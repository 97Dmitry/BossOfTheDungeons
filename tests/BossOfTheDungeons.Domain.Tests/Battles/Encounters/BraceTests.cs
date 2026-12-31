using static BossOfTheDungeons.Domain.Heroes.CharacterClassEnum;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class BraceTests
{
    private static PartyCampaign Camp(int size, CharacterClassEnum kind = Shadow) =>
        PartyCampaign.Start(Enumerable.Repeat(new PartyMember("Лис", kind), size).ToArray(), 37);

    private static PartyDecision.Brace Enter(PartyCampaign run)
    {
        Assert.True(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        int number = run.Pending!.Number;
        for (int i = 0; i < run.Heroes.Count; i++)
            Assert.True(run.Play(new PartyDecision.Confirm(i, number)));
        int actor = run.Battle!.ActiveSeat!.Value;
        return new(actor, (actor + 1) % run.Heroes.Count);
    }

    private static void Accept(PartyCampaign run, PartyDecision.Brace offer)
    {
        Assert.True(run.Play(offer.Seat, offer));
        Assert.True(run.Play(offer.Partner, new PartyDecision.Confirm(offer.Partner, run.Pending!.Number)));
    }

    [Fact]
    public void ThePartnerAloneCanAcceptAndKeepsTheNextTurnInATie()
    {
        var run = PartyCampaign.Start([new("Лис", Shadow), new("Ива", Thief)], 37);
        var offer = Enter(run);
        var (seat, partner) = offer;
        var battle = run.Battle!;
        var actor = battle.Members[seat];
        var ally = battle.Members[partner];
        actor.Drank = actor.Guarded = ally.Drank = ally.Guarded = true;
        actor.BuffTurns = ally.BuffTurns = 2;
        int time = battle.Time, history = run.History.Count;
        int ready = actor.HeroReadiness, otherReady = ally.HeroReadiness;
        int mana = actor.Mana, otherMana = ally.Mana;
        int barrier = actor.Barrier, otherBarrier = ally.Barrier;
        var plan = new BracePlan(seat, partner, 1, battle.StatsFor(seat).Life * 15 / 100,
            battle.StatsFor(partner).Life * 15 / 100);
        Assert.Equal(plan, run.Preview(offer));
        Assert.True(run.Play(seat, offer));
        Assert.Equal([partner], run.Pending!.Waiting);
        int number = run.Pending.Number;
        var consent = new PartyDecision.Confirm(partner, number);
        Assert.False(run.Play(seat, consent));
        Assert.False(run.Play(new PartyDecision.Confirm(seat, number)));
        Assert.False(run.Play(new PartyDecision.Act(seat, Command.Guard)));
        Assert.False(run.ResolvedCombat);
        Assert.Equal(plan, run.Preview(offer));
        Assert.Equal((ready, mana, barrier), (actor.HeroReadiness, actor.Mana, actor.Barrier));
        Assert.Equal((otherReady, otherMana, otherBarrier), (ally.HeroReadiness, ally.Mana, ally.Barrier));

        Assert.True(run.Play(partner, consent));
        Assert.False(run.Play(partner, consent));
        Assert.Null(run.Pending);
        Assert.True(run.ResolvedCombat);
        Assert.Equal(history + 2, run.History.Count);
        Assert.Equal(time, battle.Time);
        Assert.Equal(partner, battle.ActiveSeat);
        Assert.Equal((1, ready - Initiative.Threshold, false, false, 1),
            (actor.HeroActions, actor.HeroReadiness, actor.Drank, actor.Guarded, actor.BuffTurns));
        Assert.Equal((0, otherReady, true, true, 2),
            (ally.HeroActions, ally.HeroReadiness, ally.Drank, ally.Guarded, ally.BuffTurns));
        Assert.Equal((mana - 1, barrier + plan.ActorBarrier), (actor.Mana, actor.Barrier));
        Assert.Equal((otherMana - 1, otherBarrier + plan.PartnerBarrier), (ally.Mana, ally.Barrier));
        Assert.Equal([
            new PartyEvent(time, seat, new(EventKind.Braced, partner, 1)),
            new PartyEvent(time, seat, new(EventKind.Barrier, Amount: plan.ActorBarrier) { Owner = seat }),
            new PartyEvent(time, partner, new(EventKind.Barrier, Amount: plan.PartnerBarrier) { Owner = seat })
        ], battle.Events);
        Assert.Equal(plan.PartnerBarrier, battle.ThreatBySeat(0)[seat]);
        Assert.Contains(EventKind.Braced, run.Witnessed);
    }

    [Fact]
    public void EveryClassCanSpendItsLastManaPointWithoutReceivingGuardBonuses()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Camp(2, kind);
            var offer = Enter(run);
            var battle = run.Battle!;
            var actor = battle.Members[offer.Seat];
            var ally = battle.Members[offer.Partner];
            actor.Mana = ally.Mana = 1;
            actor.SinceLastAction = [];
            Accept(run, offer);
            Assert.Equal((0, 0), (actor.Mana, ally.Mana));
            Assert.False(actor.Guarded);
            Assert.Equal(kind == Mage ? 1 : 0, actor.Charge);
            Assert.Equal(0, ally.Charge);
            Assert.DoesNotContain(battle.Events, e => e.Event.Kind is EventKind.Guard or EventKind.Reaction);
        }
    }

    [Fact]
    public void EitherOwnerCanCancelAndNoOtherSeatCanReplaceOrAnswerTheOffer()
    {
        var run = Camp(3);
        var offer = Enter(run);
        int third = (offer.Partner + 1) % 3;
        var battle = run.Battle!;
        var original = battle.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions, m.HeroReadiness)).ToArray();
        var events = battle.Events;
        foreach (int respondent in new[] { offer.Seat, offer.Partner })
        {
            Assert.True(run.Play(offer));
            int number = run.Pending!.Number;
            Assert.False(run.Play(offer));
            Assert.False(run.Play(offer with { Partner = third }));
            Assert.Null(run.Preview(offer with { Partner = third }));
            Assert.False(run.Play(new PartyDecision.Act(offer.Seat, Command.Guard)));
            Assert.False(run.Play(new PartyDecision.Confirm(third, number)));
            Assert.False(run.Play(new PartyDecision.Decline(third, number)));
            Assert.False(run.Play(new PartyDecision.Confirm(offer.Partner, number - 2)));
            Assert.True(run.Play(new PartyDecision.Decline(respondent, number)));
            Assert.False(run.Play(new PartyDecision.Confirm(offer.Partner, number)));
            Assert.Null(run.Pending);
            Assert.False(run.ResolvedCombat);
            Assert.Same(events, battle.Events);
            Assert.Equal(original, battle.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions, m.HeroReadiness)));
        }
        Assert.True(run.Play(new PartyDecision.Act(offer.Seat, Command.Guard)));
    }

    [Fact]
    public void BothMustBeAliveAbleToPayAndAbleToGainBarrier()
    {
        var run = Camp(2);
        void Reject(PartyDecision.Brace order)
        {
            int history = run.History.Count;
            Assert.Null(run.Preview(order));
            Assert.False(run.Play(order));
            Assert.Null(run.Pending);
            Assert.Equal(history, run.History.Count);
        }
        Reject(new(0, 1));
        var offer = Enter(run);
        var (seat, partner) = offer;
        var battle = run.Battle!;
        Reject(new(partner, seat));
        Reject(new(seat, seat));
        Reject(new(seat, -1));
        Reject(new(seat, 2));
        Assert.False(run.Play(new PartyDecision.Act(seat, new Command(ActionKind.Brace))));
        Assert.False(run.Play(new PartyDecision.Act(seat, new Command(ActionKind.Brace, Target: partner))));
        foreach (int i in new[] { seat, partner })
        {
            var member = battle.Members[i];
            int max = battle.StatsFor(i).Life;
            member.Mana = 0;
            Reject(offer);
            member.Mana = 1;
            member.Barrier = max / 2;
            Reject(offer);
            member.Barrier = 0;
            member.BarrierGained = max * Battle.BarrierPercentPerTurn / 100;
            Reject(offer);
            member.BarrierGained = 0;
        }
        battle.Members[partner].Life = 0;
        Reject(offer);
    }

    [Fact]
    public void PersonalAndTickCapsLimitEachGainAndAreSharedWithCover()
    {
        var run = Camp(2);
        var offer = Enter(run);
        var (seat, partner) = offer;
        var battle = run.Battle!;
        var actor = battle.Members[seat];
        var ally = battle.Members[partner];
        int max = battle.StatsFor(seat).Life / 2;
        int tick = battle.StatsFor(partner).Life * Battle.BarrierPercentPerTurn / 100;
        actor.Barrier = max - 1;
        ally.BarrierGained = tick - 2;
        run.Heroes[partner].Study(SkillId.Cover);
        Assert.True(run.Heroes[partner].SetSkill(0, SkillId.Cover));
        var cover = new PartyCommand(partner, Command.Attack(SkillId.Cover, seat));
        Assert.Equal(new BracePlan(seat, partner, 1, 1, 2), run.Preview(offer));
        Accept(run, offer);
        Assert.Equal((max, tick), (actor.Barrier, ally.BarrierGained));
        Assert.Equal([1, 2], battle.Events.Where(e => e.Event.Kind == EventKind.Barrier).Select(e => e.Event.Amount));
        Assert.Null(battle.Preview(cover));
        Assert.Null(battle.Brace(partner, seat));
    }

    [Fact]
    public void VowConsumesCapacityBeforeTheJointBarrierOnlyForTheActivePaladin()
    {
        var run = Camp(2, Paladin);
        var offer = Enter(run);
        var battle = run.Battle!;
        var actor = battle.Members[offer.Seat];
        var ally = battle.Members[offer.Partner];
        actor.BuffTurns = ally.BuffTurns = 2;
        int life = battle.StatsFor(offer.Seat).Life;
        int vow = life * 12 / 100, cap = life * Battle.BarrierPercentPerTurn / 100;
        actor.BarrierGained = cap - vow;
        Assert.Null(run.Preview(offer));
        actor.BarrierGained = 0;
        var plan = run.Preview(offer)!;
        Assert.Equal((cap - vow, life * 15 / 100), (plan.ActorBarrier, plan.PartnerBarrier));
        Accept(run, offer);
        Assert.Equal([vow, plan.ActorBarrier, plan.PartnerBarrier],
            battle.Events.Where(e => e.Event.Kind == EventKind.Barrier).Select(e => e.Event.Amount));
        Assert.Equal((1, 2), (actor.BuffTurns, ally.BuffTurns));
    }

    [Fact]
    public void ARescueAndAJointBarrierCannotBePendingTogether()
    {
        var run = Camp(4);
        var offer = Enter(run);
        int fallen = (offer.Partner + 1) % 4;
        run.Battle!.Members[fallen].Life = 0;
        run.Heroes[offer.Seat].AddRescue(Rescue.Spark, 1);
        var revive = new PartyDecision.Revive(offer.Seat, fallen, Rescue.Spark);
        Assert.Null(run.Preview(offer with { Partner = fallen }));
        Assert.True(run.Play(revive));
        Assert.Null(run.Preview(offer));
        Assert.False(run.Play(offer));
        Assert.True(run.Play(new PartyDecision.Decline(revive.Seat, run.Pending!.Number)));
        Assert.True(run.Play(offer));
        Assert.Null(run.Preview(revive));
        Assert.False(run.Play(revive));
        Assert.True(run.Play(new PartyDecision.Decline(offer.Seat, run.Pending!.Number)));
        Assert.True(run.Play(revive));
        int number = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(offer.Seat, number)));
        Assert.True(run.Play(new PartyDecision.Confirm(fallen, number)));
        int next = run.Battle.ActiveSeat!.Value;
        Accept(run, new(next, fallen));
        Assert.Equal(0, run.Battle.Members[fallen].HeroActions);
        Assert.True(run.Battle.Members[fallen].Barrier > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLastTwoSpareEntriesCoverExactlyOneOfferAndReply(bool agree)
    {
        var run = Camp(2);
        int reserve = 2 * Initiative.MaxActions * run.Heroes.Count;
        int entrance = 1 + run.Heroes.Count;
        while (run.DecisionsLeft > reserve + entrance + 2)
            Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        var offer = Enter(run);
        var before = run.Preview(offer);
        Assert.NotNull(before);
        Assert.True(run.Play(offer));
        Assert.Equal(before, run.Preview(offer));
        int number = run.Pending!.Number;
        if (agree)
        {
            Assert.True(run.Play(new PartyDecision.Confirm(offer.Partner, number)));
            Assert.Equal(1, run.Battle!.Members[offer.Seat].HeroActions);
        }
        else
        {
            Assert.True(run.Play(new PartyDecision.Decline(offer.Partner, number)));
            Assert.Null(run.Preview(offer));
            Assert.False(run.Play(offer));
        }
        Assert.Equal(reserve, run.DecisionsLeft);
        Assert.True(run.Play(new PartyDecision.Act(run.Battle!.ActiveSeat!.Value, Command.Guard)));
    }
}
