using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class AdvancedPathTests
{
    [Theory]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void EveryNewPathAndEveryDisciplineChangesAnOutcome(CharacterClassEnum kind)
    {
        var missing = new List<string>();
        foreach (var path in Talents.Paths(kind))
        {
            Character Build(Discipline study = Discipline.None)
            {
                var hero = Veteran(kind);
                Assert.True(hero.ActiveSet.Attune(Aura.Ember));
                Assert.True(hero.Link(Support.OnGuard, hero.Profile.Second));
                if (study == Discipline.None) return hero;
                Assert.True(hero.Specialize(path, 4));
                if (Schools.Mastery(path, study)) Assert.True(hero.Train(Schools.For(path)[0], 8));
                Assert.True(hero.Train(study, 12));
                return hero;
            }
            var trained = Build();
            Assert.True(trained.Specialize(path, 4));
            if (!ChangesFight(Build(), trained)) missing.Add(path.ToString());
            foreach (var discipline in Schools.For(path))
            {
                var baseline = Schools.Mastery(path, discipline) ? Build(Schools.For(path)[0]) : trained;
                if (!ChangesFight(baseline, Build(discipline))) missing.Add(discipline.ToString());
            }
        }
        Assert.Empty(missing);
    }
}
