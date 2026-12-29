using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class DefeatAnalysisTests
{
    private static DefeatAnalysis Analyze(Character hero, Battle before, Command command)
    {
        var after = Play(hero, before, command);
        Assert.Equal(0, after.Next.Life);
        var turn = new PlayedTurn(before, command, after);
        var report = DefeatAnalysis.Analyze(turn);
        Assert.Same(turn, report.Fatal);
        return report;
    }

    [Fact]
    public void TheKillerKeepsItsIndexDespiteDefeatedEnemies()
    {
        var hero = Hero();
        var killer = Foe(strength: 400) with { Readiness = Initiative.Threshold };
        var battle = Fight(hero, Foe(), Foe(life: 0), killer);
        var report = Analyze(hero, battle, Attack(SkillId.Basic));
        Assert.Equal(2, report.Cause.Subject);
    }

    [Fact]
    public void WoundsAtFullLifeCanStillBeCleansedBeforeTheResponse()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe());
        battle.Wounds.Apply(Status.Poison, 400, 1);
        var report = Analyze(hero, battle, Guard);
        Assert.Equal(EventKind.WoundDamage, report.Cause.Kind);
        Assert.Single(battle.Wounds.Active);
        var drink = Play(hero, battle, Flask);
        Assert.True(Play(hero, drink.Next, Guard).Next.Life > 0);
    }

    [Fact]
    public void APhaseChangeAfterALethalStrikeDoesNotObscureTheKiller()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper));
        var strike = new BattleEvent(EventKind.EnemyStrike, 0, battle.Life);
        var result = new Forecast(battle with { Life = 0 }, [strike, new(EventKind.Enrage)]);
        var report = DefeatAnalysis.Analyze(new PlayedTurn(battle, Guard, result));
        Assert.Equal(strike, report.Cause);
    }

    [Fact]
    public void CollapseRequiresAVictoryAndIsNotOrdinaryDamage()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(life: 1)) with
        {
            Round = Battle.RoundLimit,
            TicksFinished = Battle.RoundLimit - 1,
            Time = Battle.RoundLimit * Initiative.Tick - 1
        };
        var report = Analyze(hero, battle, Guard);
        Assert.Equal(EventKind.Collapse, report.Cause.Kind);
        Assert.True(Play(hero, battle, Attack(SkillId.Basic)).Next.Won);
    }
}
