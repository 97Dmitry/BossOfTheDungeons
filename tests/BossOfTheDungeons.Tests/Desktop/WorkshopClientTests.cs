using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Infrastructure.Workshop;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class WorkshopClientTests
{
    private static string Example()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BossOfTheDungeons.sln"))) root = root.Parent;
        return Path.Combine(root!.FullName, "examples", "two-doors.json");
    }

    [Theory]
    [InlineData("--mod")]
    [InlineData("--mod a --save run.sqlite")]
    [InlineData("--review a --mod a")]
    [InlineData("--mod a --host internet --save group.sqlite")]
    [InlineData("--adr https://example.net --mod a --recover group.sqlite")]
    [InlineData("--host internet --mod a --record mod.botd")]
    [InlineData("--adr https://example.net --edit a")]
    [InlineData("--mod a --mod b")]
    [InlineData("--mod a --expedition https://example.net --key-file key")]
    [InlineData("--standings https://example.net --mod a")]
    [InlineData("--demo --mod a")]
    [InlineData("--mod a --demo")]
    [InlineData("--record attempt.json")]
    [InlineData("--record attempt.json --mod a --capture room.png")]
    [InlineData("--mod a --record a --record b")]
    public void IsolatedModeCannotOpenAnotherRun(string parameters) =>
        Assert.Null(Launch.Parse(parameters.Split(' ')));

    [Fact]
    public void CaptureOpensTheEditorWithoutEnteringTheHall()
    {
        var launch = Launch.Parse(["--mod", Example(), "--seed", "-901", "--still", "--mute", "--capture", "room.png"])!;
        Assert.False(launch.Save);
        using var client = new GameClient(launch);
        Assert.True(client.Still);
        Assert.Null(client.Network);
        Assert.Null(client.Solo);
        Assert.Equal(-901, client.Browser!.Seed);
        Assert.Null(client.Browser.Run);
        Assert.Equal(2, client.Browser.Current.Exits.Length);
    }

    [Fact]
    public void ExportRequiresACompletedTrialAndProducesAReplayableRecording()
    {
        var root = Directory.CreateTempSubdirectory("botd-workshop-window-");
        try
        {
            string path = Path.Combine(root.FullName, "Проба.json");
            var launch = Launch.Parse(["--mod", Example(), "--record", path])!;
            using var client = new GameClient(launch);
            var editor = client.Browser!;
            editor.Confirm();
            Assert.True(client.Flush());
            Assert.False(File.Exists(path));
            for (int i = 0; i < 30 && editor.Orders != null; i++) editor.Confirm();
            editor.Select(1);
            editor.Confirm();
            Assert.True(editor.Run!.Finished);
            var after = editor.Run.Hero;
            editor.Back();
            editor.Back();
            client.Poll();
            Assert.True(client.Exiting);
            Assert.True(client.Flush());
            var replay = WorkshopRecording.Replay(path, editor.Pack);
            Assert.True(replay.Finished);
            Assert.Equal(after.Shards, replay.Hero.Shards);
            Assert.Equal(after.Health, replay.Hero.Health);
            Assert.Throws<IOException>(() => new GameClient(launch));
            Assert.Single(root.GetFiles());
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void ACustomGroupOfGuardiansDoesNotPromiseInheritance()
    {
        var hall = ExamplePack().Start with
        {
            Enemies = [new(EnemyKind.Keeper, 40, 1), new(EnemyKind.Widow, 40, 1), new(EnemyKind.Gardener, 40, 1)],
            Exits = [ExamplePack().Find("fork").Exits[0]]
        };
        var run = new WorkshopRun(new HallPack("a", "Стражи", new string('0', 64), hall.Id, [hall]), 37);
        var shot = Assert.IsType<BossEntrance>(BossEntrance.From(run.Battle, run.Hero.Class));
        Assert.Equal(3, shot.Guardians);
        Assert.Contains("Срыв", shot.Hint);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ChoosingADoorPaysItsGoldAndRestartRestoresEnemyHealth(int exit)
    {
        using var client = new GameClient(Launch.Parse(["--mod", Example()])!);
        var browser = client.Browser!;
        var controls = new Controls();
        var bounds = Stage.Fit(1440, 810);
        controls.BeginInput(client);
        void Key(Keys key)
        {
            controls.Read(client, bounds, new KeyboardState(key), default, true, default);
            controls.Read(client, bounds, default, default, true, default);
            client.Poll();
        }

        Assert.Equal(37, browser.Seed);
        Key(Keys.Enter);
        var run = browser.Run!;
        var battle = run.Battle;
        var pack = browser.Pack;
        Key(Keys.F5);
        Assert.Same(pack, browser.Pack);
        Key(Keys.D2);
        Assert.Equal(SkillId.SteelStrike, browser.Orders!.Action(browser.Selected).Skill);
        Assert.Equal("[!] Часовой", browser.EncounterTitle);
        Assert.Empty(browser.RewardTitle);
        var predicted = browser.Orders.Choices[browser.Selected].Forecast!;
        Assert.Same(battle, run.Battle);
        Key(Keys.Enter);
        // The forecast stops before initiative advances and bleeding can tick.
        Assert.NotEmpty(predicted.Events);
        Assert.Equal(predicted.Events, run.LastAction!.Result.Events.Take(predicted.Events.Count));
        Assert.Same(run.LastAction.Result.Next, run.Battle);
        Key(Keys.D1);
        for (int i = 0; i < 30 && !run.Battle.Over; i++) Key(Keys.Enter);
        Assert.True(run.Battle.Won);
        Assert.False(run.Finished);
        var prize = browser.Current.Exits[exit].RewardInfo;
        int gold = run.Hero.Gold;
        Key(Keys.D1 + exit);
        string title = exit == 0 ? "[$] Кошель сборщика" : "[*] Осколки породы";
        Assert.Equal(title, browser.RewardTitle);
        Key(Keys.Enter);
        Assert.True(run.Finished);
        Assert.Equal(prize, run.LastRewardInfo);
        Assert.Equal(title, browser.RewardTitle);
        Assert.Equal(gold + browser.Current.Exits[exit].Reward.Gold, run.Hero.Gold);
        Key(Keys.Escape);
        Assert.Null(browser.Run);
        Key(Keys.Enter);
        Assert.NotSame(run, browser.Run);
        Assert.Equal(battle.Enemies[0].Health, browser.Run!.Battle.Enemies[0].Health);
        Key(Keys.Escape);
        Key(Keys.Escape);
        Assert.True(client.Exiting);
    }

    [Fact]
    public void AFailedReloadKeepsThePreviousGraphAndReloadDuringPlayDoesNotReadTheFile()
    {
        var first = ExamplePack();
        var second = ExamplePack();
        int reads = 0;
        var browser = new HallBrowser(new WorkshopSession(() => ++reads switch
        {
            1 => first,
            2 => throw new InvalidDataException("Проверьте переход."),
            _ => second
        }, 37));
        browser.Adjust(1);
        Assert.Equal("fork", browser.Current.Id);
        browser.Reload();
        Assert.Same(first, browser.Pack);
        Assert.Contains("Проверьте переход", browser.Message);
        browser.Reload();
        Assert.Same(second, browser.Pack);
        Assert.Equal(second.Start, browser.Current);
        browser.Confirm();
        browser.Reload();
        Assert.Equal(3, reads);
        browser.Adjust(1);
        Assert.Equal(1, browser.Orders!.Target);
        browser.Confirm();
        Assert.Equal(1, browser.Run!.LastAction!.Command.Target);
        browser.Confirm();
        Assert.True(browser.Run.Battle.Won);
        browser.Confirm();
        Assert.Equal("fork", browser.Current.Id);
        Assert.Equal(0, browser.Orders!.Target);
    }

    private static HallPack ExamplePack()
    {
        var exit = new Passage("end", new string('Я', 36), new string('Ж', 120), "+", null,
            new(1, 0, 0, 0, []), new("Медяк", "Монета лежит под порогом.", "$"));
        var entry = new Hall("entry", "Вход", "Начало", "+", 1, [], [new(EnemyKind.Guard, 1, 1), new(EnemyKind.Viper, 1, 1)],
            [exit with { Target = "fork" }], new("На посту", "У ног стража свернулась гадюка.", "!"));
        var fork = new Hall("fork", new string('Я', 36), new string('Ю', 120), "!", 5, [], [new(EnemyKind.Guard, 1, 1)],
            [exit, exit with { Id = "b" }, exit with { Id = "c" }, exit with { Id = "d" }],
            new("Караул", "Страж запер все четыре двери.", "#"));
        return new("pack", "Два зала", new string('0', 64), "entry", [fork, entry]);
    }
}
