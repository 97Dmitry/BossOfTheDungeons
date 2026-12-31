using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Progression;

public sealed partial class PartyCampaignTests
{
    private static PartyMember[] Roster(int count) => Enumerable.Range(1, count)
        .Select(i => new PartyMember($"Воин {i}", CharacterClassEnum.Warrior)).ToArray();

    private static PartyCampaign Start(int count = 2, int seed = 335) => PartyCampaign.Start(Roster(count), seed);

    private static int Propose(PartyCampaign run, Decision decision)
    {
        Assert.True(run.Play(run.Leader, new PartyDecision.Propose(run.Leader, decision)));
        return run.Pending!.Number;
    }

    internal static void Agree(PartyCampaign run, Decision decision)
    {
        int number = Propose(run, decision);
        foreach (int i in run.Pending!.Waiting)
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, number)));
        Assert.Null(run.Pending);
    }

    private static void Fight(PartyCampaign run, Route route)
    {
        Agree(run, new Decision.Enter(route));
        Win(run);
    }

    [Fact]
    public void RosterIsFixedAndOnlyTwoToFourValidSeatsAreAccepted()
    {
        foreach (int count in new[] { 0, 1, 5 })
            Assert.Throws<ArgumentOutOfRangeException>(() => Start(count));
        Assert.Throws<ArgumentException>(() => PartyCampaign.Start([Roster(1)[0], new("", CharacterClassEnum.Mage)], 1));
        Assert.Throws<ArgumentException>(() => PartyCampaign.Start([Roster(1)[0], new("Х", (CharacterClassEnum)99)], 1));
        Assert.Throws<ArgumentException>(() => PartyCampaign.Start(Roster(2), 1, Guid.Empty));
        var roster = Roster(4);
        var run = PartyCampaign.Start(roster, -123);
        roster[0] = new("Чужой", CharacterClassEnum.Paladin);
        Assert.Equal("Воин 1", run.Roster[0].Name);
        Assert.Equal("Воин 1", run.Heroes[0].Name);
        Assert.Equal(-123, run.Seed);
        Assert.NotEqual(Guid.Empty, run.AttemptId);
        Assert.All(run.Heroes, hero => Assert.True(hero.InParty));
        Assert.Distinct(run.Heroes);
    }

    [Fact]
    public void VotesAreBoundToOneProposalAndOnlyTheSenderCanAct()
    {
        var run = Start(3);
        var route = new Decision.Enter(Route.Treasury);
        Assert.False(run.Play(1, new PartyDecision.Propose(0, route)));
        Assert.False(run.Play(1, new PartyDecision.Propose(1, route)));
        Assert.False(run.Play(0, new PartyDecision.Personal(0, route)));
        Assert.False(run.Play(0, new PartyDecision.Propose(0, new Decision.Buy(0))));
        Assert.False(run.Play(3, new PartyDecision.Personal(3, new Decision.Buy(0))));
        Assert.Empty(run.History);

        int first = Propose(run, route);
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, first)));
        Assert.False(run.Play(0, new PartyDecision.Confirm(0, first)));
        Assert.False(run.Play(2, new PartyDecision.Confirm(1, first)));
        Assert.False(run.Play(2, new PartyDecision.Personal(2, new Decision.Rest())));
        run.Scout(Route.Shelter);
        Assert.Equal([1, 2], run.Pending!.Waiting);
        int second = Propose(run, new Decision.Enter(Route.Altar));
        Assert.False(run.Play(2, new PartyDecision.Confirm(2, first)));
        Assert.Equal([0, 1, 2], run.Pending!.Waiting);
        Assert.True(run.Play(2, new PartyDecision.Decline(2, second)));
        Assert.Null(run.Pending);
        Assert.Null(run.Battle);

        int third = Propose(run, route);
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, third)));
        Assert.False(run.Play(0, new PartyDecision.Personal(2, new Decision.Buy(0))));
        var item = run.Shops[2].Products[0];
        Assert.True(run.Play(2, new PartyDecision.Personal(2, new Decision.Buy(0))));
        Assert.Equal(32, run.Heroes[0].Gold);
        Assert.Equal(32 - item.Price, run.Heroes[2].Gold);
        Assert.Equal(6, run.Shops[0].Products.Count);
        Assert.Equal(5, run.Shops[2].Products.Count);
        Assert.Null(run.GiftId(2, 1));
        Assert.Null(run.Pending);
        Assert.False(run.Play(0, new PartyDecision.Confirm(0, third)));

        int fourth = Propose(run, route);
        Assert.True(run.Play(new PartyDecision.Decline(run.Leader, fourth)));
        Assert.Equal(new PartyDecision.Decline(run.Leader, fourth), run.History[^1]);
        Assert.Null(run.Pending);
        Assert.False(run.Play(1, new PartyDecision.Confirm(1, fourth)));
        Agree(run, route);
        int active = run.Battle!.ActiveSeat!.Value;
        int other = (active + 1) % run.Heroes.Count;
        Assert.False(run.Play(other, new PartyDecision.Act(active, Command.Guard)));
        Assert.False(run.Play(other, new PartyDecision.Act(other, Command.Guard)));
        Assert.False(run.Play(active, new PartyDecision.Personal(active, new Decision.Buy(0))));
        Assert.True(run.Play(active, new PartyDecision.Act(active, Command.Guard)));
    }

    [Fact]
    public void LeadershipRequiresAcceptanceAndNeverChangesHostOrSeats()
    {
        var run = Start(3);
        var first = run.Heroes[0];
        var id = run.AttemptId;
        Assert.False(run.Play(new PartyDecision.PassLead(1, 2)));
        Assert.False(run.Play(new PartyDecision.PassLead(0, 0)));
        Assert.True(run.Play(new PartyDecision.PassLead(0, 2)));
        int number = run.Pending!.Number;
        Assert.False(run.Play(new PartyDecision.Confirm(1, number)));
        Assert.True(run.Play(new PartyDecision.Decline(2, number)));
        Assert.Equal(0, run.Leader);
        Assert.True(run.Play(new PartyDecision.PassLead(0, 2)));
        Assert.True(run.Play(new PartyDecision.Confirm(2, run.Pending!.Number)));
        Assert.Equal(2, run.Leader);
        Assert.Same(first, run.Heroes[0]);
        Assert.Equal(id, run.AttemptId);
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        Fight(run, Route.Treasury);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void VictoryPaysEachEntrantOnceAndKeepsPersonalRandomStreamsStable(int seats)
    {
        var run = Start(seats);
        var control = Start(seats);
        var room = run.Scout(Route.Treasury);
        run.Scout(Route.Altar);
        Fight(run, Route.Treasury);
        Fight(control, Route.Treasury);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(2, run.Depth);
        var guaranteed = Rewards.Guaranteed(room);
        for (int i = 0; i < seats; i++)
        {
            var hero = run.Heroes[i];
            var rewards = run.LastRewards[i]!;
            Assert.Equal(guaranteed.Gold + 32, hero.Gold);
            Assert.Equal(guaranteed.Experience - 48, hero.Experience);
            Assert.Equal(2, hero.Level);
            Assert.Equal(2, rewards.Drops.Length);
            Assert.Equal(rewards.Drops, hero.Inventory.Bag.Skip(1));
            Assert.Equal(rewards.Trophies, control.LastRewards[i]!.Trophies.AsEnumerable());
            Assert.Equal(rewards.Drops.SelectMany(x => x.Affixes),
                control.LastRewards[i]!.Drops.SelectMany(x => x.Affixes));
            Assert.Equal(run.GiftId(i, 2), control.GiftId(i, 2));
            Assert.Null(run.GiftId(i, 0));
        }
        Assert.Distinct(Enumerable.Range(0, seats).Select(i => run.GiftId(i, 1)));
        Assert.NotEqual(run.LastRewards[0]!.Drops.SelectMany(x => x.Affixes),
            run.LastRewards[1]!.Drops.SelectMany(x => x.Affixes));
        Assert.False(run.Play(new PartyDecision.Act(0, Command.Guard)));
        Assert.All(run.Heroes, h => Assert.Equal(3, h.Inventory.Bag.Count));
        Fight(run, Route.Shelter);
        Assert.Equal(3, run.Depth);
    }

    [Fact]
    public void GiftIsTiedToOneItemAndTheReceiverCannotGiveItBack()
    {
        var run = Start(3);
        Fight(run, Route.Treasury);
        var owner = run.Heroes[1];
        var recipient = run.Heroes[2];
        var item = owner.Inventory.Bag[2];
        int id = run.GiftId(1, 2)!.Value;
        Assert.False(run.Play(new PartyDecision.OfferGift(0, 2, id)));
        Assert.False(run.Play(new PartyDecision.OfferGift(1, 1, id)));
        Assert.True(run.Play(new PartyDecision.OfferGift(1, 2, id)));
        int number = run.Pending!.Number;
        Assert.False(run.Play(new PartyDecision.Confirm(0, number)));
        Assert.True(run.Play(new PartyDecision.Decline(2, number)));
        Assert.Same(item, run.Gift(1, id));

        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Trade(0, false))));
        Assert.Equal(id, run.GiftId(1, 1));
        int left = owner.Gold, right = recipient.Gold;
        Assert.True(run.Play(new PartyDecision.OfferGift(1, 2, id)));
        var accept = new PartyDecision.Confirm(2, run.Pending!.Number);
        Assert.True(run.Play(accept));
        Assert.False(run.Play(accept));
        Assert.Null(run.Gift(1, id));
        Assert.Null(run.GiftId(2, recipient.Inventory.Bag.Count - 1));
        Assert.False(run.Play(new PartyDecision.OfferGift(2, 1, id)));
        Assert.DoesNotContain(owner.Inventory.Bag, x => ReferenceEquals(item, x));
        Assert.Same(item, recipient.Inventory.Bag[^1]);
        Assert.Equal(left, owner.Gold);
        Assert.Equal(right, recipient.Gold);
        var replay = PartyHistory.Replay(run);
        Assert.Null(replay.Gift(1, id));
        Assert.Null(replay.GiftId(2, replay.Heroes[2].Inventory.Bag.Count - 1));
        Assert.Equal(item.Affixes.AsEnumerable(), replay.Heroes[2].Inventory.Bag[^1].Affixes);
        Assert.False(replay.Play(new PartyDecision.OfferGift(2, 1, id)));
    }

    [Fact]
    public void SaleEquipmentOrReforgingWithdrawsAnOfferPermanently()
    {
        foreach (var action in new[] { "sell", "equip", "forge" })
        {
            var run = Start();
            Fight(run, Route.Shelter);
            var inventory = run.Heroes[0].Inventory;
            int id = run.GiftId(0, 1)!.Value;
            var offer = new PartyDecision.OfferGift(0, 1, id);
            Assert.True(run.Play(offer));
            int number = run.Pending!.Number;
            var slot = inventory.PreferredSlot(inventory.Bag[1]);
            Decision change = action switch
            {
                "sell" => new Decision.Trade(1, false),
                "equip" => new Decision.Equip(1, slot),
                _ => new Decision.Forge(1, inventory.Bag[1].Affixes.IsEmpty ? null : 0)
            };
            Assert.True(run.Play(new PartyDecision.Personal(0, change)));
            if (action == "equip")
                Assert.True(run.Play(new PartyDecision.Personal(0, new Decision.Unequip(slot))));
            Assert.Null(run.Pending);
            Assert.False(run.Play(new PartyDecision.Confirm(1, number)));
            Assert.False(run.Play(offer));
            Assert.Null(run.Gift(0, id));
        }
    }

    [Fact]
    public void TwoChallengeAurasBlockEntryUntilAnOwnerChangesTheirBuild()
    {
        var run = Start();
        Fight(run, Route.Treasury);
        Fight(run, Route.Treasury);
        for (int i = 0; i < 2; i++)
            Assert.True(run.Play(new PartyDecision.Personal(i, new Decision.Attune(Aura.Challenge))));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        Assert.Null(run.Pending);
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Attune(Aura.None))));
        Fight(run, Route.Shelter);
    }

    [Fact]
    public void JournalReservesEveryVoteAndAFlaskPerActionForEveryEntrant()
    {
        var run = Start();
        int reserved = (1 + 2 * Initiative.MaxActions) * run.Heroes.Count;
        while (run.DecisionsLeft > reserved)
            Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        Assert.Equal(reserved, run.DecisionsLeft);
        Assert.Null(run.Battle);
        while (run.DecisionsLeft > 2)
            Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        Assert.False(run.Play(new PartyDecision.PassLead(0, 1)));
        Assert.True(run.Play(new PartyDecision.Decline(0, run.Pending!.Number)));
        Assert.Null(run.Pending);
        Assert.Equal(0, run.DecisionsLeft);
    }

    [Fact]
    public void TheFallenLeaderEarnsThisVictoryButOnlyExperienceForTheNextOne()
    {
        var run = Start();
        var fallen = run.Heroes[0];
        fallen.ChangeHealth(1 - fallen.Health, fallen.Stats().Life);
        Agree(run, new Decision.Enter(Route.Treasury));
        while (run.Alive(0) && run.Battle is { ActiveSeat: int seat })
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Guard)));
        Assert.False(run.Alive(0));
        Assert.Equal(1, run.Leader);
        Assert.False(run.Play(new PartyDecision.Act(0, Command.Guard)));
        Win(run);
        Assert.False(fallen.Alive);
        Assert.Equal(2, fallen.Level);
        Assert.Equal(3, fallen.Inventory.Bag.Count);
        Assert.NotNull(run.LastRewards[0]);
        Assert.False(run.Play(new PartyDecision.Personal(0, new Decision.Rest())));
        Assert.False(run.Play(new PartyDecision.Personal(0, new Decision.Learn(Talent.Vigor))));
        int gold = fallen.Gold, shards = fallen.Shards;
        Prepare(run, 1);
        int number = Propose(run, new Decision.Enter(Route.Shelter));
        Assert.Equal([1], run.Pending!.Waiting);
        Assert.False(run.Play(new PartyDecision.Confirm(0, number)));
        Assert.True(run.Play(new PartyDecision.Confirm(1, number)));
        Win(run);
        Assert.False(fallen.Alive);
        Assert.Null(run.LastRewards[0]);
        Assert.Equal(3, fallen.Level);
        Assert.Equal(3, fallen.Inventory.Bag.Count);
        Assert.Equal((gold, shards), (fallen.Gold, fallen.Shards));
    }

    [Fact]
    public void MatchingPathActivatesSignatureButAnyoneCanWearTheGiftForItsStats()
    {
        var run = Start(seed: 29);
        Through(run, Dungeon.BossInterval);
        Assert.True(run.Play(new PartyDecision.Personal(0, new Decision.Specialize(Ascendancy.Guardian))));
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Specialize(Ascendancy.Berserker))));
        var owner = run.Heroes[0];
        var recipient = run.Heroes[1];
        var item = Assert.Single(owner.Inventory.Bag, x => x.Unique == UniqueId.IronEcho);
        var preview = HeroStats.Calculate(owner, owner.Inventory.Preview(item, Slot.Weapon2));
        Assert.True(preview.Has(item.Unique));
        int index = owner.Inventory.Backpack.IndexOf(item);
        int id = run.GiftId(0, index)!.Value;
        Assert.True(run.Play(new PartyDecision.OfferGift(0, 1, id)));
        var fit = HeroStats.Calculate(recipient, recipient.Inventory.Preview(item, Slot.Weapon2));
        Assert.False(fit.Has(item.Unique));
        Assert.True(run.Play(new PartyDecision.Confirm(1, run.Pending!.Number)));
        int slot = recipient.Inventory.Bag.Count - 1;
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Equip(slot, Slot.Weapon2))));
        Assert.Equal(fit, recipient.Stats());
        Assert.False(recipient.Stats().Has(item.Unique));
        Assert.True(recipient.Stats().HasShield);
    }
}
