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
    public void EveryoneCanInspectThePartyAndDeclineOnlyTheDisplayedRoute(int count, int width, int height)
    {
        var run = Start(count);
        int viewer = count - 1;
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        var vote = run.Pending!;
        var view = new PartyCampView(run, viewer);
        var text = Layout.Render(view.Page, 0, 0, width, height, color: false).Text;
        Assert.Contains("Ждём ответа · " + string.Join(", ", Enumerable.Range(1, count)), text);
        Assert.Contains("Подтвердить", text);
        Assert.Contains("Отказаться", text);
        Assert.Contains(Dungeon.Describe(Route.Treasury, 1).Name, text);
        Assert.DoesNotContain("Намерение", text);
        var reward = Rewards.Guaranteed(run.Scout(Route.Treasury));
        for (int i = 0; i < count; i++)
        {
            int row = Choice(view, $"Герой {i + 1}");
            var frame = Layout.Render(view.Page, row, 0, width, height, color: false);
            Assert.Contains($"Герой {i + 1}", frame.Text);
            Assert.Contains(run.Heroes[i].Name, frame.Text);
            Assert.Contains($"{reward.Gold} золота", Details(view, row));
            Assert.Null(view.Reply(row));
        }
        Assert.Same(vote, run.Pending);
        Assert.Equal(new PartyDecision.Confirm(viewer, vote.Number), view.Reply(0));

        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Altar))));
        Assert.False(run.Play(viewer, view.Reply(0)!));
        Assert.False(run.Play(viewer, view.Reply(1)!));
        Assert.Empty(run.Pending!.Confirmed);
        var replacement = new PartyCampView(run, viewer);
        Assert.True(run.Play(viewer, replacement.Reply(Choice(replacement, "Отказаться"))!));
        Assert.Null(run.Pending);
        Assert.Null(run.Battle);
        Assert.All(run.Heroes, hero => Assert.Equal(32, hero.Gold));
    }

    [Fact]
    public void ReviewShowsAllTermsWithoutCreatingAnyReplies()
    {
        var run = Start(2);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        var snapshot = run.Pending;
        var view = new PartyCampView(run, 0, readOnly: true);
        Assert.Equal("Условия", view.Page.Options[0].Label);
        Assert.Equal(run.Heroes.Count + 1, view.Page.Options.Count);
        Assert.Contains(Dungeon.Describe(Route.Treasury, 1).Name, Details(view, 0));
        Assert.DoesNotContain(view.Page.Options, o => o.Label is "Подтвердить" or "Отказаться");
        Assert.All(Enumerable.Range(0, view.Page.Options.Count), i => Assert.Null(view.Reply(i)));
        Assert.Same(snapshot, run.Pending);
    }

    [Fact]
    public void AConfirmedParticipantCanRevokeConsentWhileOthersAreWaiting()
    {
        var run = Start(3);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        var leader = new PartyCampView(run, 0);
        Assert.True(run.Play(0, leader.Reply(0)!));
        var after = new PartyCampView(run, 0);
        Assert.Null(after.Reply(0));
        Assert.Contains("Ждём ответа · 2, 3", Layout.Render(after.Page, 0, 0, 42, 16, false).Text);
        Assert.True(run.Play(0, after.Reply(1)!));
        Assert.Null(run.Pending);
    }

    [Fact]
    public void TheGiftShowsTheOriginalAndComparesItOnTheRecipientWithoutMovingAnything()
    {
        var run = Start(3);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        foreach (int i in run.Pending!.Required)
            Assert.True(run.Play(i, new PartyCampView(run, i).Reply(0)!));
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
        var receiver = new PartyCampView(run, 1);
        var sender = new PartyCampView(run, 0);
        var spectator = new PartyCampView(run, 2);
        Assert.Null(sender.Reply(0));
        Assert.Null(spectator.Reply(0));
        Assert.Null(spectator.Reply(1));
        foreach (var view in new[] { sender, receiver })
        {
            var details = Details(view, 0);
            Assert.Contains(item.Name, details);
            Assert.Contains("Герой 1 → Герой 2", details);
            Assert.Contains("Примерка", details);
            var text = Layout.Render(view.Page, 0, 0, 42, 16, false).Text;
            Assert.Contains("Отказаться", text);
            Assert.Contains(item.Name, text);
        }
        Assert.True(run.Play(1, receiver.Reply(1)!));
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
        var preview = new PartyCampView(run, 1, readOnly: true);
        Assert.Null(preview.Reply(0));
        Assert.Contains(offer.Terms, Details(preview, 0));
        Assert.Contains($"У вас будет {run.Heroes[1].Gold + offer.Gold} з.", Details(preview, 0));
        Assert.Equal(Illustrations.Traveller(offer), preview.Page.Aside!(0));
        Assert.Null(preview.Page.Aside!(1));

        for (int i = 0; i < run.Heroes.Count; i++)
            Assert.True(run.Play(i, new PartyCampView(run, i).Reply(0)!));
        Agree(run, new Decision.Enter(Route.Shelter));
        Win(run);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Secret))));
        var passage = new PartyCampView(run, 1, readOnly: true);
        Assert.Null(passage.Reply(0));
        Assert.NotNull(passage.Page.Aside!(0));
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
        var refund = new PartyCampView(run, 1);
        Assert.Contains($"Герой 2 платит {Atlas.RefundPrice} золота", Details(refund, 0));
        Assert.True(run.Play(1, refund.Reply(1)!));
        Assert.Equal(balance, run.Heroes[1].Gold);

        var route = new Decision.Venture(District.Gardens, false);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, route)));
        var gate = new PartyCampView(run, 0);
        Assert.Contains("Дозор", Details(gate, 0));
        var prizes = run.Heroes.Select((_, seat) => run.Scout(seat, route)!.Visit!.Prize).ToArray();
        for (int i = 0; i < prizes.Length; i++)
        {
            var reward = Details(gate, Choice(gate, $"Герой {i + 1}"));
            Assert.Contains($"За победу · {prizes[i].Gold} з.", reward);
            Assert.Contains(prizes[i].Drops[0].Affixes[0].ToString(), reward);
            Assert.True(run.Play(i, new PartyCampView(run, i).Reply(0)!));
        }
        Win(run);

        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Extract())));
        var exit = new PartyCampView(run, 1);
        for (int i = 0; i < prizes.Length; i++)
        {
            var cargo = run.Cargo[i];
            Assert.Contains($"Герой {i + 1} · {cargo.Gold} з.", Details(exit, 0));
            Assert.Contains($"Под риском · {cargo.Gold} з.", Details(exit, Choice(exit, $"Герой {i + 1}")));
            Assert.True(run.Play(i, new PartyCampView(run, i).Reply(0)!));
        }
        var returned = new PartyCampView(run, 0);
        for (int i = 0; i < prizes.Length; i++)
        {
            string receipt = Details(returned, Choice(returned, $"Герой {i + 1}"));
            Assert.Contains($"Вывезено · {prizes[i].Gold} з.", receipt);
            Assert.DoesNotContain("Под риском", receipt);
        }
    }

    private static PartyCampaign Start(int count) => PartyCampaign.Start(
        [.. Enumerable.Range(1, count).Select(i => new PartyMember($"Север {i}", CharacterClassEnum.Warrior))], 335);

    private static int Choice(PartyCampView view, string prefix) =>
        view.Page.Options.Select(o => o.Label).ToList().FindIndex(s => s.StartsWith(prefix, StringComparison.Ordinal));

    private static string Details(PartyCampView view, int row) =>
        string.Join(" ", view.Page.Details(row).Select(line => line.Text));
}
