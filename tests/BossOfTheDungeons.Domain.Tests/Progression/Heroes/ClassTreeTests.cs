using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class ClassTreeTests
{
    [Fact]
    public void AllHeroesCanStartInAnyGroupWithUniqueTalentNames()
    {
        const int count = 32;
        var branches = Talents.Branches;
        Assert.Equal(count, branches.Length);
        var nodes = branches.SelectMany(branch => branch.Nodes).ToArray();
        Assert.Equal(count * 6, nodes.Length);
        Assert.Equal(Enum.GetValues<Talent>(), nodes.Order());
        Assert.Equal(nodes.Length, nodes.Select(t => Talents.Describe(t).Name).Distinct().Count());
        Assert.All(nodes, t => Assert.NotEmpty(Talents.Describe(t).Effect));
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var branch in branches)
            {
                var run = Campaign.Start("Искатель", kind, 7);
                Assert.Equal(6, branch.Nodes.Length);
                Assert.False(run.Play(new Decision.Learn(branch.Junction)));
                Assert.True(run.Play(new Decision.Learn(branch.Root)));
                Assert.False(run.Play(new Decision.Learn(branch.Junction)));
                Assert.Single(run.History);
                Assert.Equal(0, run.Hero.Points);
            }
    }

    [Fact]
    public void AllForksAreReachableAndResettableWithoutCrossUnlockingOtherGroups()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            foreach (var branch in Talents.Branches)
            {
                foreach (var focus in new[] { branch.Focus, branch.OtherFocus })
                    foreach (var key in new[] { branch.Keystone, branch.OtherKeystone })
                    {
                        var hero = Veteran(kind);
                        var other = branch.Root == Talent.Vigor ? Talents.Branches[^1] : Talents.Branches[0];
                        Assert.True(hero.Learn(other.Root));
                        Assert.True(hero.Learn(other.Junction));
                        Assert.False(hero.Learn(branch.Junction));
                        Assert.Equal(4, Talents.ShortestPath(key, hero.Learned).Length);
                        Assert.True(hero.Learn(branch.Root));
                        Assert.True(hero.Learn(branch.Junction));
                        Assert.False(hero.Learn(key));
                        Assert.True(hero.Learn(focus));
                        Assert.False(hero.Learn(Talents.Rule(focus).Excludes!.Value));
                        Assert.True(hero.Learn(key));
                        Assert.False(hero.Learn(Talents.Rule(key).Excludes!.Value));
                        Assert.Equal(14, hero.Points);
                        hero.Gold = hero.RefundCost;
                        Assert.True(hero.Refund());
                        Assert.Equal(20, hero.Points);
                        Assert.Empty(hero.Learned);
                    }
            }
        }
    }
}
