namespace BossOfTheDungeons.Domain.Crafting;

public sealed record Essence(DamageType Type, string Name, EnemyKind Source, District District,
    ItemPropertyType Prefix, ItemPropertyType Suffix)
{
    public const int FirstFloor = 9;
    public const int Chance = 25;

    public static readonly ImmutableArray<Essence> All =
    [
        new(DamageType.PhysicalDamage, "Физический урон", EnemyKind.Revenant, District.Foundry,
            ItemPropertyType.AddedPhysical, ItemPropertyType.PhysicalDamage),
        new(DamageType.MagicalDamage, "Магия", EnemyKind.Oracle, District.Observatory,
            ItemPropertyType.AddedMagic, ItemPropertyType.MagicDamage),
        new(DamageType.FireDamage, "Огонь", EnemyKind.Chimera, District.Foundry,
            ItemPropertyType.AddedFire, ItemPropertyType.FireDamage),
        new(DamageType.HolyDamage, "Свет", EnemyKind.Guard, District.Observatory,
            ItemPropertyType.AddedHoly, ItemPropertyType.HolyDamage),
        new(DamageType.ChaosDamage, "Хаос", EnemyKind.Viper, District.Gardens,
            ItemPropertyType.AddedChaos, ItemPropertyType.ChaosDamage)
    ];

    public static Essence? From(Dungeon room, Enemy enemy) =>
        room.Depth < FirstFloor ? null : All.FirstOrDefault(e => e.Source == enemy.Kind);

    internal static bool Drops(int roll) => roll is >= 0 and < Chance;

    internal static ImmutableArray<DamageType> Roll(RunRandom random, Dungeon room)
    {
        if (room.Depth < FirstFloor) return [];
        var dice = room.Visit is { } visit
            ? random.For(StreamId.AtlasEssence, (int)visit.District, room.Depth - Dungeon.FinalDepth)
            : random.For(StreamId.Essence, room.Depth, (int)room.Route);
        // Always draw once per original position, including enemies without a material.
        ImmutableArray<DamageType> drops = [];
        foreach (var enemy in room.Enemies)
            if (Drops(dice.Next(100)) && From(room, enemy) is { } essence)
                drops = drops.Add(essence.Type);
        return drops;
    }
}
