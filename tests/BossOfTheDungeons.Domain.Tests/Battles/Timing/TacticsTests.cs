using static BossOfTheDungeons.Tests.Battles.Arena;
using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TacticsTests
{
    private static Battle Ready(Character hero, params Enemy[] enemies)
    {
        hero.Tactical = true;
        var battle = Battle.Begin(hero, new Dungeon(9, Route.Shelter, [], enemies));
        battle.HeroReadiness = Initiative.Threshold;
        return battle;
    }

    // Exercise one ready actor without advancing anyone else. Combat.Open works on a copy.
    private static Battle Act(Character hero, Battle battle, int index = 0, int seed = 12) =>
        Combat.Open(hero, battle with { Pending = [index, -1] }, seed);

    private static Battle Find(Character hero, Battle battle, Move move, int index = 0)
    {
        for (int seed = 0; seed < 100; ++seed)
        {
            var next = Act(hero, battle, index, seed);
            if (next.OpeningEvents.Any(e => e.ExecutedMove == move)) return next;
        }
        throw new InvalidOperationException($"Не выбран приём {move}.");
    }

    [Fact]
    public void TacticalInterruptCanBeStakedOnAnyLivingGuardian()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Kiln), Foe(EnemyKind.Ringer));
        Assert.True(state.CanInterrupt(0));
        Assert.True(state.CanInterrupt(1));
        var preview = Play(hero, state, Command.Interrupt(SkillId.Basic));
        Assert.True(preview.Next.Enemies[0].Marked);
        Assert.False(preview.Next.CanInterrupt(1));
        Assert.False(state.InterruptSpent);
        Assert.DoesNotContain(preview.Events, e => e.Kind == EventKind.EnemyMove);
    }

    [Fact]
    public void OnlyAnActualInterruptProtectsFromTheWaveAndTheMarkDoesNotInfluenceChoice()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Keeper));
        var marked = state.Copy();
        marked.Enemies[0].Marked = true;
        var results = new HashSet<bool>();
        for (int seed = 0; seed < 64; seed++)
        {
            var original = Act(hero, state, seed: seed);
            var expected = Assert.Single(original.OpeningEvents, e => e.Kind == EventKind.EnemyMove).ExecutedMove!.Value;
            var attempt = Act(hero, marked, seed: seed);
            bool heavy = Intent.IsHeavy(expected);
            results.Add(heavy);
            Assert.Equal(heavy, attempt.InterruptedThisTick);
            Assert.False(attempt.Enemies[0].Marked);
            Assert.Equal(original.Enemies[0].Energy, attempt.Enemies[0].Energy);
            if (heavy)
            {
                Assert.Equal(expected, Assert.Single(attempt.OpeningEvents).InterruptedMove);
                Assert.Equal(state.Life, attempt.Life);
            }
            else
            {
                Assert.Equal(EventKind.MissedInterrupt, attempt.OpeningEvents[0].Kind);
                Assert.Equal(original.OpeningEvents, attempt.OpeningEvents.Skip(1));
            }
        }
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public void AWeakerWoundIsSkippedButExtendingOneIsWorthConsidering()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Hound, strength: 20));
        var resolver = new TurnResolver(hero, hero.Stats(), state, new Dice(0));
        Assert.Contains(resolver.Evaluate(0), o => o.Action.Kind == Move.Bleed);

        state.Wounds.Apply(Status.Bleed, 10, 3);
        Assert.Contains(EnemyAction.Legal(hero, state, 0), a => a.Kind == Move.Bleed);
        Assert.Equal(Move.Strike, Assert.Single(resolver.Evaluate(0)).Action.Kind);

        state.Wounds.Cleanse();
        state.Wounds.Apply(Status.Bleed, 4, 1);
        Assert.Contains(resolver.Evaluate(0), o => o.Action.Kind == Move.Bleed);
    }

    [Fact]
    public void AUniqueLethalOptionWinsEvenWhenAResourceWouldBeSaved()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Guard, strength: 20));
        state.Life = 30;
        for (int seed = 0; seed < 50; seed++)
        {
            var result = Act(hero, state, seed: seed);
            Assert.Equal(0, result.Life);
            Assert.Equal(Move.Slam, result.OpeningEvents[0].ExecutedMove);
        }
        state.Enemies[0].Energy = 0;
        var basic = Act(hero, state);
        Assert.Equal(Move.Strike, basic.OpeningEvents[0].ExecutedMove);
        Assert.True(basic.Life > 0);
        Assert.Equal(2, basic.Enemies[0].Energy);
    }

    [Fact]
    public void EmptyAndDeadTargetsNeverReceiveAidAndTheOracleCanSaveAnAlly()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Oracle), Foe(EnemyKind.Revenant));
        state.Guarded = true;
        Assert.DoesNotContain(EnemyAction.Legal(hero, state, 0), a => a.Kind is Move.Restore or Move.Cleanse);
        var ally = state.Enemies[1];
        ally.Health = 10;
        ally.Effects.Apply(Status.Poison, 100, 2);
        var saved = Act(hero, state);
        Assert.Equal(Move.Cleanse, saved.OpeningEvents[0].ExecutedMove);
        Assert.Empty(saved.Enemies[1].Effects.Active);
        Assert.True(ally.Effects.Has(Status.Poison));
        Assert.DoesNotContain(EnemyAction.Legal(hero, saved, 0), a => a.Target >= 0);
        ally.Health = 0;
        Assert.DoesNotContain(EnemyAction.Legal(hero, state, 0), a => a.Target == 1);
    }

    [Theory]
    [InlineData(EnemyKind.Oracle)]
    [InlineData(EnemyKind.Leech)]
    public void ALinkCanExpireBreakOrBenefitASingleStrike(EnemyKind source)
    {
        var hero = Hero();
        var state = Ready(hero, Foe(source), Foe(EnemyKind.Revenant, strength: 80));
        state.Guarded = true;
        var linked = Find(hero, state, Move.Aid);
        var ally = linked.Enemies[1];
        Assert.Equal(0, ally.AllySource);
        Assert.Equal(2000, ally.AidUntil);
        ally.Energy = 0;
        var guarded = Act(hero, linked, 1);
        Assert.Null(guarded.Enemies[1].AllySource);
        Assert.DoesNotContain(guarded.OpeningEvents, e => e.Kind is EventKind.AidDrain or EventKind.AidPower);

        linked.Guarded = false;
        var hit = Act(hero, linked, 1);
        Assert.Null(hit.Enemies[1].AllySource);
        if (source == EnemyKind.Oracle)
        {
            var intent = Intent.Read(ally, state.Wounds, Move.Strike) with { Power = 100 };
            Assert.Equal(intent.Damage(hero.Stats().Defense, state.Wounds),
                Assert.Single(hit.OpeningEvents, e => e.Kind == EventKind.EnemyStrike).Amount);
        }
        else
        {
            Assert.Equal(linked.Mana - 2, hit.Mana);
            var absorbed = Act(hero, linked with { Barrier = 200 }, 1);
            Assert.Equal(linked.Mana, absorbed.Mana);
        }
        linked.Enemies[0].Health = 1;
        var cut = Play(hero, linked, Command.Attack(SkillId.Basic));
        Assert.Null(cut.Next.Enemies[1].AllySource);
        Assert.Empty(EnemyAction.Legal(hero, cut.Next, 0));
        linked.Time = 2000;
        linked.ExpireTactics();
        Assert.Null(ally.AllySource);
    }

    [Fact]
    public void ProvocationControlsThePrimaryTargetAndReactionUntilConsumedOrCleansed()
    {
        var hero = Hero();
        hero.GainExperience(500);
        Assert.True(hero.Link(Support.OnGuard, SkillId.Sunder));
        var state = Ready(hero, Foe(EnemyKind.Hound), Foe(EnemyKind.Guard));
        state.Enemies[0].Health = 50;
        var taunted = Find(hero, state, Move.Taunt, 1);
        Assert.Equal(1, taunted.Provoker);
        Assert.Null(new Combat(hero, taunted, 12).Preview(Command.Attack(SkillId.Sunder, 0)));
        var area = Play(hero, taunted, Command.Attack(SkillId.Sunder, 1));
        Assert.Null(area.Next.Provoker);
        Assert.True(area.DamageTo(0) > 0);
        var guarded = Play(hero, taunted, Command.Guard);
        Assert.Equal(1, Assert.Single(guarded.Events, e => e.Kind == EventKind.Reaction).Subject);
        Assert.Null(guarded.Next.Provoker);
        var cleansed = Play(hero, taunted, Command.Flask);
        Assert.Null(cleansed.Next.Provoker);
        Assert.Equal(1, taunted.Provoker);
        Assert.DoesNotContain(EnemyAction.Legal(hero, cleansed.Next, 1), a => a.Kind == Move.Taunt);
    }

    [Fact]
    public void ABlockProtectsFromTheNextHeroAttackAndCannotBeRepeated()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Guard));
        state.Guarded = true;
        var blocked = Find(hero, state, Move.Block);
        Assert.True(blocked.Enemies[0].Blocking);
        var attack = Command.Attack(SkillId.Basic);
        Assert.True(Play(hero, blocked, attack).DamageTo(0) < Play(hero, state, attack).DamageTo(0));
        Assert.DoesNotContain(EnemyAction.Legal(hero, blocked, 0), a => a.Kind == Move.Block);
        Assert.False(Act(hero, blocked).Enemies[0].Blocking);
    }

    [Theory]
    [InlineData(EnemyKind.Kiln)]
    [InlineData(EnemyKind.Ringer)]
    public void GuardiansChangeOnePhasePerActionEvenAfterCrossingBothThresholds(EnemyKind kind)
    {
        var hero = Hero();
        var battle = Ready(hero, Foe(kind));
        battle.Enemies[0].Health = 125;
        battle.Enemies[0].Marked = true;
        var second = Act(hero, battle);
        Assert.Equal(2, second.Enemies[0].Phase);
        Assert.Single(second.OpeningEvents, e => e.Kind == EventKind.Enrage);
        var third = Act(hero, second);
        Assert.Equal(3, third.Enemies[0].Phase);
        Assert.Single(third.OpeningEvents, e => e.Kind == EventKind.ThirdPhase);
        third.Enemies[0].Health = 500;
        var healed = Act(hero, third);
        Assert.Equal(3, healed.Enemies[0].Phase);
    }

    [Fact]
    public void HeatSurvivesAFlaskAndAHeavyMoveConsumesItEvenWhenInterrupted()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Kiln));
        var kiln = state.Enemies[0];
        kiln.Enraged = kiln.ThirdPhase = true;
        var hot = Find(hero, state, Move.Burn);
        Assert.Equal(2000, hot.Enemies[0].BoostUntil);
        var drink = Play(hero, hot, Command.Flask);
        Assert.Empty(drink.Next.Wounds.Active);
        Assert.Equal(2000, drink.Next.Enemies[0].BoostUntil);
        hot.Enemies[0].Marked = true;
        var interrupted = Act(hero, hot);
        Assert.Single(interrupted.OpeningEvents, e => e.InterruptedMove == Move.Flare);
        Assert.Equal(0, interrupted.Enemies[0].BoostUntil);
        hot.Time = 2000;
        hot.ExpireTactics();
        Assert.Equal(0, hot.Enemies[0].BoostUntil);
    }

    [Fact]
    public void ARealResonanceEnablesTheThirdPhaseSiphonBoost()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Ringer, life: 2000));
        var ringer = state.Enemies[0];
        ringer.Enraged = ringer.ThirdPhase = true;
        ringer.Resonance = DamageType.PhysicalDamage;
        var strike = Play(hero, state, Command.Attack(SkillId.Basic));
        Assert.True(strike.Next.Enemies[0].Resonated);
        var siphon = Find(hero, strike.Next, Move.Siphon);
        Assert.Equal(2000, siphon.Enemies[0].BoostUntil);
        Assert.False(siphon.Enemies[0].Resonated);
        var guard = Play(hero, state, Command.Guard);
        Assert.Null(guard.Next.Enemies[0].Resonance);
        Assert.False(guard.Next.Enemies[0].Resonated);
    }

    [Fact]
    public void ProvidencePreventsTauntAndOnlyTwoOfTheFourPointsAreNeeded()
    {
        var hero = Hero(CharacterClassEnum.Paladin);
        var state = Ready(hero, Foe(EnemyKind.Guard), Foe(EnemyKind.Leech));
        Assert.True(state.Enemies[1].TauntImmune);
        Assert.Contains(EnemyAction.Legal(hero, state, 0), a => a.Kind == Move.Taunt);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Templar, 16));
        Assert.True(hero.Train(Discipline.ArmorOfLight));
        Assert.True(hero.Train(Discipline.Providence));
        Assert.Equal(2, hero.PathPoints);
        Assert.DoesNotContain(EnemyAction.Legal(hero, state, 0), a => a.Kind == Move.Taunt);
    }

    [Fact]
    public void PoisonKillingTheProvokerFreesTheTargetBeforeInput()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Guard), Foe(EnemyKind.Hound));
        state.Provoker = 0;
        state.Enemies[0].Health = 1;
        state.Enemies[0].Effects.Apply(Status.Poison, 100, 1);
        state.HeroReadiness = 0;
        var turn = Combat.Open(hero, state, 2);
        Assert.False(turn.Enemies[0].Alive);
        Assert.Null(turn.Provoker);
        Assert.NotNull(new Combat(hero, turn, 2).Preview(Command.Attack(SkillId.Basic, 1)));
    }

    [Fact]
    public void SupportNeedsTheCorrectRosterAndTwoPersonalActionsToRecharge()
    {
        var hero = Hero();
        var state = Ready(hero, Foe(EnemyKind.Oracle), Foe(EnemyKind.Guard));
        state.Guarded = true;
        var early = state with { Room = state.Room with { Depth = 8 } };
        var hunt = state with { Room = state.Room with { Hunt = Hunt.At(new RunRandom(1), 9) } };
        var ruler = Ready(hero, Foe(EnemyKind.Oracle), Foe(EnemyKind.Smelter));
        foreach (var illegal in new[] { early, hunt, ruler })
            Assert.DoesNotContain(EnemyAction.Legal(hero, illegal, 0), a => a.Target >= 0);
        var link = Find(hero, state, Move.Aid);
        var first = Act(hero, link);
        var second = Act(hero, first);
        foreach (var cooling in new[] { link, first })
            Assert.DoesNotContain(EnemyAction.Legal(hero, cooling, 0), a => a.Target >= 0);
        second.Enemies[0].Energy = Enemy.MaxEnergy;
        second.Enemies[1].BreakAid();
        Assert.Contains(EnemyAction.Legal(hero, second, 0), a => a.Kind == Move.Aid);
    }

    [Fact]
    public void ProjectionWeightsRejectAWeakerOptionEvenWhenItIsLegal()
    {
        EnemyOption[] options = [new(new(Move.Slam), 30), new(new(Move.Block), 30), new(new(Move.Strike), 19)];
        var chosen = Enumerable.Range(0, 100).Select(i => EnemyOption.Select(options, new Dice((ulong)i)).Kind).ToHashSet();
        Assert.True(chosen.SetEquals([Move.Slam, Move.Block]));
    }
}
