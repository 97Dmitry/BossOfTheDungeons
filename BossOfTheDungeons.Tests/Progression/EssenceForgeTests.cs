using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Skills.Enums.DamageType;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class EssenceForgeTests
{
    internal static readonly Item Blade = new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 15, ItemRate.Rare,
        [new(ItemPropertyType.AddedFire, 9, 1), new(ItemPropertyType.Armor, 14, 3), new(ItemPropertyType.Mana, 1, 4)]);
    internal static readonly Item Ring = new(ItemTypeEnum.Ring, null, 24, ItemRate.Rare,
        [new(ItemPropertyType.Power, 5, 1, true), new(ItemPropertyType.FireDamage, 46, 1),
            new(ItemPropertyType.Dexterity, 4, 3)], Sigil: Sigil.Marrow);

    [Fact]
    public void EachDamageTypeHasAnExactRangeForBothKindsOfBaseAndAllHundredRolls()
    {
        Assert.Equal(DamageParts.Types.ToArray(), Essence.All.Select(e => e.Type));
        foreach (var material in Essence.All)
            foreach (var item in new[] { Blade, Blade with { Weapon = WeaponItemTypeEnum.TwoHanded },
                     Ring, Ring with { Type = ItemTypeEnum.Amulet } })
            {
                bool flat = item.Type == ItemTypeEnum.Weapon;
                int index = flat ? 1 : 2;
                var basis = item with
                {
                    Affixes = item.Affixes.SetItem(flat ? 0 : 1,
                    flat ? new(ItemPropertyType.Life, 30, 1) : new(ItemPropertyType.Mana, 1, 3))
                };
                var plan = EssencePlan.Create(basis, index, material.Type)!;
                Assert.Equal(flat ? material.Prefix : material.Suffix, plan.Stat);
                Assert.Equal((1, 4), (plan.Units, plan.Shards));
                ForgeBand t2 = flat ? new(75, 2, 7, 9) : new(75, 2, 36, 40);
                ForgeBand t1 = flat ? new(25, 1, 9, 11) : new(25, 1, 46, 50);
                Assert.Equal(new[] { t2, t1 }, plan.Bands);
                for (int i = 0; i < 100; i++) Assert.Equal(i < 75 ? t2 : t1, plan.BandAt(i));
                Assert.Null(EssencePlan.Create(plan.Preview(0, true), index, null));
                var first = plan.Preview(1, false);
                Assert.False(first.Sealed);
                Assert.Equal(new Modifier(plan.Stat, t1.Minimum, 1), first.Affixes[index]);
                Assert.Equal(plan.Stat, plan.Preview(0, false).Affixes[index].Stat);
                var temper = EssencePlan.Create(first, index, null)!;
                Assert.Equal(material, temper.Material);
                Assert.Equal((2, 12), (temper.Units, temper.Shards));
                int best = flat ? 15 : 70, worst = flat ? 3 : 16;
                ForgeBand[] outcomes = [new(40, Modifier.ExceptionalTier, best, best), new(40, 1, t1.Minimum, t1.Minimum),
                new(20, 4, worst, worst)];
                Assert.Equal(outcomes, temper.Bands);
                for (int i = 0; i < 100; i++) Assert.Equal(outcomes[i / 40], temper.BandAt(i));
                for (int i = 0; i < outcomes.Length; i++)
                {
                    var result = temper.Preview(i, true);
                    Assert.Equal(index, result.TemperedAffix);
                    Assert.True(result.Sealed);
                    Assert.Equal(first.Base, result.Base);
                    Assert.Equal(first.Sigil, result.Sigil);
                    Assert.Equal(first.HasImprint, result.HasImprint);
                    Assert.Equal(basis.Affixes.Where((_, j) => j != index), result.Affixes.Where((_, j) => j != index));
                    Assert.Equal(new Modifier(plan.Stat, outcomes[i].Minimum, outcomes[i].Tier), result.Affixes[index]);
                    Assert.Equal((first.SellPrice, first.Salvage), (result.SellPrice, result.Salvage));
                    Assert.Null(EssencePlan.Create(result, index, null));
                    Assert.Null(EssencePlan.Create(result, index, ChaosDamage));
                }
            }
    }

    [Fact]
    public void TheSoleAllowedPropertyIsFreeFitsTheFamilyAndCannotBeDuplicated()
    {
        foreach (var item in new[]
        {
            Blade with { Level = 14 }, Blade with { Level = 25 }, Blade with { Weapon = WeaponItemTypeEnum.Shield },
            Blade with { Type = ItemTypeEnum.Armor, Weapon = null }, Blade with { Rarity = ItemRate.Magical },
            Blade with { Rarity = ItemRate.Legendary }, Blade with { Relic = Relic.Salt },
            Blade with { Unique = UniqueId.TwinFangs }, Ring with { Type = ItemTypeEnum.Belt }
        })
            Assert.False(EssencePlan.Accepts(item));

        Assert.Null(EssencePlan.Create(Blade, 0, FireDamage));
        Assert.Null(EssencePlan.Create(Blade, 1, FireDamage));
        Assert.Null(EssencePlan.Create(Blade, 2, MagicalDamage));
        Assert.Null(EssencePlan.Create(Ring, 0, MagicalDamage));
        Assert.Null(EssencePlan.Create(Ring, 0, null));
        Assert.Null(EssencePlan.Create(Ring, 1, FireDamage));
        Assert.Null(EssencePlan.Create(Ring, 2, FireDamage));
        Assert.Null(EssencePlan.Create(Ring, 1, (DamageType)123));
        var bound = Ring with { Affixes = Ring.Affixes.SetItem(1, Ring.Affixes[1] with { Bound = true }) };
        Assert.Null(EssencePlan.Create(bound, 1, null));
        Assert.Null(EssencePlan.Create(bound, 1, HolyDamage));
        var t2 = Blade with { Affixes = Blade.Affixes.SetItem(0, new(ItemPropertyType.AddedFire, 9, 2)) };
        Assert.Null(EssencePlan.Create(t2, 0, null));
        Assert.NotNull(EssencePlan.Create(Blade, 0, null));
    }

    [Fact]
    public void BothOperationsCheckCurrentResourcesAndIndicesBeforeRecordingOrCharging()
    {
        var run = Campaign.Start("Огонь", CharacterClassEnum.Warrior, 4);
        var hero = run.Hero;
        var bag = hero.Inventory.Backpack;
        bag[0] = Blade;
        hero.Shards = 14;
        hero.AddEssence(FireDamage, 1);
        hero.AddEssence(HolyDamage, 2);
        Decision[] invalid = [new Decision.Temper(0, 0), new Decision.Temper(0, 1), new Decision.Temper(-1, 0),
            new Decision.Temper(1, 0), new Decision.Temper(0, 3), new Decision.Refine(0, -1, HolyDamage),
            new Decision.Refine(0, 1, ChaosDamage), new Decision.Refine(0, 0, FireDamage),
            new Decision.Refine(0, 2, HolyDamage), new Decision.Refine(0, 1, (DamageType)42)];
        foreach (var action in invalid) Assert.False(run.Play(action));
        Assert.Equal(14, hero.Shards);
        hero.AddEssence(FireDamage, 1);
        hero.Shards = 3;
        var refine = new Decision.Refine(0, 1, HolyDamage);
        Assert.False(run.Play(refine));
        Assert.Equal(3, hero.Shards);
        hero.Shards = 11;
        var temper = new Decision.Temper(0, 0);
        Assert.False(run.Play(temper));
        Assert.Equal(11, hero.Shards);
        Assert.Same(Blade, bag[0]);
        Assert.Equal(2, hero.EssenceCount(HolyDamage));
        Assert.Equal(2, hero.EssenceCount(FireDamage));
        Assert.Empty(run.History);
        Assert.Equal(0, run.Crafts);
        hero.Shards = 16;
        Assert.True(run.Play(refine));
        Assert.False(run.Play(refine));
        hero.AddEssence(MagicalDamage, 1);
        Assert.False(run.Play(new Decision.Refine(0, 0, MagicalDamage)));
        Assert.Equal(1, hero.EssenceCount(MagicalDamage));
        Assert.Equal(12, hero.Shards);
        Assert.Equal(1, hero.EssenceCount(HolyDamage));
        Assert.Equal(2, hero.EssenceCount(FireDamage));
        Assert.True(run.Play(temper));
        Assert.Equal(0, hero.Shards);
        Assert.Equal(0, hero.EssenceCount(FireDamage));
        Assert.Equal(1, hero.EssenceCount(HolyDamage));
        Assert.Equal(new Decision[] { refine, temper }, run.History);
        Assert.Equal((2, 2), (run.EssenceCrafts, run.Crafts));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATransferPreservesTheRecipientsChoiceEvenAfterOtherCrafts(bool refineTarget)
    {
        var run = EchoCheckpoint.Before();
        var hero = run.Hero;
        hero.Shards = 100;
        hero.AddEssence(HolyDamage, 2);
        var bag = hero.Inventory.Backpack;
        bag.Clear();
        var baseRing = Ring with { Affixes = Ring.Affixes.SetItem(0, Ring.Affixes[0] with { Bound = false }) };
        bag.Add(baseRing);
        bag.Add(baseRing with
        {
            Type = ItemTypeEnum.Amulet,
            Affixes = baseRing.Affixes.SetItem(0, new(ItemPropertyType.Power, 8, 1))
        });
        int index = refineTarget ? 0 : 1;
        Assert.True(run.Play(new Decision.Refine(index, 2, HolyDamage)));
        Assert.True(run.Play(new Decision.Forge(index, 2)));
        Assert.True(run.Play(new Decision.Forge(index)));
        Assert.True(run.Play(new Decision.Inscribe(index, Sigil.Cistern)));
        Assert.True(bag[index].Refined);
        Assert.True(run.Play(new Decision.Transfer(0, 1, 0, 0)));
        var recipient = Assert.Single(bag);
        Assert.Equal(new Modifier(ItemPropertyType.Power, 8, 1, true), recipient.Affixes[0]);
        Assert.Equal(refineTarget, recipient.Refined);
        Assert.False(recipient.Sealed);
        Assert.NotNull(EssencePlan.Create(recipient, 1, null));
        Assert.Equal(!refineTarget, run.Play(new Decision.Refine(0, 1, HolyDamage)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EvenAnUnchangedTemperPermanentlyClosesTheWholeItemButNotTrade(bool salvage)
    {
        var run = EchoCheckpoint.Before();
        var hero = run.Hero;
        hero.Shards = 100;
        hero.AddEssence(FireDamage, 6);
        var bag = hero.Inventory.Backpack;
        bag.Clear();
        bag.Add(Ring with { Affixes = Ring.Affixes.SetItem(0, Ring.Affixes[0] with { Bound = false }) });
        bag.Add(new Item(ItemTypeEnum.Amulet, null, 24, ItemRate.Magical, [new(ItemPropertyType.Life, 32, 1)]));
        Assert.NotEmpty(TransferPlan.Options(bag[0], bag[1]));
        Assert.NotEmpty(TransferPlan.Options(bag[1], bag[0]));
        var plan = EssencePlan.Create(bag[0], 1, null)!;
        foreach (int outcome in Enumerable.Range(0, 3))
        {
            var item = bag[0] = plan.Preview(outcome, false);
            Assert.False(item.CanUpgrade);
            Assert.False(Sigils.Accepts(item));
            Assert.Empty(TransferPlan.Options(item, bag[1]));
            Assert.Empty(TransferPlan.Options(bag[1], item));
            Assert.False(run.Play(new Decision.Inscribe(0, Sigil.Cistern)));
            Assert.False(run.Play(new Decision.Forge(0)));
            Assert.False(run.Play(new Decision.Forge(0, 2)));
            Assert.False(run.Play(new Decision.Transfer(0, 1, 0, null)));
            Assert.False(run.Play(new Decision.Transfer(1, 0, 1, null)));
            Assert.False(run.Play(new Decision.Temper(0, 1)));
            Assert.Same(item, bag[0]);
        }
        Assert.Equal(100, hero.Shards);
        var closed = bag[0];
        Assert.True(run.Play(new Decision.Equip(0, Slot.Ring2)));
        Assert.Same(closed, hero.Inventory.Equipped[Slot.Ring2]);
        Assert.True(run.Play(new Decision.Unequip(Slot.Ring2)));
        int gold = hero.Gold;
        Assert.True(run.Play(new Decision.Trade(bag.Count - 1, salvage)));
        Assert.Equal(gold + (salvage ? 0 : closed.SellPrice), hero.Gold);
        Assert.Equal(100 + (salvage ? closed.Salvage : 0), hero.Shards);
    }

    [Fact]
    public void PreviewFailuresAndOrdinaryCraftsDoNotChangeEitherSequence()
    {
        foreach (int seed in Enumerable.Range(0, 100))
        {
            var a = Campaign.Start("Медь", CharacterClassEnum.Warrior, seed);
            var b = a.Restart();
            foreach (var run in new[] { a, b })
            {
                run.Hero.Shards = 40;
                run.Hero.AddEssence(FireDamage, 2);
                run.Hero.AddEssence(ChaosDamage, 1);
                run.Hero.Inventory.Backpack.Add(Blade);
                run.Hero.Inventory.Backpack.Add(Ring);
            }
            var refine = new Decision.Refine(1, 1, ChaosDamage);
            var temper = new Decision.Temper(2, 1);
            var forge = new Decision.Forge(0, 0);
            Assert.True(a.Play(forge));
            Assert.False(a.Play(refine with { Affix = 2 }));
            Assert.True(a.Play(refine));
            Assert.True(a.Play(temper));
            var plan = EssencePlan.Create(Blade, 1, ChaosDamage)!;
            for (int i = 0; i < 2; i++)
            {
                plan.Preview(i, true);
                plan.Preview(i, false);
            }
            Assert.True(b.Play(refine));
            Assert.True(b.Play(temper));
            Assert.True(b.Play(forge));
            Assert.Equal((3, 2), (a.Crafts, a.EssenceCrafts));
            for (int i = 0; i < 3; i++)
                Assert.Equal(a.Hero.Inventory.Bag[i].Affixes.ToArray(), b.Hero.Inventory.Bag[i].Affixes.ToArray());
            Assert.Equal(plan.Roll(new RunRandom(seed).For(StreamId.EssenceForge)).Affixes.ToArray(),
                b.Hero.Inventory.Bag[1].Affixes.ToArray());
            Assert.Equal(EssencePlan.Create(Ring, 1, null)!.Roll(new RunRandom(seed).For(StreamId.EssenceForge, step: 1))
                .Affixes.ToArray(), b.Hero.Inventory.Bag[2].Affixes.ToArray());
        }
    }
}
