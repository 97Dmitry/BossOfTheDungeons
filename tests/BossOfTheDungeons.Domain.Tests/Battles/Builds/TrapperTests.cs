using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TrapperTests
{
    private static Character Trapper()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Ranger);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Trapper, 16));
        Assert.True(hero.Train(Discipline.VenomTrail));
        Assert.True(hero.Train(Discipline.Antidote));
        return hero;
    }

    [Fact]
    public void BleedCreatesPoisonOnTheNextHitAndOnlyThenCanSnareShock()
    {
        var hero = Trapper();
        Assert.True(hero.Train(Discipline.Snare));
        Assert.True(hero.Train(Discipline.Toxic));
        foreach (var point in new[] { Talent.Barb, Talent.SaltWound, Talent.RedFangs }) Assert.True(hero.Learn(point));
        var hit = Command.Attack(SkillId.Basic);
        var first = Play(hero, Fight(hero, Foe(life: 5000)), hit).Next;
        Assert.Equal(Status.Bleed, Assert.Single(first.Enemies[0].Effects.Active).Kind);
        var second = Play(hero, first, hit).Next;
        Assert.True(second.Enemies[0].Effects.Has(Status.Poison));
        Assert.False(second.Enemies[0].Effects.Has(Status.Shock));
        var third = Play(hero, second, hit).Next;
        Assert.True(third.Enemies[0].Effects.Has(Status.Shock));
        Assert.Equal(2, third.Enemies[0].Effects.Active.Count(x => x.Kind == Status.Poison));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADirectKillExtendsOneCopyForTheFirstSurvivorEvenWithOutbreak(bool outbreak)
    {
        var hero = Trapper();
        if (outbreak)
            foreach (var point in new[] { Talent.Blight, Talent.Venom, Talent.Duration, Talent.Outbreak })
                Assert.True(hero.Learn(point));
        var doomed = Foe(life: 1);
        doomed.Effects.Apply(Status.Poison, 2, 2);
        doomed.Effects.Apply(Status.Poison, 3, 5);
        doomed.Effects.Apply(Status.Poison, 4, 7);
        var state = Fight(hero, Foe(), doomed, Foe());
        state.Slows.Apply(20, Initiative.Tick);
        var turn = Play(hero, state, Command.Attack(SkillId.Basic, 1));
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Kind == EventKind.Death).Subject);
        var first = turn.Next.Enemies[0];
        Assert.Equal(491, first.Health);
        Assert.Equal([2, 4, 6], first.Effects.Active.Select(e => e.Turns));
        var other = turn.Next.Enemies[2];
        Assert.Equal(outbreak ? 491 : 500, other.Health);
        if (outbreak) Assert.Equal([1, 4, 6], other.Effects.Active.Select(e => e.Turns));
        else Assert.Empty(other.Effects.Active);
        Assert.Empty(state.Enemies[0].Effects.Active);
        Assert.Equal(turn.Events, Play(hero, state, Command.Attack(SkillId.Basic, 1)).Events);
    }

    [Fact]
    public void ADeathDuringTheTickSpreadsOnlyUnspentTurnsAndNeverTicksTheRecipientTwice()
    {
        var hero = Trapper();
        var doomed = Foe(life: 1);
        doomed.Effects.Apply(Status.Poison, 9, 1);
        doomed.Effects.Apply(Status.Poison, 7, 3);
        var state = Fight(hero, doomed, Foe());
        state.Slows.Apply(20, Initiative.Tick);
        var turn = Play(hero, state, Command.Guard);
        Assert.Equal(500, turn.Next.Enemies[1].Health);
        Assert.Equal(new Effect(Status.Poison, 7, 3) { NextAt = 2 * Initiative.Tick }, Assert.Single(turn.Next.Enemies[1].Effects.Active));
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Antidote);
    }

    [Fact]
    public void HarvestCannotSpendAndTransferTheSameDoses()
    {
        var hero = Trapper();
        hero.Study(SkillId.Harvest);
        Assert.True(hero.SetSkill(2, SkillId.Harvest));
        var doomed = Foe();
        doomed.Effects.Apply(Status.Poison, 200, 3);
        var turn = Play(hero, Fight(hero, doomed, Foe()), Command.Attack(SkillId.Harvest));
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Harvest);
        Assert.Single(turn.Events, e => e.Kind == EventKind.Death);
        Assert.Empty(turn.Next.Enemies[1].Effects.Active);
    }

    [Fact]
    public void AntidoteTakesTheTwoWeakestDosesAfterTheReactionAndBeforeTheHit()
    {
        var hero = Trapper();
        Assert.True(hero.Link(Support.OnGuard, hero.Profile.Second));
        var foe = Foe(life: 5000, strength: 420);
        foe.Effects.Apply(Status.Poison, 8, 1);
        foe.Effects.Apply(Status.Poison, 4, 5);
        foe.Effects.Apply(Status.Poison, 3, 3);
        foe.Effects.Apply(Status.Burn, 1, 2);
        var start = Fight(hero, foe);
        var preview = Preview(hero, start, Command.Guard);
        Assert.DoesNotContain(preview.Events, e => e.Kind == EventKind.Antidote);
        var result = Face(hero, start, Command.Guard, Move.Strike);
        var events = result.Events.ToList();
        int consumed = events.FindIndex(e => e.Kind == EventKind.Antidote);
        int reaction = events.FindIndex(e => e.Kind == EventKind.Reaction);
        Assert.InRange(reaction, 0, consumed - 1);
        Assert.Equal(new BattleEvent(EventKind.Antidote, 0, 2), events[consumed]);
        Assert.Equal(EventKind.Barrier, events[consumed + 1].Kind);
        Assert.Equal(hero.Stats().Life * 16 / 100, events[consumed + 1].Amount);
        Assert.Equal(EventKind.EnemyStrike, events[consumed + 2].Kind);
        Assert.Equal(new Effect(Status.Poison, 4, 5),
            Assert.Single(result.Next.Enemies[0].Effects.Active, e => e.Kind == Status.Poison));
        Assert.Equal(3, start.Enemies[0].Effects.Active.Count(e => e.Kind == Status.Poison));
    }

    [Theory]
    [InlineData(true, 24, 0)]
    [InlineData(false, 24, 1)]
    [InlineData(true, 1000, 1)]
    [InlineData(false, 420, 2)]
    public void OnlyTheDosesNeededToStopTheStrikeOrFillTheBarrierAreSpent(bool nearlyFull, int strength, int doses)
    {
        var hero = Trapper();
        var foe = Foe(strength: strength);
        foe.Effects.Apply(Status.Poison, 6, 3);
        foe.Effects.Apply(Status.Poison, 2, 4);
        var start = Fight(hero, foe);
        if (nearlyFull) start.Barrier = hero.Stats().Life / 2 - 1;
        var turn = Face(hero, start, Command.Guard, Move.Strike);
        Assert.Equal(doses, turn.Events.Where(e => e.Kind == EventKind.Antidote).Sum(e => e.Amount));
        Assert.Equal(2 - doses, turn.Next.Enemies[0].Effects.Active.Count);
        if (doses == 1) Assert.Equal(6, Assert.Single(turn.Next.Enemies[0].Effects.Active).Power);
        if (doses > 0 && nearlyFull) Assert.Equal(1, Assert.Single(turn.Events, e => e.Kind == EventKind.Barrier).Amount);
    }

    [Fact]
    public void ReachingEitherBarrierLimitLeavesBothDosesOnTheEnemy()
    {
        var hero = Trapper();
        var foe = Foe(strength: 1000);
        foe.Effects.Apply(Status.Poison, 6, 3);
        foe.Effects.Apply(Status.Poison, 2, 4);
        var full = Fight(hero, foe) with { Barrier = hero.Stats().Life / 2 };
        var capped = Fight(hero, foe) with { BarrierGained = hero.Stats().Life * Battle.BarrierPercentPerTurn / 100 };
        foreach (var opening in new[] { full, capped })
        {
            var result = Face(hero, opening, Command.Guard, Move.Strike);
            Assert.True(result.Next.Life < opening.Life);
            Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.Antidote);
            Assert.Equal(foe.Effects.Active, result.Next.Enemies[0].Effects.Active);
        }
    }

    [Fact]
    public void ABlockedStrikeAnEnemyBlockAndASecondOpponentLeaveTheDosesAlone()
    {
        var hero = Trapper();
        var foe = Foe(strength: 24);
        foe.Effects.Apply(Status.Poison, 6, 3);
        var start = Fight(hero, foe);
        start.Barrier = 10;
        var covered = Face(hero, start, Command.Guard, Move.Strike);
        start.Barrier = 0;
        var blocked = Face(hero, start, Command.Guard, Move.Block);
        var group = Face(hero, Fight(hero, foe, Foe()), Command.Guard, Move.Strike, Move.Strike);
        foreach (var turn in new[] { covered, blocked, group })
        {
            Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Antidote);
            Assert.True(turn.Next.Enemies[0].Effects.Has(Status.Poison));
        }
    }

    [Fact]
    public void ASecondStrikeDuringTheSameGuardCannotTakeMorePoison()
    {
        var hero = Trapper();
        var foe = Foe(strength: 420);
        foe.Readiness = 2 * Initiative.Threshold;
        for (int i = 0; i < 4; i++) foe.Effects.Apply(Status.Poison, 2, 3);
        var result = Face(hero, Fight(hero, foe), Command.Guard, Move.Strike);
        Assert.Equal(2, result.Events.Count(e => e.Kind == EventKind.EnemyStrike));
        Assert.Equal(2, Assert.Single(result.Events, e => e.Kind == EventKind.Antidote).Amount);
        Assert.Equal(2, result.Next.Enemies[0].Effects.Active.Count);
    }
}
