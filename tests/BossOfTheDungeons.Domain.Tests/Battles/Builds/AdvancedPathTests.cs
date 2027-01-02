using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class AdvancedPathTests
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void EveryPathAndEveryDisciplineChangesAnOutcome(CharacterClassEnum kind)
    {
        var missing = new List<string>();
        foreach (var path in Talents.Paths(kind))
        {
            Character Build()
            {
                var hero = Veteran(kind);
                hero.GuardiansDefeated = 4;
                Assert.True(hero.ActiveSet.Attune(Aura.Ember));
                Assert.True(hero.Link(Support.OnGuard, hero.Profile.Second));
                if (path == Ascendancy.Berserker) Assert.True(hero.Link(Support.BloodPrice, hero.Profile.First));
                if (path is Ascendancy.Occultist or Ascendancy.Inquisitor or Ascendancy.Corsair)
                {
                    var spell = path == Ascendancy.Occultist ? SkillId.SteelStrike : SkillId.Storm;
                    hero.Study(spell);
                    Assert.True(hero.SetSkill(2, spell));
                }
                if (path == Ascendancy.Occultist)
                {
                    hero.Study(SkillId.Plague);
                    Assert.True(hero.SetSkill(3, SkillId.Plague));
                }
                var blade = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Common, []);
                if (path is Ascendancy.Guardian or Ascendancy.Templar) Arena.Wear(hero, blade with { Weapon = WeaponItemTypeEnum.Shield });
                if (path == Ascendancy.Raider)
                {
                    Arena.Wear(hero, blade);
                    Arena.Wear(hero, blade);
                }
                return hero;
            }
            var trained = Build();
            Assert.True(trained.Specialize(path, 4));
            if (!ChangesFight(Build(), trained)) missing.Add(path.ToString());
            foreach (var discipline in PathTalents.For(path))
            {
                var before = Build();
                var after = Build();
                var required = new Stack<Discipline>();
                for (var parent = PathTalents.Parent(path, discipline); parent != Discipline.None; parent = PathTalents.Parent(path, parent))
                    required.Push(parent);
                foreach (var hero in new[] { before, after })
                {
                    Assert.True(hero.Specialize(path, 4));
                    foreach (var parent in required) Assert.True(hero.Train(parent));
                }
                Assert.True(after.Train(discipline));
                var preview = before.PreviewLearning(discipline)!;
                Assert.Equal(after.Stats(), preview.Stats());
                foreach (var skill in after.Skills.Append(SkillId.Basic))
                    Assert.Equal(SkillPlan.Build(after, after.Stats(), skill), SkillPlan.Build(preview, preview.Stats(), skill));
                Assert.False(before.Has(discipline));
                Assert.Equal(after.PathPoints + 1, before.PathPoints);
                if (!ChangesFight(before, after)) missing.Add(discipline.ToString());
            }
        }
        Assert.Empty(missing);
    }
}
