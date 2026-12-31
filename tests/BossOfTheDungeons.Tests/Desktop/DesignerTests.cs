using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Infrastructure.Workshop;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using static BossOfTheDungeons.Desktop.Rendering.DesignerLayout;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class DesignerTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-editor-");
    private readonly Controls _controls = new();
    private readonly GameClient _client;
    private string FileName => Path.Combine(_folder.FullName, "Пробный зал.json");
    private HallBrowser Browser => _client.Browser!;
    private HallDesigner Designer => Browser.Designer!;

    public DesignerTests()
    {
        _client = new GameClient(Launch.Parse(["--edit", FileName, "--seed", "37"])!);
        _controls.BeginInput(_client);
    }

    public void Dispose()
    {
        _client.Dispose();
        _folder.Delete(true);
    }

    private void Frame(KeyboardState keys = default, MouseState mouse = default)
    {
        _controls.Read(_client, Stage.Fit(1440, 810), keys, mouse, true, default);
        _client.Poll();
        _controls.BeginInput(_client);
    }

    private void Press(params Keys[] keys)
    {
        Frame(new KeyboardState(keys));
        Frame();
    }

    private void Mouse(Point p, ButtonState state) => Frame(mouse: new(p.X, p.Y, 0, state, 0, 0, 0, 0));

    private void Click(Rectangle box)
    {
        Mouse(box.Center, ButtonState.Pressed);
        Mouse(box.Center, ButtonState.Released);
    }

    private void Fill(int row, string text)
    {
        Click(Row(row));
        Assert.NotNull(Designer.Prompt);
        foreach (var ch in text) _controls.Type(ch);
        Press(Keys.Enter);
    }

    [Fact]
    public void TypedDraftPlaysWithoutWritingAndReturnsToTheInspector()
    {
        byte[] before = File.ReadAllBytes(FileName);
        Fill(0, "Серебряный мост");
        Assert.Equal("Серебряный мост", Designer.Hall.Name);
        Assert.True(Designer.Dirty);
        Press(Keys.Tab);
        Assert.Equal(Inspector.Enemies, Designer.Tab);
        Click(Row(4));
        int index = Array.FindIndex(Designer.Picker!.Items, o => o.Enemy == EnemyKind.Bear);
        Click(Option(index, Designer.Picker.Items.Length));
        Fill(5, "17");
        Click(Arrow(6, 1));
        Click(Tab((int)Inspector.Reward));
        Fill(4, "246");
        Press(Keys.F6);
        Assert.Null(Browser.Designer);
        var trial = Browser.Run!;
        Assert.Equal("Серебряный мост", trial.Current.Name);
        var enemy = Assert.Single(trial.Current.Enemies);
        Assert.Equal(EnemyKind.Bear, enemy.Kind);
        Assert.Equal(17, enemy.Life);
        Assert.Equal(7, enemy.Strength);
        Assert.Equal(246, trial.Current.Exits[0].Reward.Gold);
        Assert.Equal(before, File.ReadAllBytes(FileName));
        Press(Keys.Escape);
        Assert.Equal(Inspector.Reward, Designer.Tab);
        Press(Keys.LeftControl, Keys.S);
        Assert.False(Designer.Dirty);
        Assert.Equal(trial.Pack.Checksum, ModFile.Read(FileName).Checksum);
        Press(Keys.Escape);
        Assert.Null(Browser.Designer);
        Assert.Equal("Серебряный мост", Browser.Current.Name);
        Click(HallPainter.Edit);
        Assert.NotNull(Browser.Designer);
    }

    [Fact]
    public void MouseConnectionsCanBeMadeRemovedAndUndoneBeforeSaving()
    {
        Click(NewHall);
        string second = Designer.Hall.Id;
        Assert.Equal(2, Designer.Source.Halls.Length);
        Click(Prev);
        Assert.Equal(second, Designer.Hall.Exits[0].Target);
        var from = Link(1, 2).Center;
        Mouse(from, ButtonState.Pressed);
        Assert.True(Designer.Linking);
        var to = Nodes(Designer.Source)[1].Center;
        Mouse(to, ButtonState.Pressed);
        Mouse(to, ButtonState.Released);
        Assert.False(Designer.Graph);
        Assert.Equal(second, Designer.Hall.Exits[1].Target);
        Press(Keys.LeftControl, Keys.Z);
        Assert.Null(Designer.Hall.Exits[1].Target);
        Press(Keys.LeftControl, Keys.Y);
        Click(Link(0, 2));
        Click(End);
        Click(Link(1, 2));
        Click(End);
        Assert.NotNull(Designer.Invalid);
        Click(Save);
        Assert.NotNull(Designer.Error);
        Assert.Single(ModFile.Read(FileName).Halls);
        Click(PlayTrial);
        Assert.Null(Browser.Run);
        Click(Undo);
        Assert.Null(Designer.Invalid);
        Click(Save);
        Assert.Equal(second, ModFile.Read(FileName).Start.Exits[1].Target);
        Click(Target(1, 2));
        Assert.Equal(second, Designer.Hall.Id);
        Press(Keys.G);
        Click(Nodes(Designer.Source)[0]);
        Assert.Equal("fork", Designer.Hall.Id);
    }

    [Fact]
    public void InvalidInputAndReloadAndClosePromptsCannotLoseUnsavedChanges()
    {
        Fill(3, "Нельзя");
        Assert.NotNull(Designer.Error);
        Assert.NotNull(Designer.Prompt);
        Press(Keys.Escape);
        Assert.False(Designer.Dirty);
        Fill(0, "Палата");
        Press(Keys.F5);
        Assert.NotNull(Designer.Confirmation);
        Press(Keys.Escape);
        Assert.Equal("Палата", Designer.Hall.Name);
        Assert.False(Browser.ConfirmClose());
        Assert.True(Browser.ClosePending);
        Click(Cancel);
        Assert.False(Browser.Exiting);
        Press(Keys.F6);
        var run = Browser.Run;
        Assert.NotNull(run);
        Assert.False(Browser.ConfirmClose());
        Press(Keys.Escape);
        Assert.Same(run, Browser.Run);
        Assert.False(Browser.ClosePending);
        Press(Keys.Escape);
        Press(Keys.Escape);
        Assert.NotNull(Designer.Confirmation);
        Click(Accept);
        Assert.Equal("Развилка", Browser.Current.Name);
        Press(Keys.F2);
        Assert.Equal("Развилка", Designer.Hall.Name);
        Assert.True(Browser.ConfirmClose());
    }

    [Fact]
    public void ExternalChangesDoNotReplaceOpenTextOrOverwriteTheAuthorsFile()
    {
        Press(Keys.Enter);
        foreach (var ch in "Казарма") _controls.Type(ch);
        string changed = File.ReadAllText(FileName).Replace("Развилка", "Башня");
        File.WriteAllText(FileName, changed);
        Frame();
        Assert.Equal("Развилка", Designer.Hall.Name);
        Press(Keys.Enter);
        Press(Keys.LeftControl, Keys.S);
        Assert.True(Designer.Conflict);
        Assert.Equal(changed, File.ReadAllText(FileName));
        Click(Save);
        var copy = Assert.Single(_folder.GetFiles(), f => f.FullName != FileName);
        Assert.Equal("Казарма", ModFile.Read(copy.FullName).Start.Name);
        Press(Keys.F5);
        Click(Accept);
        Assert.Equal("Башня", Designer.Hall.Name);
        Assert.False(Designer.Dirty);
    }

    [Fact]
    public void UnmodifiedFileRefreshesBetweenRunsAndClampsTheSelection()
    {
        var clock = new Clock();
        var browser = new HallBrowser(ModFile.Open(FileName, 37, clock), edit: true);
        var desk = browser.Designer!;
        desk.SelectExit(1, Inspector.Exit);
        browser.Poll();
        var writer = ModFile.Open(FileName, 37);
        var draft = writer.Editor!;
        Assert.Null(draft.RemoveExit(0, 1));
        Assert.Null(writer.Save());
        clock.Tick();
        browser.Poll();
        Assert.Equal(0, desk.ExitIndex);
        Assert.Single(desk.Hall.Exits);
        browser.Confirm();
        Assert.Null(draft.AddExit(0));
        Assert.Null(writer.Save());
        clock.Tick();
        browser.Poll();
        Assert.Single(browser.Current.Exits);
        browser.Back();
        browser.Poll();
        Assert.Equal(2, desk.Hall.Exits.Length);
    }

    private sealed class Clock : TimeProvider
    {
        private long _time;
        public override long GetTimestamp() => _time;
        public void Tick() => _time += TimestampFrequency;
    }

    [Fact]
    public void SharedResourcesDetachAndTheFullGraphFitsEvenForIncompleteDrafts()
    {
        Click(NewHall);
        Click(Tab((int)Inspector.Enemies));
        Click(Row(2));
        Click(Row(7));
        Assert.Equal(2, Designer.Encounter.Enemies.Length);
        Click(Tab((int)Inspector.Reward));
        Click(Row(3));
        Fill(4, "299");
        Click(Prev);
        Assert.Single(Designer.Encounter.Enemies);
        Assert.NotEqual("299", Designer.Rows[4].Value);
        Click(Next);
        for (int i = 2; i < WorkshopCatalog.MaxHalls; i++) Click(NewHall);
        var nodes = Nodes(Designer.Source);
        Assert.Equal(WorkshopCatalog.MaxHalls, nodes.Length);
        Assert.All(nodes, node =>
        {
            Assert.True(node.Width >= 150 && node.Height >= 56);
            Assert.True(Stage.Fit(1440, 810).Contains(node));
            Assert.Single(nodes, box => box.Intersects(node));
        });
        Click(Link(0, 1));
        Click(nodes[0]);
        Assert.Contains("Цикл", Designer.Invalid);
        Assert.Equal(nodes.Length, Nodes(Designer.Source).Length);
    }
}
