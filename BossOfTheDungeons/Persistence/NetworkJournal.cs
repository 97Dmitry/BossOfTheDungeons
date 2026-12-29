using System.Text.Json;

namespace BossOfTheDungeons.Persistence;

// One committed request is one revision. A confirmed proposal stores its
// proposal and all required votes together, never a partially approved vote.
internal sealed record NetworkCommit(int Seat, Guid RequestId, string ActionId, PartyDecision[] Decisions);

internal sealed partial record NetworkJournal
{
    internal const int CurrentVersion = 2;

    // Version and Revision identify the rules for replay. CommittedRevision
    // instead counts durable requests, independently of the wire protocol.
    private sealed record Document(int NetworkVersion, int Version, int Revision, Guid AttemptId,
        int Seed, PartyMember[] Roster, int Generation, int HostSeat, HostStatus Status, TransferStamp? Transfer,
        int CommittedRevision, NetworkCommit[] Commits, string Digest);

    public Guid AttemptId { get; }
    public int Seed { get; }
    public IReadOnlyList<PartyMember> Roster { get; }
    public int Generation { get; private init; }
    public int HostSeat { get; private init; }
    public HostStatus Status { get; private init; }
    public TransferStamp? Transfer { get; private init; }
    public IReadOnlyList<NetworkCommit> Commits { get; private init; }
    public int Revision => Commits.Count;

    private NetworkJournal(Guid attemptId, int seed, PartyMember[] roster, int generation, NetworkCommit[] commits)
    {
        AttemptId = attemptId;
        Seed = seed;
        Roster = Array.AsReadOnly(roster);
        Generation = generation;
        Commits = Array.AsReadOnly(commits);
    }

    public static NetworkJournal Start(PartyCampaign run)
    {
        if (run.History.Count != 0) throw new InvalidDataException("Для сетевого старта нужен новый отряд.");
        return new(run.AttemptId, run.Seed, [.. run.Roster], 1, []);
    }

    // The host has already played this batch on a candidate copy. Leave the
    // published journal unchanged until the candidate file replaces it.
    public NetworkJournal Append(NetworkCommit commit)
    {
        if (Status != HostStatus.Active) throw new InvalidDataException("Права записи у этого хоста нет.");
        Validate(commit);
        if (Commits.Any(c => c.Seat == commit.Seat && c.RequestId == commit.RequestId))
            throw new InvalidDataException("Повтор запроса в сетевом журнале.");
        if (Commits.Sum(c => c.Decisions.Length) + commit.Decisions.Length > Campaign.DecisionLimit)
            throw new InvalidDataException("Сетевой журнал заполнен.");
        var copy = commit with { Decisions = [.. commit.Decisions] };
        return this with { Commits = Array.AsReadOnly<NetworkCommit>([.. Commits, copy]) };
    }

    private void Validate(NetworkCommit commit)
    {
        if (commit == null || commit.RequestId == Guid.Empty || (uint)commit.Seat >= Roster.Count ||
            commit.ActionId is not { Length: >= 1 and <= 64 } ||
            !commit.ActionId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or ':' or '.') ||
            commit.Decisions is not { Length: >= 1 and <= 5 } || commit.Decisions[^1]?.Seat != commit.Seat)
            throw new InvalidDataException("Неверные данные сетевого запроса.");

        var actions = commit.Decisions;
        if (actions.Length == 1 && actions[0] is PartyDecision.Personal or PartyDecision.Act) return;
        if (actions.Length < 2 ||
            actions[0] is not (PartyDecision.Propose or PartyDecision.PassLead or PartyDecision.OfferGift or PartyDecision.Revive) ||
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

    private Document Snapshot() => new(CurrentVersion, PartyReplay.CurrentVersion, PartyReplay.CurrentRevision,
        AttemptId, Seed, [.. Roster], Generation, HostSeat, Status, Transfer, Revision, [.. Commits], "");

    public string Digest => Checksum(Snapshot());

    public void Write(Stream output)
    {
        var document = Snapshot();
        JsonSerializer.Serialize(output, document with { Digest = Checksum(document) }, Replay.Options);
    }

    public static NetworkJournal Read(Stream input) => Replay.ReadDocument(input, root =>
    {
        var journal = Parse(root);
        journal.Restore();
        return journal;
    });

    internal static NetworkJournal Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(Document.NetworkVersion), out var marker) ||
            marker.ValueKind != JsonValueKind.Number || !marker.TryGetInt32(out int version) || version != CurrentVersion)
            throw new InvalidDataException("Нужен отдельный сетевой журнал поддерживаемой версии.");
        Replay.CheckHeader(root, PartyReplay.CurrentVersion, PartyReplay.CurrentRevision);
        Replay.CheckIdentity(root);
        if (!root.TryGetProperty(nameof(Roster), out var roster) || roster.ValueKind != JsonValueKind.Array ||
            roster.GetArrayLength() is < 2 or > 4)
            throw new InvalidDataException("В журнале нужен отряд из 2–4 героев.");
        if (!root.TryGetProperty(nameof(Commits), out var commits) || commits.ValueKind != JsonValueKind.Array ||
            commits.GetArrayLength() > Campaign.DecisionLimit)
            throw new InvalidDataException("Неверная история сетевых запросов.");

        var document = root.Deserialize<Document>(Replay.Options)!;
        if (document.Generation < 1 || document.CommittedRevision != document.Commits.Length ||
            !root.GetProperty(nameof(Status)).ValueEquals(document.Status.ToString()))
            throw new InvalidDataException("Неверный статус, поколение или ревизия сетевого журнала.");
        for (int i = 0; i < document.Roster.Length; i++)
        {
            var member = document.Roster[i];
            if (member == null || !Character.ValidName(member.Name) || !Enum.IsDefined(member.Class) ||
                !roster[i].GetProperty(nameof(PartyMember.Class)).ValueEquals(member.Class.ToString()))
                throw new InvalidDataException("Неверное имя или класс участника отряда.");
        }
        if (document.Digest != Checksum(document with { Digest = "" }))
            throw new InvalidDataException("Контрольная сумма сетевого журнала не совпала.");
        var journal = new NetworkJournal(document.AttemptId, document.Seed, document.Roster, document.Generation, document.Commits)
        {
            HostSeat = document.HostSeat,
            Status = document.Status,
            Transfer = document.Transfer
        };
        journal.ValidateOwner();
        return journal;
    }
}
