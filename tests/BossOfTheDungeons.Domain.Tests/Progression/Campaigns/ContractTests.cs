using BossOfTheDungeons.Tests.Battles;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class ContractTests
{
    private static readonly Decision.Sign Order = new(ContractKind.Pilgrimage, Slot.Ring2);

    [Theory]
    [InlineData(1, false)]
    [InlineData(17, true)]
    [InlineData(18, false)]
    [InlineData(20, false)]
    [InlineData(21, true)]
    [InlineData(23, false)]
    [InlineData(24, false)]
    public void OnlyTheFirstCampOfEachEchoRegionOffersContracts(int depth, bool available)
    {
        var run = EchoCheckpoint.Before(depth);
        int shards = run.Hero.Shards;
        int count = run.History.Count;
        Assert.Equal(available, run.OffersContracts);
        Assert.Equal(available, run.Offer(Order) != null);
        Assert.Equal(available, run.Play(Order));
        Assert.False(run.Play(Order));
        Assert.False(run.OffersContracts);
        Assert.Equal(count + (available ? 1 : 0), run.History.Count);
        Assert.Equal(shards - (available ? EchoContract.Price : 0), run.Hero.Shards);
    }

    [Fact]
    public void RejectedSignaturesAreAtomicAndPreviewIsFree()
    {
        var run = EchoCheckpoint.Before();
        int count = run.History.Count, shards = run.Hero.Shards;
        foreach (var invalid in new[]
        {
            Order with { Kind = (ContractKind)99 }, Order with { Slot = (Slot)99 },
            Order with { Weapon = WeaponItemTypeEnum.Shield }, Order with { Slot = Slot.Weapon2 },
            Order with { Slot = Slot.Weapon1, Weapon = WeaponItemTypeEnum.Shield },
            Order with { Slot = Slot.Weapon2, Weapon = WeaponItemTypeEnum.TwoHanded }
        })
        {
            Assert.Null(run.Offer(invalid));
            Assert.False(run.Play(invalid));
        }
        Assert.Equal(shards, run.Hero.Shards);
        run.Hero.Shards = EchoContract.Price - 1;
        Assert.NotNull(run.Offer(Order));
        Assert.False(run.Play(Order));
        Assert.Equal(count, run.History.Count);
        Assert.Null(run.Contract);
        Assert.Equal(EchoContract.Price - 1, run.Hero.Shards);
        run.Hero.Shards++;
        Assert.True(run.Play(Order));
        Assert.Equal(0, run.Hero.Shards);
    }

    [Theory]
    [InlineData(ContractKind.Pilgrimage, ItemPropertyType.Power)]
    [InlineData(ContractKind.Abstinence, ItemPropertyType.Life)]
    [InlineData(ContractKind.Haste, ItemPropertyType.HitDamage)]
    public void ChangingBasePreservesTheRollAndLeavesRoomForCrafting(ContractKind kind, ItemPropertyType stat)
    {
        foreach (var depth in new[] { 17, 21 })
        {
            var run = EchoCheckpoint.Before(depth);
            var orders = EchoContract.Options(kind).ToArray();
            Assert.Equal(12, orders.Length);
            Assert.Distinct(orders);
            var first = run.Offer(orders[0])!.Reward;
            foreach (var order in orders)
            {
                var item = run.Offer(order)!.Reward;
                Assert.Contains(order.Slot, Inventory.Slots(item));
                Assert.Equal(order.Weapon, item.Weapon);
                Assert.Equal(depth + 3, item.Level);
                Assert.Equal(ItemRate.Rare, item.Rarity);
                Assert.Equal(3, item.Affixes.Length);
                Assert.Equal(stat, item.Affixes[0].Stat);
                Assert.Equal(1, item.Affixes[0].Tier);
                Assert.Equal(first.Affixes.ToArray(), item.Affixes.ToArray());
                Assert.Distinct(item.Affixes.Select(m => m.Stat));
                Assert.True(item.CanUpgrade);
                Assert.False(item.HasImprint);
            }
        }
    }

    [Fact]
    public void PilgrimageAllowsAnyOrderButRepeatedRouteBreaksItAtTheEntrance()
    {
        var hero = Arena.Hero();
        var signed = EchoCheckpoint.Before().Offer(Order)!;
        EchoContract Win(EchoContract contract, Route route)
        {
            var room = new Dungeon(17 + contract.Wins, route, [], [Arena.Foe(life: 1)]);
            var state = Battle.Begin(hero, room, contract) with { HeroReadiness = Initiative.Threshold };
            return Arena.Play(hero, state, Command.Attack(SkillId.Basic)).Next.Contract!;
        }
        var first = Win(signed, Route.Altar);
        var second = Win(first, Route.Shelter);
        Assert.Empty(signed.Visited);
        Assert.True(second.BreaksOn(Route.Altar));
        Assert.True(second.BreaksOn(Route.Shelter));
        Assert.False(second.BreaksOn(Route.Treasury));
        Assert.True(Win(second, Route.Treasury).Fulfilled);
        Assert.True(second.Enter(Route.Altar).Broken);
        Assert.False(Win(second, Route.Altar).Fulfilled);
    }

    [Theory]
    [InlineData(ContractKind.Abstinence, true)]
    [InlineData(ContractKind.Haste, false)]
    public void OnlyAValidFlaskBreaksAbstinenceAndItNeverCostsATurn(ContractKind kind, bool broken)
    {
        var hero = Arena.Hero();
        var contract = EchoCheckpoint.Before().Offer(Order with { Kind = kind });
        var state = Battle.Begin(hero, new Dungeon(17, Route.Shelter, [], [Arena.Foe()]), contract) with { HeroReadiness = Initiative.Threshold };
        Assert.Null(new Combat(hero, state, 1).Preview(Command.Flask));
        state.Life--;
        var next = Arena.Play(hero, state, Command.Flask).Next;
        Assert.True(state.Contract!.Active);
        Assert.Equal(broken, next.Contract!.Broken);
        Assert.Equal(0, next.Contract.Turns);
        Assert.Equal(state.Round, next.Round);
        Assert.Equal(state.Flasks - 1, next.Flasks);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, true)]
    public void AbstinenceTestsLifeBeforeVictoryHealingAndIgnoresBarrier(int margin, bool broken)
    {
        Assert.Equal(51, EchoContract.MinimumLife(101));
        var hero = Arena.Hero();
        var contract = EchoCheckpoint.Before().Offer(Order with { Kind = ContractKind.Abstinence });
        var before = Battle.Begin(hero, new Dungeon(17, Route.Shelter, [], [Arena.Foe(life: 1)]), contract) with { HeroReadiness = Initiative.Threshold };
        before.Life = EchoContract.MinimumLife(hero.Stats().Life) + margin;
        before.Barrier = 20;
        var after = Arena.Play(hero, before, Command.Attack(SkillId.Basic)).Next;
        Assert.True(after.Won);
        Assert.Equal(before.Life, after.Life);
        Assert.Equal(broken, after.Contract!.Broken);
        Assert.True(before.Contract!.Active);
        Assert.Equal(0, before.Contract.Wins);
    }

    [Fact]
    public void BothLeechAndLingeringWoundsCountTowardsTheHealthThreshold()
    {
        var hero = Arena.Hero();
        Assert.True(hero.Specialize(Ascendancy.Berserker, 4));
        var contract = EchoCheckpoint.Before().Offer(Order with { Kind = ContractKind.Abstinence });
        var before = Battle.Begin(hero, new Dungeon(17, Route.Shelter, [], [Arena.Foe(blocking: true)]), contract) with { HeroReadiness = Initiative.Threshold };
        int minimum = EchoContract.MinimumLife(hero.Stats().Life);
        before.Life = minimum - 1;
        before.Barrier = 0;
        var attack = Command.Attack(SkillId.SteelStrike);
        var healed = Arena.Play(hero, before, attack);
        Assert.Contains(healed.Events, e => e.Kind == EventKind.Leech);
        Assert.True(healed.Next.Life >= minimum);
        Assert.True(healed.Next.Contract!.Active);
        before.Wounds.Apply(Status.Bleed, 12, 1);
        var wounded = Arena.Play(hero, before, attack);
        Assert.Contains(wounded.Events, e => e.Kind == EventKind.WoundDamage);
        Assert.InRange(wounded.Next.Life, 1, minimum - 1);
        Assert.True(wounded.Next.Contract!.Broken);
    }

    [Theory]
    [InlineData(3999, true)]
    [InlineData(4000, true)]
    [InlineData(4001, false)]
    public void HasteCanWinExactlyAtTheDeadline(int finalBattleTime, bool success)
    {
        var progress = EchoCheckpoint.Before().Offer(Order with { Kind = ContractKind.Haste })!;
        progress = progress.Observe(3 * Initiative.Tick, won: true, violation: false)
            .Observe(3 * Initiative.Tick, won: true, violation: false);
        Assert.False(progress.Broken);
        progress = progress.Observe(finalBattleTime, won: true, violation: false);
        Assert.Equal(success, progress.Fulfilled);
        Assert.Equal(!success, progress.Broken);
        Assert.Equal(6 * Initiative.Tick + finalBattleTime, progress.Time);
    }

    [Fact]
    public void BreakingAnOathPreservesCombatDropsAndShopWithoutPayingTheBonus()
    {
        var run = EchoCheckpoint.Before();
        var control = EchoCheckpoint.Before();
        Assert.True(run.Play(Order));
        foreach (var decision in EchoCheckpoint.Through(20).Skip(control.History.Count))
        {
            Assert.True(control.Play(decision));
            Assert.True(run.Play(decision));
            if (decision is Decision.Enter && run.Depth == 18) Assert.True(run.Contract!.Broken);
            if (decision is not Decision.Act || run.LastRewards == null) continue;
            Assert.Equal(control.LastRewards!.Gold, run.LastRewards.Gold);
            Assert.Equal(control.LastRewards.Drops.Select(i => i.Name), run.LastRewards.Drops.Select(i => i.Name));
            Assert.Equal(control.LastRewards.Drops.SelectMany(i => i.Affixes), run.LastRewards.Drops.SelectMany(i => i.Affixes));
            Assert.Equal(control.Shop.Products.Select(i => i.Name), run.Shop.Products.Select(i => i.Name));
        }
        Assert.Null(run.Contract);
        Assert.Equal(control.Hero.Health, run.Hero.Health);
        Assert.Equal(control.Hero.Shards - EchoContract.Price, run.Hero.Shards);
        Assert.Equal(control.Turns, run.Turns);
    }
}
