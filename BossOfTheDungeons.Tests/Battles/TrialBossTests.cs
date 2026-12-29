using static BossOfTheDungeons.Dungeons.District;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TrialBossTests
{
    private readonly Character _hero = Character.Create("Дозор", CharacterClassEnum.Warrior);

    internal static Dungeon Room(District district, params District[] won)
    {
        var visit = new Crossing(district, 3, won.Length + 1, true, won.Length, new Rewards(0, 0, 0, 0, []))
        {
            Trial = true,
            TrialOrder = [.. won]
        };
        var boss = Arena.Foe(Atlas.Ruler(district), life: 2000, strength: 10);
        return new Dungeon(40, Route.Boss, [], [boss]) { Visit = visit };
    }

    private Battle Trial(District district, params District[] won)
    {
        var battle = Battle.Begin(_hero, Room(district, won));
        battle.HeroReadiness = Initiative.Threshold;
        return battle;
    }

    // Isolate one legal choice in a ready group, without waiting for another action.
    private Forecast Respond(Battle battle, Move move)
    {
        var copy = battle.Copy();
        copy.Pending = [0, -1];
        copy.Enemies[0].Readiness = Initiative.Threshold;
        var resolver = new TurnResolver(_hero, _hero.Stats(), copy, new Dice(0));
        return resolver.Advance(new RunRandom(37), (state, index, _) =>
        {
            var action = new EnemyAction(move);
            Assert.Contains(action, EnemyAction.Legal(_hero, state, index));
            return action;
        });
    }

    [Fact]
    public void CastHalvesOddBarrierBeforeDamageAndOnlyInTheTrial()
    {
        var state = Trial(Foundry);
        state.Barrier = 51;
        var ordinary = state with { Room = state.Room with { Visit = state.Room.Visit! with { Trial = false } } };
        var original = Respond(ordinary, Move.Cast);
        var turn = Respond(state, Move.Cast);
        int hit = Assert.Single(original.Events, e => e.Kind == EventKind.EnemyStrike).Amount;
        Assert.Equal(51 - hit, original.Next.Barrier);
        Assert.Equal(26 - hit, turn.Next.Barrier);
        Assert.Equal(51, state.Barrier);
        Assert.Equal(new BattleEvent(EventKind.TrialBarrier, 0, 25), turn.Events[1]);
        Assert.Equal(EventKind.EnemyStrike, turn.Events[2].Kind);
        Assert.DoesNotContain(original.Events, IsAddition);
    }

    private static bool IsAddition(BattleEvent e) =>
        e.Kind is EventKind.TrialBarrier or EventKind.TrialFlask or EventKind.TrialPower;

    [Theory]
    [InlineData(0, true, 0)]
    [InlineData(1, true, 0)]
    [InlineData(3, true, 2)]
    [InlineData(1, false, 1)]
    public void BloomCanOnlyTakeOneAvailableChargeWhenPoisoned(int charges, bool poisoned, int left)
    {
        var state = Trial(Gardens);
        state.Flasks = charges;
        if (poisoned) state.Wounds.Apply(Status.Poison, 1, 2);
        var turn = Respond(state, Move.Bloom);
        Assert.Equal(left, turn.Next.Flasks);
        Assert.Equal(charges - left, turn.Events.Count(IsAddition));
        if (charges > left)
        {
            Assert.Equal(new BattleEvent(EventKind.TrialFlask, 0, 1), turn.Events[1]);
            Assert.Equal(EventKind.EnemyStrike, turn.Events[2].Kind);
        }
        Assert.Equal(charges, state.Flasks);
    }

    [Fact]
    public void CleansingPoisonWithAFlaskDoesNotForfeitASecondCharge()
    {
        var state = Trial(Gardens);
        state.Wounds.Apply(Status.Poison, 1, 2);
        var clean = new Combat(_hero, state, 37).Commit(Command.Flask)!.Next;
        var turn = Respond(clean, Move.Bloom);
        Assert.Equal(state.Flasks - 1, turn.Next.Flasks);
        Assert.DoesNotContain(turn.Events, IsAddition);
    }

    [Theory]
    [InlineData(2, 1.25)]
    [InlineData(3, 1)]
    public void EclipseTestsManaBeforeItsOwnDrain(int mana, double factor)
    {
        var state = Trial(Observatory);
        state.Mana = mana;
        var turn = Respond(state, Move.Eclipse);
        var intent = Intent.Read(state.Enemies[0], state.Wounds, Move.Eclipse, factor);
        int expected = intent.Damage(_hero.Stats().Defense, state.Wounds);
        Assert.Equal(expected, Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyStrike).Amount);
        Assert.Equal(mana < 3, turn.Events.Any(e => e.Kind == EventKind.TrialPower));
        Assert.Equal(mana, Assert.Single(turn.Events, e => e.Kind == EventKind.DrainMana).Amount);
        Assert.Equal(0, turn.Next.Mana);
    }

    [Fact]
    public void AutomaticHarvestCanPutTheHeroBelowTheManaThresholdBeforeEclipse()
    {
        var hero = Character.Create("Дозор", CharacterClassEnum.Shadow);
        hero.GainExperience(2000);
        Assert.True(hero.Specialize(Ascendancy.Assassin, Dungeon.BossInterval));
        Assert.True(hero.Link(Support.OnCritical, SkillId.Harvest));
        var state = Battle.Begin(hero, Room(Observatory));
        state.HeroReadiness = Initiative.Threshold;
        state.Enemies[0].Readiness = Initiative.Threshold / 2;
        state.Wounds.Apply(Status.Shock, 0, 2);
        var combat = new Combat(hero, state, 37);
        var attack = Command.Attack(SkillId.DoubleStrike);
        var own = combat.Preview(attack)!;
        Assert.Equal(3, Assert.Single(own.Events, e => e.Kind == EventKind.Reaction).Amount);
        Assert.Equal(0, own.Next.Mana);
        Assert.DoesNotContain(own.Events, IsAddition);
        var turn = combat.Commit(attack)!;
        Assert.Equal(own.Events, turn.Events.Take(own.Events.Count));
        Assert.Contains(turn.Events, e => e.ExecutedMove == Move.Eclipse);
        Assert.Contains(turn.Events, e => e.Kind == EventKind.TrialPower);
    }

    [Theory]
    [InlineData(Foundry, Move.Cast)]
    [InlineData(Gardens, Move.Bloom)]
    [InlineData(Observatory, Move.Eclipse)]
    [InlineData(Heart, Move.Oblivion)]
    public void ProjectionIncludesTheAdditionButIgnoresTheMark(District district, Move move)
    {
        var state = district == Heart ? Trial(Heart, Gardens, Observatory, Foundry) : Trial(district);
        state.Barrier = 51;
        state.Mana = 2;
        state.Wounds.Apply(Status.Poison, 1, 2);
        var resolver = new TurnResolver(_hero, _hero.Stats(), state, new Dice(0));
        var options = resolver.Evaluate(0);
        var received = Respond(state, move);
        Assert.Single(received.Events, IsAddition);

        var ordinary = state with { Room = state.Room with { Visit = state.Room.Visit! with { Trial = false } } };
        Assert.DoesNotContain(Respond(ordinary, move).Events, IsAddition);
        var guard = Respond(state with { Guarded = true }, move);
        Assert.DoesNotContain(guard.Events, IsAddition);

        state.Enemies[0].Marked = true;
        Assert.Equal(options, resolver.Evaluate(0));
        var projected = resolver.ProjectEnemyAction(0, new EnemyAction(move));
        Assert.Equal(received.Next.Barrier, projected.Barrier);
        Assert.Equal(received.Next.Flasks, projected.Flasks);
        Assert.Equal(received.Next.Mana, projected.Mana);
        var cancelled = Respond(state, move);
        Assert.Equal(move, Assert.Single(cancelled.Events).InterruptedMove);
        Assert.Equal(state.Barrier, cancelled.Next.Barrier);
        Assert.Equal(state.Flasks, cancelled.Next.Flasks);
        Assert.Equal(state.Mana, cancelled.Next.Mana);
    }

    [Theory]
    [InlineData(Foundry, Gardens, Observatory)]
    [InlineData(Foundry, Observatory, Gardens)]
    [InlineData(Gardens, Foundry, Observatory)]
    [InlineData(Gardens, Observatory, Foundry)]
    [InlineData(Observatory, Foundry, Gardens)]
    [InlineData(Observatory, Gardens, Foundry)]
    public void OblivionCyclesBackwardsThroughVictoriesAcrossPhases(District first, District second, District third)
    {
        var state = Trial(Heart, first, second, third);
        state.Barrier = 1000;
        state.Mana = 2;
        state.Charge = 2;
        state.Wounds.Apply(Status.Poison, 1, 2);
        state.Enemies[0].Hurt(1000);
        foreach (var source in new[] { third, second, first, third })
        {
            var turn = Respond(state, Move.Oblivion);
            var expected = source switch
            {
                Foundry => EventKind.TrialBarrier,
                Gardens => EventKind.TrialFlask,
                _ => EventKind.TrialPower
            };
            Assert.Equal(expected, Assert.Single(turn.Events, IsAddition).Kind);
            Assert.Equal(2, turn.Next.Enemies[0].Phase);
            Assert.Equal(0, turn.Next.Charge);
            Assert.Equal(2, turn.Next.Mana);
            Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.EnemyHeal);
            var recharge = Respond(turn.Next, Move.Strike);
            Assert.DoesNotContain(recharge.Events, IsAddition);
            state = recharge.Next;
        }
    }

    [Fact]
    public void InterruptedGuardedAndInapplicableOblivionsStillAdvanceTheCycle()
    {
        var state = Trial(Heart, Gardens, Observatory, Foundry);
        state.Barrier = 500;
        state.Mana = 2;
        state.Enemies[0].Marked = true;
        var stopped = Respond(state, Move.Oblivion);
        Assert.Equal(Move.Oblivion, Assert.Single(stopped.Events).InterruptedMove);
        var second = Respond(stopped.Next, Move.Strike).Next;
        Assert.Contains(Respond(second, Move.Oblivion).Events, e => e.Kind == EventKind.TrialPower);
        var guarded = Respond(second with { Guarded = true }, Move.Oblivion);
        Assert.DoesNotContain(guarded.Events, IsAddition);
        var third = Respond(guarded.Next with { Guarded = false }, Move.Strike).Next;
        var noPoison = Respond(third, Move.Oblivion);
        Assert.DoesNotContain(noPoison.Events, IsAddition);
        var fourth = Respond(noPoison.Next, Move.Strike).Next;
        Assert.Contains(Respond(fourth, Move.Oblivion).Events, e => e.Kind == EventKind.TrialBarrier);
        fourth.Enemies[0].Effects.Apply(Status.Fracture, 0, 1);
        Assert.DoesNotContain(Respond(fourth, Move.Oblivion).Events, IsAddition);
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    public void CastChecksFractureAtTheInstantTheBossActs(int delay, bool stripped)
    {
        var state = Trial(Foundry);
        var enemy = state.Enemies[0];
        enemy.Effects.Apply(Status.Fracture, 0, 1);
        enemy.Readiness = Initiative.Threshold - delay * Initiative.Rate(enemy.Initiative);
        state.Barrier = 51;
        state.HeroReadiness = 0;
        var resolver = new TurnResolver(_hero, _hero.Stats(), state, new Dice(0));
        var turn = resolver.Advance(new RunRandom(37), (_, _, _) => new EnemyAction(Move.Cast));
        Assert.Equal(stripped, turn.Events.Any(e => e.Kind == EventKind.TrialBarrier));
        Assert.False(turn.Next.Enemies[0].Effects.Has(Status.Fracture));
    }

    [Fact]
    public void ActualCastAndWaveAreAbsentFromThePreviewAndBothCancelledByASuccessfulInterrupt()
    {
        var state = Trial(Foundry) with { Time = 2300, Round = 3, TicksFinished = 2, Barrier = 250 };
        state.Wounds.Time = state.Time;
        var enemy = state.Enemies[0];
        enemy.Effects.Time = state.Time;
        enemy.Readiness = Initiative.Threshold - 100 * Initiative.Rate(enemy.Initiative);
        var combat = new Combat(_hero, state, 37);
        var attack = Command.Attack(SkillId.Basic);
        var preview = combat.Preview(attack)!;
        Assert.Equal(250, preview.Next.Barrier);
        Assert.Equal(state.Time, preview.Next.Time);
        Assert.DoesNotContain(preview.Events, IsAddition);
        var turn = combat.Commit(attack)!;
        Assert.Equal(preview.Events, turn.Events.Take(preview.Events.Count));
        Assert.Equal(125, Assert.Single(turn.Events, IsAddition).Amount);
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Wave);
        var stopped = combat.Commit(Command.Interrupt(SkillId.Basic))!;
        Assert.Contains(stopped.Events, e => e.InterruptedMove == Move.Cast);
        Assert.Contains(stopped.Events, e => e.Kind == EventKind.WaveStopped);
        Assert.DoesNotContain(stopped.Events, IsAddition);
        Assert.Equal(250, stopped.Next.Barrier);
        Assert.Equal(turn.Events, combat.Commit(attack)!.Events);
    }

    [Fact]
    public void DefeatingAReadyRulerLeavesNoAddition()
    {
        var state = Trial(Foundry) with { Barrier = 51, Pending = [0] };
        state.Enemies[0].Health = 1;
        state.Enemies[0].Readiness = Initiative.Threshold;
        var turn = new Combat(_hero, state, 37).Commit(Command.Attack(SkillId.Basic))!;
        Assert.True(turn.Next.Won);
        Assert.Equal(51, turn.Next.Barrier);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.EnemyMove || IsAddition(e));
    }
}
