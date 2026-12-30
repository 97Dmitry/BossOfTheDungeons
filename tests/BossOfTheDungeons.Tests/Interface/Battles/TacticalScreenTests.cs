using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class TacticalScreenTests
{
    private static Character Warrior() => Campaign.Start("Дозор", CharacterClassEnum.Warrior, 1).Hero;

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ScoutingAndInterruptNeverRevealTheGuardiansNextMove(int width, int height)
    {
        var hero = Warrior();
        var room = new Dungeon(4, Route.Boss, [], [Foe(EnemyKind.Keeper)]);
        var scouting = new Panel();
        CampScreen.AppendThreats(scouting, hero, room);
        Assert.DoesNotContain(scouting, line => line.Text.Contains("Сейчас и далее") || line.Text.Contains("начнётся с"));
        Assert.Contains(scouting, line => line.Text.Contains("Инициатива 8,50"));
        Assert.Contains(scouting, line => line.Text.Contains("излом на 2 такта"));
        var battle = Combat.Open(hero, Battle.Begin(hero, room), 7);
        var terminal = new ScriptedTerminal("x", "x", "0") { Width = width, Height = height };
        var view = new BattleView(hero, battle, 7, 0);
        Assert.Equal(-1, view.Choose(new Menu(terminal), 0));
        Assert.Contains("X Срыв", terminal.Frames[0]);
        Assert.Contains("Срыв ВКЛ", terminal.Frames[1]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[2]);
        Assert.All(terminal.Frames, f => Assert.DoesNotContain("Раскол", f));
        Assert.False(battle.InterruptSpent);

        var page = new BattleView(hero, battle, 7, 0, interrupt: true).Build();
        Assert.Contains(page.Details(0), line => line.Text.Contains("Метка срыва"));
        Assert.DoesNotContain(page.Details(0), line => line.Text.Contains("следующем ходу"));
        var color = Layout.Render(page, 0, 0, width, height, true).Text;
        // A different AI roll for the same visible encounter must not change the preview.
        battle.Enemies[0].TurnsTaken++;
        var alternative = new BattleView(hero, battle, 7, 0, interrupt: true).Build();
        Assert.Equal(color, Layout.Render(alternative, 0, 0, width, height, true).Text);
        Assert.Equal(page.Shortcuts, alternative.Shortcuts);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void HoundAppearsInTheLogBeforeTheFirstInputAndTheWaveUsesClockTime(int width, int height)
    {
        var hero = Warrior();
        var visit = new Crossing(District.Foundry, 1, 1, true, 0, new Rewards(0, 0, 0, 0, []));
        var room = new Dungeon(25, Route.Treasury, [], [Foe(EnemyKind.Hound)]) { Visit = visit };
        var battle = Combat.Open(hero, Battle.Begin(hero, room), 1);
        var strike = Assert.Single(battle.OpeningEvents, e => e.Kind == EventKind.EnemyStrike);
        var view = new BattleView(hero, battle, 1, 0);
        var page = view.Build();
        var frame = Layout.Render(page, 0, 0, width, height, false).Text;
        Assert.Contains($"До хода · Костяной пёс наносит вам {strike.Amount}", frame);
        Assert.Contains("До волны 1,888 т.", frame);
        Assert.Contains("И 12,00", frame);
        Assert.Contains("И 9,00", frame);
        Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width));
        Assert.Contains(page.Details(page.Options.Count - 1), l => l.Text.Contains("наносит вам"));
        Assert.DoesNotContain(page.Details(0), l => l.Text.Contains("наносит вам"));
        Assert.Equal(1112, battle.Time);
    }

    [Theory]
    [InlineData(Keepsake.None, 1)]
    [InlineData(Keepsake.None, 2)]
    [InlineData(Keepsake.None, 3)]
    [InlineData(Keepsake.Lens, 1)]
    public void FlaskRechargeHintAccountsForTheLens(Keepsake keepsake, int remaining)
    {
        var hero = Warrior();
        hero.Keepsake = keepsake;
        var battle = Fight(hero, Foe()) with { Flasks = 1, KillsToCharge = remaining };
        var view = new BattleView(hero, battle, 7, 0);
        int flask = Array.IndexOf(view.Commands, Command.Flask);
        var details = view.Build().Details(flask);
        if (keepsake == Keepsake.Lens)
        {
            Assert.Contains(details, l => l.Text.Contains("С Линзой убийства не пополняют флягу."));
            Assert.DoesNotContain(details, l => l.Text.Contains("до заряда фляги"));
        }
        else Assert.Contains(details, l => l.Text == $"Убийств до заряда фляги · {remaining}");
    }

    [Fact]
    public void ProvocationLocksBothArrowsAndSelectionFromInspection()
    {
        var hero = Warrior();
        var battle = Fight(hero, Foe(EnemyKind.Oracle), Foe(EnemyKind.Guard));
        battle.Provoker = 1;
        var view = new BattleView(hero, battle, 7, 0);
        Assert.Equal(1, view.Target);
        view.Adjust(0, -1);
        Assert.Equal(1, view.Target);
        var terminal = new ScriptedTerminal("1", "0", "0", "d", "1");
        var menu = new Menu(terminal);
        view.Inspect(menu);
        Assert.Equal(1, view.Target);
        view.Inspect(menu);
        Assert.Equal(-1, view.Choose(menu, 0));
        Assert.Null(view.Build().Options[0].Blocked);
        Assert.NotNull(view.Combat.Preview(view.Commands[0]));
        Assert.Null(view.Combat.Preview(Command.Flask)!.Next.Provoker);
        Assert.Equal(1, battle.Provoker);
        Assert.Equal(0, view.Choose(menu, 0));
        Assert.Equal(1, view.Commands[0].Target);
        Assert.Contains("Провокация", terminal.Frames[^1]);
    }

    [Fact]
    public void InspectionShowsActiveSupportPhaseAndIndependentSlowTimers()
    {
        var hero = Warrior();
        var battle = Fight(hero, Foe(EnemyKind.Revenant), Foe(EnemyKind.Oracle));
        battle.Time = 1500;
        var ally = battle.Enemies[0];
        ally.AllySource = 1;
        ally.AidUntil = 2500;
        ally.Slows.Apply(10, 3000);
        ally.Slows.Apply(20, 2000);
        var content = BattleLog.Inspect(battle, 0, hero.Stats());
        Assert.Contains(content, l => l.Text.Contains("Слепой оракул") && l.Text.Contains("+25%") && l.Text.Contains("1 т."));
        Assert.Contains(content, l => l.Text.Contains("−20%") && l.Text.Contains("0,5 т."));
        Assert.Contains(content, l => l.Text.Contains("−10%") && l.Text.Contains("1,5 т."));

        var kiln = Foe(EnemyKind.Kiln) with { Enraged = true, ThirdPhase = true, BoostUntil = 1000 };
        var details = BattleLog.Inspect(Fight(hero, kiln), 0, hero.Stats());
        Assert.Contains(details, l => l.Text.Contains("Фаза III"));
        Assert.Contains(details, l => l.Text.Contains("Жар") && l.Text.Contains("×1,25"));
    }

    [Fact]
    public void SteadyStrideShowsTheAdjustedSlowOnTheHeroAndInTheLog()
    {
        var hero = Hero();
        hero.GainExperience(1000);
        Assert.True(hero.Learn(Talent.Fleet));
        Assert.True(hero.Learn(Talent.SteadyStride));
        var initial = Opening(hero, Foe(EnemyKind.Oracle));
        var battle = Enumerable.Range(0, 100).Select(seed => Combat.Open(hero, initial, seed))
            .First(b => b.OpeningEvents.Any(e => e.ExecutedMove == Move.Slow));
        Assert.Equal(20, battle.Slows.Percent);
        Assert.Equal(Initiative.Calculate(9.3f, 15), battle.HeroInitiative);
        Assert.Equal(15, Assert.Single(battle.OpeningEvents, e => e.Kind == EventKind.Slowed).Amount);
        var view = new BattleView(hero, battle, 1, 0);
        var page = view.Build();
        var log = new Panel();
        BattleLog.Opening(log, battle);
        Assert.Contains(log, l => l.Text.Contains("замедление −15%"));
        Assert.Contains(page.Details(view.Commands.Length), l => l.Text.Contains("Замедление −15%"));
        foreach (int width in new[] { 75, 120 })
            Assert.Contains("Замедление −15%", Layout.Render(page, 0, 0, width, 24, false).Text);
    }

    [Theory]
    [InlineData(true, 5, 0)]
    [InlineData(false, 0, 0)]
    [InlineData(false, 1, 1)]
    [InlineData(false, 5, 2)]
    public void SiphonReportsOnlyManaActuallyTaken(bool guarded, int mana, int lost)
    {
        var hero = Hero();
        // Even at zero mana, a previous resonance makes Siphon worthwhile in phase III.
        var bell = Foe(EnemyKind.Ringer) with { Enraged = true, ThirdPhase = true, Health = 125, Resonated = mana == 0 };
        var initial = Opening(hero, bell) with { Guarded = guarded, Mana = mana };
        var battle = Enumerable.Range(0, 100).Select(seed => Combat.Open(hero, initial, seed))
            .First(b => b.OpeningEvents.Any(e => e.ExecutedMove == Move.Siphon));
        Assert.Equal(mana - lost, battle.Mana);
        var log = new Panel();
        BattleLog.Opening(log, battle);
        Assert.Contains(log, l => l.Text.EndsWith("· Сглаз"));
        if (lost == 0) Assert.DoesNotContain(log, l => l.Text.Contains("мана", StringComparison.OrdinalIgnoreCase));
        else Assert.Contains(log, l => l.Text.Contains($"ваша мана −{lost}"));
    }

    [Fact]
    public void ComparisonStopsAtOneActionEvenWhenTheHistoryContainsMore()
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 37);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        var review = new BattleReview(run, 1);
        Assert.Contains(review.Turns[0].Result.Events, e => e.Kind == EventKind.EnemyMove);
        var journal = new ScriptedTerminal("w", "0") { Height = 36 };
        Chronicle.ShowTurns(review, new Menu(journal));
        Assert.Contains("Ваше действие", journal.Frames[^1]);
        Assert.Contains("Затем в бою", journal.Frames[^1]);
        var terminal = new ScriptedTerminal("1", "0", "0");
        Chronicle.Compare(review, review.Turns[0], new Menu(terminal));
        string report = terminal.Frames[1];
        Assert.Contains("Только свои действия", report);
        Assert.DoesNotContain("Проверить ход", report);
        Assert.DoesNotContain("наносит вам", report);
        Assert.Equal(0, terminal.Remaining);
    }

    [Fact]
    public void DefeatShowsOnlyTheRecordedDamage()
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Mage, 7);
        while (run.State == CampaignState.Camp)
        {
            Assert.True(run.Play(new Decision.Enter(Dungeon.Routes(run.Depth)[^1])));
            while (run.Battle is { } battle)
            {
                int target = battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
                Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
            }
        }
        Assert.Equal(CampaignState.Fallen, run.State);
        var review = new BattleReview(run, run.Depth);
        var terminal = new ScriptedTerminal("0") { Height = 36 };
        DefeatScreen.Open(review, new Menu(terminal));
        string report = Assert.Single(terminal.Frames);
        Assert.Contains("фактический исход", report);
        Assert.DoesNotContain("выхода нет", report);
        Assert.DoesNotContain("можно было выжить", report);
        Assert.DoesNotContain("вариантов", report, StringComparison.OrdinalIgnoreCase);
    }
}
