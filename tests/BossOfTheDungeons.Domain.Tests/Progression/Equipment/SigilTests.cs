using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class SigilTests
{
    private static Item Ring(Sigil sigil = Sigil.None) =>
        new(ItemTypeEnum.Ring, null, 10, ItemRate.Common, [], Sigil: sigil);
    private static Item Weapon(WeaponItemTypeEnum type) => new(ItemTypeEnum.Weapon, type, 1, ItemRate.Common, []);

    [Fact]
    public void EngravingHasItsOwnSlotAndDoesNotRerollOtherProperties()
    {
        var run = EchoCheckpoint.Before(9);
        var bag = run.Hero.Inventory.Backpack;
        var ring = Ring() with { Affixes = [new(ItemPropertyType.Life, 14, 3, Bound: true)] };
        bag.Add(ring);
        bag.Add(Weapon(WeaponItemTypeEnum.OneHanded));
        bag.Add(new Item(ItemTypeEnum.Amulet, null, 10, ItemRate.Legendary, [], Relic.Rod));
        var action = new Decision.Inscribe(bag.Count - 3, Sigil.Marrow);
        int history = run.History.Count;
        int crafts = run.Crafts;
        run.Hero.Shards = 8;
        Assert.False(run.Play(action with { Index = -1 }));
        Assert.False(run.Play(action with { Index = bag.Count }));
        Assert.False(run.Play(action with { Index = bag.Count - 1 }));
        Assert.False(run.Play(action with { Index = bag.Count - 2 }));
        Assert.False(run.Play(action with { Sigil = Sigil.None }));
        Assert.False(run.Play(action with { Sigil = (Sigil)999 }));
        Assert.False(run.Play(action with { Sigil = Sigil.Marrow | Sigil.Flame }));
        Assert.Equal(8, run.Hero.Shards);
        Assert.True(run.Play(action));
        Assert.False(run.Play(action));
        Assert.Equal(4, run.Hero.Shards);
        Assert.Equal(ring with { Sigil = Sigil.Marrow }, bag[^3]);
        Assert.True(run.Play(action with { Sigil = Sigil.Anvil }));
        Assert.False(run.Play(action));
        Assert.Equal(0, run.Hero.Shards);
        Assert.Equal(history + 2, run.History.Count);
        Assert.Equal(crafts, run.Crafts);
        var early = EchoCheckpoint.Before(8);
        early.Hero.Inventory.Backpack.Add(ring);
        early.Hero.Shards = 20;
        Assert.False(early.Play(action with { Index = early.Hero.Inventory.Bag.Count - 1 }));
    }

    [Fact]
    public void TransferringAnAffixWakesTheReceivingRuneWithoutCopyingTheDonorsRune()
    {
        var target = Ring(Sigil.Marrow);
        var donor = Ring(Sigil.Cistern) with { Affixes = [new(ItemPropertyType.Life, 6, 4)] };
        var plan = Assert.Single(TransferPlan.Options(target, donor));
        Assert.Equal(Sigil.Marrow, plan.Result.Sigil);
        var stats = HeroStats.Calculate(Hero(), [plan.Result]);
        Assert.True(stats.Has(Sigil.Marrow));
        Assert.False(stats.Has(Sigil.Cistern));
    }

    [Fact]
    public void DisplacingBothHandsRecalculatesEveryConditionBeforeCommit()
    {
        var hero = Hero();
        var bag = hero.Inventory.Backpack;
        void Equip(Item item, Slot slot)
        {
            bag.Add(item);
            Assert.True(hero.Inventory.Equip(0, slot));
        }
        Equip(Ring(Sigil.Unarmed), Slot.Ring1);
        Equip(Ring(Sigil.Anvil), Slot.Ring2);
        Equip(Ring(Sigil.Bastion) with { Type = ItemTypeEnum.Belt }, Slot.Belt);
        Assert.True(hero.Stats().Has(Sigil.Unarmed));
        Assert.Equal(hero.Stats().Life * 18 / 100, hero.Stats().Barrier);
        Equip(Weapon(WeaponItemTypeEnum.Shield), Slot.Weapon2);
        Assert.False(hero.Stats().Has(Sigil.Unarmed));
        Assert.True(hero.Stats().Has(Sigil.Bastion));
        Equip(Weapon(WeaponItemTypeEnum.OneHanded), Slot.Weapon1);
        var axe = Weapon(WeaponItemTypeEnum.TwoHanded);
        var stats = HeroStats.Calculate(hero, hero.Inventory.Preview(axe, Slot.Weapon1));
        Assert.True(stats.Has(Sigil.Anvil));
        Assert.False(stats.Has(Sigil.Bastion));
        Assert.Contains(Status.Fracture, SkillPlan.Build(hero, stats, SkillId.Basic).Inflicts(hero));
        Assert.True(hero.Stats().Has(Sigil.Bastion));
        Equip(axe, Slot.Weapon1);
        Assert.Equal(stats, hero.Stats());
        Assert.True(Play(hero, Fight(hero, Foe()), Command.Attack(SkillId.Basic)).Next.Enemies[0].Effects.Has(Status.Fracture));
    }

    [Fact]
    public void DuplicateRunesDoNotStackAndProjectedAuraControlsFlameAndCistern()
    {
        var hero = Hero();
        var ring = Ring(Sigil.Cistern);
        var ordinary = HeroStats.Calculate(hero, [Ring(), Ring()]);
        Assert.Equal(HeroStats.Calculate(hero, [ring, Ring()]), HeroStats.Calculate(hero, [ring, ring]));
        Item[] gear = [ring, Ring(Sigil.Flame)];
        var dry = HeroStats.Calculate(hero, gear, Aura.None);
        Assert.Equal(ordinary.Mana + 3, dry.Mana);
        var lit = HeroStats.Calculate(hero, gear, Aura.Ward);
        Assert.False(lit.Has(Sigil.Cistern));
        Assert.True(lit.Has(Sigil.Flame));
        Assert.DoesNotContain(Status.Burn, SkillPlan.Build(hero, dry, SkillId.Basic).Inflicts(hero, critical: true));
        Assert.Contains(Status.Burn, SkillPlan.Build(hero, lit, SkillId.Basic).Inflicts(hero, critical: true));
        Assert.Empty(SkillPlan.Preview(hero, lit, SkillId.SteelStrike, [Support.Brutality]).Inflicts(hero, critical: true));
    }

    [Fact]
    public void MarrowNeedsItsOwnImprintAndChorusDiscountsOnlyLinkedReactions()
    {
        var hero = Hero();
        var ring = Ring(Sigil.Marrow);
        var other = Ring(Sigil.Chorus) with { Affixes = [new(ItemPropertyType.Life, 6, 4, Bound: true)] };
        var stats = HeroStats.Calculate(hero, [ring, other]);
        Assert.False(stats.Has(Sigil.Marrow));
        Assert.False(HeroStats.Calculate(hero, [other]).Has(Sigil.Chorus));
        Assert.True(stats.Has(Sigil.Chorus));
        Assert.Equal(3, SkillPlan.Preview(hero, stats, SkillId.SteelStrike, [Support.OnGuard]).Cost);
        Assert.Equal(4, SkillPlan.Preview(hero, stats, SkillId.SteelStrike, []).Cost);
        Assert.True(HeroStats.Calculate(hero, [ring with { Affixes = other.Affixes }]).DotBonus > stats.DotBonus);
        var blade = Weapon(WeaponItemTypeEnum.OneHanded);
        Assert.True(HeroStats.Calculate(hero, [Ring(Sigil.Twins), blade, blade]).CriticalChance >
            HeroStats.Calculate(hero, [Ring(Sigil.Twins), blade]).CriticalChance);
    }
}
