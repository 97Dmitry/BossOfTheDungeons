using static BossOfTheDungeons.Domain.Abilities.Support;

namespace BossOfTheDungeons.Tests.Simulation;

// Calibration seeds only. ClassBalanceTests runs the chosen plans on separate seeds.
public sealed class SupportComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Necromancer, OnGuard, OnCritical)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Raider, Rot, BloodPrice)]
    [InlineData(CharacterClassEnum.Rogue, Ascendancy.Swashbuckler, BloodPrice, Echo)]
    [InlineData(CharacterClassEnum.Ranger, Ascendancy.Trapper, Fortify, Echo)]
    public void AChangeOfOneSupportImprovesEchoCompletion(CharacterClassEnum kind, Ascendancy path,
        Support previous, Support selected)
    {
        var plan = ClassBuilds.For(kind, path);
        Assert.Single(plan.Links, l => l.Support == selected);
        Assert.DoesNotContain(plan.Links, l => l.Support == previous);
        int Play(Support support)
        {
            var build = plan with { Links = plan.Links.Select(l => l.Support == selected ? (support, l.Skill) : l).ToArray() };
            int campaign = 0, echo = 0, patrol = 0, breach = 0;
            foreach (int seed in Enumerable.Range(1500, 64))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Path);
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                if (run.State != CampaignState.Completed) continue;
                echo++;
                if (AtlasCheckpoint.FirstCrown(run, false)) patrol++;
                if (AtlasCheckpoint.FirstCrown(run, true)) breach++;
            }
            output.WriteLine($"{path} {support} {campaign}/{echo}/{patrol}/{breach}");
            return echo;
        }
        Assert.True(Play(previous) < Play(selected));
    }
}
