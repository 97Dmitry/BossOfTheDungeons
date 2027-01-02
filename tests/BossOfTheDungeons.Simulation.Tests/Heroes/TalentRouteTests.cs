using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class TalentRouteTests(ITestOutputHelper output)
{
    [Fact]
    public void TheWarriorCanTradePhysicalDamageForArmourWithoutDelayingGreatCut()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Warrior;
        var build = ClassBuilds.For(kind, Ascendancy.Berserker);
        // The sixth point pays for Temper on the direct route or Plates on the shortcut.
        Build Route(Talent sixth) => build with
        {
            Priorities = [Vigor, Might, Edge, Crusher, Shatter, sixth, SawEdge, DeepBite, GreatCut,
                Insight, Blood, Alchemy, Harvest, Blight, Venom, Barb, SaltWound, RedFangs, PowderKeg, Resolve]
        };
        var direct = Route(Temper);
        var shortcut = Route(Plates);
        foreach (var plan in new[] { direct, shortcut })
        {
            int campaign = 0, echo = 0, trained = 0;
            foreach (int seed in Enumerable.Range(74000, 32))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, plan).Play(training: Training.Path);
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                if (run.State == CampaignState.Completed) echo++;
                if (!run.Hero.Has(GreatCut)) continue;
                trained++;
                Assert.Equal(plan == direct, run.Hero.Has(Temper));
                Assert.Equal(plan == shortcut, run.Hero.Has(Plates));
                Assert.Equal(plan.Priorities.Take(9), run.History.OfType<Decision.Learn>().Take(9).Select(d => d.Talent));
            }
            Assert.Equal(32, trained);
            output.WriteLine($"{plan.Priorities[5]}: GreatCut {trained}/32, campaign {campaign}/32, echo {echo}/32");
        }
    }
}
