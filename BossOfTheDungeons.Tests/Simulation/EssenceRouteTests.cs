using static BossOfTheDungeons.Tests.Simulation.AtlasComparisonTests;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EssenceRouteTests(ITestOutputHelper output)
{
    internal static readonly (DamageType Type, CharacterClassEnum Kind, Ascendancy Path)[] Builds =
    [
        (DamageType.PhysicalDamage, CharacterClassEnum.Warrior, Ascendancy.Berserker),
        (DamageType.MagicalDamage, CharacterClassEnum.Mage, Ascendancy.Necromancer),
        (DamageType.FireDamage, CharacterClassEnum.Mage, Ascendancy.Elementalist),
        (DamageType.HolyDamage, CharacterClassEnum.Paladin, Ascendancy.Cantor),
        (DamageType.ChaosDamage, CharacterClassEnum.ShadowMage, Ascendancy.Alchemist)
    ];

    private sealed class Results
    {
        public int Reached, Detours, WithMaterial, WithBase, Refined, Fights, Refines, Tempers, Shards, Units;
        public Voyage City { get; } = new();
    }

    [Fact]
    public void SeekingTheFirstEssenceReachesMoreHeroesIncludingDeathsAndMissingBases()
    {
        foreach (var (type, kind, path) in Builds)
        {
            var plan = BuildPairs.For(kind, path).A.Plan;
            var normal = new Results();
            var targeted = new Results();
            foreach (int seed in Enumerable.Range(60000, 128))
            {
                Measure(normal, false);
                Measure(targeted, true);

                void Measure(Results totals, bool seek)
                {
                    var forge = new ForgeStrategy(type, seek);
                    var game = new Expedition(kind, seed, Strategy.Tactical, plan) { IgnoreUniques = true, Forge = forge };
                    var run = game.Play(training: Training.Path);
                    if (run.Cleared >= Essence.FirstFloor - 1) totals.Reached++;
                    if (run.State == CampaignState.Completed) Sail(run, totals.City, true, refit: game.Refit, circles: 1);
                    totals.Detours += forge.Detours;
                    if (forge.SawBase) totals.WithBase++;
                    if (forge.Orders.Count > 0 || run.Hero.EssenceCount(type) > 0) totals.WithMaterial++;
                    if (forge.Orders.FirstOrDefault(w => !w.Plan.Temper) is { } first)
                    {
                        totals.Refined++;
                        totals.Fights += first.Battles - (Essence.FirstFloor - 1);
                    }
                    foreach (var order in forge.Orders)
                    {
                        Assert.Equal(type, order.Plan.Material.Type);
                        totals.Shards += order.Plan.Shards;
                        totals.Units += order.Plan.Units;
                        if (order.Plan.Temper) totals.Tempers++;
                        else totals.Refines++;
                    }
                }
            }
            foreach (var result in new[] { normal, targeted })
            {
                var city = result.City;
                output.WriteLine($"Route {type} {path} {(result == normal ? "usual" : "target")}: " +
                    $"reached {result.Reached}/128, detours {result.Detours}, material {result.WithMaterial}, " +
                    $"base {result.WithBase}, refined {result.Refined}, battles {result.Fights}, " +
                    $"operations {result.Refines}/{result.Tempers}, spent {result.Units}/{result.Shards}, " +
                    $"lost {city.Lost}/{city.LostEssences}, crowns {city.Finished[0]}");
                Assert.True(result.Refined > 0);
                Assert.Equal(result.Refines + 2 * result.Tempers, result.Units);
                Assert.Equal(4 * result.Refines + 12 * result.Tempers, result.Shards);
            }
            Assert.Equal(normal.Reached, targeted.Reached);
            Assert.True(targeted.WithMaterial > normal.WithMaterial, type.ToString());
        }
    }
}
