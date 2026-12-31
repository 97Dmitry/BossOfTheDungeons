using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;

namespace BossOfTheDungeons.Desktop.Audio;

// Both the film and the public room projection describe confirmed actions.
// A caption always names the actor or target, even on a silent client.
internal readonly record struct CombatCue(Cue Sound, string Text, float At = 0, bool Heavy = false)
{
    public int Priority => Sound switch
    {
        Cue.Bell => 5,
        Cue.Phase => 4,
        Cue.Revive or Cue.Death or Cue.Interrupt => 3,
        Cue.Burn or Cue.Shock or Cue.Block => 2,
        _ => 1
    };

    internal static CombatCue? Describe(EventKind kind, Status? status, string? enemy, string hero,
        int amount = 0, bool critical = false) => kind switch
        {
            EventKind.Enrage when enemy != null => new(Cue.Phase, $"{enemy} · фаза II", Heavy: true),
            EventKind.ThirdPhase when enemy != null => new(Cue.Phase, $"{enemy} · фаза III", Heavy: true),
            EventKind.Interrupted when enemy != null => new(Cue.Interrupt, $"{enemy} · приём сорван"),
            EventKind.Death when enemy != null => new(Cue.Death, $"{enemy} · гибель"),
            EventKind.Revived => new(Cue.Revive, $"{hero} · возвращение в бой"),
            EventKind.Guard => new(Cue.Block, $"{hero} · защита"),
            EventKind.Braced => new(Cue.Block, $"Щит к щиту · {hero}"),
            EventKind.EnemyBlocked when enemy != null => new(Cue.Block, $"{enemy} · блок"),
            EventKind.Flask => new(Cue.Heal, $"{hero} · фляга"),
            EventKind.EnemyHeal when enemy != null => new(Cue.Heal, $"{enemy} · исцеление"),
            EventKind.Prayer => new(Cue.Heal, $"{hero} · молитва"),
            EventKind.Afflicted or EventKind.Wound when status == Status.Burn =>
                new(Cue.Burn, $"{(kind == EventKind.Wound ? hero : enemy)} · поджог"),
            EventKind.Afflicted or EventKind.Wound when status == Status.Shock =>
                new(Cue.Shock, $"{(kind == EventKind.Wound ? hero : enemy)} · шок"),
            EventKind.Strike or EventKind.EnemyStrike or EventKind.Reflection or EventKind.Execution or EventKind.Explosion
                when enemy != null => new(Cue.Hit, $"{(kind == EventKind.EnemyStrike ? hero : enemy)} · " +
                    $"{(critical ? "критический удар" : "удар")} −{amount}", Heavy: critical || kind == EventKind.Explosion),
            EventKind.Wave => new(Cue.Hit, $"{hero} · волна −{amount}", Heavy: true),
            EventKind.Collapse => new(Cue.Hit, $"{hero} · обвал", Heavy: true),
            _ => null
        };

    internal static CombatCue Fallen(string hero) => new(Cue.Bell, $"{hero} · звон по павшему", Heavy: true);

    public static string Summary(IEnumerable<BattleEvent> events, IReadOnlyList<Enemy> enemies) =>
        Summary(events.Select(e => new PartyEvent(0, 0, e)), enemies, _ => "Герой");

    public static string Summary(IEnumerable<PartyEvent> events, IReadOnlyList<Enemy> enemies, Func<int, string> hero)
    {
        var highlights = events.Select(entry => Describe(entry.Event.Kind, entry.Event.Status,
                (uint)entry.Event.Subject < enemies.Count ? enemies[entry.Event.Subject].Name : null,
                entry.Event.Kind == EventKind.Braced ? $"{hero(entry.Seat)} и {hero(entry.Event.Subject)}" : hero(entry.Seat)))
            .OfType<CombatCue>().Where(c => c.Priority >= 2).DistinctBy(c => c.Text)
            .OrderByDescending(c => c.Priority).Take(3).Select(c => c.Text).ToArray();
        return highlights.Length == 0 ? "" : $" {string.Join(". ", highlights)}.";
    }
}
