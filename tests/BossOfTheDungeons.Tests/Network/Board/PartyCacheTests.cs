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
