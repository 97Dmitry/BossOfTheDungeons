namespace BossOfTheDungeons.Tests.Battles;

public sealed class InitiativeTests
{
    [Fact]
    public void TheHoundMovesBeforeTheFirstInputAndPreviewsStopAtTheHero()
    {
        var hero = Arena.Hero();
        hero.Tactical = true;
        var start = Arena.Fight(hero, Arena.Foe(EnemyKind.Hound));
        var battle = Combat.Open(hero, start, 1);
        Assert.Equal(1112, battle.Time);
        Assert.Equal(1, battle.Enemies[0].TurnsTaken);
        Assert.Contains(battle.OpeningEvents, e => e.Kind == EventKind.EnemyStrike);
        Assert.Equal(0, start.Time);
        Assert.Equal(0, start.Enemies[0].TurnsTaken);
        var combat = new Combat(hero, battle, 1);
        var preview = combat.Preview(Command.Guard)!;
        Assert.Equal(battle.Time, preview.Next.Time);
        Assert.Equal(1, preview.Next.Enemies[0].TurnsTaken);
        Assert.DoesNotContain(preview.Events, e => e.Kind == EventKind.EnemyStrike);
        var result = combat.Commit(Command.Guard)!;
        Assert.Equal(preview.Events, result.Events.Take(preview.Events.Count));
        Assert.Equal(2223, result.Next.Time);
        Assert.Equal(2, result.Next.Enemies[0].TurnsTaken);
        Assert.Null(new Combat(hero, result.Next, 1).Preview(Command.Guard));
    }

    [Theory]
    [InlineData(0, 0, 6)]
    [InlineData(100, 50, 14)]
    [InlineData(15, 20, 12)]
    [InlineData(10.005f, 0, 10.01f)]
    [InlineData(10.004f, 0, 10)]
    [InlineData(9.5f, 15, 8.08f)]
    [InlineData(float.MaxValue, 100, 6)]
    public void ClampAndRoundAfterSlowing(float speed, float slow, float expected) =>
        Assert.Equal(expected, Initiative.Calculate(speed, slow));

    [Theory]
    [InlineData(-1)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidInitiativeIsRejectedBeforeClamping(float invalid)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Initiative.Calculate(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => Initiative.Calculate(9, invalid));
    }

    [Fact]
    public void ResidualReadinessIsKeptBetweenPersonalTurns()
    {
        static int[] Times(EnemyKind kind, int count)
        {
            int rate = Initiative.Rate(Arena.Foe(kind).Initiative);
            int balance = 0, time = 0;
            var turns = new List<int>();
            while (turns.Count < count)
            {
                int wait = Initiative.Wait(balance, rate);
                time += wait;
                balance += rate * wait - Initiative.Threshold;
                turns.Add(time);
            }
            return [.. turns];
        }
        Assert.Equal([834, 1667, 2500], Times(EnemyKind.Hound, 3));
        Assert.Equal([1250, 2500], Times(EnemyKind.Revenant, 2));
        Assert.Equal(1000, Initiative.Wait(0, Initiative.Rate(10)));
        Assert.Equal(1002, Initiative.Wait(0, Initiative.Rate(9.99f)));
    }

    private static Character Rogue()
    {
        var hero = Arena.Hero(CharacterClassEnum.Rogue);
        hero.Tactical = true;
        return hero;
    }

    [Fact]
    public void OverlappingSlowsExpireIndependentlyAndDoNotRemoveReadiness()
    {
        var hero = Rogue();
        var state = Arena.Fight(hero, Arena.Foe(EnemyKind.Revenant)) with { Time = 500, HeroReadiness = 500_000 };
        Assert.True(state.Slows.Apply(20, 1800));
        Assert.True(state.Slows.Apply(20, 2100));
        Assert.True(state.Slows.Apply(10, 2500));
        Assert.Equal(2, state.Slows.Active.Count);
        var ready = Combat.Open(hero, state, 17);
        Assert.Equal(1125, ready.Time);
        Assert.Equal(8, ready.HeroInitiative);
        var next = new Combat(hero, ready, 17).Commit(Command.Guard)!.Next;
        // 975 * 800 + 245 * 900 at 2345 leaves a residual of 500.
        Assert.Equal(2345, next.Time);
        Assert.Equal(9, next.HeroInitiative);
        Assert.Equal(1_000_500, next.HeroReadiness);
        Assert.Equal(20, ready.Slows.Percent);
        Assert.Equal(10, next.Slows.Percent);
    }

    [Fact]
    public void TiesHaveNoFixedFirstPositionAndAreNotRerolledByAFlask()
    {
        var hero = Rogue();
        var state = Arena.Fight(hero, Arena.Foe(EnemyKind.Oracle)) with { Life = 50 };
        int first = 0;
        for (int seed = 0; seed < 10_000; seed++)
        {
            var ready = Combat.Open(hero, state, seed);
            Assert.Equal(1000, ready.Time);
            if (ready.Enemies[0].TurnsTaken == 0) first++;
        }
        Assert.InRange(first, 4800, 5200);

        var many = Arena.Fight(hero, Arena.Foe(EnemyKind.Oracle), Arena.Foe(EnemyKind.Cinderling),
            Arena.Foe(EnemyKind.Namesake)) with
        { Life = 50 };
        var permutations = new HashSet<string>();
        for (int seed = 0; seed < 512; seed++)
        {
            var ready = Combat.Open(hero, many, seed);
            if (ready.Over) continue;
            var actors = ready.OpeningEvents.Where(e => e.Kind == EventKind.EnemyMove)
                .Select(e => e.Subject).Append(-1).Concat(ready.Pending);
            permutations.Add(string.Join(",", actors));
            if (ready.Pending.Length != 3) continue;
            var sip = new Combat(hero, ready, seed).Commit(Command.Flask)!.Next;
            Assert.Equal(ready.Time, sip.Time);
            Assert.Equal(ready.HeroReadiness, sip.HeroReadiness);
            Assert.Equal(ready.Pending, sip.Pending);
            Assert.Equal(ready.Groups, sip.Groups);
            Assert.Null(new Combat(hero, sip, seed).Preview(Command.Flask));
        }
        Assert.Equal(24, permutations.Count);
    }

    [Fact]
    public void DeathInsideAGroupSkipsOnlyThatSlot()
    {
        var hero = Rogue();
        var state = Arena.Fight(hero, Arena.Foe(EnemyKind.Cinderling, life: 1), Arena.Foe(EnemyKind.Oracle));
        var ready = Enumerable.Range(0, 100).Select(seed => Combat.Open(hero, state, seed))
            .First(b => b.Pending.Length == 2);
        var next = new Combat(hero, ready, 17).Commit(Command.Attack(SkillId.Basic))!;
        Assert.False(next.Next.Enemies[0].Alive);
        Assert.Equal(0, next.Next.Enemies[0].TurnsTaken);
        Assert.True(next.Next.Enemies[1].TurnsTaken >= 1);
    }

    [Fact]
    public void EachDoseHasItsOwnClockAndRefreshDoesNotDelayDamage()
    {
        var effects = new Effects { Time = 120 };
        effects.Apply(Status.Poison, 12, 2);
        effects.Apply(Status.Burn, 18, 2);
        effects.Time = 940;
        effects.Apply(Status.Poison, 20, 3);
        effects.Apply(Status.Burn, 18, 3);
        effects.ExtendDamage(1, 6);
        Assert.Equal(1120, effects.NextEvent);
        effects.Time = 1120;
        Assert.Equal(30, effects.DueDamage(default));
        effects.Elapse(timed: true);
        Assert.Equal(1940, effects.NextEvent);
        effects.Time = 1940;
        Assert.Equal(20, effects.DueDamage(default));
        Assert.Equal(2, effects.Active[0].Turns);
        Assert.Equal(3, effects.Active[^1].Turns);
    }

    [Fact]
    public void PeriodicVictoryPrecedesATiedActionWaveAndCollapse()
    {
        var hero = Rogue();
        var room = AtlasRooms.Generate(new(17), 3, new(District.Foundry, true), 1, 3, 0, hero.Trophies);
        var battle = Battle.Begin(hero, room) with
        {
            Time = 29_000,
            TicksFinished = 29,
            HeroReadiness = 0,
            Life = 1,
            Barrier = 0
        };
        var enemy = battle.Enemies[0];
        enemy.Effects.Time = battle.Time;
        enemy.Effects.Apply(Status.Poison, 500, 1);
        enemy.Effects.Apply(Status.Shock, 0, 1);
        enemy.Health = enemy.Effects.Damage(enemy.Defense);
        var won = Combat.Open(hero, battle, 9);
        Assert.True(won.Won);
        Assert.Equal(30_000, won.Time);
        Assert.Equal(0, won.HeroActions);
        Assert.DoesNotContain(won.OpeningEvents, e => e.Kind is EventKind.Collapse or EventKind.Wave);
        enemy.Effects.Cleanse();
        var ready = Combat.Open(hero, battle, 9);
        Assert.Equal(30_000, ready.Time);
        var guard = new Combat(hero, ready, 9).Commit(Command.Guard)!;
        Assert.Equal([EventKind.Guard, EventKind.WaveStopped, EventKind.Collapse], guard.Events.Select(e => e.Kind));
        var attack = new Combat(hero, ready, 9).Commit(Command.Attack(SkillId.Basic))!;
        Assert.Equal(EventKind.Wave, attack.Events[^1].Kind);
        Assert.Equal(0, attack.Next.Life);
    }

    [Fact]
    public void TimeAndEncounterNumbersUseIndependentFullWidthCoordinates()
    {
        var random = new RunRandom(37);
        int[] Draw(StreamId id, int encounter, int time, int group)
        {
            var dice = random.BattleEvent(id, encounter, time, group);
            return [dice.Next(100000), dice.Next(100000)];
        }
        var expected = Draw(StreamId.Initiative, 255, 12000, 256);
        int loot = random.For(StreamId.AtlasLoot, 2, 256).Next(100000);
        Assert.NotEqual(expected, Draw(StreamId.Initiative, 256, 12000, 256));
        Assert.NotEqual(expected, Draw(StreamId.Initiative, 255, 12000, 0));
        Assert.NotEqual(expected, Draw(StreamId.Initiative, 255, 12000, 255));
        Assert.NotEqual(expected, Draw(StreamId.Tactics, 255, 12000, 256));
        Assert.Equal(expected, Draw(StreamId.Initiative, 255, 12000, 256));
        Assert.Equal(loot, random.For(StreamId.AtlasLoot, 2, 256).Next(100000));
    }
}
