namespace BossOfTheDungeons.Tests.Simulation;

public sealed class ClassBalanceTests
{
    private static readonly (CharacterClassEnum Kind, Ascendancy Path, Talent Final)[] Keystones =
    [
        (CharacterClassEnum.Mage, Ascendancy.Elementalist, Talent.MagicToFire),
        (CharacterClassEnum.Thief, Ascendancy.Arsonist, Talent.MagicToFire),
        (CharacterClassEnum.Mage, Ascendancy.Necromancer, Talent.BurnToPoison),
        (CharacterClassEnum.ShadowMage, Ascendancy.Alchemist, Talent.BurnToPoison)
    ];

    private static Build WithKeystone(Build plan, Talent final) => plan with
    {
        Priorities = [plan.Priorities[0], Talent.WeaponSparks, Talent.PotentWounds,
            final == Talent.MagicToFire ? Talent.VenomFocus : Talent.FractureIgnition, final, .. plan.Priorities[5..]]
    };

    private const int Start = 4100;

    [Fact]
    public void TheBuildsExerciseEveryGroupAndSpendTwentyPointsLegally()
    {
        var learned = new HashSet<Talent>();
        var paths = new HashSet<Ascendancy>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var build = ClassBuilds.For(kind, path);
                Assert.True(paths.Add(build.Path));
                var shared = ClassBuilds.Shared(kind);
                Assert.Equal(8, shared.Zip(build.Priorities).Count(p => p.First == p.Second));
                var control = Campaign.Start("Сокол", kind, Start).Hero;
                control.GainExperience(10000);
                foreach (var talent in shared) Assert.True(control.Learn(talent), $"{path}: {talent}");
                Assert.Equal(0, control.Points);
                Assert.Equal(Character.LevelCap, build.Priorities.Length);
                Assert.Equal(12, build.Priorities.Except(shared).Count());
                learned.UnionWith(build.Priorities);
                var hero = Campaign.Start("Сокол", kind, Start).Hero;
                hero.GainExperience(10000);
                foreach (var talent in build.Priorities) Assert.True(hero.Learn(talent), $"{path}: {talent}");
                Assert.Equal(0, hero.Points);
                Assert.True(hero.Specialize(path, Dungeon.BossInterval));
                Assert.Equal(PathTalents.PointLimit, build.PathOrder!.Length);
                foreach (var id in build.PathOrder)
                {
                    hero.GuardiansDefeated++;
                    Assert.True(hero.Train(id), $"{path}: {id}");
                    Assert.Equal(0, hero.PathPoints);
                }
            }
        Assert.Equal(24, paths.Count);
        foreach (var (kind, path, final) in Keystones)
        {
            var build = WithKeystone(ClassBuilds.For(kind, path), final);
            var hero = Campaign.Start("Сокол", kind, Start).Hero;
            hero.GainExperience(10000);
            foreach (var talent in build.Priorities) Assert.True(hero.Learn(talent), $"{path}: {talent}");
            Assert.Equal(0, hero.Points);
            learned.UnionWith(build.Priorities);
        }
        var plans = BuildPairs.For(CharacterClassEnum.Warrior, Ascendancy.Berserker);
        foreach (var haste in new[] { false, true })
        {
            var hero = Campaign.Start("Сокол", CharacterClassEnum.Warrior, Start).Hero;
            hero.GainExperience(10000);
            foreach (var talent in BuildPairs.WithInitiative(plans.A.Plan, haste))
                Assert.True(hero.Learn(talent));
            Assert.Equal(0, hero.Points);
            learned.UnionWith(hero.Learned);
        }
        foreach (var area in Talents.Areas)
            foreach (var build in ClassBuilds.AreaPlans(area))
            {
                var hero = Campaign.Start("Сокол", area.Class, Start).Hero;
                hero.GainExperience(10000);
                foreach (var talent in build.Priorities) Assert.True(hero.Learn(talent), $"{build.Path}: {talent}");
                Assert.Equal(0, hero.Points);
                learned.UnionWith(hero.Learned);
            }
        Assert.All(Talents.Branches, group => Assert.Contains(group.Root, learned.Union(ClassBuilds.Shared(CharacterClassEnum.Warrior))));
    }
}
