using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class RhythmScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ReserveIsExplainedBeforeCommitAndIsLocalToEachSet(int width, int height)
    {
        var run = Campaign.Start("Ирга", CharacterClassEnum.Warrior, 37);
        Assert.False(run.Play(new Decision.Attune(Aura.Ward)));
        run.Hero.GainExperience(1000);
        Assert.False(run.Play(new Decision.Attune((Aura)999)));
        Assert.True(run.Play(new Decision.Unlink(Support.Thrift)));
        Assert.True(run.Play(new Decision.Link(Support.Echo, SkillId.SteelStrike)));
        int saved = 0;
        var terminal = new ScriptedTerminal("с", "s", "0", "c", "2", "f", "", "c", "1", "f", "0", "0")
        { Width = width, Height = height };
        new SkillScreen(new Session(run, new Menu(terminal), () => saved++)).Open();
        Assert.Contains("C аура", terminal.Frames[0]);
        Assert.Contains("Мана 7 → 5 · Резерв 2", terminal.Frames[2]);
        Assert.Contains("Стальной удар: нужно 6", terminal.Frames[2]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[3]);
        Assert.Contains("Оплот", terminal.Frames[10]);
        Assert.Equal(Aura.None, run.Hero.ActiveSet.Aura);
        Assert.Equal(Aura.Ward, run.Hero.ReserveSet!.Aura);
        Assert.Equal(3, saved);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void AReadyBuffAndAnInterruptAreAlternativesUntilEnter(int width, int height)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper, step: 1), Foe(EnemyKind.Widow, step: 2));
        battle.Charge = 3;
        var terminal = new ScriptedTerminal("а", "ч", "f", "", "q") { Width = width, Height = height };
        var view = new BattleView(hero, battle, 41, 1);
        int index = view.Choose(new Menu(terminal), 1);
        Assert.Contains("F Натиск", terminal.Frames[0]);
        Assert.Contains("Натиск ВКЛ", terminal.Frames[1]);
        Assert.DoesNotContain("Натиск ВКЛ", terminal.Frames[2]);
        Assert.Contains("Срыв ВКЛ", terminal.Frames[2]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[3]);
        Assert.Equal(Command.Empower(SkillId.SteelStrike, 1), view.Commands[index]);
        Assert.Equal(3, battle.Charge);
        Assert.False(battle.InterruptSpent);
    }

    [Fact]
    public void EmpowerIsConsumedOnceWhenConfirmedAndSurvivesTheNextForecast()
    {
        var run = EchoCheckpoint.Before(4);
        Assert.True(run.Play(new Decision.Enter(Route.Boss)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        var terminal = new ScriptedTerminal("f", "1", "q");
        int saved = 0;
        new BattleScreen(new Session(run, new Menu(terminal), () => saved++)).Open();
        Assert.Equal(1, saved);
        Assert.Equal(Command.Empower(SkillId.Basic), run.LastAction!.Command);
        Assert.Contains("Натиск · 1 х.", terminal.Frames[^1]);
        Assert.Equal(0, run.Battle!.Charge);
    }
}
