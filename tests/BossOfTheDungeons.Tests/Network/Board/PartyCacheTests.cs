using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyCacheTests
{
    private static readonly PartyBoard Board = new();

    [Fact]
    public void TheLeaderCanPreviewTheCacheAndEachVoterSeesOnlyTheirOwnBalance()
    {
        var party = PartyCampaignTests.AtCache();
        party.Heroes[1].Gold = 827316;
        var choices = Board.Choices(party, 0);
        var open = Assert.Single(choices, c => c.Id == "cache:open");
        var pass = Assert.Single(choices, c => c.Id == "cache:pass");
        Assert.DoesNotContain(Board.Choices(party, 1), c => c.Id.StartsWith("cache:"));
        var balances = party.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        int before = party.History.Count;
        var details = Board.Preview(party, 0, open)!;
        Assert.Contains(details, l => l.Contains("Тайник у колодца"));
        Assert.Contains(details, l => l.Contains("6 з.") && l.Contains("2 оск."));
        Assert.DoesNotContain(details, l => l.Contains("82731"));
        Assert.Contains(Board.Preview(party, 0, pass)!, l => l.Contains("без затрат"));
        Assert.Equal(before, party.History.Count);
        Assert.True(party.Play(0, open.Decision));
        Assert.Contains(Board.Describe(party, 1), l => l.Contains("827310"));
        Assert.DoesNotContain(Board.Describe(party, 0), l => l.Contains("82731"));
        Assert.Equal(balances, party.Heroes.Select(h => (h.Gold, h.Shards)));
    }

    [Fact]
    public void ABlockedVisitLeavesTheFreeRouteAndExplainsTheMissingGold()
    {
        var party = PartyCampaignTests.AtCache();
        party.Heroes[1].Gold = 5;
        Assert.DoesNotContain(Board.Choices(party, 0), c => c.Id == "cache:open");
        Assert.Contains(Board.Choices(party, 0), c => c.Id == "cache:pass");
        Assert.Contains(Board.Describe(party, 0), l => l.Contains("не хватает золота"));
        var enter = Assert.Single(Board.Choices(party, 0), c => c.Id == "enter:shelter");
        Assert.Contains(Board.Preview(party, 0, enter)!, l => l.Contains("мимо тайника"));
    }

    [Fact]
    public void RouteToTheGuardianUsesPublicRewardsForEachHallBeforeAVote()
    {
        var party = PartyCampaignTests.AtCache();
        var lines = Board.Describe(party, 1);
        Assert.Contains(lines, line => line.Contains("Ключник") && line.Contains("4"));
        foreach (var route in Dungeon.Routes(party.DisplayDepth))
        {
            var reward = Rewards.Guaranteed(party.Scout(route));
            Assert.Contains(lines, line => line.Contains(Dungeon.Describe(route, party.DisplayDepth).Name)
                && line.Contains($"{reward.Gold} з.") && line.Contains($"{reward.HealPercent}%"));
        }
        Assert.Null(party.Pending);
    }

    [Theory]
    [InlineData(37, "Старьёвщик", "осколков")]
    [InlineData(335, "Звонарь парома", "золота")]
    public void TheLeaderCanOfferATradeOnlyWhenEveryoneCanAffordIt(int seed, string name, string resource)
    {
        var run = PartyCampaignTests.AtTrade(seed);
        var visitor = run.Trade!;
        Assert.Equal(name, visitor.Name);
        var guest = run.Heroes[1];
        guest.Shards = guest.Gold = 0;
        Assert.DoesNotContain(Board.Choices(run, 0), c => c.Id == "bargain:accept");
        var pass = Assert.Single(Board.Choices(run, 0), c => c.Id == "bargain:pass");
        Assert.Contains(Board.Describe(run, 1), l => l.Contains($"не хватает {resource}"));
        Assert.Contains(Board.Preview(run, 0, pass)!, l => l.Contains("останется закрыт"));
        Assert.DoesNotContain(Board.Choices(run, 1), c => c.Id.StartsWith("bargain:"));
        var hall = Assert.Single(Board.Choices(run, 0), c => c.Id == "enter:treasury");
        Assert.Contains(Board.Preview(run, 0, hall)!, l => l.Contains("закроет обмен"));

        guest.Gold = 123456;
        guest.Shards = 50;
        var offer = Assert.Single(Board.Choices(run, 0), c => c.Id == "bargain:accept");
        Assert.Contains(Board.Preview(run, 0, offer)!, l => l.Contains(visitor.Terms));
        Assert.True(run.Play(offer.Decision));
        var lines = Board.Describe(run, 1);
        Assert.Contains(lines, l => l.Contains(name));
        Assert.Contains(lines, l => l.Contains("тайный проход"));
        Assert.Contains(lines, l => l.Contains($"{guest.Gold + visitor.Gold} з.") && l.Contains($"{guest.Shards + visitor.Shards} оск."));
        Assert.DoesNotContain(Board.Describe(run, 0), l => l.Contains("1234"));
    }

    [Fact]
    public void OnlyTheLeaderCanProposeTheFourthHallAndVotersSeeTheRiskAndTheReward()
    {
        var run = PartyCampaignTests.AtTrade();
        PartyCampaignTests.Agree(run, new Decision.Bargain(true));
        PartyCampaignTests.Agree(run, new Decision.Enter(Route.Shelter));
        PartyCampaignTests.Win(run);
        var passage = Assert.Single(Board.Choices(run, 0), c => c.Id == "enter:secret");
        Assert.DoesNotContain(Board.Choices(run, 1), c => c.Id == "enter:secret");
        var preview = Board.Preview(run, 0, passage)!;
        Assert.Contains(preview, l => l.Contains("Сборщик долгов"));
        Assert.Contains(preview, l => l.Contains("Взыскание"));
        Assert.Contains(preview, l => l.Contains("Осколки 4"));
        Assert.Contains(preview, l => l.Contains("Лечение 20%"));
        Assert.True(run.Play(passage.Decision));
        Assert.Contains(Board.Describe(run, 1), l => l.Contains("Затопленный склеп"));
    }

    [Fact]
    public void AReturnPrayerInTheCryptOnlyChargesTheDesignatedPlayerAfterAllVotes()
    {
        var run = PartyCampaignTests.AtTrade();
        PartyCampaignTests.Agree(run, new Decision.Bargain(true));
        PartyCampaignTests.Agree(run, new Decision.Enter(Route.Shelter));
        PartyCampaignTests.Win(run);
        foreach (var hero in run.Heroes) hero.ChangeHealth(1 - hero.Health, hero.Stats().Life);
        run.Heroes[1].AddPrayer(Prayer.Return, 1);
        var prayed = Assert.Single(Board.Choices(run, 0), c => c.Id == "enter:secret:Return:1");
        Assert.Contains(Board.Preview(run, 0, prayed)!, l => l.Contains("О возврате"));
        Assert.True(run.Play(prayed.Decision));
        int n = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, n)));
        Assert.Equal(1, run.Heroes[1].Count(Prayer.Return));
        Assert.True(run.Play(new PartyDecision.Confirm(1, n)));
        Assert.Equal(0, run.Heroes[1].Count(Prayer.Return));
        Assert.Equal(1, run.Battle!.PrayerPayer);
        Assert.Equal(Prayer.Return, run.Battle.Prayer);
        var before = run.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        while (run.Battle?.ActiveSeat is int seat)
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, 0))));
        Assert.True(run.LastReturned);
        Assert.Equal(before, run.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.All(run.Heroes, h => Assert.Equal(1, h.Health));
        Assert.Contains(Route.Secret, run.Routes);
        Assert.Null(run.Trade);
    }

    [Fact]
    public void TheCrossroadsMapComparesExtractionWithBothStakesWithoutAdvancingTheTrip()
    {
        var party = PartyCampaignTests.AtlasStart();
        PartyCampaignTests.Agree(party, new Decision.Venture(District.Gardens, false));
        PartyCampaignTests.Win(party);
        int history = party.History.Count;
        var cargo = party.Cargo[1];
        var lines = Board.Describe(party, 1);
        Assert.Contains(lines, line => line.Contains("пройдено 1/3")
            && line.Contains($"тревога {party.Atlas!.Alarm}/{Atlas.MaxAlarm}"));
        Assert.Contains(lines, line => line.Contains($"При выходе · {cargo.Gold} з. · {cargo.Shards} оск."));
        foreach (bool peril in new[] { false, true })
        {
            var prize = party.Scout(1, new Decision.Venture(District.Gardens, peril))!.Visit!.Prize;
            Assert.Contains(lines, line => line.Contains(peril ? "Пролом" : "Дозор")
                && line.Contains($"+{prize.Gold} з. · +{prize.Shards} оск."));
        }
        Assert.Equal(history, party.History.Count);
        Assert.Equal(cargo, party.Cargo[1]);
        Assert.Null(party.Pending);
    }
}
