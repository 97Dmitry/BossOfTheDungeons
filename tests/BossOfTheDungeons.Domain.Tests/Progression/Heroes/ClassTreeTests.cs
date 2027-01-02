using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class ClassTreeTests
{
    [Fact]
    public void EachClassOpensANineGroupAreaWithReciprocalCrossings()
    {
        Assert.Equal(Enum.GetValues<CharacterClassEnum>(), Talents.Areas.Select(area => area.Class));
        var all = Talents.Areas.SelectMany(area => area.Branches).ToArray();
        Assert.Equal(72, all.Distinct().Count());
        Assert.Equal(38 * 2, all.Sum(branch => Talents.Neighbours(branch).Length - 2));
        foreach (var area in Talents.Areas)
        {
            Assert.Equal(9, area.Branches.Length);
            Assert.Contains(Talents.Start(area.Class), area.Branches);
            foreach (var branch in area.Branches)
            {
                Assert.Same(area, Talents.AreaOf(branch));
                var links = Talents.Neighbours(branch);
                Assert.InRange(links.Length, 3, 4);
                Assert.Equal(links.Length, links.Distinct().Count());
                Assert.DoesNotContain(branch, links);
                Assert.All(links.Skip(2), other => Assert.NotSame(area, Talents.AreaOf(other)));
                foreach (var link in links)
                {
                    Assert.Contains(branch, Talents.Neighbours(link));
                    foreach (var key in new[] { branch.Keystone, branch.OtherKeystone })
                    {
                        var bought = Talents.ShortestPath(key, new HashSet<Talent>()).ToHashSet();
                        Assert.Equal([link.Junction], Talents.ShortestPath(link.Junction, bought));
                    }
                }
            }
        }
    }

    [Fact]
    public void AWarriorCanCarryBleedingThroughThePoisonAndHealingCrossing()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { Talent.Barb, Talent.SaltWound, Talent.RedFangs, Talent.BloodTrail })
            Assert.True(hero.Learn(id));
        Assert.True(hero.Learn(Talent.Spores));
        Assert.True(hero.Learn(Talent.Alchemy));
        Assert.False(hero.Has(Talent.VenomSac));
        Assert.False(hero.Has(Talent.Blood));
        Assert.True(hero.Has(Talent.Barb));
        Assert.Equal(14, hero.Points);
    }

    [Theory]
    [InlineData(Talent.Meteor)]
    [InlineData(Talent.Shatter)]
    public void EitherStrengthKeystoneOpensBothAdjacentJunctionsUntilRefund(Talent key)
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher }) Assert.True(hero.Learn(id));
        Assert.False(hero.Learn(Talent.SawEdge));
        Assert.True(hero.Learn(key));
        Assert.True(hero.Learn(Talent.SawEdge));
        Assert.False(hero.Has(Talent.Temper));
        Assert.True(hero.Learn(Talent.Counterweight));
        Assert.False(hero.Has(Talent.Haft));
        Assert.False(hero.Learn(Talent.SaltWound));
        Assert.Equal(14, hero.Points);
        Assert.True(hero.Learn(Talent.Temper));
        hero.Gold = hero.RefundCost;
        Assert.True(hero.Refund());
        Assert.False(hero.Learn(Talent.SawEdge));
        Assert.Equal(20, hero.Points);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TwentyPointsBuySixConsecutiveKeystonesAndOneMoreJunction(int direction)
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var hero = Veteran(kind);
            var branch = Talents.Start(kind);
            for (int step = 0; step < 6; step++)
            {
                var route = Talents.ShortestPath(branch.Keystone, hero.Learned);
                Assert.Equal(step == 0 ? 4 : 3, route.Length);
                foreach (var id in route) Assert.True(hero.Learn(id));
                Assert.Equal(step == 0, hero.Has(branch.Root));
                Assert.True(hero.Has(branch.Keystone));
                branch = Talents.Neighbours(branch)[direction];
            }

            Assert.Equal(1, hero.Points);
            Assert.True(hero.Learn(branch.Junction));
            Assert.False(hero.Has(branch.Root));
            Assert.False(hero.Learn(branch.Focus));
            Assert.Equal(20, hero.Learned.Count);
            hero.Gold = hero.RefundCost;
            Assert.True(hero.Refund());
            Assert.False(hero.Learn(branch.Junction));
            Assert.Equal(20, hero.Points);
        }
    }

    [Fact]
    public void FollowingTheMapOnceVisitsEveryGroupAndEachLinkWorksInBothDirections()
    {
        var first = Talents.Start(CharacterClassEnum.Warrior);
        var visited = new HashSet<Talent>();
        var current = first;
        while (visited.Add(current.Root))
        {
            var next = Talents.Neighbours(current)[1];
            Assert.Equal(current, Talents.Neighbours(next)[0]);
            foreach (var key in new[] { current.Keystone, current.OtherKeystone })
            {
                var learned = Talents.ShortestPath(key, new HashSet<Talent>()).ToHashSet();
                Assert.True(Talents.CanReach(next.Junction, learned));
                Assert.Equal(3, Talents.ShortestPath(next.Keystone, learned).Length);
                Assert.All(Talents.Branches.Where(b => b != current && !Talents.Neighbours(current).Contains(b)),
                    b => Assert.False(Talents.CanReach(b.Junction, learned)));
            }
            current = next;
        }
        Assert.Equal(first, current);
        Assert.True(visited.SetEquals(Talents.Branches.Select(b => b.Root)));
        Assert.Equal(8, Enum.GetValues<CharacterClassEnum>().Select(Talents.Start).Distinct().Count());
    }

    [Fact]
    public void BothForksAndTiedEntriesRemainVisibleUntilTheHeroCommits()
    {
        var learned = new HashSet<Talent> { Talent.Might, Talent.Edge };
        var forks = Talents.Routes(Talent.Meteor, learned);
        Assert.Collection(forks,
            path => Assert.Equal([Talent.Crusher, Talent.Meteor], path),
            path => Assert.Equal([Talent.Heavy, Talent.Meteor], path));
        learned.Add(Talent.Heavy);
        Assert.Empty(Talents.Routes(Talent.Crusher, learned));
        var entries = Talents.Routes(Talent.SawEdge, learned);
        Assert.Collection(entries,
            path => Assert.Equal([Talent.Temper, Talent.SawEdge], path),
            path => Assert.Equal([Talent.Meteor, Talent.SawEdge], path),
            path => Assert.Equal([Talent.Shatter, Talent.SawEdge], path));
        learned.Add(Talent.Meteor);
        Assert.Equal([Talent.SawEdge], Assert.Single(Talents.Routes(Talent.SawEdge, learned)));
        Assert.Empty(Talents.Routes(Talent.Shatter, learned));
        Assert.Empty(Talents.Routes(Talent.Meteor, learned));
    }

    [Fact]
    public void AllHeroesCanStartInAnyGroupWithUniqueTalentNames()
    {
        const int count = 72;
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
    public void BuyingTwoNodesDoesNotOpenAnotherGroupAndRefundRestoresEveryFork()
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
