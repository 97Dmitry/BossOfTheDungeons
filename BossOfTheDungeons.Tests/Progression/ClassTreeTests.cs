using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class ClassTreeTests
{
    [Fact]
    public void EveryNodeHasOneOwnerAndEveryHeroHasFiftyFourOptions()
    {
        var seen = Talents.Branches.SelectMany(branch => branch.Nodes).ToHashSet();
        Assert.Equal(36, seen.Count);
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var hero = Veteran(kind);
            var branches = Talents.Personal(kind);
            Assert.Equal(3, branches.Length);
            Assert.Equal(hero.Profile.First, branches[0].Skill);
            Assert.Equal(hero.Profile.Second, branches[1].Skill);
            Assert.Null(branches[2].Skill);
            Assert.Equal(54, Talents.Branches.Concat(branches).SelectMany(b => b.Nodes).Distinct().Count());
            foreach (var branch in branches)
            {
                Assert.Equal(6, branch.Nodes.Length);
                foreach (var node in branch.Nodes)
                {
                    Assert.True(seen.Add(node));
                    Assert.Equal(kind, Talents.Rule(node).Owner);
                    var description = Talents.Describe(node);
                    Assert.NotEmpty(description.Name);
                    Assert.NotEmpty(description.Effect);
                }
            }
        }
        Assert.Equal(180, seen.Count);
        Assert.Equal(Enum.GetValues<Talent>(), seen.Order());
    }

    [Fact]
    public void ClassBranchesShareTheBudgetButCannotCrossUnlockOrLeakBetweenHeroes()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var other = kind == CharacterClassEnum.Mage ? CharacterClassEnum.Shadow : CharacterClassEnum.Mage;
            var wrong = Campaign.Start("Чужак", other, 7);
            foreach (var branch in Talents.Personal(kind))
            {
                Assert.False(wrong.Play(new Decision.Learn(branch.Root)));
                Assert.Empty(wrong.History);
                Assert.Equal(1, wrong.Hero.Points);
                foreach (var focus in new[] { branch.Focus, branch.OtherFocus })
                    foreach (var key in new[] { branch.Keystone, branch.OtherKeystone })
                    {
                        var hero = Veteran(kind);
                        Assert.True(hero.Learn(Talent.Vigor));
                        Assert.True(hero.Learn(Talent.Plates));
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
