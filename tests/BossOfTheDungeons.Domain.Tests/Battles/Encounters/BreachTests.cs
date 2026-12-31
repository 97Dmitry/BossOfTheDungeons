using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class BreachTests
{
    private static Battle Opening(Character hero, Enemy foe, int round = 3, bool peril = true)
    {
        var visit = new Crossing(District.Foundry, 1, 3, peril, 0, new Rewards(0, 0, 0, 0, []));
        var battle = Battle.Begin(hero, new Dungeon(25, Route.Boss, [], [foe]) { Visit = visit });
        battle.Round = round;
        battle.Time = (round - 1) * Initiative.Tick;
        battle.TicksFinished = round - 1;
        battle.HeroReadiness = Initiative.Threshold;
        return battle;
    }

    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, true, false)]
    [InlineData(3, true, true)]
    [InlineData(4, true, false)]
    [InlineData(6, true, true)]
    [InlineData(6, false, false)]
    public void BreachWavesSpendBarrierBeforeLifeEveryThirdTick(int round, bool peril, bool due)
    {
        var hero = Hero();
        var state = Opening(hero, Foe(EnemyKind.Smelter), round, peril);
        state.Barrier = 18;
        int loss = state.Life * 40 / 100;
        var result = Play(hero, state, Command.Attack(SkillId.Basic));
        Assert.Equal(state.Life - (due ? loss - 18 : 0), result.Next.Life);
        Assert.Equal(due ? 0 : 18, result.Next.Barrier);
        Assert.Equal(due, result.Events.Any(e => e.Kind == EventKind.Wave && e.Amount == loss));
        Assert.Equal(18, state.Barrier);
        Assert.Equal(round, state.Round);
    }

    [Fact]
    public void DrinkingDoesNotSkipTheWaveButGuardInterruptOrVictoryCancelIt()
    {
        var hero = Hero();
        var state = Opening(hero, Foe(EnemyKind.Smelter));
        state.Life -= 20;
        var drink = Play(hero, state, Command.Flask);
        Assert.Equal(state.Round, drink.Next.Round);
        Assert.DoesNotContain(drink.Events, e => e.Kind == EventKind.Wave);
        var attack = Play(hero, drink.Next, Command.Attack(SkillId.Basic));
        Assert.Contains(attack.Events, e => e.Kind == EventKind.Wave);
        foreach (var choice in new[] { Command.Guard, Command.Interrupt(SkillId.Basic) })
        {
            var turn = Face(hero, drink.Next, choice, Move.Cast);
            Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Wave);
            Assert.Single(turn.Events, e => e.Kind == EventKind.WaveStopped);
        }
        var victory = Play(hero, Opening(hero, Foe(life: 1)), Command.Attack(SkillId.Basic));
        Assert.True(victory.Next.Won);
        Assert.Equal(hero.Stats().Life, victory.Next.Life);
    }

    [Fact]
    public void WaveAfterTheResponseAndBeforeWoundsCanBeTheFatalEvent()
    {
        var hero = Hero();
        var state = Opening(hero, Foe(EnemyKind.Smelter, strength: 4));
        state.Life = 30;
        state.Wounds.Apply(Status.Bleed, 35, 2, nextAt: state.Time + Initiative.Tick + 200);
        var command = Command.Attack(SkillId.Basic);
        var result = Face(hero, state, command, Move.Strike);
        Assert.Equal(0, result.Next.Life);
        Assert.Contains(result.Events, e => e.Kind == EventKind.EnemyStrike);
        Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.WoundDamage);
        var report = DefeatAnalysis.Analyze(new PlayedTurn(state, command, result));
        Assert.Equal(EventKind.Wave, report.Cause.Kind);
        Assert.True(Play(hero, state, Command.Guard).Next.Life > 0);
    }
}
