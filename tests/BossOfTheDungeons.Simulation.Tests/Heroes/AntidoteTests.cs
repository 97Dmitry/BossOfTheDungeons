using BossOfTheDungeons.Domain.Battles.Resolution;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class AntidoteTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(0, 6, 11)]
    [InlineData(6, 0, 0)]
    public void TheSixPointBlowCostsTwoDosesOnlyIfItWouldReachTheRanger(
        int barrier, int saved, int poisonLost)
    {
        var hero = Hero(CharacterClassEnum.Ranger);
        hero.GuardiansDefeated = 2;
        Assert.True(hero.Specialize(Ascendancy.Trapper, 8));
        Assert.True(hero.Train(Discipline.VenomTrail));
        Assert.True(hero.Train(Discipline.Antidote));
        var enemy = Foe(strength: 24);
        enemy.Effects.Apply(Status.Poison, 8, 1);
        enemy.Effects.Apply(Status.Poison, 3, 3);
        var opening = Fight(hero, enemy) with { Barrier = barrier };
        // At this speed the enemy strikes before the poison tick, then the ranger acts.
        opening.Slows.Apply(20, Initiative.Tick);
        var normal = Face(hero, opening, Command.Guard, Move.Strike);
        var control = Face(WithoutAntidote(hero), opening, Command.Guard, Move.Strike);
        Assert.Equal(6, Assert.Single(normal.Events, e => e.Kind == EventKind.EnemyStrike).Amount);
        Assert.Equal(saved, normal.Next.Life - control.Next.Life);
        Assert.Equal(saved, Absorbed(opening, normal) - Absorbed(opening, control));
        Assert.Equal(poisonLost, normal.Next.Enemies[0].Health - control.Next.Enemies[0].Health);
        Assert.Equal(barrier == 0 ? 5 : 0, normal.Next.Barrier);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheTrapperSpendsPoisonOnlyWhenTheExtraBarrierAbsorbsDamage(bool tap, bool forge)
    {
        var plan = BuildPairs.For(CharacterClassEnum.Ranger, Ascendancy.Trapper).B.Plan;
        if (tap)
            plan = plan with
            {
                Priorities = [.. plan.Priorities.Select(t => t switch
                {
                    Talent.BlackVeil => Talent.VeinTap,
                    Talent.DarkSustenance => Talent.Solstice,
                    _ => t
                })]
            };

        var series = new Series();
        foreach (int seed in Enumerable.Range(74000, 32))
        {
            var run = new Expedition(CharacterClassEnum.Ranger, seed, Strategy.Tactical, plan)
            {
                IgnoreUniques = true,
                Forge = forge ? new ForgeStrategy() : null
            }.Play(training: Training.Path);
            if (!run.EnteredEcho) continue;
            if (run.State == CampaignState.Completed) series.Wins++;
            series.Runs++;
            int triggers = series.Triggers;
            Replay(run, series);
            if (series.Triggers == triggers) series.Unused++;
        }
        output.WriteLine($"Vein Tap {tap}, forge {forge}, wins {series.Wins}/{series.Runs}, " +
            $"unused in {series.Unused} runs, triggers {series.Triggers}/{series.Turns} turns, " +
            $"doses {series.Doses}, barrier {series.Granted}, absorbed by next turn {series.Saved}, " +
            $"poison foregone by next turn {series.ImmediateCost}, through matched commands {series.PoisonLost}, " +
            $"control finished earlier {series.EarlyWins} wins / {series.EarlyDeaths} deaths");
        Assert.True(series.Triggers > 0);
        Assert.InRange(series.Unused, 1, series.Runs - 1);
        Assert.InRange(series.Saved, series.Triggers, series.Granted);
        Assert.Equal(0, series.ImmediateCost);
        if (tap)
        {
            Assert.True(series.PoisonLost > 0);
            Assert.True(series.EarlyDeaths > 0);
        }
    }

    private sealed class Series
    {
        public int Wins, Runs, Unused, Turns, Triggers, Doses, Granted, Saved;
        public int ImmediateCost, PoisonLost, EarlyWins, EarlyDeaths;
    }

    private static Character WithoutAntidote(Character hero) =>
        hero.PreviewDisciplines(hero.Disciplines.Where(d => d != Discipline.Antidote));

    private static int Absorbed(Battle before, Forecast result) =>
        before.Barrier + result.Events.Where(e => e.Kind == EventKind.Barrier).Sum(e => e.Amount) - result.Next.Barrier;

    private void Replay(Campaign run, Series series)
    {
        var copy = run.Restart();
        Character? without = null;
        Battle? control = null;
        foreach (var decision in run.History)
        {
            if (copy.EnteredEcho && decision is Decision.Enter)
            {
                Assert.True(copy.Hero.Has(Discipline.Antidote));
                without = WithoutAntidote(copy.Hero);
                control = null;
            }
            var before = copy.Battle;
            Assert.True(copy.Play(decision));
            if (without == null || decision is not Decision.Act act) continue;
            if (act.Command != Command.Flask) series.Turns++;
            var result = copy.LastTurn!;
            bool triggered = result.Events.Any(e => e.Kind == EventKind.Antidote);
            if (triggered) control = before;
            if (control == null) continue;

            var replay = Match(without, control, run.Seed, act.Command, result);
            int cost = Wounds(replay) - Wounds(result);
            if (cost != 0)
            {
                CheckPoison(before!, control, result, replay);
                output.WriteLine($"{run.Seed}/{control.Room.Depth}/{control.HeroActions + 1}: poison foregone {cost}");
            }
            series.PoisonLost += cost;
            if (triggered)
            {
                var events = result.Events.ToList();
                int index = events.FindIndex(e => e.Kind == EventKind.Antidote);
                Assert.Equal(EventKind.Barrier, events[index + 1].Kind);
                int granted = events[index + 1].Amount;
                int saved = Absorbed(control, result) - Absorbed(control, replay);
                Assert.InRange(saved, 1, granted);
                Assert.Equal(saved, result.Next.Life - replay.Next.Life);
                series.Triggers++;
                series.Doses += events[index].Amount;
                series.Granted += granted;
                series.Saved += saved;
                series.ImmediateCost += cost;
                output.WriteLine($"{run.Seed}/{control.Room.Depth}/{control.HeroActions + 1}: " +
                    $"doses {events[index].Amount}, barrier {granted}, saved {saved}, poison {cost}");
            }
            if (replay.Next.Over && !result.Next.Over)
            {
                output.WriteLine($"{run.Seed}/{control.Room.Depth}/{control.HeroActions + 1}: " +
                    $"control ended earlier, won {replay.Next.Won}, trapper with Antidote has {result.Next.Life} life");
                if (replay.Next.Won) series.EarlyWins++;
                else series.EarlyDeaths++;
            }
            control = replay.Next.Over ? null : replay.Next;
        }
        Assert.Equal(run.State, copy.State);
    }

    private static int Wounds(Forecast result) =>
        result.Events.Where(e => e.Kind == EventKind.Ailment).Sum(e => e.Amount);

    // Each tick groups all wounds. Only attribute its difference to poison
    // if bleed, burns and their modifiers agree in both copies.
    private static void CheckPoison(Battle first, Battle second, Forecast actual, Forecast replay)
    {
        var enemy = Assert.Single(first.Enemies, e => e.Alive);
        var other = Assert.Single(second.Enemies, e => e.Alive);
        Assert.Equal(enemy.Kind, other.Kind);
        Assert.DoesNotContain(actual.Events.Concat(replay.Events),
            e => e.Kind == EventKind.Afflicted && e.Status is Status.Burn or Status.Bleed);
        if (!enemy.Effects.Active.Concat(other.Effects.Active).Any(e => e.Kind is Status.Burn or Status.Bleed)) return;
        Assert.Equal(enemy.Effects.Active.Where(e => e.Kind != Status.Poison),
            other.Effects.Active.Where(e => e.Kind != Status.Poison));
        Assert.Equal(actual.Next.Time, replay.Next.Time);
        Assert.Equal(actual.Events.Where(e => e.Kind == EventKind.Afflicted && e.Status == Status.Shock),
            replay.Events.Where(e => e.Kind == EventKind.Afflicted && e.Status == Status.Shock));
    }

    // Removing the extra barrier can change which attack the enemy prefers.
    // Keep the original reply as long as it is legal, even after a phase change.
    private static Forecast Match(Character hero, Battle before, int seed, Command command, Forecast recorded)
    {
        var action = Preview(hero, before, command, seed);
        if (command == Command.Flask || action.Next.Over) return action;
        var random = new RunRandom(seed);
        var resolver = new TurnResolver(hero, hero.Stats(), action.Next,
            random.BattleEvent(StreamId.HeroAction, before.Room.Depth, 0, before.HeroActions));
        var moves = new Queue<BattleEvent>(recorded.Events.Where(e => e.Kind is EventKind.Interrupted or EventKind.EnemyMove));
        var elapsed = resolver.Advance(random, (battle, index, _) =>
        {
            var move = moves.Dequeue();
            Assert.Equal(move.Subject, index);
            return Assert.Single(EnemyAction.Legal(hero, battle, index),
                option => option.Kind == (move.ExecutedMove ?? move.InterruptedMove) &&
                    (move.Kind == EventKind.Interrupted || option.Target == move.Amount));
        });
        return new Forecast(elapsed.Next, [.. action.Events, .. elapsed.Events]);
    }
}
