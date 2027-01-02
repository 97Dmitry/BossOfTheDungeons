using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class PathTalentTests
{
    [Fact]
    public void EveryPathOffersThreeBranchesAndOnlyLegalFourPointAllocations()
    {
        var seen = new HashSet<Discipline>();
        var paths = new HashSet<Ascendancy>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            Assert.Equal(3, Talents.Paths(kind).Length);
            foreach (var path in Talents.Paths(kind))
            {
                Assert.True(paths.Add(path));
                Assert.NotEqual(Talents.Describe(Ascendancy.None), Talents.Describe(path));
                var choices = PathTalents.For(path);
                var branches = PathTalents.Branches(path);
                Assert.Equal(3, branches.Length);
                Assert.All(branches, b => Assert.Equal(path == Ascendancy.Guardian ? 5 : 2, b.Nodes.Length));
                Assert.Equal(choices, branches.SelectMany(b => b.Nodes));
                Assert.All(choices, d =>
                {
                    Assert.True(seen.Add(d));
                    Assert.NotEmpty(PathTalents.Describe(d).Effect);
                });
                int builds = 0;
                foreach (var plan in PathPlans.Allocate(path, 4))
                {
                    var hero = Character.Create("Путь", kind);
                    hero.GuardiansDefeated = 4;
                    Assert.False(hero.Train(choices[0]));
                    Assert.True(hero.Specialize(path, 16));
                    Assert.Equal(4, hero.PathPoints);
                    foreach (var branch in branches)
                        foreach (var node in branch.Nodes.Skip(1)) Assert.False(hero.Train(node));
                    foreach (var d in plan)
                    {
                        Assert.True(hero.Train(d));
                        Assert.False(hero.Train(d));
                    }
                    Assert.Equal(0, hero.PathPoints);
                    Assert.Equal(4, hero.Disciplines.Count);
                    Assert.All(choices, d => Assert.False(hero.Train(d)));
                    Assert.Equal(1, hero.Points);
                    Assert.Equal(32, hero.Gold);
                    builds++;
                }
                Assert.Equal(path == Ascendancy.Guardian ? 18 : 6, builds);
            }
        }
        Assert.Equal(24, paths.Count);
        Assert.Equal(153, seen.Count);
        Assert.Equal(Enum.GetValues<Discipline>().Skip(1), seen.Order());
        Assert.Equal(Enum.GetValues<Ascendancy>().Skip(1), paths.Order());
    }

    [Fact]
    public void TrainingIsValidatedInCampBeforeChargingOrRecording()
    {
        var run = EchoCheckpoint.Before(13);
        var hero = run.Hero;
        hero.Gold = PathTalents.RefundPrice - 1;
        var general = hero.Learned.ToArray();
        var refund = new Decision.RefundPath();
        var school = new Decision.Train(Discipline.Rend);
        var other = new Decision.Train(Discipline.BloodOath);
        var mastery = new Decision.Train(Discipline.LastWall);
        int count = run.History.Count;
        Assert.False(run.Play(new Decision.Train(Discipline.None)));
        Assert.False(run.Play(new Decision.Train((Discipline)999)));
        Assert.False(run.Play(new Decision.Train(Discipline.Counter)));
        Assert.False(run.Play(mastery));
        Assert.False(run.Play(refund));
        Assert.Equal(3, hero.PathPoints);
        Assert.True(run.Play(school));
        Assert.False(run.Play(school));
        Assert.True(run.Play(other));
        Assert.True(run.Play(mastery));
        Assert.Equal(0, hero.PathPoints);
        Assert.False(run.Play(new Decision.Train(Discipline.Feast)));
        Assert.False(run.Play(refund));
        Assert.Equal(3, hero.Disciplines.Count);
        Assert.Equal(count + 3, run.History.Count);
        hero.Gold++;
        Assert.True(run.Play(refund));
        Assert.Equal(0, hero.Gold);
        Assert.Equal(3, hero.PathPoints);
        Assert.Empty(hero.Disciplines);
        Assert.Equal(Ascendancy.Berserker, hero.Path);
        Assert.True(hero.Learned.SetEquals(general));
        hero.Gold = PathTalents.RefundPrice;
        Assert.False(run.Play(refund));
        Assert.True(run.Play(school));
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.False(run.Play(refund));
        Assert.False(run.Play(other));
        Assert.Equal(PathTalents.RefundPrice, hero.Gold);
    }

    [Fact]
    public void OnlyCampaignGuardiansAwardPointsAndTheTwoRefundsAreIndependent()
    {
        foreach (int depth in new[] { 4, 5, 8, 9, 12, 13, 16, 17, 21, 24 })
        {
            var run = EchoCheckpoint.Before(depth);
            Assert.Equal(Math.Min(4, (depth - 1) / 4), run.Hero.PathPoints);
        }
        var camp = EchoCheckpoint.Before(5);
        Assert.True(camp.Play(new Decision.Train(Discipline.Rend)));
        Assert.False(camp.Play(new Decision.Train(Discipline.Feast)));
        Assert.True(camp.Play(new Decision.Refund()));
        Assert.True(camp.Hero.Has(Discipline.Rend));
        Assert.Equal(0, camp.Hero.PathPoints);
    }
}
