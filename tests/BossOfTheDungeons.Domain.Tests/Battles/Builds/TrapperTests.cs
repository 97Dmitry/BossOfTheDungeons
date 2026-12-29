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
    public void GuardConsumesTheTwoLowestRemainingTotalsBeforeTheReaction()
    {
        var hero = Trapper();
        Assert.True(hero.Link(Support.OnGuard, hero.Profile.Second));
        var foe = Foe(life: 5000);
        foe.Effects.Apply(Status.Poison, 8, 1);
        foe.Effects.Apply(Status.Poison, 4, 5);
        foe.Effects.Apply(Status.Poison, 3, 3);
        foe.Effects.Apply(Status.Burn, 1, 2);
        var start = Fight(hero, foe);
        var result = Play(hero, start, Command.Guard);
        var events = result.Events.ToList();
        int consumed = events.FindIndex(e => e.Kind == EventKind.Antidote);
        Assert.Equal(new BattleEvent(EventKind.Antidote, 0, 2), events[consumed]);
        Assert.Equal(hero.Stats().Life * 16 / 100, events[consumed + 1].Amount);
        Assert.Equal(EventKind.Barrier, events[consumed + 1].Kind);
        Assert.True(events.FindIndex(e => e.Kind == EventKind.Reaction) > consumed + 1);
        Assert.Equal(new Effect(Status.Poison, 4, 5),
            Assert.Single(result.Next.Enemies[0].Effects.Active, e => e.Kind == Status.Poison));
        Assert.True(result.Next.Enemies[0].Effects.Has(Status.Burn));
        Assert.Equal(3, start.Enemies[0].Effects.Active.Count(e => e.Kind == Status.Poison));
        start.Barrier = hero.Stats().Life / 2 - 1;
        Assert.Equal(1, Assert.Single(Play(hero, start, Command.Guard).Events, e => e.Kind == EventKind.Barrier).Amount);
    }
}
