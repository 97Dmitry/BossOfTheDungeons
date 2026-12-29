namespace BossOfTheDungeons.Tests.Progression;

public sealed class EquipmentTests
{
    private static Item Weapon(WeaponItemTypeEnum hands) =>
        new(ItemTypeEnum.Weapon, hands, 1, ItemRate.Common, []);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ElementalPropertiesRemainInTheirPoolsThroughRollsReforgingAndTransfers(bool tactical)
    {
        var dice = new Dice(601);
        var found = new HashSet<ItemPropertyType>();
        for (int i = 0; i < 1500; i++)
        {
            var item = ItemGenerator.Generate(dice, 24, ItemRate.Rare, tactical: tactical);
            Check(item);
            Check(ItemGenerator.Reforge(dice, item, i % item.Affixes.Length, tactical));
            if (item.CanUpgrade) Check(ItemGenerator.Upgrade(dice, item, tactical: tactical));
        }
        Assert.Equal(tactical, found.Contains(ItemPropertyType.Initiative));
        Assert.Equal(Enum.GetValues<ItemPropertyType>().Length - (tactical ? 0 : 1), found.Count);
        var blade = Weapon(WeaponItemTypeEnum.OneHanded) with
        {
            Affixes = [new(ItemPropertyType.AddedFire, 3, 4), new(ItemPropertyType.PoisonOnHit, 10, 4)]
        };
        Assert.Empty(TransferPlan.Options(Weapon(WeaponItemTypeEnum.Shield), blade));
        Assert.Equal(2, TransferPlan.Options(Weapon(WeaponItemTypeEnum.TwoHanded), blade).Count());

        void Check(Item item)
        {
            foreach (var modifier in item.Affixes)
            {
                found.Add(modifier.Stat);
                if (modifier.Stat == ItemPropertyType.Initiative)
                {
                    Assert.True(tactical);
                    Assert.Equal(ItemTypeEnum.Boots, item.Type);
                    Assert.False(modifier.IsPrefix);
                    Assert.Equal(25 * (5 - modifier.Tier), modifier.Value);
                }
                if (modifier.Stat is >= ItemPropertyType.AddedPhysical and <= ItemPropertyType.AddedHoly or ItemPropertyType.PoisonOnHit)
                    Assert.True(item.Weapon is WeaponItemTypeEnum.OneHanded or WeaponItemTypeEnum.TwoHanded);
                if (modifier.Stat is >= ItemPropertyType.PhysicalDamage and <= ItemPropertyType.HolyDamage)
                    Assert.True(item.Type is ItemTypeEnum.Ring or ItemTypeEnum.Amulet);
            }
        }
    }

    [Fact]
    public void UniqueRewardsAreFixedAndCannotEnterTheRandomPoolOrForge()
    {
        var dice = new Dice(722);
        Assert.Throws<ArgumentOutOfRangeException>(() => ItemGenerator.Generate(dice, 12, ItemRate.Unique));
        var donor = ItemGenerator.Generate(dice, 24, ItemRate.Rare);
        var names = new HashSet<string>();
        foreach (var id in Enum.GetValues<UniqueId>().Where(id => id != UniqueId.None))
        {
            var item = Uniques.Get(id);
            Assert.Equal(id, item.Unique);
            Assert.Equal(ItemRate.Unique, item.Rarity);
            Assert.Equal(Relic.None, item.Relic);
            Assert.True(names.Add(item.Name));
            Assert.NotEmpty(item.Effect);
            Assert.False(item.CanUpgrade);
            Assert.False(Sigils.Accepts(item));
            Assert.Empty(TransferPlan.Options(item, donor));
            Assert.Empty(TransferPlan.Options(donor, item));
            Assert.Throws<InvalidOperationException>(() => ItemGenerator.Reforge(dice, item, 0));
            Assert.Throws<InvalidOperationException>(() => ItemGenerator.Upgrade(dice, item));
            var run = Campaign.Start("Шрам", CharacterClassEnum.Warrior, (int)id);
            var hero = run.Hero;
            hero.Shards = 100;
            hero.Inventory.Backpack.Add(item);
            Assert.False(run.Play(new Decision.Forge(1, 0)));
            Assert.False(run.Play(new Decision.Forge(1)));
            Assert.Empty(run.History);
            Assert.Equal(100, hero.Shards);
            var slot = hero.Inventory.PreferredSlot(item);
            var preview = HeroStats.Calculate(hero, hero.Inventory.Preview(item, slot));
            Assert.Equal(item.RequiredPath == Ascendancy.None, preview.Has(id));
            Assert.False(hero.Stats().Has(id));
            Assert.True(run.Play(new Decision.Equip(1, slot)));
            Assert.Equal(preview, hero.Stats());
            Assert.Equal(item, Uniques.Get(id));
        }
        Assert.Equal(32, names.Count);
    }

    [Fact]
    public void TwoHandedSwapDisplacesBothHandsAndPreviewAgreesWithEquip()
    {
        var hero = Character.Create("Молот", CharacterClassEnum.Warrior);
        var inventory = hero.Inventory;
        var blade = Weapon(WeaponItemTypeEnum.OneHanded);
        var shield = Weapon(WeaponItemTypeEnum.Shield);
        var axe = Weapon(WeaponItemTypeEnum.TwoHanded);
        inventory.Backpack.AddRange([blade, shield, axe]);
        Assert.True(inventory.Equip(0, Slot.Weapon1));
        Assert.False(inventory.Equip(0, Slot.Weapon1));
        Assert.True(inventory.Equip(0, Slot.Weapon2));
        var preview = HeroStats.Calculate(hero, inventory.Preview(axe, Slot.Weapon1));
        Assert.Equal(2, inventory.Equipped.Count);
        Assert.False(inventory.Equip(0, Slot.Weapon2));
        Assert.True(inventory.Equip(0, Slot.Weapon1));
        Assert.Equal(preview, hero.Stats());
        Assert.Equal(axe, Assert.Single(inventory.Equipped).Value);
        Assert.Equal(new[] { blade, shield }, inventory.Bag);
        Assert.True(inventory.Equip(1, Slot.Weapon2));
        Assert.Equal(shield, Assert.Single(inventory.Equipped).Value);
        Assert.Equal(new[] { blade, axe }, inventory.Bag);
    }

    [Fact]
    public void IdenticalRingsHaveIndependentSlotsAndChangesDoNotHeal()
    {
        var hero = Character.Create("Зола", CharacterClassEnum.Shadow);
        var inventory = hero.Inventory;
        var ring = new Item(ItemTypeEnum.Ring, null, 2, ItemRate.Magical, [new(ItemPropertyType.Life, 13, 4)]);
        inventory.Backpack.AddRange([ring, ring]);
        hero.ChangeHealth(-41, hero.Stats().Life);
        decimal fraction = hero.LifeFraction;
        for (int i = 0; i < 50; i++)
        {
            Assert.True(inventory.Equip(0, inventory.PreferredSlot(ring)));
            Assert.Equal(Slot.Ring2, inventory.PreferredSlot(ring));
            Assert.True(inventory.Equip(0, Slot.Ring2));
            Assert.Equal(101, hero.Stats().Life);
            Assert.Equal(fraction, hero.LifeFraction);
            Assert.True(inventory.Unequip(Slot.Ring2));
            Assert.True(inventory.Unequip(Slot.Ring1));
        }
        Assert.Equal(34, hero.Health);
        Assert.Equal(2, inventory.Bag.Count);
    }

    [Fact]
    public void ItemGenerationAndReforgingRespectLevelTiersAndAffixFamilies()
    {
        var dice = new Dice(722);
        var relics = new HashSet<Relic>();
        for (int level = 1; level <= ItemGenerator.LevelCap; level++)
            for (int i = 0; i < 40; i++)
            {
                var rate = (ItemRate)(i % 4);
                var item = ItemGenerator.Generate(dice, level, rate);
                Assert.Equal(level, item.Level);
                Assert.Equal(rate, item.Rarity);
                Assert.NotEmpty(Inventory.Slots(item));
                if (rate == ItemRate.Legendary)
                {
                    relics.Add(item.Relic);
                    Assert.False(item.CanUpgrade);
                    Assert.NotEqual(Relic.None, item.Relic);
                    Assert.Throws<InvalidOperationException>(() => ItemGenerator.Reforge(dice, item, 0));
                    continue;
                }
                Assert.Equal(Relic.None, item.Relic);
                while (item.CanUpgrade) item = ItemGenerator.Upgrade(dice, item);
                Assert.Equal(ItemRate.Rare, item.Rarity);
                Assert.Equal(4, item.Affixes.Length);
                Assert.Equal(2, item.Affixes.Count(a => a.IsPrefix));
                Assert.Equal(4, item.Affixes.Select(a => a.Stat).Distinct().Count());
                Assert.All(item.Affixes, a => Assert.InRange(a.Tier, Math.Max(1, 4 - level / 5), 4));
                int index = i % 4;
                var changed = ItemGenerator.Reforge(dice, item, index);
                Assert.Equal(item.Affixes[index].IsPrefix, changed.Affixes[index].IsPrefix);
                Assert.DoesNotContain(item.Affixes, a => a.Stat == changed.Affixes[index].Stat);
                Assert.Equal(item.Affixes.RemoveAt(index).ToArray(), changed.Affixes.RemoveAt(index).ToArray());
            }
        Assert.Equal(Enum.GetValues<Relic>().Length - 1, relics.Count);
    }

    [Fact]
    public void InsufficientFundsAreAtomicAndExactChangeIsAccepted()
    {
        var run = Campaign.Start("Ртуть", CharacterClassEnum.Warrior, -1);
        var item = run.Shop.Products[0];
        run.Hero.Gold = item.Price - 1;
        Assert.False(run.Play(new Decision.Buy(0)));
        Assert.Same(item, run.Shop.Products[0]);
        Assert.Empty(run.History);
        run.Hero.Gold++;
        Assert.True(run.Play(new Decision.Buy(0)));
        Assert.Equal(0, run.Hero.Gold);
        Assert.Same(item, run.Hero.Inventory.Bag[^1]);
        Assert.True(run.Play(new Decision.Trade(1, false)));
        Assert.Equal(item.SellPrice, run.Hero.Gold);
        Assert.False(run.Play(new Decision.Trade(1, false)));
    }

    [Fact]
    public void FailedReforgeDoesNotSpendCurrencyOrAdvanceRandomStream()
    {
        var run = Campaign.Start("Звон", CharacterClassEnum.Shadow, 9);
        var control = Campaign.Start("Звон", CharacterClassEnum.Shadow, 9);
        var original = run.Hero.Inventory.Bag[0];
        Assert.False(run.Play(new Decision.Forge(0, -1)));
        Assert.False(run.Play(new Decision.Forge(0, original.Affixes.Length)));
        Assert.Equal(0, run.Crafts);
        Assert.Same(original, run.Hero.Inventory.Bag[0]);
        Assert.Equal(control.Hero.Shards, run.Hero.Shards);
        Assert.True(run.Play(new Decision.Forge(0, 0)));
        Assert.True(control.Play(new Decision.Forge(0, 0)));
        Assert.Equal(control.Hero.Inventory.Bag[0].Affixes.ToArray(), run.Hero.Inventory.Bag[0].Affixes.ToArray());
        Assert.False(run.Play(new Decision.Forge(0, 0)));
        Assert.Equal(1, run.Crafts);
    }
}
