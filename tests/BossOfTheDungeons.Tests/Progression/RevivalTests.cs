using BossOfTheDungeons.Tests.Persistence;
using static BossOfTheDungeons.Domain.Heroes.CharacterClassEnum;
using static BossOfTheDungeons.Tests.Progression.PartyCampaignTests;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class RevivalTests
{
    private static void PlayUntilOpportunity(PartyCampaign run)
    {
        while (run.Battle is { } battle)
        {
            int seat = battle.ActiveSeat!.Value;
            if (run.Preview(new PartyDecision.Revive(seat, 2, Rescue.Spark)) != null) return;
            var member = battle.Members[seat];
            int target = member.Provoker ?? Enumerable.Range(0, battle.Enemies.Count)
                .Where(i => battle.Enemies[i].Alive).MinBy(i => battle.Enemies[i].Health);
            var order = Command.Attack(run.Heroes[seat].Skills[0], target);
            if (battle.Blocked(new(seat, order)) != null) order = Command.Attack(SkillId.Basic, target);
            if (seat != 2 && member.Life * 2 < battle.StatsFor(seat).Life && battle.Blocked(new(seat, Command.Flask)) == null)
                order = Command.Flask;
            Assert.True(run.Play(seat, new PartyDecision.Act(seat, order)));
        }
    }

    // A spark bought on floor five (seed 7), or a seal dropped by the Keeper
    // (seed 142). The mage goes without a flask in both recorded campaigns.
    internal static PartyCampaign Opportunity(Rescue item)
    {
        var run = PartyCampaign.Start([new("Ива", Warrior), new("Иней", Warrior), new("Огонь", Mage)],
            item == Rescue.Spark ? 7 : 142);
        for (int depth = 1; depth <= Rescues.UnlockFloor; depth++)
        {
            Assert.Equal(depth, run.Depth);
            for (int i = 0; i < 2; i++)
            {
                if (!run.Alive(i)) continue;
                while (run.Heroes[i].Inventory.Bag.Count > 0)
                    Assert.True(run.Play(i, new PartyDecision.Personal(i, new Decision.Trade(0, false))));
                if (depth < Rescues.UnlockFloor) Assert.Null(run.Shops[i].RescueOffer);
            }
            if (depth == Rescues.UnlockFloor) break;
            Agree(run, new Decision.Enter(depth == Dungeon.BossInterval ? Route.Boss : Route.Treasury));
            PlayUntilOpportunity(run);
        }
        run = PartyHistory.Reload(run);
        if (item == Rescue.Spark)
        {
            Assert.Equal(item, run.Shops[0].RescueOffer);
            int gold = run.Heroes[0].Gold;
            var purchase = new PartyDecision.Personal(0, new Decision.BuyRescue(item));
            Assert.True(run.Play(purchase));
            Assert.False(run.Play(purchase));
            Assert.Equal(gold - Rescues.Price(item), run.Heroes[0].Gold);
            run = PartyHistory.Reload(run);
            Assert.Null(run.Shops[0].RescueOffer);
            Agree(run, new Decision.Enter(Route.Treasury));
            PlayUntilOpportunity(run);
            Assert.Equal(0, run.Battle!.ActiveSeat);
        }
        else Assert.Equal(Rescue.Seal, Assert.Single(run.LastRewards[0]!.RescueItems));
        Assert.Equal(1, run.Heroes[0].Count(item));
        Assert.False(run.Alive(2));
        return run;
    }

    private static void Accept(PartyCampaign run, PartyDecision.Revive request)
    {
        Assert.True(run.Play(request.Seat, request));
        int number = run.Pending!.Number;
        Assert.True(run.Play(request.To, new PartyDecision.Confirm(request.To, number)));
        Assert.False(run.Play(request.To, new PartyDecision.Confirm(request.To, number)));
        var payment = new PartyDecision.Confirm(request.Seat, number);
        Assert.True(run.Play(payment.Seat, payment));
        Assert.False(run.Play(payment.Seat, payment));
        Assert.Null(run.Pending);
    }

    [Theory]
    [InlineData(Rescue.Spark)]
    [InlineData(Rescue.Seal)]
    public void BothOwnersCanRefuseAndReplayCannotDuplicateTheCostOrThePenalty(Rescue item)
    {
        var run = Opportunity(item);
        var request = new PartyDecision.Revive(0, 2, item);
        var offer = run.Preview(request)!;
        Assert.Equal(item == Rescue.Seal ? 1 : 0, offer.Resurrections);
        Assert.Equal(offer.After.Life / (item == Rescue.Seal ? 2 : 4), offer.Life);
        Assert.False(run.Play(request with { To = 0 }));
        Assert.False(run.Play(1, request));
        Assert.False(run.Play(request with { To = -1 }));
        Assert.False(run.Play(request with { To = run.Heroes.Count }));
        Assert.False(run.Play(request with { Item = (Rescue)42 }));
        Assert.False(run.Play(new PartyDecision.Personal(2, new Decision.Rest())));
        Assert.False(run.Play(new PartyDecision.Act(0, new Command(ActionKind.Revive, Target: 2))));
        int? time = run.Battle?.Time;
        foreach (int respondent in new[] { 0, 2 })
        {
            Assert.True(run.Play(request));
            int number = run.Pending!.Number;
            Assert.Equal([0, 2], run.Pending.Required);
            Assert.False(run.Play(request));
            Assert.False(run.Play(new PartyDecision.Act(0, Command.Guard)));
            Assert.False(run.Play(new PartyDecision.Confirm(1, number)));
            Assert.True(run.Play(new PartyDecision.Confirm(0, number)));
            Assert.False(run.ResolvedCombat);
            var restored = PartyHistory.Replay(run);
            Assert.Equal([0], restored.Pending!.Confirmed);
            Assert.True(restored.Play(new PartyDecision.Decline(respondent, number)));
            Assert.Null(restored.Pending);
            Assert.False(restored.Play(new PartyDecision.Confirm(2, number)));
            Assert.Equal(1, restored.Heroes[0].Count(item));
            Assert.True(run.Play(new PartyDecision.Decline(respondent, number)));
            Assert.Equal(1, run.Heroes[0].Count(item));
            Assert.False(run.Alive(2));
            Assert.Equal(time, run.Battle?.Time);
        }

        Accept(run, request);
        Assert.Equal(item == Rescue.Spark, run.ResolvedCombat);
        Assert.Equal(0, run.Heroes[0].Count(item));
        Assert.Equal(0, run.Heroes[2].Count(item));
        Assert.Equal(offer.Resurrections, run.Heroes[2].Resurrections);
        if (item == Rescue.Seal)
        {
            Assert.Equal(offer.After, run.Heroes[2].Stats());
            Assert.Equal(offer.Life, run.Heroes[2].Health);
        }
        else
        {
            var revived = Assert.Single((run.Battle ?? run.LastBattle)!.Events, e => e.Event.Kind == EventKind.Revived);
            Assert.Equal((0, 2, offer.Life), (revived.Event.Owner, revived.Seat, revived.Event.Amount));
        }
        var copy = PartyHistory.Replay(run);
        Assert.Equal(run.ResolvedCombat, copy.ResolvedCombat);
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.Leader, copy.Leader);
        Assert.Equal(run.State, copy.State);
        Assert.Equal(0, copy.Heroes[0].Count(item));
        Assert.Equal(offer.Resurrections, copy.Heroes[2].Resurrections);
        Assert.Equal(run.Heroes[2].Stats(), copy.Heroes[2].Stats());
        Assert.Equal(run.Heroes[2].Health, copy.Heroes[2].Health);
        Assert.Equal(run.Battle?.Time, copy.Battle?.Time);
        Assert.Equal(run.Battle?.Members[2].Life, copy.Battle?.Members[2].Life);
        Assert.Equal(run.Battle?.Members[2].Raised, copy.Battle?.Members[2].Raised);
        Assert.False(copy.Play(request));
    }

    [Fact]
    public void FrozenTieDoesNotGiveTheRaisedHeroAnImmediateActionOrResetTheirAllowances()
    {
        var run = PartyCampaign.Start(Enumerable.Repeat(new PartyMember("Лис", Shadow), 4).ToArray(), 25);
        Agree(run, new Decision.Enter(Route.Shelter));
        var battle = run.Battle!;
        int actor = battle.ActiveSeat!.Value;
        int target = (actor + 1) % 4;
        var fallen = battle.Members[target];
        Assert.True(fallen.HeroReadiness >= Initiative.Threshold);
        fallen.Life = 0;
        fallen.Barrier = 7;
        fallen.Healed = 4;
        fallen.BarrierGained = 2;
        fallen.Drank = fallen.Guarded = true;
        fallen.Charge = fallen.BuffTurns = fallen.Flasks = fallen.Mana = 1;
        fallen.Wounds.Apply(Status.Poison, 100, 3);
        fallen.Slows.Apply(20, 2000);
        foreach (var member in battle.Members) member.InterruptSpent = true;
        var request = new PartyDecision.Revive(actor, target, Rescue.Spark);
        run.Heroes[actor].AddRescue(Rescue.Spark, 2);
        int now = battle.Time;
        Accept(run, request);
        Assert.Equal(now, battle.Time);
        Assert.NotEqual(target, battle.ActiveSeat);
        Assert.True(fallen.Raised);
        Assert.Equal(battle.StatsFor(target).Life / 4, fallen.Life);
        Assert.Equal((0, 0, 0), (fallen.HeroReadiness, fallen.Barrier, fallen.BuffTurns));
        Assert.Empty(fallen.Wounds.Active);
        Assert.Empty(fallen.Slows.Active);
        Assert.False(fallen.Guarded);
        Assert.True(fallen.Drank);
        Assert.True(fallen.InterruptSpent);
        Assert.Equal((1, 1, 1, 4, 2), (fallen.Mana, fallen.Flasks, fallen.Charge, fallen.Healed, fallen.BarrierGained));
        Assert.Equal(1, battle.Members[actor].HeroActions);
        Assert.Null(battle.Members[actor].LastAttack);
        Assert.All(battle.Events, e => Assert.NotEqual(EventKind.Reaction, e.Event.Kind));
        Assert.True(run.Play(new PartyDecision.Act(battle.ActiveSeat!.Value, Command.Guard)));
        Assert.NotEqual(target, battle.ActiveSeat);
        Assert.True(run.Play(new PartyDecision.Act(battle.ActiveSeat!.Value, Command.Guard)));
        Assert.True(battle.Time > now);
        Assert.Equal(0, fallen.HeroActions);
        fallen.Life = 0;
        int next = battle.ActiveSeat!.Value;
        run.Heroes[next].AddRescue(Rescue.Spark, 1);
        Assert.False(run.Play(request with { Seat = next }));
    }

    [Fact]
    public void AtlasRescueItemsBelongToTheirFinderOnlyAfterExtraction()
    {
        var run = AtlasStart();
        int seals = run.Heroes[1].Count(Rescue.Seal);
        Agree(run, new Decision.Venture(District.Observatory, false, new AtlasRoute(Direct: true)));
        Win(run);
        var boss = new Decision.Venture(District.Observatory, false);
        var safe = run.Scout(1, boss)!.Visit!.Prize.RescueItems;
        Assert.Equal(Rescue.Seal, Assert.Single(safe));
        Assert.Equal(safe.AsEnumerable(), run.Scout(1, boss with { Peril = true })!.Visit!.Prize.RescueItems);
        Assert.Empty(run.Scout(0, boss)!.Visit!.Prize.RescueItems);
        Agree(run, boss);
        Assert.Equal(seals, run.Heroes[1].Count(Rescue.Seal));
        Assert.Empty(run.Cargo[1].RescueItems);
        Win(run);
        Assert.Equal(Rescue.Seal, Assert.Single(run.LastReturns[1]!.Cargo.RescueItems));
        Assert.Empty(run.Cargo[1].RescueItems);
        Assert.Equal(seals + 1, run.Heroes[1].Count(Rescue.Seal));
        Assert.Equal(seals + 1, PartyHistory.Reload(run).Heroes[1].Count(Rescue.Seal));
    }

    [Fact]
    public void AReturnAfterUsingASparkRestoresTheItemAndTheDeceasedLeaderEvenAfterReplay()
    {
        var template = AtlasStart();
        var run = PartyCampaign.Start(template.Roster, template.Seed);
        foreach (var decision in template.History)
        {
            // The extra purchase shifts the journal numbers for later proposals.
            Assert.True(run.Play(decision is PartyDecision.Confirm reply
                ? reply with { Proposal = run.Pending!.Number } : decision));
            if (run.Depth == 13 && run.Shops[1].RescueOffer == Rescue.Spark)
                Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.BuyRescue(Rescue.Spark))));
        }
        var rescuer = run.Heroes[1];
        int stock = rescuer.Count(Rescue.Spark);
        Assert.True(stock > 0);
        Assert.True(run.Play(new PartyDecision.Personal(0, new Decision.BuyPrayer(Prayer.Return))));
        foreach (var slot in run.Heroes[0].Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new PartyDecision.Personal(0, new Decision.Unequip(slot))));
        var before = run.Heroes.Select(h => (h.LifeFraction, h.Gold, h.Flasks)).ToArray();
        var enter = new Decision.Venture(District.Gardens, true) { Prayer = Prayer.Return };
        Assert.True(run.Play(new PartyDecision.Propose(0, enter, 0)));
        int number = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, number)));
        Assert.True(run.Play(new PartyDecision.Confirm(1, number)));
        var spark = new PartyDecision.Revive(1, 0, Rescue.Spark);
        bool raised = false;
        while (run.Battle is { ActiveSeat: int seat } battle)
        {
            if (run.Preview(spark) != null)
            {
                Assert.False(raised);
                Assert.Equal(1, run.Leader);
                Accept(run, spark);
                Assert.Equal(stock - 1, rescuer.Count(Rescue.Spark));
                raised = true;
                continue;
            }
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
        }
        Assert.True(raised);
        Assert.True(run.LastReturned);
        foreach (var result in new[] { run, PartyHistory.Reload(run) })
        {
            Assert.Equal(0, result.Leader);
            Assert.Equal(before, result.Heroes.Select(h => (h.LifeFraction, h.Gold, h.Flasks)));
            Assert.Equal(0, result.Heroes[0].Count(Prayer.Return));
            Assert.Equal(stock, result.Heroes[1].Count(Rescue.Spark));
            Assert.Equal(1, result.Returns);
            Assert.Empty(result.Atlas!.Visits);
        }
    }

    [Fact]
    public void SealAtACrossroadsReinstatesVotingAndAllowsRemovalOfAConflictingAura()
    {
        var run = AtlasStart();
        Agree(run, new Decision.Venture(District.Gardens, false));
        Win(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        var owner = run.Heroes[0];
        var fallen = run.Heroes[1];
        fallen.EndFight(0, 0, 0);
        owner.AddRescue(Rescue.Seal, 1);
        owner.AddRescue(Rescue.Spark, 1);
        Assert.True(owner.Attune(Aura.Challenge));
        Assert.True(fallen.Attune(Aura.Challenge));
        Assert.False(run.Play(new PartyDecision.Revive(0, 1, Rescue.Spark)));
        Assert.False(run.Play(new PartyDecision.Personal(0, new Decision.BuyRescue(Rescue.Seal))));
        Accept(run, new PartyDecision.Revive(0, 1, Rescue.Seal));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Venture(District.Gardens, false))));
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Attune(Aura.None))));
        Assert.True(run.Play(new PartyDecision.Propose(0, new Decision.Extract())));
        Assert.Equal([0, 1], run.Pending!.Required);
    }
}
