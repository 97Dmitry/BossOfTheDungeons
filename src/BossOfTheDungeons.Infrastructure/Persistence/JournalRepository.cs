using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.Model;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;
using Microsoft.EntityFrameworkCore;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// The cursor belongs to a single exclusive lease. A failed transaction
// discards it. It is never used to satisfy a read or a recovery check.
internal sealed record JournalCursor(object Source, int Count, int Bytes);

internal sealed partial class JournalRepository(SaveDbContext db)
{
    internal JournalCursor? Cursor { get; set; }

    internal Campaign? ReadSolo()
    {
        if (Header("solo") is not { } row) return null;
        var run = Solo(row, out int bytes);
        Cursor = new(run, run.History.Count, bytes);
        return run;
    }

    internal PartyCampaign? ReadParty()
    {
        if (Header("party") is not { } row) return null;
        var party = Party(row, out int bytes);
        // Cancelling an unfinished proposal may append a new refusal.
        Cursor = new(party, party.History.Count, bytes);
        party.CancelPending();
        return party;
    }

    internal SavedRun? ReadForReview()
    {
        var row = Header();
        if (row == null) return null;
        if (row.Kind == "solo") return new SavedRun(Solo: Solo(row, out _));
        if (row.Kind == "party") return new SavedRun(Party: Party(row, out _));
        var journal = Network(row);
        return new SavedRun(Party: journal.Restore(), Network: journal);
    }

    private CampaignRow? Header(string? expected = null)
    {
        var row = Projection.SingleHeader(db.Campaigns, "похода");
        if (row == null)
        {
            if (db.Heroes.Any() || db.Decisions.Any() || db.Owners.Any() || db.Commits.Any())
                throw new InvalidDataException("В базе отсутствует заголовок похода.");
            return null;
        }
        if (row.Kind is not ("solo" or "party" or "network") || expected != null && row.Kind != expected)
            throw new InvalidDataException("Это сохранение другого режима. Проверьте, выбран ли файл одиночного похода или отряда.");
        if (row.Version != RulesEdition.Version)
            throw new InvalidDataException($"Версия журнала {row.Version} несовместима с игрой.");
        if (row.Revision != (row.Kind == "solo" ? RulesEdition.Solo : RulesEdition.Party))
            throw new InvalidDataException($"Редакция журнала v{row.Version} несовместима с игрой.");
        if (row.Attempt == Guid.Empty || row.Slot != 1 || row.PartySize is < 1 or > 4 ||
            (row.Kind == "solo") != (row.PartySize == 1) || (row.Kind == "network") != (row.HistoryLength == null) ||
            row.HistoryLength is < 0 or > Campaign.DecisionLimit ||
            (row.Mode != null) != (row.Kind == "solo") || (row.Challenge != null) != (row.Kind == "solo") ||
            row.Kind != "network" && (db.Owners.Any() || db.Commits.Any()))
            throw new InvalidDataException("Повреждён заголовок журнала.");
        return row;
    }

    private PartyMember[] Roster(CampaignRow row)
    {
        var heroes = db.Heroes.OrderBy(h => h.Seat).ToArray();
        if (heroes.Length != row.PartySize || heroes.Where((hero, seat) =>
            hero.Attempt != row.Attempt || hero.Seat != seat || !Character.ValidName(hero.Name)).Any())
            throw new InvalidDataException("Повреждён состав отряда.");
        return [.. heroes.Select(h => new PartyMember(h.Name, Projection.Parse<CharacterClassEnum>(h.Class)))];
    }

    private Campaign Solo(CampaignRow row, out int bytes)
    {
        var hero = Roster(row)[0];
        var header = new Replay(row.Version, row.Revision, hero.Name, hero.Class, row.Seed,
            Projection.Parse<RunMode>(row.Mode!), Projection.Parse<ChallengeId>(row.Challenge!), row.Attempt, []);
        if (!new RunRules(header.Mode, header.Challenge).Valid)
            throw new InvalidDataException("Несовместимые режим и испытание.");
        bytes = HeaderSize(header);
        return (header with { Actions = Actions<Decision>(row, ref bytes) }).Restore();
    }

    private PartyCampaign Party(CampaignRow row, out int bytes)
    {
        var header = new PartyReplay(row.Version, row.Revision, row.Attempt, row.Seed, Roster(row), []);
        bytes = HeaderSize(header);
        return (header with { Actions = Actions<PartyDecision>(row, ref bytes) }).Restore();
    }

    private T[] Actions<T>(CampaignRow row, ref int bytes)
    {
        var actions = new T[row.HistoryLength!.Value];
        int i = 0;
        foreach (var item in db.Decisions.OrderBy(d => d.Position))
        {
            if (i == actions.Length || item.Attempt != row.Attempt || item.Revision != null || item.Position != i + 1)
                throw new InvalidDataException("Нарушен порядок решений похода.");
            bytes = WithDecision(bytes, i, item.Payload);
            actions[i++] = Projection.Decode<T>(item.Payload);
        }
        if (i != actions.Length) throw new InvalidDataException("Число решений в журнале не совпадает с записью о походе.");
        return actions;
    }

    private static int HeaderSize<T>(T header) => JsonSerializer.SerializeToUtf8Bytes(header, Replay.Options).Length;
    private static int WithDecision(int size, int index, string payload) =>
        Projection.CheckSize((long)size + Encoding.UTF8.GetByteCount(payload) + (index == 0 ? 0 : 1));

    internal void Write(Campaign run) =>
        Checkpoint(run, run.AttemptId, run.History, () =>
        {
            var header = new Replay(Replay.CurrentVersion, Replay.CurrentRevision, run.Hero.Name, run.Hero.Class,
                run.Seed, run.Rules.Mode, run.Rules.Challenge, run.AttemptId, []);
            Insert(new(run.AttemptId, "solo", header.Version, header.Revision, run.Seed, 1, run.History.Count,
                header.Mode.ToString(), header.Challenge.ToString()), [new PartyMember(header.Name, header.Class)]);
            return HeaderSize(header);
        });

    internal void Write(PartyCampaign run) =>
        Checkpoint(run, run.AttemptId, run.History, () =>
        {
            var header = new PartyReplay(PartyReplay.CurrentVersion, PartyReplay.CurrentRevision,
                run.AttemptId, run.Seed, [.. run.Roster], []);
            Insert(new(run.AttemptId, "party", header.Version, header.Revision, run.Seed, run.Roster.Count,
                run.History.Count, null, null), run.Roster);
            return HeaderSize(header);
        });

    private void Insert(CampaignRow row, IReadOnlyList<PartyMember> roster)
    {
        db.Campaigns.Add(row);
        db.Heroes.AddRange(roster.Select((hero, seat) => new HeroRow(seat, row.Attempt, hero.Name, hero.Class.ToString())));
    }

    private void Checkpoint<T>(object source, Guid id, IReadOnlyList<T> history, Func<int> replace)
    {
        int start = 0, bytes;
        if (Cursor is { } saved && ReferenceEquals(saved.Source, source))
        {
            start = saved.Count;
            bytes = saved.Bytes;
            int count = history.Count;
            if (start == count) return;
            if (start > count || db.Campaigns.Where(c => c.Attempt == id && c.HistoryLength == start)
                .ExecuteUpdate(update => update.SetProperty(c => c.HistoryLength, count)) != 1)
                throw new InvalidDataException("Журнал изменился. Откройте поход заново.");
        }
        else
        {
            // Explicit replacement must also remove rows whose foreign keys
            // were damaged. A cascade alone cannot reach orphaned records.
            db.Decisions.ExecuteDelete();
            db.Commits.ExecuteDelete();
            db.Owners.ExecuteDelete();
            db.Heroes.ExecuteDelete();
            db.Campaigns.ExecuteDelete();
            bytes = replace();
        }
        for (int i = start; i < history.Count; i++)
        {
            string payload = JsonSerializer.Serialize(history[i], Replay.Options);
            bytes = WithDecision(bytes, i, payload);
            db.Decisions.Add(new(id, null, i + 1, payload));
        }
        Cursor = new(source, history.Count, bytes);
    }
}
