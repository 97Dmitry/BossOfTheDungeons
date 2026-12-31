using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class RunModeScreenTests
{
    private MemoryCampaignStore Store { get; } = new();

    private List<string> Play(int width, int height, params string[] keys)
    {
        var terminal = new ScriptedTerminal(keys) { Width = width, Height = height };
        Assert.Equal(0, new Game(new Menu(terminal), Store, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        Assert.All(terminal.Frames, frame =>
        {
            string[] lines = frame.Split('\n');
            Assert.Equal(height, lines.Length);
            Assert.All(lines, line => Assert.True(line.Length < width));
        });
        return terminal.Frames;
    }

    [Fact]
    public void WorkshopCanOpenWithoutAnExistingCampaignOrSaveStore()
    {
        foreach (bool save in new[] { false, true })
        {
            var terminal = new ScriptedTerminal(save ? "8" : "5") { Width = 42, Height = 16 };
            var game = new Game(new Menu(terminal), save ? Store : null, 37);
            Assert.Equal(0, game.Run());
            Assert.True(game.Workshop);
            Assert.Null(game.NetworkHost);
            Assert.Null(Store.Read());
        }
    }

    [Fact]
    public void MainMenuOffersTheThreeStartsWithoutChangingTheUsualPath()
    {
        Assert.Equal(["Новый поход", "Полевой справочник", "Испытания", "Одна жизнь", "Хроника", "Создать игру", "Подключиться", "Мастерская залов", "Выйти"],
            TitleScreen.Start(null, 37, true).Options.Select(o => o.Label));
        Assert.DoesNotContain(TitleScreen.Start(null, 37, false).Options, o => o.Label == "Хроника");
        Play(42, 16, "3", "0", "4", "0", "q");
        Assert.Null(Store.Read());
        Play(42, 16, "1", "3", "Мира", "q");
        Assert.Equal("Мира", Store.Read()!.Hero.Name);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void NoFlaskIsExplainedOnStartInCampAndOnNumberedBattleChoice(int width, int height)
    {
        var frames = Play(width, height, "3", "1", "1", "Дозор", "e", "5", "q");
        Assert.Contains("Без фляги", frames[1]);
        Assert.Contains("Победить хранителя 16-го этажа", frames[2]);
        Assert.Contains("Победить хранителя 16-го этажа", frames[4]);
        Assert.Contains("Без фляги", frames[^1]);
        Assert.DoesNotContain("без траты хода", frames[^1]);
        var run = Store.Read()!;
        Assert.Single(run.History);
        Assert.Equal(Character.MaxFlasks, run.Battle!.Flasks);
        var review = new BattleView(run.Hero, run.Battle, run.Seed, 0, review: true);
        int flask = review.IndexOfAction(Command.Flask);
        Assert.Contains("Без фляги", review.Build().Options[flask].Blocked);
        Assert.Null(review.Combat.Preview(Command.Flask));
    }

    [Fact]
    public void StartAndClassSelectionExplainTheChronicleBeforeTheFirstSave()
    {
        const string file = "/tmp/записи\n/run.sqlite";
        var run = Campaign.Start("Дозор", CharacterClassEnum.Mage, 7);
        foreach (var page in new[]
        {
            TitleScreen.Start(null, 37, true, file),
            TitleScreen.Start(run, 37, true, file),
            TitleScreen.Classes(37, default, file),
            TitleScreen.Classes(37, new RunRules(RunMode.OneLife), file),
            TitleScreen.Classes(37, TitleScreen.Challenge(0), file)
        })
        {
            string body = string.Join(" ", page.Details(0).Select(l => l.Text));
            Assert.Contains("В Хронике останутся имя и класс героя, сид, режим, итог, открытия и рекорды.", body);
            Assert.Contains("/tmp/записи�/run.sqlite", body);
            var view = Layout.Render(page, 0, 0, 42, 16, false);
            var lines = Enumerable.Range(0, view.MaxScroll + 1)
                .SelectMany(i => Layout.Render(page, 0, i, 42, 16, false).Text.Split('\n'));
            Assert.Contains(lines, line => line.Contains("run.sqlite"));
        }
    }

    [Fact]
    public void BothSetsExplainWhyTheThreeReactionsAreUnavailable()
    {
        var rules = new RunRules(RunMode.Challenge, ChallengeId.SelfReliant);
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 37, rules);
        run.Hero.GainExperience(10000);
        for (int set = 1; set <= 2; set++)
        {
            Assert.Equal(set, run.Hero.ActiveSet.Number);
            var links = run.Hero.Links.ToArray();
            var terminal = new ScriptedTerminal("1", "10", "11", "12", "q") { Width = 42, Height = 16 };
            var session = new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint"));
            new SkillScreen(session).Open();
            Assert.Equal(0, terminal.Remaining);
            Assert.All(terminal.Frames.TakeLast(3), frame =>
            {
                Assert.Contains("Своими руками", frame);
                Assert.Contains("запрещает", frame);
                Assert.DoesNotContain("После привязки", frame);
            });
            Assert.Equal(links, run.Hero.Links.ToArray());
            if (set == 1) Assert.True(run.Play(new Decision.SwitchSkills()));
        }
        var frames = Play(76, 16, "3", "2", "1", "Дозор", "2", "1", "10", "4", "1", "q");
        Assert.Contains("Пройти 24-й этаж", frames[4]);
        Assert.Contains("Своими руками", frames[^3]);
        var saved = Store.Read()!;
        Assert.Equal(rules, saved.Rules);
        Assert.Equal([new Decision.Unlink(Support.Thrift), new Decision.Link(Support.Fan, SkillId.SteelStrike)], saved.History);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EncyclopediaIsReachableByMenuAndShortcutAndDoesNotAdvanceTheCampaign(bool atlas)
    {
        var run = atlas ? AtlasCheckpoint.Open() : Campaign.Start("Дозор", CharacterClassEnum.Mage, 7);
        var before = run.History.ToArray();
        var terminal = new ScriptedTerminal("10", "0", "r", "0", "q") { Width = 42, Height = 16 };
        var session = new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint"));
        new CampScreen(session).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(before, run.History);
        Assert.Contains("Энциклопедия", terminal.Frames[1]);
        Assert.Contains("Энциклопедия", terminal.Frames[3]);
    }

    private static Campaign OneLifeAtlas()
    {
        var source = AtlasCheckpoint.Open();
        var run = Campaign.Start(source.Hero.Name, source.Hero.Class, source.Seed, new RunRules(RunMode.OneLife));
        foreach (var action in source.History) Assert.True(run.Play(action));
        return run;
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void OneLifeKeepsTheBreachAtNumberTwoAndAllowsBanking(int width, int height)
    {
        var start = Play(width, height, "4", "1", "Тора", "q");
        Assert.Contains("Взять первую корону Атласа", start[^1]);
        Assert.True(Store.Read()!.Rules.OneLife);
        var run = OneLifeAtlas();
        Store.Write(run);
        var preview = Play(width, height, "1", "1", "1", "3", "1", "q");
        Assert.Contains("Взять первую корону Атласа", preview[1]);
        Assert.Contains("только Пролом", preview[^1]);
        Assert.DoesNotContain("За бой:", preview[^1]);
        Assert.Equal(run.History, Store.Read()!.History);
        Play(width, height, "1", "1", "1", "3", "2", "q");
        var saved = Store.Read()!;
        Assert.True(saved.Battle!.Room.Visit!.Peril);
        Assert.True(saved.Atlas!.CurrentRoute.Direct);
        AtlasCheckpoint.Finish(saved);
        Store.Write(saved);
        var branch = Play(width, height, "1", "1", "3", "2", "1", "q");
        Assert.Contains("Литейная 2/2", branch[1]);
        Assert.Contains("Волна −", branch[1]);
        Assert.Contains("только Пролом", branch[2]);
        Assert.Contains("Убежище", branch[^1]);
        var back = Store.Read()!;
        Assert.Equal(run.Hero.Gold + saved.Atlas.Cargo.Gold, back.Hero.Gold);
        Assert.Equal(CampaignState.Camp, back.State);
        Assert.Empty(back.Atlas!.Seals);
    }

    private static Campaign BeforeHeart()
    {
        var run = OneLifeAtlas();
        var route = new AtlasRoute(Direct: true);
        Assert.True(run.Play(new Decision.Venture(District.Foundry, true, route)));
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Extract()));
        foreach (var district in new[] { District.Foundry, District.Gardens, District.Observatory })
        {
            Assert.True(run.Play(new Decision.Venture(district, true, route)));
            AtlasCheckpoint.Finish(run);
            Assert.True(run.Play(new Decision.Venture(district, true)));
            AtlasCheckpoint.Finish(run);
        }
        Assert.True(run.Atlas!.HeartOpen);
        return run;
    }

    [Fact]
    public void FirstCrownGoesStraightToTheFinalResults()
    {
        var played = BeforeHeart();
        Assert.True(played.Play(new Decision.Venture(District.Heart, true)));
        AtlasCheckpoint.Finish(played);
        Assert.Equal(CampaignState.Victory, played.State);
        var run = played.Restart();
        foreach (var decision in played.History.SkipLast(1)) Assert.True(run.Play(decision));
        Store.Write(run);
        var command = Assert.IsType<Decision.Act>(played.History[^1]).Command;
        var view = new BattleView(run.Hero, run.Battle!, run.Seed, 0);
        int key = view.IndexOfAction(command) + 1;
        Assert.True(key > 0);
        var keys = new List<string> { "1" };
        if (command.Kind == ActionKind.Interrupt) keys.Add("x");
        if (command.Kind == ActionKind.Empower) keys.Add("f");
        var frames = Play(120, 36, [.. keys, key.ToString(), "q"]);
        Assert.Contains("Победа · Одна жизнь", frames[^1]);
        Assert.Contains("Первая корона Атласа", frames[^1]);
        Assert.Contains("Повторить поход", frames[^1]);
        Assert.DoesNotContain("Круг 2", frames[^1]);
        Assert.DoesNotContain("Убежище", frames[^1]);
        Assert.Equal(played.History, Store.Read()!.History);
        var book = Store.ReadChronicle();
        var result = Assert.Single(book.Records);
        Assert.True(result.Map.Direct);
        Assert.Equal(Stake.Breach, result.Group.Stake);
        Assert.True(result.Group.Start.Rules.OneLife);
        Assert.Equal(played.ElapsedTicks, result.Ticks);
        Assert.True(book.Achievements.SetEquals([Achievement.OneLife, Achievement.Crown]));
    }

    [Fact]
    public void OpeningDefeatInTheHeartEndsOneLifeWithoutOfferingARefuge()
    {
        var run = BeforeHeart();
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        Store.Write(run);
        var frames = Play(76, 16, "1", "1", "4", "1", "2", "q");
        Assert.Contains("только Пролом", frames[^2]);
        Assert.Contains("Герой пал · Одна жизнь", frames[^1]);
        Assert.Contains("Взять первую корону Атласа", frames[^1]);
        Assert.DoesNotContain("Убежище", frames[^1]);
        Assert.DoesNotContain("восстановлены", frames[^1]);
        Assert.Equal(CampaignState.Fallen, Store.Read()!.State);
    }

    [Theory]
    [InlineData(ChallengeId.NoFlask, 78000)]
    [InlineData(ChallengeId.SelfReliant, 78002)]
    public void GoalOffersReviewAndRetryButNeverAnotherFloor(ChallengeId challenge, int seed)
    {
        var rules = new RunRules(RunMode.Challenge, challenge);
        var build = BuildPairs.For(CharacterClassEnum.Warrior, Ascendancy.Berserker).A.Plan;
        var game = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, build, rules: rules)
        { IgnoreUniques = true, Forge = new ForgeStrategy() };
        var run = game.Play(training: Training.Path);
        Assert.Equal(CampaignState.Victory, run.State);
        Store.Write(run);
        var result = Play(75, 16, "1", "2", "1", "q");
        Assert.Contains("Победа · " + rules.Name, result[1]);
        Assert.Contains(rules.Goal, result[1]);
        Assert.Contains("Разбор боёв", result[1]);
        Assert.Contains("Повторить поход", result[1]);
        Assert.Contains($"Тактов: {run.ElapsedTicks}", result[1]);
        Assert.DoesNotContain("Открыть Атлас", result[1]);
        Assert.DoesNotContain("Войти в Эхо", result[1]);
        Assert.Equal(run.History, Store.Read()!.History);
        var retry = Play(120, 36, "1", "2", "2", "3", "Мира", "q");
        Assert.Contains(rules.Goal, retry[^1]);
        var fresh = Store.Read()!;
        Assert.Equal(seed, fresh.Seed);
        Assert.Equal(rules, fresh.Rules);
        Assert.NotEqual(run.AttemptId, fresh.AttemptId);
        Assert.Equal(CharacterClassEnum.Mage, fresh.Hero.Class);
        Assert.Empty(fresh.History);
    }
}
