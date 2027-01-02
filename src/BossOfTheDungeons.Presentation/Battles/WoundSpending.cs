namespace BossOfTheDungeons.Presentation.Battles;

public static class WoundSpending
{
    public static string Name(Status status) => Facets.Describe(status switch
    {
        Status.Burn => Facet.Detonation,
        Status.Bleed => Facet.OpenWound,
        Status.Poison => Facet.VenomBurst,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    }).Name;

    public static string Describe(Status status, int damage, int remaining)
    {
        string spent = status switch
        {
            Status.Burn => "снят поджог",
            Status.Bleed => "снято кровотечение",
            Status.Poison => "снята 1 доза яда",
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        string left = status == Status.Poison ? $"осталось доз яда · {remaining}" : $"осталось {remaining} т.";
        return $"{Name(status)} · {spent} · урон {damage} · {left}";
    }

    public static string Brief(Status status, int damage, int remaining) =>
        $"{Name(status)} −{damage} · {Balance(status, remaining)}";

    public static string Balance(Status status, int remaining) =>
        status == Status.Poison ? $"яд ×{remaining}" : $"{Labels.StatusName(status)} {remaining} т.";

    public static int Remaining(RoomEnemy enemy, Status status) => enemy.Health == 0 ? 0 :
        status == Status.Poison ? enemy.Effects.Count(e => e.Kind == status) :
        enemy.Effects.FirstOrDefault(e => e.Kind == status)?.Turns ?? 0;

    public static int Remaining(Enemy enemy, Status status) => !enemy.Alive ? 0 :
        status == Status.Poison ? enemy.Effects.Active.Count(e => e.Kind == status) :
        enemy.Effects.Active.FirstOrDefault(e => e.Kind == status)?.Turns ?? 0;
}
