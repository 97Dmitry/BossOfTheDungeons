using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Battles;

namespace BossOfTheDungeons.Desktop.Audio;

// Both the film and the public room projection describe confirmed actions.
// A caption always names the actor or target, even on a silent client.
internal readonly record struct CombatCue(Cue Sound, string Text, float At = 0, bool Heavy = false)
{
    public bool CaptionOnly { get; private init; }
    private bool ProtectsAlly { get; init; }
    private bool SpendsWound { get; init; }

    public int Priority => Sound switch
    {
        Cue.Bell => 5,
        Cue.Phase => 4,
        _ when ProtectsAlly || SpendsWound => 3,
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
            EventKind.Antidote => new(Cue.Block, $"{hero} · Противоядие · снято доз яда — {amount}"),
            EventKind.Guard => new(Cue.Block, $"{hero} · защита"),
            EventKind.Braced => new(Cue.Block, $"Щит к щиту · {hero}"),
            EventKind.EnemyBlocked when enemy != null => new(Cue.Block, $"{enemy} · блок"),
            EventKind.Flask => new(Cue.Heal, $"{hero} · фляга"),
            EventKind.EnemyHeal when enemy != null => new(Cue.Heal, $"{enemy} · исцеление"),
            EventKind.Prayer => new(Cue.Heal, $"{hero} · молитва"),
            EventKind.Discharge when enemy != null && status is Status.Burn or Status.Bleed or Status.Poison =>
                new(Cue.Hit, $"{enemy} · {WoundSpending.Name(status.Value)} −{amount}", Heavy: true) { SpendsWound = true },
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

    internal static CombatCue PathEffect(BattleEvent entry, string guardian, string? ally)
    {
        string action = ally == null ? guardian : $"{guardian} → {ally}";
        return new(Cue.Block, $"{action} · {PathEffectText.Describe(entry.Source, entry.Amount, entry.Status)}")
        { ProtectsAlly = ally != null, CaptionOnly = PathTalents.Bonus(entry.Source) != null };
    }

    internal static CombatCue Fallen(string hero) => new(Cue.Bell, $"{hero} · звон по павшему", Heavy: true);

    public static string Summary(IEnumerable<BattleEvent> events, IReadOnlyList<Enemy> enemies) =>
        // The solo report already lists Guard alongside the changes to the hero's resources.
        Summary(events.Where(e => e.Kind != EventKind.Guard).Select(e => new PartyEvent(0, 0, e)), enemies, _ => "Герой");

    public static string Summary(IEnumerable<PartyEvent> events, IReadOnlyList<Enemy> enemies, Func<int, string> hero)
    {
        var effects = new List<string>();
        var highlights = new List<CombatCue>();
        foreach (var (_, seat, entry) in events)
        {
            if (entry.Kind == EventKind.PathEffect)
            {
                effects.Add(PathEffect(entry, hero(seat), entry.ProtectedSeat is int ally ? hero(ally) : null).Text);
                continue;
            }
            var cue = Describe(entry.Kind, entry.Status,
                (uint)entry.Subject < enemies.Count ? enemies[entry.Subject].Name : null,
                entry.Kind == EventKind.Braced ? $"{hero(seat)} и {hero(entry.Subject)}" : hero(seat), entry.Amount);
            if (cue is { Priority: >= 2 } hit) highlights.Add(hit);
        }
        var lines = effects.Distinct().Concat(highlights.DistinctBy(c => c.Text)
            .OrderByDescending(c => c.Priority).Take(3).Select(c => c.Text)).ToArray();
        return lines.Length == 0 ? "" : $" {string.Join(". ", lines)}.";
    }
}
