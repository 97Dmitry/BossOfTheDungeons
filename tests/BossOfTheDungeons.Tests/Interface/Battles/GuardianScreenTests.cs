using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GuardianScreenTests
{
    [Fact]
    public void CleansingBeforeAnInterruptPreventsDeathFromTheNextTickWithoutRevealingEnemyActions()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        var battle = Fight(hero, Foe(EnemyKind.Kiln), Foe(EnemyKind.Ringer)) with { Life = 5, Barrier = 0 };
        battle.Wounds.Apply(Status.Poison, 50, 2, nextAt: Initiative.Tick / 2);
        var command = Command.Interrupt(SkillId.DoubleStrike);
        var view = new BattleView(hero, battle, 17, 0, interrupt: true);
        var preview = view.Combat.Preview(command)!;
        Assert.True(preview.Next.Enemies[0].Marked);
        Assert.DoesNotContain(preview.Events, e => e.Kind is EventKind.EnemyMove or EventKind.WoundDamage);
        var frame = Layout.Render(view.Build(), view.IndexOfAction(command), 0, 120, 36, false).Text;
        Assert.Contains($"Мана {battle.Mana} → {preview.Next.Mana}", frame);
        Assert.DoesNotContain("!Набат", frame);

        var fatal = Play(hero, battle, command);
        Assert.Equal(EventKind.WoundDamage, fatal.Events[^1].Kind);
        Assert.Equal(0, fatal.Next.Life);
        var cleansed = view.Combat.Preview(Command.Flask)!.Next;
        Assert.Empty(cleansed.Wounds.Active);
        Assert.True(Play(hero, cleansed, command).Next.Life > 0);
        Assert.Equal(5, battle.Life);
        Assert.False(battle.InterruptSpent);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(80, 24)]
    [InlineData(120, 36)]
    public void InspectingBothSetsInCampAndSkillsPreservesTheActiveSet(int width, int height)
    {
        var run = EchoCheckpoint.Before();
        var hero = run.Hero;
        var original = hero.ActiveSet;
        var terminal = new ScriptedTerminal("а", "0", "f", "", "2", "1", "", "0", "а", "", "0", "q")
        { Width = width, Height = height };
        int saved = 0;
        new CampScreen(new Session(run, new Menu(terminal), () => saved++)).Open();

        var frames = terminal.Frames;
        Assert.Contains("F наборы", frames[0]);
        Assert.Contains("C контракт", frames[0]);
        Assert.Contains("Набор II · копия первого", frames[1]);
        Assert.Contains("Enter", frames[1]);
        Assert.Equal(frames[0], frames[2]);
        Assert.Equal(frames[1], frames[3]);
        Assert.Contains("Набор II", frames[4]);
        Assert.Contains("F наборы", frames[5]);
        Assert.Contains("Набор II", frames[8]);
        Assert.Contains("Набор I ", frames[9]);
        Assert.Contains("Набор II", frames[9]);
        Assert.Contains("смена: 1", frames[9]);
        Assert.Contains("Эхо + Бережливость", frames[9]);
        Assert.Contains("Набор I", frames[10]);
        Assert.Same(original, hero.ActiveSet);
        Assert.Equal(2, original.Supports(SkillId.SteelStrike).Length);
        Assert.Single(hero.ReserveSet!.Supports(SkillId.SteelStrike));
        Assert.Equal(3, saved);
        Assert.Equal(0, terminal.Remaining);
    }

    [Fact]
    public void SetShortcutIsUnavailableBeforeUnlock()
    {
        var run = EchoCheckpoint.Before(1);
        var terminal = new ScriptedTerminal("f", "2", "а", "q");
        int saved = 0;
        new CampScreen(new Session(run, new Menu(terminal), () => saved++)).Open();
        Assert.Equal(terminal.Frames[0], terminal.Frames[1]);
        Assert.Equal(terminal.Frames[2], terminal.Frames[3]);
        Assert.DoesNotContain(terminal.Frames, f => f.Contains("F наборы"));
        Assert.Null(run.Hero.ReserveSet);
        Assert.Equal(0, saved);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void ReserveShowsChangedSlotsAndManaShortageBeforeSwitching(int width)
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 1);
        run.Hero.GainExperience(1000);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Unlink(Support.Thrift)));
        Assert.True(run.Play(new Decision.Link(Support.Echo, SkillId.SteelStrike)));
        Assert.True(run.Play(new Decision.Link(Support.Leech, SkillId.SteelStrike)));
        Assert.True(run.Play(new Decision.BuySkill(SkillId.Plague)));
        Assert.True(run.Play(new Decision.SetSkill(2, SkillId.Plague)));
        Assert.True(run.Play(new Decision.SwitchSkills()));

        int decisions = run.History.Count, saved = 0;
        var terminal = new ScriptedTerminal("0") { Width = width, Height = 16 };
        SkillSets.Open(new Session(run, new Menu(terminal), () => saved++));
        string frame = Assert.Single(terminal.Frames);
        Assert.Contains("смена: 1, 3", frame);
        Assert.Contains("Стальной удар", frame);
        Assert.Contains("! Мана 8 > 7", frame);
        Assert.Contains("Споровый дождь", frame);
        Assert.Equal(1, run.Hero.ActiveSet.Number);
        Assert.Equal(decisions, run.History.Count);
        Assert.Equal(0, saved);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(80, 24)]
    [InlineData(120, 36)]
    public void OnlyConfirmingTheTargetedAttackSpendsTheCharge(int width, int height)
    {
        var run = EchoCheckpoint.Before(4);
        Assert.True(run.Play(new Decision.Enter(Route.Boss)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        var command = Command.Interrupt(SkillId.Basic);
        var expected = new Combat(run.Hero, run.Battle!, run.Seed).Preview(command)!;
        var terminal = new ScriptedTerminal("ч", "x", "x", "", "ч", "q")
        { Width = width, Height = height };
        int saved = 0;
        new BattleScreen(new Session(run, new Menu(terminal), () => saved++)).Open();

        var frames = terminal.Frames;
        Assert.Contains("X Срыв −2 м.", frames[0]);
        Assert.DoesNotContain("!Тиски", frames[0]);
        Assert.Contains("Срыв ВКЛ", frames[1]);
        Assert.Contains("X отмена", frames[1]);
        Assert.DoesNotContain("×Тиски", frames[1]);
        Assert.Equal(frames[0], frames[2]);
        Assert.Equal(frames[1], frames[3]);
        Assert.Contains("Срыв 0/1", frames[4]);
        Assert.Equal(frames[4], frames[5]);
        Assert.Equal(command, run.LastAction!.Command);
        Assert.Equal(expected.Events, run.LastTurn!.Events.Take(expected.Events.Count));
        Assert.Equal(expected.Next.Mana, run.Battle!.Mana);
        Assert.True(run.Battle.InterruptSpent);
        Assert.Equal(1, saved);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 1)]
    public void AlternativeOpeningKeepsTheSkillButNeverRedirectsTheInterrupt(
        bool spent, bool defeated, int expectedTarget)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper, life: defeated ? 0 : 500),
            Foe(EnemyKind.Widow));
        battle.InterruptSpent = spent;
        var recorded = Command.Interrupt(SkillId.SteelStrike, 0);
        var view = new BattleView(hero, battle, 7, recorded.Target, review: true, interrupt: true);

        int selected = view.IndexOfAction(recorded);
        Assert.Equal(Command.Attack(SkillId.SteelStrike, expectedTarget), view.Commands[selected]);
        Assert.Equal(Command.Guard, view.Commands[view.IndexOfAction(Command.Guard)]);
        var details = BattleLog.Inspect(battle, view.Target, hero.Stats());
        Assert.Equal(!spent, details.Any(line => line.Text.Contains("X · метка")));
        Assert.Equal(!spent, view.Build().Shortcuts.Contains(Key.X));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void SwitchingGuardiansKeepsTheSelectedSkillAndAimsTheMarkAtTheNewTarget(int width, int height)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper), Foe(EnemyKind.Widow));
        var view = new BattleView(hero, battle, 7, 0);
        var terminal = new ScriptedTerminal("x", "d", "x", "ч", "")
        { Width = width, Height = height };
        int index = view.Choose(new Menu(terminal), 1);
        Assert.Equal(1, index);
        Assert.Equal(Command.Interrupt(SkillId.SteelStrike, 1), view.Commands[index]);
        Assert.Contains("Срыв ВКЛ", terminal.Frames[1]);
        Assert.Contains("Срыв ВКЛ", terminal.Frames[2]);
        Assert.DoesNotContain("Срыв ВКЛ", terminal.Frames[3]);
        Assert.Equal(terminal.Frames[2], terminal.Frames[4]);
        var forecast = view.Combat.Preview(view.Commands[index])!;
        Assert.False(forecast.Next.Enemies[0].Marked);
        Assert.True(forecast.Next.Enemies[1].Marked);
        Assert.DoesNotContain(forecast.Events, e => e.Kind == EventKind.EnemyMove);
        Assert.All(battle.Enemies, enemy => Assert.False(enemy.Marked));
        Assert.Equal(0, terminal.Remaining);
        Assert.False(battle.InterruptSpent);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void PreviewShowsTheCostOfMissingAReactionAndDoesNotAdvanceTheEnemy(int width)
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        hero.GainExperience(2000);
        Assert.True(hero.Specialize(Ascendancy.Assassin, Dungeon.BossInterval));
        Assert.True(hero.Link(Support.OnCritical, SkillId.Harvest));
        var battle = Fight(hero, Foe(EnemyKind.Widow));
        var view = new BattleView(hero, battle, 17, 0);
        var terminal = new ScriptedTerminal("ч", "x", "0") { Width = width, Height = 16 };
        Assert.Equal(-1, view.Choose(new Menu(terminal), 1));
        Assert.Contains("↳ Отсечение", terminal.Frames[0]);
        Assert.Contains("Отсечение", terminal.Frames[1]);
        Assert.Contains("нужно", terminal.Frames[1]);
        Assert.Contains("Срыв ВКЛ", terminal.Frames[1]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[2]);
        Assert.False(battle.InterruptSpent);
        Assert.Equal(0, battle.Enemies[0].TurnsTaken);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void CleansingPreservesBothInterruptTargetsAndDoesNotAdvanceTheClock(int width)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Widow), Foe(EnemyKind.Ringer));
        battle.Wounds.Apply(Status.Poison, 1, 2);
        battle.Wounds.Apply(Status.Poison, 2, 3);
        var view = new BattleView(hero, battle, 17, 0);
        var page = view.Build();
        int flask = view.IndexOfAction(Command.Flask);
        string preview = Layout.Render(page, flask, 0, width, 16, false).Text;
        Assert.Contains("снято 2", preview);
        Assert.DoesNotContain("снято 2", Layout.Render(page, 0, 0, width, 16, false).Text);
        var after = Play(hero, battle, Command.Flask).Next;
        Assert.Equal(2, battle.Wounds.Active.Count);
        Assert.Empty(after.Wounds.Active);
        Assert.True(after.CanInterrupt(0));
        Assert.True(after.CanInterrupt(1));
        Assert.Equal(battle.Time, after.Time);
        Assert.Equal(battle.HeroReadiness, after.HeroReadiness);
        Assert.All(after.Enemies, enemy => Assert.Equal(0, enemy.TurnsTaken));
    }

    [Theory]
    [InlineData(Infusion.Ash, true)]
    [InlineData(Infusion.Mirror, false)]
    public void FlaskPreviewShowsTheChangeToTheKilnsFireAndSkipsTheFallen(Infusion infusion, bool burning)
    {
        var hero = Hero();
        Assert.True(hero.Infuse(infusion, 12));
        var battle = Fight(hero, Foe(EnemyKind.Kiln), Foe(EnemyKind.Widow, life: 0));
        if (burning) battle.Enemies[0].Effects.Apply(Status.Burn, 2, 3);
        else battle.Wounds.Apply(Status.Burn, 2, 3);
        var view = new BattleView(hero, battle, 17, 0);
        var frame = Layout.Render(view.Build(), view.IndexOfAction(Command.Flask), 0, 42, 16, false);
        Assert.Contains(burning ? "погашено 1" : "поджог ×1", frame.Text);
        var after = view.Combat.Preview(Command.Flask)!.Next;
        Assert.Equal(!burning, after.Enemies[0].Stoked);
        Assert.Empty(after.Enemies[1].Effects.Active);
        Assert.Equal(burning, battle.Enemies[0].Stoked);
    }
}
