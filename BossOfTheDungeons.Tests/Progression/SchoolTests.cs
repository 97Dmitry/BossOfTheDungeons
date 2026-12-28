using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class SchoolTests
{
    [Fact]
    public void AllNinetySixRoutesBelongToOnePathAndKeepBothChoicesIndependent()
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
                var choices = Schools.For(path);
                Assert.Equal(4, choices.Length);
                Assert.All(choices, d =>
                {
                    Assert.True(seen.Add(d));
                    Assert.NotEmpty(Schools.Describe(d).Effect);
                });
                foreach (var first in choices.Take(2))
                    foreach (var second in choices.Skip(2))
                    {
                        var hero = Character.Create("Школа", kind);
                        Assert.False(hero.Train(first, 8));
                        Assert.True(hero.Specialize(path, 4));
                        Assert.False(hero.Train(first, 7));
                        Assert.False(hero.Train(second, 12));
                        Assert.True(hero.Train(first, 8));
                        Assert.False(hero.Train(second, 11));
                        Assert.True(hero.Train(second, 12));
                        Assert.Equal(first, hero.School);
                        Assert.Equal(second, hero.Mastery);
                        Assert.Equal(32, hero.Gold);
                    }
            }
        }
        Assert.Equal(24, paths.Count);
        Assert.Equal(96, seen.Count);
        Assert.Equal(Enum.GetValues<Discipline>().Skip(1), seen.Order());
        Assert.Equal(Enum.GetValues<Ascendancy>().Skip(1), paths.Order());
    }

    [Fact]
    public void TrainingIsValidatedInCampBeforeChargingOrRecording()
    {
        var run = EchoCheckpoint.Before(13);
        var hero = run.Hero;
        hero.Gold = Schools.RetrainPrice;
        var school = new Decision.Train(Discipline.Rend);
        var other = new Decision.Train(Discipline.BloodOath);
        var mastery = new Decision.Train(Discipline.LastWall);
        int count = run.History.Count;
        Assert.False(run.Play(new Decision.Train(Discipline.None)));
        Assert.False(run.Play(new Decision.Train((Discipline)999)));
        Assert.False(run.Play(new Decision.Train(Discipline.Counter)));
        Assert.False(run.Play(mastery));
        Assert.True(run.Play(school));
        Assert.False(run.Play(school));
        Assert.True(run.Play(mastery));
        Assert.True(run.Play(other));
        Assert.Equal(0, hero.Gold);
        Assert.False(run.Play(school));
        Assert.Equal(Discipline.BloodOath, hero.School);
        Assert.Equal(mastery.Choice, hero.Mastery);
        Assert.Equal(count + 3, run.History.Count);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        hero.Gold = Schools.RetrainPrice;
        Assert.False(run.Play(school));
        Assert.Equal(Schools.RetrainPrice, hero.Gold);
    }
}
