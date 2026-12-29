using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class PathItemTests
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
    public void EveryPathPowerChangesARealTurnWithTheSameBaseAndAffixes(CharacterClassEnum kind)
    {
        foreach (var path in Talents.Paths(kind))
        {
            var item = Uniques.For(path);
            Assert.Equal(path, item.RequiredPath);
            Assert.Contains(Talents.Describe(path).Name, item.Effect);
            var plain = item with { Rarity = ItemRate.Rare, Unique = UniqueId.None };
            var wearer = Veteran(kind);
            var control = Veteran(kind);
            var other = Veteran(kind);
            Wear(wearer, item);
            Wear(control, plain);
            Wear(other, item);
            Assert.Equal(control.Stats(), wearer.Stats());
            Assert.True(other.Specialize(Talents.Paths(kind).First(p => p != path), 4));
            Assert.False(other.Stats().Has(item.Unique));
            Assert.False(other.Specialize(path, 4));
            Assert.False(other.Stats().Has(item.Unique));
            foreach (var hero in new[] { wearer, control })
            {
                Assert.True(hero.Specialize(path, 4));
                if (path == Ascendancy.Cantor)
                {
                    Assert.True(hero.ActiveSet.Attune(Aura.Ward));
                    Assert.True(hero.Link(Support.OnGuard, SkillId.Sanctuary));
                }
                if (path == Ascendancy.Occultist)
                    foreach (var node in new[] { Talent.Spark, Talent.HotCore, Talent.FireTrail })
                        Assert.True(hero.Learn(node));
            }
            Assert.True(wearer.Stats().Has(item.Unique));
            Assert.Equal(control.Stats(), wearer.Stats() with { Uniques = UniqueId.None });
            Assert.True(ChangesTurn(control, wearer), $"{path}: {item.Name}");
            Assert.True(wearer.Inventory.Unequip(Inventory.Slots(item)[0]));
            Assert.False(wearer.Stats().Has(item.Unique));
        }
    }

    [Fact]
    public void TwoCantorRingsDiscountEachReactionOnlyOnceAndUseThePreviewedAura()
    {
        var hero = Veteran(CharacterClassEnum.Paladin);
        Assert.True(hero.Specialize(Ascendancy.Cantor, 4));
        var item = Uniques.For(Ascendancy.Cantor);
        Assert.Equal(ItemTypeEnum.Ring, item.Type);
        int Cost(Aura aura) => SkillPlan.Preview(hero, HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, aura),
            SkillId.Sanctuary, [Support.OnGuard]).Cost;
        int full = Cost(Aura.Ward);
        Wear(hero, item);
        Assert.Equal(full - 2, Cost(Aura.Ward));
        Wear(hero, item);
        Assert.Equal(full - 2, Cost(Aura.Ward));
        Assert.Equal(full, Cost(Aura.None));
        Assert.True(hero.Inventory.Unequip(Slot.Ring1));
        Assert.Equal(full - 2, Cost(Aura.Ward));
        Assert.True(hero.Inventory.Unequip(Slot.Ring2));
        Assert.Equal(full, Cost(Aura.Ward));
    }

    [Fact]
    public void LongbowBreaksBlockOnlyWhenTheSameEnemyIsTargetedManuallyAgain()
    {
        var hero = Veteran(CharacterClassEnum.Ranger);
        Assert.True(hero.Specialize(Ascendancy.Marksman, 4));
        var bow = Uniques.For(hero.Path);
        Assert.Equal("Лук", bow.BaseName);
        Wear(hero, bow);
        int Shot(int target, int step)
        {
            var state = Fight(hero, Foe(life: 5000, blocking: step == 1), Foe(life: 5000, blocking: step == 1));
            state.LastTarget = 0;
            return Play(hero, state, Command.Attack(SkillId.Pin, target))
                .Events.Single(e => e.Kind == EventKind.Strike).Amount;
        }
        Assert.Equal(Shot(0, 0), Shot(0, 1));
        Assert.True(Shot(1, 0) > Shot(1, 1));
        Assert.True(hero.Inventory.Unequip(Slot.Weapon1));
        Assert.True(Shot(0, 0) > Shot(0, 1));
    }
}
