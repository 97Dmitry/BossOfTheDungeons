namespace BossOfTheDungeons.Tests.Progression;

public sealed class AtlasTrialTests
{
    private static AtlasJourney Ready()
    {
        var trip = new AtlasJourney();
        for (int i = 0; i < 3; i++)
        {
            Assert.Null(trip.Trial(District.Foundry));
            trip.Crown();
        }
        Assert.True(trip.City.Learn(AtlasTalent.Guides));
        Assert.True(trip.City.Learn(AtlasTalent.Supplies));
        trip.Conquer(District.Foundry);
        trip.Fight(trip.Scout(District.Gardens, new AtlasRoute(Direct: true)));
        Assert.Null(trip.Trial(District.Gardens));
        trip.City.Extract(trip.Hero);
        Assert.Null(trip.Trial((District)42));
        return trip;
    }

    private static void BackInRefuge(AtlasJourney trip, bool won)
    {
        var city = trip.City;
        Assert.False(city.InTrial);
        Assert.Null(city.Active);
        Assert.Empty(city.TrialWins);
        Assert.Empty(city.Cargo.Drops);
        Assert.Equal(0, city.Alarm);
        Assert.Equal(0, city.TripTurns);
        Assert.Equal(won, city.TrialComplete);
        Assert.True(city.UsedShortcut);
        Assert.Equal(16, city.CircleTurns);
        Assert.Equal(40, city.BestThird);
        Assert.Null(city.BestDirectThird);
        Assert.Equal(3, city.Crowns);
        Assert.Equal(2, city.Points);
        Assert.Equal(District.Foundry, Assert.Single(city.Seals));
        Assert.Equal(trip.Hero.Stats().Life, trip.Hero.Health);
        Assert.Equal(Character.MaxFlasks, trip.Hero.Flasks);
        Assert.NotNull(trip.Scout(District.Gardens));
        Assert.NotNull(trip.Trial(District.Gardens));
        Assert.Null(trip.Trial(District.Heart));
    }

    [Theory]
    [InlineData(District.Foundry, District.Gardens, District.Observatory)]
    [InlineData(District.Foundry, District.Observatory, District.Gardens)]
    [InlineData(District.Gardens, District.Foundry, District.Observatory)]
    [InlineData(District.Gardens, District.Observatory, District.Foundry)]
    [InlineData(District.Observatory, District.Gardens, District.Foundry)]
    [InlineData(District.Observatory, District.Foundry, District.Gardens)]
    public void FourRulersInAnyOrderUseTheirOwnProgressAndBankExactlyOnce(District a, District b, District c)
    {
        var trip = Ready();
        var city = trip.City;
        var hero = trip.Hero;
        int gold = hero.Gold, shards = hero.Shards;
        District[] order = [a, b, c, District.Heart];
        int max = hero.Stats().Life;
        hero.ChangeHealth(-max / 2, max);
        hero.Flasks = 1;
        for (int i = 0; i < order.Length; i++)
        {
            if (i < 3) Assert.Null(trip.Trial(District.Heart));
            if (i > 0) Assert.Null(trip.Scout(District.Foundry));
            foreach (var past in order[..i]) Assert.Null(trip.Trial(past));
            Assert.Equal(order[..i], city.TrialWins.ToArray());
            var room = trip.Trial(order[i])!;
            var visit = room.Visit!;
            Assert.True(visit.Trial && visit.Peril && visit.Ruler);
            Assert.Equal(i == 3, visit.Final);
            Assert.Equal($"{i + 1}/4", visit.Position);
            Assert.Equal(3, visit.Rank);
            Assert.Equal(i, visit.Alarm);
            Assert.Equal(order[..i], visit.TrialOrder.ToArray());
            var boss = Assert.Single(room.Enemies);
            Assert.Equal(Atlas.Ruler(order[i]), boss.Kind);
            var ordinary = AtlasRooms.Generate(trip.Random, city.Encounters + 1, new Decision.Venture(order[i], true),
                3, 3, i, hero.Trophies, seals: i, tactical: true);
            var normal = Assert.Single(ordinary.Enemies);
            Assert.Equal(ordinary.Hazards, room.Hazards);
            Assert.InRange(Math.Abs(100 * boss.MaxHealth - 105 * normal.MaxHealth), 0, 102);
            Assert.InRange(Math.Abs(100 * boss.Strength - 115 * normal.Strength), 0, 107);
            var prize = visit.Prize;
            var expected = ordinary.Visit!.Prize;
            Assert.Equal(expected.Drops[0].Affixes.ToArray(), prize.Drops[0].Affixes.ToArray());
            if (i < 3)
            {
                Assert.Equal((60, 4, 15), (prize.Gold, prize.Shards, prize.HealPercent));
                Assert.Empty(prize.Trophies);
                Assert.Empty(prize.Essences);
                var item = Assert.Single(prize.Drops);
                Assert.Equal(ItemRate.Rare, item.Rarity);
                Assert.Equal(4, item.Affixes.Length);
                Assert.Equal(UniqueId.None, item.Unique);
            }
            else
            {
                Assert.Equal((190, 9, 100), (prize.Gold, prize.Shards, prize.HealPercent));
                Assert.Equal(expected.Trophies.ToArray(), prize.Trophies.ToArray());
                Assert.Equal(expected.Drops.Select(item => item.Unique), prize.Drops.Select(item => item.Unique));
            }
            int life = hero.Health;
            Assert.Equal(gold, hero.Gold);
            trip.Fight(room, turns: 5);
            if (i == 3) continue;
            Assert.Equal(life + max * 15 / 100, hero.Health);
            Assert.Equal(1, hero.Flasks);
            Assert.Equal((i + 1) * 60, city.Cargo.Gold);
        }
        Assert.Equal(ReturnKind.TrialWon, city.LastReturn!.Kind);
        Assert.Equal(20, city.LastReturn.Rounds);
        Assert.Equal((gold + 370, shards + 21), (hero.Gold, hero.Shards));
        BackInRefuge(trip, won: true);
        trip.Fight(trip.Trial(a)!, win: false);
        BackInRefuge(trip, won: true);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void LeavingOrDyingAtEachTransitionResetsOnlyTheTrial(int wins, bool lose)
    {
        var trip = Ready();
        var city = trip.City;
        var hero = trip.Hero;
        int gold = hero.Gold, shards = hero.Shards, bag = hero.Inventory.Backpack.Count;
        int before = city.Encounters;
        var order = Enum.GetValues<District>();
        for (int i = 0; i < wins; i++) trip.Fight(trip.Trial(order[i])!);
        if (lose)
        {
            trip.Fight(trip.Trial(order[wins])!, win: false);
            Assert.Contains(Dungeon.FinalDepth + city.Encounters, city.Losses);
        }
        else city.Extract(hero);
        Assert.Equal(lose ? ReturnKind.Lost : ReturnKind.Extracted, city.LastReturn!.Kind);
        Assert.Equal(wins, city.LastReturn.Cargo.Drops.Length);
        int kept = lose ? 0 : wins;
        Assert.Equal((gold + kept * 60, shards + kept * 4, bag + kept),
            (hero.Gold, hero.Shards, hero.Inventory.Backpack.Count));
        Assert.Equal(before + wins + (lose ? 1 : 0), city.Encounters);
        BackInRefuge(trip, won: false);
        var retry = trip.Trial(District.Foundry)!;
        Assert.Equal(Dungeon.FinalDepth + city.Encounters + 1, retry.Depth);
        Assert.Equal(1, retry.Visit!.Stage);
        Assert.Empty(retry.Visit.TrialOrder);
    }
}
