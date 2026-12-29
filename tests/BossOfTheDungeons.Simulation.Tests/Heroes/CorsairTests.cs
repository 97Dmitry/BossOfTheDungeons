using static BossOfTheDungeons.Domain.Abilities.Support;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Simulation;

// Follow up the Corsair gap without retuning the original holdout or its builds.
public sealed class CorsairTests(ITestOutputHelper output)
{
    [Fact]
    public void SeparateTheLastThreePointsFromHowSweepIsPaidFor()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Rogue;
        var original = ClassBuilds.For(kind, Ascendancy.Corsair);
        Assert.Equal([SaltWound, RedFangs, PowderKeg], original.Priorities[^3..]);
        var critical = original with { Priorities = [.. original.Priorities[..^3], Agility, Precision, Ambush] };
        Build PayLife(Build build) => build with
        {
            Links = build.Links.Select(link => link switch
            {
                (Thrift, SkillId.Sweep) => (BloodPrice, SkillId.Sweep),
                (Echo, SkillId.Sweep) => (Leech, SkillId.Sweep),
                _ => link
            }).ToArray()
        };
        var reference = Play("bleeding", original);
        var crit = Play("critical", critical, reference);
        var life = Play("life", PayLife(original), reference);
        var both = Play("critical+life", PayLife(critical), reference);
        Play("general", original with { Priorities = ClassBuilds.Shared(kind) }, reference);
        Assert.All(new[] { crit, life, both }, result => Assert.InRange(result.Count, 1, 64));

        HashSet<int> Play(string name, Build build, HashSet<int>? baseline = null)
        {
            var cleared = new HashSet<int>();
            int campaign = 0, patrol = 0, breach = 0;
            foreach (int seed in Enumerable.Range(5100, 64))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Path);
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                if (run.State != CampaignState.Completed) continue;
                Assert.True(run.Hero.Learned.SetEquals(build.Priorities));
                foreach (var (support, skill) in build.Links) Assert.Equal(skill, run.Hero.Links[support]);
                cleared.Add(seed);
                if (AtlasCheckpoint.FirstCrown(run, false)) patrol++;
                if (AtlasCheckpoint.FirstCrown(run, true)) breach++;
            }
            string change = baseline == null ? "" : $" (+{cleared.Except(baseline).Count()} -{baseline.Except(cleared).Count()})";
            output.WriteLine($"{name}: {campaign}/{cleared.Count}/{patrol}/{breach}{change}");
            Assert.NotEmpty(cleared);
            return cleared;
        }
    }
}
