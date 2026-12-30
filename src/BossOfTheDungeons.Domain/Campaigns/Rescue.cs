namespace BossOfTheDungeons.Domain.Campaigns;

public enum Rescue { Spark, Seal }

public static class Rescues
{
    public const int UnlockFloor = 5;

    public static string Name(Rescue item) => item switch
    {
        Rescue.Spark => "Искра жизни",
        Rescue.Seal => "Печать воскрешения",
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    public static int Price(Rescue item) => item switch
    {
        Rescue.Spark => 160,
        Rescue.Seal => 400,
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    // Disjoint intervals in one draw per slot. The shop and each family of
    // encounters have streams independent of equipment, pages and essences.
    private static Rescue? Pick(int roll, int sparks, int seals) =>
        roll < sparks ? Rescue.Spark : roll < sparks + seals ? Rescue.Seal : null;

    internal static Rescue? ShopOffer(Dice dice) => Pick(dice.Next(10_000), 600, 150);

    internal static Rescue? Drop(EnemyKind kind, int roll) => kind switch
    {
        EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy => Pick(roll, 50, 10),
        EnemyKind.Keeper or EnemyKind.Widow or EnemyKind.Kiln or EnemyKind.Ringer or EnemyKind.Tollkeeper => Pick(roll, 100, 25),
        EnemyKind.Smelter or EnemyKind.Gardener or EnemyKind.Astronomer or EnemyKind.Namesake => Pick(roll, 200, 50),
        _ => null
    };

    internal static Rewards Include(RunRandom random, Dungeon room, Rewards prize)
    {
        if (room.Visit is { Trial: true, Final: false }) return prize;
        var dice = room.Visit is { } visit
            ? random.For(StreamId.AtlasRescue, (int)visit.District, room.Depth - Dungeon.FinalDepth)
            : random.For(StreamId.Rescue, room.Depth, (int)room.Route);
        foreach (var enemy in room.Enemies)
            if (Drop(enemy.Kind, dice.Next(10_000)) is { } item)
                prize = prize with { RescueItems = prize.RescueItems.Add(item) };
        return prize;
    }
}

public sealed record Revival(int Life, HeroStats Before, HeroStats After, int Resurrections);
