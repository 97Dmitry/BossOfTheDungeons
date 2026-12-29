using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class RescueItemTests
{
    [Fact]
    public void TheFirstFiveSealsApplyOnceAfterAllBonusesAndDirectStatsStayIntact()
    {
        Assert.Equal([100, 80, 64, 51, 50, 50], Enumerable.Range(0, 6).Select(n => HeroStats.AfterSeals(100, n)));
        Assert.Equal(11, HeroStats.AfterSeals(21, 3));
        Assert.Equal(1, HeroStats.AfterSeals(1, 5));
        var hero = Character.Create("Верный", CharacterClassEnum.Warrior);
        Assert.True(hero.Learn(Talent.Might));
        for (int i = 0; i < 2; i++)
        {
            hero.Inventory.Backpack.Add(new(ItemTypeEnum.Ring, null, 20, ItemRate.Magical, [new(ItemPropertyType.Strength, 7)]));
            Assert.True(hero.Inventory.Equip(0, i == 0 ? Slot.Ring1 : Slot.Ring2));
        }
        Assert.Equal((30, 140), (hero.Stats().Strength, hero.Stats().Life));
        hero.EndFight(0, 0, 0);
        hero.Resurrect();
        Assert.Equal((24, 128, 64), (hero.Stats().Strength, hero.Stats().Life, hero.Health));
        foreach (var type in new[] { ItemTypeEnum.Helmet, ItemTypeEnum.Gloves })
        {
            var item = new Item(type, null, 20, ItemRate.Magical, [new(ItemPropertyType.Strength, 5)]);
            var slot = hero.Inventory.PreferredSlot(item);
            var expected = HeroStats.Calculate(hero, hero.Inventory.Preview(item, slot));
            hero.Inventory.Backpack.Add(item);
            Assert.True(hero.Inventory.Equip(0, slot));
            Assert.Equal(expected, hero.Stats());
        }
        Assert.Equal(32, hero.Stats().Strength);
        foreach (int value in new[] { 25, 20, 20, 20 })
        {
            hero.EndFight(0, 0, 0);
            var offer = hero.PreviewSeal();
            Assert.False(hero.Alive);
            hero.Resurrect();
            Assert.Equal(offer.After, hero.Stats());
            Assert.Equal(offer.Life, hero.Health);
            Assert.Equal(value, hero.Stats().Strength);
        }
        Assert.Equal(5, hero.Resurrections);
    }

    [Fact]
    public void ReducedAttributesChangeBothLoadoutsDamageAndDefensesButNeverReduceBaseLife()
    {
        var hero = Character.Create("Свет", CharacterClassEnum.Mage);
        hero.GainExperience(10_000);
        Assert.True(hero.Attune(Aura.Ward));
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.Attune(Aura.Miasma));
        var before = hero.Stats();
        var fire = SkillPlan.Build(hero, before, SkillId.FireBall);
        hero.EndFight(0, 0, 0);
        hero.Resurrect();
        var after = hero.Stats();
        Assert.Equal(before.Life, after.Life);
        Assert.Equal(before.Barrier, after.Barrier);
        Assert.Equal(before.Defense.Armor, after.Defense.Armor);
        Assert.Equal(before.Initiative, after.Initiative);
        Assert.True(before.Mana > after.Mana);
        Assert.True(before.CriticalChance > after.CriticalChance);
        Assert.True(before.Defense.Magic > after.Defense.Magic);
        Assert.True(before.Defense.Chaos > after.Defense.Chaos);
        var weaker = SkillPlan.Build(hero, after, SkillId.FireBall);
        Assert.True(fire.Hit > weaker.Hit);
        Assert.True(fire.AilmentBase > weaker.AilmentBase);
        var reserve = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, hero.ReserveSet!.Aura);
        Assert.Equal(2, reserve.ReservedMana);
        Assert.Equal(3, after.ReservedMana);
        Assert.True(hero.SwitchSkills());
        Assert.Equal(reserve, hero.Stats());
        Assert.Equal(1, hero.Resurrections);
        var dex = new Item(ItemTypeEnum.Amulet, null, 20, ItemRate.Rare,
            [new(ItemPropertyType.Dexterity, 28), new(ItemPropertyType.ChaosResistance, 66)]);
        var replacement = HeroStats.Calculate(hero, [dex]);
        Assert.Equal(24, replacement.Dexterity);
        Assert.Equal(75, replacement.Defense.Chaos);
        Assert.Equal(5 + hero.Level + 12, replacement.Power);
    }

    [Fact]
    public void ShopStockIsPersonalAndDoesNotRerollAfterRefusingThePrice()
    {
        var solo = Campaign.Start("Один", CharacterClassEnum.Warrior, 7);
        solo.Hero.Gold = 900;
        Assert.False(solo.Play(new Decision.BuyRescue(Rescue.Seal)));
        Assert.Null(solo.Shop.RescueOffer);
        Assert.Equal(900, solo.Hero.Gold);
        foreach (var item in Enum.GetValues<Rescue>())
        {
            var hero = Character.Create("Страж", CharacterClassEnum.Warrior);
            hero.InParty = true;
            var shop = new Domain.Trading.Shop();
            var plain = new Domain.Trading.Shop();
            var random = Enumerable.Range(0, 1024).Select(seed => new RunRandom(seed))
                .First(r => Rescues.ShopOffer(r.For(StreamId.RescueShop, 4)) == item);
            shop.Refresh(random.For(StreamId.Shop, 4), 5, true, random.For(StreamId.RescueShop, 4));
            plain.Refresh(random.For(StreamId.Shop, 4), 5, true);
            Assert.Equal(plain.Products.SelectMany(i => i.Affixes), shop.Products.SelectMany(i => i.Affixes));
            Assert.Null(plain.RescueOffer);
            hero.Gold = Rescues.Price(item) - 1;
            Assert.False(shop.BuyRescue(hero, item));
            Assert.False(shop.BuyRescue(solo.Hero, item));
            Assert.Equal(item, shop.RescueOffer);
            Assert.Equal(0, hero.Count(item));
            hero.Gold++;
            Assert.True(shop.BuyRescue(hero, item));
            Assert.Equal(0, hero.Gold);
            Assert.Equal(1, hero.Count(item));
            Assert.Null(shop.RescueOffer);
        }
    }

    [Fact]
    public void TwinGateRollsForBothPositionsAndAnAtlasRescueMustBeBroughtBack()
    {
        var first = Foe(EnemyKind.Keeper);
        var second = Foe(EnemyKind.Ringer);
        var gate = new Dungeon(20, Route.Boss, [], [first, second]);
        foreach (int seed in Enumerable.Range(0, 256))
        {
            var streams = new RunRandom(seed).ForSeat(1);
            var rolls = streams.For(StreamId.Rescue, gate.Depth, (int)gate.Route);
            var expected = gate.Enemies.Select(e => Rescues.Drop(e.Kind, rolls.Next(10_000))).OfType<Rescue>();
            Assert.Equal(expected, Rescues.Include(streams, gate, Rewards.Empty).RescueItems);
        }
        var ruler = new Dungeon(27, Route.Boss, [], [Foe(EnemyKind.Smelter)])
        {
            Visit = new Crossing(District.Foundry, 1, 3, true, 0, Rewards.Empty)
        };
        var prize = Enumerable.Range(0, 1024)
            .Select(i => Rescues.Include(new RunRandom(i).ForSeat(0), ruler, Rewards.Empty))
            .First(r => !r.RescueItems.IsEmpty);
        var item = Assert.Single(prize.RescueItems);
        var hero = Character.Create("Лёд", CharacterClassEnum.Shadow);
        hero.InParty = true;
        var cargo = Rewards.Empty.Pack(prize).Pack(Rewards.Empty);
        Assert.Equal(0, hero.Count(item));
        Assert.Equal(item, Assert.Single(cargo.RescueItems));
        cargo.Grant(hero);
        Assert.Equal(1, hero.Count(item));
    }
}
