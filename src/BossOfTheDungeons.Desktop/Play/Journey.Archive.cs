using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Guidebook;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public void Archive()
    {
        if (Exiting) return;
        _parents.Clear();
        var page = ArchivePage(manage: !_readOnly && _session.LoadError == null && Run != null);
        Show(page.Screen, page.Title, page.Rows);
    }

    private Choice ArchiveChoice() => new("Хроника", "Попытки, рекорды, достижения и открытия.", Open: () => ArchivePage(manage: false));

    private Sheet ArchivePage(bool manage)
    {
        if (_session.Archive is not { } archive)
            return new(Screen.Archive, "Хроника", [new("В меню", "В походе без сохранения хроника недоступна.")]);

        Choice AttemptRow(string label, string description, string name, StartConditions start)
        {
            if (!manage || start.PartySize > 1) return new(label, description);
            return new(label, $"{description} Повторите условия с первого этажа.", Confirmation:
                $"Выбрать героя для новой попытки? Сид {start.Seed} · {start.Rules.Name}. Текущий поход пока не изменится.")
            {
                OnAccept = () => Repeat(start.Seed, start.Rules, name, start.Class)
            };
        }

        var book = archive.Book;
        var knowledge = book.Knowledge;
        var mechanics = DiscoveryGuide.Mechanics.Where(knowledge.Events.Contains).ToArray();
        var rows = new List<Choice>();
        if (_session.LoadError is { } reason) rows.Add(new("Только чтение", reason));
        if (archive.Error is { } error && error != _session.LoadError) rows.Add(new("Ошибка хроники", error));
        rows.Add(new("Последние походы", $"Попыток {book.Attempts.Length} из {RunBook.Limit}.",
            book.Attempts.IsEmpty ? "Нет записей." : null, Open: () => new(Screen.Archive, "Попытки",
                book.Attempts.Select(a =>
                {
                    string state = a.Transferred ? "Передано" : StateName(a.State);
                    string name = a.Start.PartySize > 1 ? $"Отряд · {a.Start.PartySize}" : a.Start.Rules.Name;
                    return AttemptRow($"{a.Name} · {state}",
                        $"{name} · {Archetypes.For(a.Start.Class).Name} · Сид {a.Start.Seed}. Побед {a.Cleared} · " +
                        $"Корон {a.Crowns} · Печатей {a.Seals} · Тактов {a.Ticks} · Возвратов {a.Returns}.", a.Name, a.Start);
                }).ToArray())));
        rows.Add(new("Рекорды", $"Лучших результатов {book.Records.Length}.",
            book.Records.IsEmpty ? "Рекордов пока нет." : null, Open: () => new(Screen.Archive, "Рекорды",
                book.Records.OrderBy(r => r.Ticks).Select(r =>
                    AttemptRow($"{r.Name} · {r.Ticks} т.", $"{r.Group.Start.Rules.Name} · Сид {r.Group.Start.Seed}. " +
                        $"{Archetypes.For(r.Group.Start.Class).Name}. {RecordDetails(r)}", r.Name, r.Group.Start)).ToArray())));
        rows.Add(new("Достижения", string.Join(" · ", book.Achievements.Order().Select(id => id switch
        {
            Achievement.OneLife => "Одна жизнь",
            Achievement.NoFlask => "Без фляги",
            Achievement.SelfReliant => "Своими руками",
            Achievement.Crown => "Корона Атласа",
            Achievement.FourRulers => "Четыре правителя",
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        }).DefaultIfEmpty("Пока нет достижений."))));
        rows.Add(new("Открытия", $"Врагов {knowledge.Enemies.Count} · Механик {mechanics.Length} · " +
            $"Трофейных умений {knowledge.Skills.Count} · Уникальных вещей {knowledge.Items.Count}.",
            Open: () => new(Screen.Archive, "Открытия", [
                Section("Враги", knowledge.Enemies.Order().Select(DiscoveryGuide.Enemy), Enum.GetValues<EnemyKind>().Length),
                Section("Механики", mechanics.Select(DiscoveryGuide.Mechanic), DiscoveryGuide.Mechanics.Count),
                Section("Редкие приёмы", knowledge.Skills.Order().Select(DiscoveryGuide.Rare), Grimoire.All.Length),
                Section("Уникальные вещи", knowledge.Items.Order().Select(DiscoveryGuide.Unique), Enum.GetValues<UniqueId>().Length - 1)
            ])));
        if (manage)
        {
            rows.Add(new("Обновить из сохранения", "Заново учесть сохранённый поход в хронике.",
                _session.SaveError == null ? null : "Сначала сохраните поход.")
            {
                OnAccept = () => { archive.Retry(); Archive(); }
            });
            const string clear = "Удалить все результаты, достижения и открытия? Отменить удаление нельзя. Текущий поход сохранится.";
            rows.Add(new("Очистить хронику", clear, Confirmation: clear)
            {
                OnAccept = () => { archive.Clear(); Archive(); }
            });
        }
        return new(Screen.Archive, "Хроника", rows);
    }

    private static Choice Section(string title, IEnumerable<Node> known, int total)
    {
        var entries = known.Select(node => new Choice(node.Name, node.Effect)).ToArray();
        return new(title, $"Открыто {entries.Length}/{total}. Разведка и прогноз не засчитываются.",
            entries.Length == 0 ? "Нет открытых статей." : null, Open: () => new(Screen.Archive, title, entries));
    }

    private static string RecordDetails(BestTime result)
    {
        var group = result.Group;
        var detail = group.Rank == 0 ? $"{group.Start.Rules.Goal}." : $"Круг Атласа · ранг {group.Rank}.";
        if (group.Start.PartySize > 1) detail += $" Отряд · {group.Start.PartySize}.";
        if (result.Path != Ascendancy.None) detail += $" {Talents.Describe(result.Path).Name}.";
        if (group.Returned) detail += " С возвратом.";
        if (group.Rank > 0 || group.Start.Rules.OneLife)
        {
            detail += group.Stake switch
            {
                Stake.Patrol => " Только Дозор.",
                Stake.Breach => " Только Пролом.",
                _ => " Смешанная ставка."
            };
            if (result.Map.Direct) detail += " Прямой путь.";
            if (result.Map.Siege) detail += " Осада.";
            if (result.Map.RaisedAlarm) detail += " Тревога.";
        }
        return detail;
    }

    private static string StateName(CampaignState state) => state switch
    {
        CampaignState.Crowned => "Корона собора",
        CampaignState.Completed => "Эхо пройдено",
        CampaignState.Fallen => "Поражение",
        CampaignState.Victory => "Цель достигнута",
        CampaignState.Crossroads => "Развилка",
        CampaignState.Fighting => "Бой",
        _ => "Лагерь"
    };
}
