using static BossOfTheDungeons.Domain.Abilities.SkillId;

namespace BossOfTheDungeons.Domain.Abilities;

public static class Grimoire
{
    // Stable order is part of the replay format. Never take a random index into a hash set.
    public static readonly ImmutableArray<SkillId> All =
        [.. Enum.GetValues<SkillId>().Where(id => Skill.Get(id).Source != null)];

    public static ImmutableArray<SkillId> Pages(EnemyKind kind) => kind switch
    {
        EnemyKind.Guard => [Bulwark, Fetters],
        EnemyKind.Hound => [Bloodletting, Ram],
        EnemyKind.Viper => [Needles, Web, DistillVenom],
        EnemyKind.Chimera => [Crucible, Cauterize, EmberWard],
        EnemyKind.Revenant => [Fetters, Ram],
        EnemyKind.Oracle => [Sparks, Vespers],
        EnemyKind.Leech => [Overtone, Requiem],
        EnemyKind.Bear => [Bloodletting, Bulwark],
        EnemyKind.Bran => [Ram, Bulwark],
        EnemyKind.Iva => [Cauterize, Vespers],
        EnemyKind.Roy => [Web, Needles],
        EnemyKind.Tollkeeper => [Bloodletting, Fetters, Vespers],
        EnemyKind.Cinderling => [Sparks, Crucible],
        EnemyKind.Briar => [Web, Bloodletting],
        EnemyKind.Wisp => [Overtone, Vespers],
        EnemyKind.Smelter => [Ram, Crucible, Cauterize, EmberWard],
        EnemyKind.Gardener => [Needles, Web, Bloodletting, DistillVenom],
        EnemyKind.Astronomer => [Sparks, Overtone, Vespers],
        EnemyKind.Namesake => [Requiem, Bulwark, Fetters],
        _ => [.. All.Where(id => Skill.Get(id).Source == kind)]
    };

    public static IEnumerable<EnemyKind> Sources(SkillId id) =>
        Enum.GetValues<EnemyKind>().Where(kind => Pages(kind).Contains(id));

    public static int Chance(Dungeon room, Enemy foe) => foe.Boss
        ? room.Visit != null ? 35 : room.TwinGate ? 30 : 25
        : foe.Kind is EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy ? 12 : foe.Trait == Trait.None ? 4 : 8;

    internal static ImmutableArray<SkillId> Roll(RunRandom random, Dungeon room, IReadOnlySet<SkillId> known)
    {
        var pages = new List<SkillId>();
        for (int index = 0; index < room.Enemies.Count; index++)
        {
            var foe = room.Enemies[index];
            // Reserve a separate stream per position. Changing the pool cannot move later rolls.
            var dice = room.Visit is { } visit
                ? random.For(StreamId.AtlasPage, (int)visit.District * 8 + index, room.Depth - Dungeon.FinalDepth)
                : random.For(StreamId.Grimoire, room.Depth, (int)room.Route * 8 + index);
            if (dice.Next(100) >= Chance(room, foe)) continue;
            var choices = Pages(foe.Kind).Where(id => !known.Contains(id) && !pages.Contains(id)).ToArray();
            if (choices.Length > 0) pages.Add(choices[dice.Next(choices.Length)]);
        }
        return [.. pages];
    }
}
