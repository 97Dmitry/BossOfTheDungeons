using static BossOfTheDungeons.Tests.Progression.PartyCampaignTests;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyCampViewTests
{
    [Theory]
    [InlineData(2, 42, 16)]
    [InlineData(3, 42, 16)]
    [InlineData(4, 42, 16)]
    [InlineData(4, 75, 16)]
    [InlineData(3, 76, 16)]
    [InlineData(2, 120, 36)]
    public void RouteReviewShowsEachHerosRewardWithoutCastingAVote(int count, int width, int height)
    {
        var run = Start(count);
        int viewer = count - 1;
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        var vote = run.Pending!;
        var view = PartyCampView.Build(run, viewer);
        var text = Layout.Render(view, 0, 0, width, height, color: false).Text;
        Assert.Contains("Ждём ответа · " + string.Join(", ", Enumerable.Range(1, count)), text);
        Assert.Equal("Условия", view.Options[0].Label);
        Assert.Equal(count + 1, view.Options.Count);
        Assert.DoesNotContain(view.Options, option => option.Label is "Подтвердить" or "Отказаться");
        Assert.Contains(Dungeon.Describe(Route.Treasury, 1).Name, text);
        Assert.DoesNotContain("Намерение", text);
        var reward = Rewards.Guaranteed(run.Scout(Route.Treasury));
        for (int i = 0; i < count; i++)
        {
            int row = Choice(view, $"Герой {i + 1}");
            var frame = Layout.Render(view, row, 0, width, height, color: false);
            Assert.Contains($"Герой {i + 1}", frame.Text);
            Assert.Contains(run.Heroes[i].Name, frame.Text);
            Assert.Contains($"{reward.Gold} золота", Details(view, row));
        }
        Assert.Same(vote, run.Pending);
        Assert.Null(run.Battle);
        Assert.All(run.Heroes, hero => Assert.Equal(32, hero.Gold));
    }

    [Fact]
    public void ReplacingAProposalChangesTheReviewWithoutRedirectingAnEarlierVote()
    {
        var run = Start(2);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        var vote = run.Pending!.Number;
        var before = PartyCampView.Build(run, 1);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Altar))));
        var after = PartyCampView.Build(run, 1);
        Assert.Contains(Dungeon.Describe(Route.Treasury, 1).Name, Details(before, 0));
        Assert.Contains(Dungeon.Describe(Route.Altar, 1).Name, Details(after, 0));
        Assert.False(run.Play(1, new PartyDecision.Confirm(1, vote)));
        Assert.False(run.Play(1, new PartyDecision.Decline(1, vote)));
        Assert.Empty(run.Pending!.Confirmed);
        Assert.True(run.Play(1, new PartyDecision.Decline(1, run.Pending.Number)));
        Assert.Null(run.Pending);
        Assert.Null(run.Battle);
    }

    [Fact]
    public void AConfirmedParticipantCanRevokeConsentWhileOthersAreWaiting()
    {
        var run = Start(3);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        int vote = run.Pending!.Number;
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote)));
        var after = PartyCampView.Build(run, 0);
        Assert.Equal("готов", after.Options[Choice(after, "Герой 1")].Value);
        Assert.Contains("Ждём ответа · 2, 3", Layout.Render(after, 0, 0, 42, 16, false).Text);
        Assert.True(run.Play(0, new PartyDecision.Decline(0, vote)));
        Assert.Null(run.Pending);
    }

    [Fact]
    public void TheGiftShowsTheOriginalAndComparesItOnTheRecipientWithoutMovingAnything()
    {
        var run = Start(3);
        Agree(run, new Decision.Enter(Route.Shelter));
        while (run.Battle is { } battle)
        {
            int seat = battle.ActiveSeat!.Value;
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
            Assert.True(run.Play(seat, new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
        }
        int index = Enumerable.Range(0, run.Heroes[0].Inventory.Bag.Count).First(i => run.GiftId(0, i) != null);
        int number = run.GiftId(0, index)!.Value;
        var item = run.Gift(0, number)!;
        Assert.True(run.Play(0, new PartyDecision.OfferGift(0, 1, number)));
        var receiver = PartyCampView.Build(run, 1);
        var sender = PartyCampView.Build(run, 0);
        int vote = run.Pending!.Number;
        Assert.False(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.False(run.Play(2, new PartyDecision.Confirm(2, vote)));
        Assert.False(run.Play(2, new PartyDecision.Decline(2, vote)));
        foreach (var view in new[] { sender, receiver })
        {
            var details = Details(view, 0);
            Assert.Contains(item.Name, details);
            Assert.Contains("Герой 1 → Герой 2", details);
            Assert.Contains("Примерка", details);
            var text = Layout.Render(view, 0, 0, 42, 16, false).Text;
            Assert.DoesNotContain("Отказаться", text);
            Assert.Contains(item.Name, text);
        }
        Assert.True(run.Play(1, new PartyDecision.Decline(1, vote)));
        Assert.Same(item, run.Gift(0, number));
        Assert.DoesNotContain(run.Heroes[1].Inventory.Bag, other => ReferenceEquals(other, item));
        Assert.Null(run.Pending);
    }

    [Fact]
    public void AReplayShowsTheTravellersTermsAndTheCryptWarningWithoutOfferingAVote()
    {
        var run = AtTrade();
        var offer = run.Trade!;
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Bargain(true))));
        var preview = PartyCampView.Build(run, 1);
        Assert.Equal("Условия", preview.Options[0].Label);
        Assert.Contains(offer.Terms, Details(preview, 0));
        Assert.Contains($"У вас будет {run.Heroes[1].Gold + offer.Gold} з.", Details(preview, 0));
        Assert.Equal(Illustrations.Traveller(offer), preview.Aside!(0));
        Assert.Null(preview.Aside!(1));

        for (int i = 0; i < run.Heroes.Count; i++)
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, run.Pending!.Number)));
        Agree(run, new Decision.Enter(Route.Shelter));
        Win(run);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Secret))));
        var passage = PartyCampView.Build(run, 1);
        Assert.Equal("Условия", passage.Options[0].Label);
        Assert.NotNull(passage.Aside!(0));
        Assert.Contains("Взыскание", Details(passage, 0));
        Assert.Contains("без печати", Details(passage, 0));
    }

    [Fact]
    public void TheAtlasNamesThePayerAndTracksEachPersonalPrizeThroughReturn()
    {
        var run = AtlasStart();
        Agree(run, new Decision.LearnAtlas(AtlasTalent.Supplies));
        int balance = run.Heroes[1].Gold;
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.RefundAtlas(), 1)));
        var refund = PartyCampView.Build(run, 1);
        Assert.Contains($"Герой 2 платит {Atlas.RefundPrice} золота", Details(refund, 0));
        Assert.True(run.Play(1, new PartyDecision.Decline(1, run.Pending!.Number)));
        Assert.Equal(balance, run.Heroes[1].Gold);

        var route = new Decision.Venture(District.Gardens, false);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, route)));
        var gate = PartyCampView.Build(run, 0);
        Assert.Contains("Дозор", Details(gate, 0));
        var prizes = run.Heroes.Select((_, seat) => run.Scout(seat, route)!.Visit!.Prize).ToArray();
        for (int i = 0; i < prizes.Length; i++)
        {
            var reward = Details(gate, Choice(gate, $"Герой {i + 1}"));
            Assert.Contains($"За победу · {prizes[i].Gold} з.", reward);
            Assert.Contains(prizes[i].Drops[0].Affixes[0].ToString(), reward);
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, run.Pending!.Number)));
        }
        Win(run);

        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Extract())));
        var exit = PartyCampView.Build(run, 1);
        for (int i = 0; i < prizes.Length; i++)
        {
            var cargo = run.Cargo[i];
            Assert.Contains($"Герой {i + 1} · {cargo.Gold} з.", Details(exit, 0));
            Assert.Contains($"Под риском · {cargo.Gold} з.", Details(exit, Choice(exit, $"Герой {i + 1}")));
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, run.Pending!.Number)));
        }
        var returned = PartyCampView.Build(run, 0);
        for (int i = 0; i < prizes.Length; i++)
        {
            string receipt = Details(returned, Choice(returned, $"Герой {i + 1}"));
            Assert.Contains($"Вывезено · {prizes[i].Gold} з.", receipt);
            Assert.DoesNotContain("Под риском", receipt);
        }
    }

    private static PartyCampaign Start(int count) => PartyCampaign.Start(
        [.. Enumerable.Range(1, count).Select(i => new PartyMember($"Север {i}", CharacterClassEnum.Warrior))], 335);

    private static int Choice(Page view, string prefix) =>
        view.Options.Select(o => o.Label).ToList().FindIndex(s => s.StartsWith(prefix, StringComparison.Ordinal));

    private static string Details(Page view, int row) =>
        string.Join(" ", view.Details(row).Select(line => line.Text));
}
