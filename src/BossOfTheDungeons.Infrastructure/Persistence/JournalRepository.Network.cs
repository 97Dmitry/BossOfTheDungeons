using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.Model;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;
using Microsoft.EntityFrameworkCore;

namespace BossOfTheDungeons.Infrastructure.Persistence;

internal sealed partial class JournalRepository
{
    internal NetworkJournal? ReadNetwork()
    {
        if (Header("network") is not { } row) return null;
        var journal = Network(row);
        journal.Restore();
        Cursor = new(journal, journal.Revision, 0);
        return journal;
    }

    private NetworkJournal Network(CampaignRow row)
    {
        var owner = Projection.SingleHeader(db.Owners, "сетевого журнала");
        if (owner == null || owner.Attempt != row.Attempt || owner.Format != NetworkJournalJson.CurrentVersion ||
            owner.Generation < 1 || owner.Revision is < 0 or > Campaign.DecisionLimit)
            throw new InvalidDataException("Неверная версия или состояние сетевого журнала.");

        var roster = Roster(row);
        var commits = new NetworkCommit[owner.Revision];
        int revision = 0, count = 0, bytes = 0;
        // Walk both sequences in order. A join could hide dangling decisions
        // or a request that lost every vote.
        using var actions = db.Decisions.OrderBy(d => d.Revision).ThenBy(d => d.Position).AsEnumerable().GetEnumerator();
        bool more = actions.MoveNext();
        foreach (var request in db.Commits.OrderBy(c => c.Revision))
        {
            if (++revision > commits.Length || request.Revision != revision || request.Attempt != row.Attempt ||
                request.ActionId.Length is < 1 or > 64)
                throw new InvalidDataException("Нарушена история сетевых запросов.");
            var batch = ImmutableArray.CreateBuilder<PartyDecision>();
            while (more && actions.Current.Revision == revision)
            {
                var item = actions.Current;
                if (item.Attempt != row.Attempt || item.Position != batch.Count + 1 || batch.Count >= 5 ||
                    ++count > Campaign.DecisionLimit)
                    throw new InvalidDataException("Нарушен порядок решений сетевого отряда.");
                bytes = Projection.CheckSize((long)bytes + Encoding.UTF8.GetByteCount(item.Payload));
                batch.Add(Projection.Decode<PartyDecision>(item.Payload));
                more = actions.MoveNext();
            }
            if (batch.Count == 0 || batch[^1].Seat != request.Seat)
                throw new InvalidDataException("Запрос не совпадает с последним решением участника.");
            commits[revision - 1] = new(request.Seat, request.RequestId, request.ActionId, batch.ToImmutable());
        }
        if (more || revision != commits.Length)
            throw new InvalidDataException("Длина сетевого журнала не совпала с ревизией.");

        if (owner.Transfer != null) Projection.CheckSize((long)bytes + Encoding.UTF8.GetByteCount(owner.Transfer));
        var transfer = owner.Transfer == null ? null : Projection.Decode<TransferStamp>(owner.Transfer);
        return NetworkJournal.Rehydrate(NetworkJournalJson.Instance, row.Attempt, row.Seed, roster, owner.Generation,
            owner.Host, Projection.Parse<HostStatus>(owner.Status), transfer, commits, owner.Digest);
    }

    internal void WriteNetwork(NetworkJournal journal, bool createOnly)
    {
        if (createOnly && db.Campaigns.Any()) throw new IOException("В этом файле уже есть поход. Выберите свободное имя файла.");
        var previous = Cursor?.Source as NetworkJournal;
        if (previous == null && Header("network") is { } row) previous = Network(row);
        var (digest, bytes) = NetworkJournalJson.Measure(journal);
        Projection.CheckSize(bytes);
        string? transfer = journal.Transfer == null ? null : JsonSerializer.Serialize(journal.Transfer, Replay.Options);
        string status = journal.Status.ToString();
        if (previous == null)
        {
            Insert(new(journal.AttemptId, "network", PartyReplay.CurrentVersion, PartyReplay.CurrentRevision,
                journal.Seed, journal.Roster.Count, null, null, null), journal.Roster);
            db.Owners.Add(new(journal.AttemptId, NetworkJournalJson.CurrentVersion, journal.Generation,
                journal.HostSeat, status, transfer, journal.Revision, digest));
        }
        else
        {
            string expected = previous.Digest;
            if (previous.Revision == journal.Revision && expected == digest) return;
            if (!journal.CanReplace(previous) || db.Owners
                .Where(o => o.Attempt == journal.AttemptId && o.Digest == expected && o.Status != "Transferred")
                .ExecuteUpdate(update => update
                    .SetProperty(o => o.Generation, journal.Generation)
                    .SetProperty(o => o.Host, journal.HostSeat)
                    .SetProperty(o => o.Status, status)
                    .SetProperty(o => o.Transfer, transfer)
                    .SetProperty(o => o.Revision, journal.Revision)
                    .SetProperty(o => o.Digest, digest)) != 1)
                throw new InvalidDataException("Журнал отряда изменился или права перешли другому хосту. Проверьте, у кого действующее сохранение.");
        }

        // The owner change and every vote of a new request share a transaction.
        for (int i = previous?.Revision ?? 0; i < journal.Revision; i++)
        {
            var commit = journal.Commits[i];
            db.Commits.Add(new(i + 1, journal.AttemptId, commit.Seat, commit.RequestId, commit.ActionId));
            db.Decisions.AddRange(commit.Decisions.Select((step, index) =>
                new DecisionRow(journal.AttemptId, i + 1, index + 1, JsonSerializer.Serialize(step, Replay.Options))));
        }
        Cursor = new(journal, journal.Revision, 0);
    }
}
