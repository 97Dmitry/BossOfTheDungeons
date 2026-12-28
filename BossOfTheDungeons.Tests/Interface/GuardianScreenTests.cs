using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GuardianScreenTests
{
    [Fact]
    public void HandbookAssassinNeedsTheFlaskBeforeInterruptingTheKiln()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Shadow;
        var run = new Expedition(kind, 100, Strategy.Tactical, ClassBuilds.For(kind, Ascendancy.Assassin))
            .Play(training: Training.Path);
        var book = new BattleReview(run, 24);
        var before = book.Turns[1].Before;
        var attack = Command.Interrupt(SkillId.DoubleStrike);
        var view = new BattleView(book.Hero, before, book.Seed, attack.Target, book.Turns[0], interrupt: true);
        var frame = Layout.Render(view.Build(), view.IndexOfAction(attack), 0, 120, 36, false).Text;
        Assert.Contains("×Вспышка", frame);
        Assert.Contains("!Набат", frame);
        Assert.Contains("Жизнь 74 → 0", frame);
        Assert.Contains("Мана 9 → 3", frame);
        var fatal = view.Combat.Preview(attack)!;
        Assert.Contains(fatal.Events, e => e.Kind == EventKind.EnemyStrike && e.Subject == 1 && e.Amount == 125);
        Assert.Equal(EventKind.WoundDamage, fatal.Events[^1].Kind);
        Assert.Equal(0, fatal.Next.Life);

        var cleansed = view.Combat.Preview(Command.Flask)!.Next;
        Assert.Equal((2, 208), (cleansed.Round, cleansed.Life));
        Assert.Empty(cleansed.Wounds.Active);
        var saved = new Combat(book.Hero, cleansed, book.Seed).Preview(attack)!.Next;
        Assert.Equal((239, 3), (saved.Life, saved.Mana));
        Assert.Equal(74, before.Life);
        Assert.False(before.InterruptSpent);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(80, 24)]
    [InlineData(120, 36)]
    public void CompareSetsFromCampAndSkillsWithoutChangingTheOriginal(int width, int height)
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
    [InlineData(true, false, 0)]
    [InlineData(false, true, 1)]
    public void AlternativeOpeningKeepsTheSkillButNeverRedirectsTheInterrupt(
        bool spent, bool defeated, int expectedTarget)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper, step: 1, life: defeated ? 0 : 500),
            Foe(EnemyKind.Widow, step: 2));
        battle.InterruptSpent = spent;
        var recorded = Command.Interrupt(SkillId.SteelStrike, 0);
        var view = new BattleView(hero, battle, 7, recorded.Target, review: true, interrupt: true);

        int selected = view.IndexOfAction(recorded);
        Assert.Equal(Command.Attack(SkillId.SteelStrike, expectedTarget), view.Commands[selected]);
        Assert.Equal(Command.Guard, view.Commands[view.IndexOfAction(Command.Guard)]);
        var details = BattleLog.Inspect(battle, view.Target, hero.Stats().Defense);
        Assert.Equal(spent, details.Any(line => line.Text.Contains("Срыв уже использован")));
        Assert.Equal(!spent, details.Any(line => line.Text.Contains("X добавит срыв")));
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
        Assert.Contains("!Тиски", frames[0]);
        Assert.Contains("Срыв ВКЛ", frames[1]);
        Assert.Contains("X отмена", frames[1]);
        Assert.Contains("×Тиски", frames[1]);
        Assert.Equal(frames[0], frames[2]);
        Assert.Equal(frames[1], frames[3]);
        Assert.Contains("Срыв 0/1", frames[4]);
        Assert.Equal(frames[4], frames[5]);
        Assert.Equal(command, run.LastAction!.Command);
        Assert.Equal(expected.Events, run.LastTurn!.Events);
        Assert.Equal(expected.Next.Mana, run.Battle!.Mana);
        Assert.True(run.Battle.InterruptSpent);
        Assert.Equal(1, saved);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void HeavySecondGuardianIsVisibleAndSwitchingTargetKeepsTheSelectedSkill(int width, int height)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper), Foe(EnemyKind.Widow, step: 2));
        var view = new BattleView(hero, battle, 7, 0);
        var terminal = new ScriptedTerminal("x", "", "d", "x", "ч", "")
        { Width = width, Height = height };
        int index = view.Choose(new Menu(terminal), 1);
        Assert.Equal(1, index);
        Assert.Equal(Command.Interrupt(SkillId.SteelStrike, 1), view.Commands[index]);
        Assert.Contains("!Укус", terminal.Frames[0]);
        Assert.Contains("Выберите хранителя", terminal.Frames[1]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[2]);
        Assert.Contains("×Укус", terminal.Frames[3]);
        Assert.DoesNotContain("×Укус", terminal.Frames[4]);
        Assert.Equal(terminal.Frames[3], terminal.Frames[5]);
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
        var battle = Fight(hero, Foe(EnemyKind.Widow, step: 2));
        var view = new BattleView(hero, battle, 17, 0);
        var terminal = new ScriptedTerminal("ч", "x", "0") { Width = width, Height = 16 };
        Assert.Equal(-1, view.Choose(new Menu(terminal), 1));
        Assert.Contains("↳ Отсечение", terminal.Frames[0]);
        Assert.Contains("Отсечение", terminal.Frames[1]);
        Assert.Contains("нужно", terminal.Frames[1]);
        Assert.Contains("×Укус", terminal.Frames[1]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[2]);
        Assert.False(battle.InterruptSpent);
        Assert.Equal(2, battle.Enemies[0].Step);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void FlaskShowsBothPendingMovesAfterCleansingWithoutSpendingTheInterrupt(int width)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Widow, step: 2), Foe(EnemyKind.Ringer, step: 2));
        battle.Wounds.Apply(Status.Poison, 1, 2);
        battle.Wounds.Apply(Status.Poison, 2, 3);
        var view = new BattleView(hero, battle, 17, 0);
        var page = view.Build();
        int flask = view.IndexOfAction(Command.Flask);
        string preview = Layout.Render(page, flask, 0, width, 16, false).Text;
        var after = Play(hero, battle, Command.Flask).Next;
        foreach (var enemy in battle.Enemies)
        {
            var move = Intent.Read(enemy, battle.Wounds);
            int oldDamage = move.Damage(view.Combat.Stats.Defense, battle.Wounds);
            int newDamage = Intent.Read(enemy, after.Wounds).Damage(view.Combat.Stats.Defense, after.Wounds);
            Assert.True(newDamage < oldDamage);
            Assert.Contains($"{move.Name} {oldDamage}→{newDamage}", preview);
            Assert.DoesNotContain($"{oldDamage}→{newDamage}", Layout.Render(page, 0, 0, width, 16, false).Text);
        }
        Assert.Equal(2, battle.Wounds.Active.Count);
        Assert.True(after.CanInterrupt(0));
        Assert.True(after.CanInterrupt(1));
        Assert.Equal(battle.Round, after.Round);
    }

    [Theory]
    [InlineData(Infusion.Ash, true)]
    [InlineData(Infusion.Mirror, false)]
    public void FlaskComparesTheKilnsOwnBurnEvenWhenAnInfusionMakesItStronger(Infusion infusion, bool burning)
    {
        var hero = Hero();
        Assert.True(hero.Infuse(infusion, 12));
        var battle = Fight(hero, Foe(EnemyKind.Kiln), Foe(EnemyKind.Widow, life: 0, step: 2));
        if (burning) battle.Enemies[0].Effects.Apply(Status.Burn, 2, 3);
        else battle.Wounds.Apply(Status.Burn, 2, 3);
        var view = new BattleView(hero, battle, 17, 0);
        var frame = Layout.Render(view.Build(), view.IndexOfAction(Command.Flask), 0, 42, 16, false);
        Assert.Contains(burning ? "поджог 11→8" : "поджог 8→11", frame.Text);
        Assert.DoesNotContain("Укус", frame.Text);
        Assert.Equal(burning, battle.Enemies[0].Stoked);
    }
}
