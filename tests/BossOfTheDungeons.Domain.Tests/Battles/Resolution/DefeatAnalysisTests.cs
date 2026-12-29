using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class DefeatAnalysisTests
{
    private static DefeatAnalysis Analyze(Character hero, Battle before, params Command[] commands)
    {
        var turns = new List<PlayedTurn>();
        foreach (var command in commands)
        {
            var after = Play(hero, before, command);
            turns.Add(new PlayedTurn(before, command, after));
            before = after.Next;
        }
        Assert.Equal(0, before.Life);
        return DefeatAnalysis.Analyze(hero, turns, 17);
    }

    [Fact]
    public void AFreeDrinkIsNeverMistakenForSurvivingTheRound()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(strength: 80)) with { Life = 1 };
        var report = Analyze(hero, battle, Attack(SkillId.Basic));
        Assert.Equal(8, report.LastRoundOptions);
        var choice = Assert.Single(report.Escapes).First;
        Assert.NotNull(choice.Flask);
        Assert.Equal(Guard, choice.Move.Command);
        Assert.Equal(2, choice.Move.Result.Next.Round);
        Assert.Equal(1, battle.Life);
        Assert.Equal(Character.MaxFlasks, battle.Flasks);

        var dry = battle with { Room = battle.Room with { Hazards = [Hazard.Drought] } };
        var doomed = Analyze(hero, dry, Attack(SkillId.Basic));
        Assert.Equal(4, doomed.LastRoundOptions);
        Assert.Empty(doomed.Escapes);
        Assert.False(doomed.LookedBack);
    }

    [Fact]
    public void AnAlreadyUsedFlaskIsIncludedOnlyOnceAndDoesNotCountAsAPreviousRound()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(strength: 80)) with { Life = 1 };
        var report = Analyze(hero, battle, Flask, Attack(SkillId.Basic));
        Assert.False(report.LookedBack);
        Assert.Equal(8, report.LastRoundOptions);
        Assert.Equal(Character.MaxFlasks - 1, Assert.Single(report.Escapes).Outcome.Flasks);
    }

    [Fact]
    public void ChangingTargetHonorsTheOriginalRosterDeadSlotsAndResourceLimits()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(step: 1), Foe(life: 0), Foe(life: 1, strength: 400)) with
        {
            Mana = 0,
            Guarded = true
        };
        var report = Analyze(hero, battle, Attack(SkillId.Basic));
        Assert.Equal(2, report.Cause.Subject);
        Assert.Equal(2, report.LastRoundOptions);
        var alternative = Assert.Single(report.Escapes);
        Assert.Equal(Attack(SkillId.Basic, 2), alternative.First.Move.Command);
        Assert.False(alternative.Outcome.Won);
        Assert.True(alternative.Outcome.Life > 0);
    }

    [Fact]
    public void WoundsAtFullLifeCanStillBeCleansedBeforeTheResponse()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(step: 1));
        battle.Wounds.Apply(Status.Poison, 400, 1);
        var report = Analyze(hero, battle, Guard);
        Assert.Equal(EventKind.WoundDamage, report.Cause.Kind);
        Assert.NotEmpty(report.Escapes);
        Assert.All(report.Escapes, line => Assert.NotNull(line.First.Flask));
        Assert.Single(battle.Wounds.Active);
    }

    [Fact]
    public void GuardingABlockLeavesNoEscapeFromTheNextSlam()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(strength: 80, step: 1));
        var report = Analyze(hero, battle, Guard, Attack(SkillId.Basic));
        Assert.True(report.LookedBack);
        Assert.NotEmpty(report.Escapes);
        Assert.All(report.Escapes, line =>
        {
            Assert.Equal(ActionKind.Attack, line.First.Move.Command.Kind);
            Assert.NotNull(line.Second);
            Assert.Equal(Guard, line.Second.Move.Command);
            Assert.Same(line.First.Move.Result.Next, line.Second.Move.Before);
            Assert.Equal(3, line.Outcome.Round);
            Assert.True(line.Outcome.Life > 0);
        });
    }

    [Fact]
    public void APhaseChangeAfterALethalStrikeDoesNotObscureTheKiller()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper, strength: 500) with { Health = 251 });
        var report = Analyze(hero, battle, Attack(SkillId.Basic));
        Assert.Equal(EventKind.Enrage, report.Fatal.Result.Events[^1].Kind);
        Assert.Equal(EventKind.EnemyStrike, report.Cause.Kind);
        Assert.Equal(0, report.Cause.Subject);
    }

    [Fact]
    public void CollapseRequiresAVictoryAndIsNotOrdinaryDamage()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(step: 1)) with { Round = Battle.RoundLimit };
        var report = Analyze(hero, battle, Guard);
        Assert.Equal(EventKind.Collapse, report.Cause.Kind);
        Assert.Empty(report.Escapes);
        var victory = Analyze(hero, Fight(hero, Foe(life: 1)) with { Round = Battle.RoundLimit }, Guard);
        Assert.NotEmpty(victory.Escapes);
        Assert.All(victory.Escapes, line => Assert.True(line.Outcome.Won));
    }
}
