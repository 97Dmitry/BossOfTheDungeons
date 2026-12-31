using System.Collections.Immutable;

namespace BossOfTheDungeons.Application.Journals;

// One committed request is one revision. A confirmed proposal stores its
// proposal and all required votes together, never a partially approved vote.
public sealed record NetworkCommit(int Seat, Guid RequestId, string ActionId, ImmutableArray<PartyDecision> Decisions);

public sealed partial record NetworkJournal
{
    private readonly IJournalIntegrity _integrity;

    public Guid AttemptId { get; }
    public int Seed { get; }
    public IReadOnlyList<PartyMember> Roster { get; }
    public int Generation { get; private init; }
    public int HostSeat { get; private init; }
    public HostStatus Status { get; private init; }
    public TransferStamp? Transfer { get; private init; }
    public IReadOnlyList<NetworkCommit> Commits { get; private init; }
    public int Revision => Commits.Count;

    private NetworkJournal(IJournalIntegrity integrity, Guid attemptId, int seed, PartyMember[] roster, int generation, NetworkCommit[] commits)
    {
        _integrity = integrity;
        AttemptId = attemptId;
        Seed = seed;
        Roster = Array.AsReadOnly(roster);
        Generation = generation;
        Commits = Array.AsReadOnly(commits);
    }

    public static NetworkJournal Start(IJournalIntegrity integrity, PartyCampaign run)
    {
        if (run.CurrentHall != null)
            throw new InvalidDataException("Проба мастерской не входит в журнал похода.");
        if (run.History.Count != 0) throw new InvalidDataException("Для сетевого старта нужен новый отряд.");
        return new(integrity, run.AttemptId, run.Seed, [.. run.Roster], 1, []);
    }

    // The host has already played this batch on a candidate copy. Leave the
    // published journal unchanged until the candidate file replaces it.
    public NetworkJournal Append(NetworkCommit commit)
    {
        if (Status != HostStatus.Active) throw new InvalidDataException("Этот хост больше не может записывать решения отряда.");
        Validate(commit);
        if (Commits.Any(c => c.Seat == commit.Seat && c.RequestId == commit.RequestId))
            throw new InvalidDataException("Повтор запроса в сетевом журнале.");
        if (Commits.Sum(c => c.Decisions.Length) + commit.Decisions.Length > Campaign.DecisionLimit)
            throw new InvalidDataException("Сетевой журнал заполнен.");
        return this with { Commits = Array.AsReadOnly<NetworkCommit>([.. Commits, commit]) };
    }

    private void Validate(NetworkCommit commit)
    {
        if (commit == null || commit.RequestId == Guid.Empty || (uint)commit.Seat >= Roster.Count ||
            commit.ActionId is not { Length: >= 1 and <= 64 } ||
            !commit.ActionId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or ':' or '.') ||
            commit.Decisions.IsDefault || commit.Decisions.Length is < 1 or > 5 || commit.Decisions[^1]?.Seat != commit.Seat)
            throw new InvalidDataException("Неверные данные сетевого запроса.");

        var actions = commit.Decisions;
        if (actions.Length == 1 && actions[0] is PartyDecision.Personal or PartyDecision.Act) return;
        if (actions.Length < 2 ||
            actions[0] is not (PartyDecision.Propose or PartyDecision.PassLead or PartyDecision.OfferGift or
                PartyDecision.Revive or PartyDecision.Brace) ||
            actions[0] is PartyDecision.Brace brace && (actions.Length != 2 || commit.Seat != brace.Partner) ||
            actions.Skip(1).Any(d => d is not PartyDecision.Confirm) ||
            !commit.ActionId.StartsWith("yes-", StringComparison.Ordinal) ||
            !Guid.TryParseExact(commit.ActionId.AsSpan(4), "N", out var proposal) || proposal == Guid.Empty)
            throw new InvalidDataException("Неверное общее решение отряда.");
    }

    public PartyCampaign Restore() => ReplayThrough(Commits.Count);

    private PartyCampaign ReplayThrough(int count)
    {
        var party = PartyCampaign.Start(Roster, Seed, AttemptId);
        var seen = new HashSet<(int Seat, Guid RequestId)>();
        foreach (var commit in Commits.Take(count))
        {
            Validate(commit);
            if (!seen.Add((commit.Seat, commit.RequestId)))
                throw new InvalidDataException("Повтор запроса в сетевом журнале.");
            foreach (var decision in commit.Decisions)
                if (!party.Play(decision.Seat, decision))
                    throw new InvalidDataException($"Недопустимое решение отряда №{party.History.Count + 1}.");
            if (party.Pending != null) throw new InvalidDataException("Не все участники подтвердили решение.");
        }
        return party;
    }

    public string Digest => _integrity.Digest(this);

    public static NetworkJournal Rehydrate(IJournalIntegrity integrity, Guid attemptId, int seed,
        PartyMember[] roster, int generation, int hostSeat, HostStatus status, TransferStamp? transfer,
        NetworkCommit[] commits, string digest)
    {
        var journal = new NetworkJournal(integrity, attemptId, seed, [.. roster], generation, [.. commits])
        {
            HostSeat = hostSeat,
            Status = status,
            Transfer = transfer
        };
        if (journal.Digest != digest)
            throw new InvalidDataException("Контрольная сумма сетевого журнала не совпала. Проверьте, что у вас полная копия файла.");
        journal.ValidateOwner();
        return journal;
    }
}
