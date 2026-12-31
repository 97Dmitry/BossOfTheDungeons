using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.Model;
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

    internal SavedRun? ReadForReview()
    {
        var row = Header();
        if (row == null) return null;
        if (row.Kind == "solo") return new SavedRun(Solo(row, out _));
        return new SavedRun(Network(row));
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
        if (row.Kind is not ("solo" or "network") || expected != null && row.Kind != expected)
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
        var rules = new RunRules(Projection.Parse<RunMode>(row.Mode!), Projection.Parse<ChallengeId>(row.Challenge!));
        if (!rules.Valid) throw new InvalidDataException("Несовместимые режим и испытание.");
        var run = Campaign.Start(hero.Name, hero.Class, row.Seed, rules, row.Attempt);
        bytes = 0;
        foreach (var item in db.Decisions.OrderBy(d => d.Position))
        {
            if (item.Attempt != row.Attempt || item.Revision != null ||
                item.Position != run.History.Count + 1 || item.Position > row.HistoryLength)
                throw new InvalidDataException("Нарушен порядок решений похода.");
            bytes = Projection.AddBytes(bytes, item.Payload);
            if (!run.Play(Projection.Decode<Decision>(item.Payload)))
                throw new InvalidDataException($"Недопустимое действие №{item.Position}.");
        }
        if (run.History.Count != row.HistoryLength)
            throw new InvalidDataException("Число решений в журнале не совпадает с записью о походе.");
        return run;
    }

    private void Insert(CampaignRow row, IReadOnlyList<PartyMember> roster)
    {
        db.Campaigns.Add(row);
        db.Heroes.AddRange(roster.Select((hero, seat) => new HeroRow(seat, row.Attempt, hero.Name, hero.Class.ToString())));
    }

    internal void Write(Campaign run)
    {
        var id = run.AttemptId;
        var history = run.History;
        int start = 0, bytes;
        if (Cursor is { } saved && ReferenceEquals(saved.Source, run))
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
            Insert(new(id, "solo", RulesEdition.Version, RulesEdition.Solo, run.Seed, 1, history.Count,
                run.Rules.Mode.ToString(), run.Rules.Challenge.ToString()), [new PartyMember(run.Hero.Name, run.Hero.Class)]);
            bytes = 0;
        }
        for (int i = start; i < history.Count; i++)
        {
            string payload = JsonSerializer.Serialize(history[i], DecisionCodec.Options);
            bytes = Projection.AddBytes(bytes, payload);
            db.Decisions.Add(new(id, null, i + 1, payload));
        }
        Cursor = new(run, history.Count, bytes);
    }
}
