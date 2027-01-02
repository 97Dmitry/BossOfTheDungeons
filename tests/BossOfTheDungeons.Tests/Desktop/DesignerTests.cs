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
    private Rectangle _bounds = Stage.Fit(1440, 810);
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
        _controls.Read(_client, _bounds, keys, mouse, true, default);
        _client.Poll();
        _controls.BeginInput(_client);
    }

    private void Press(params Keys[] keys)
    {
        Frame(new KeyboardState(keys));
        Frame();
    }

    private void Mouse(Point p, ButtonState state) => Frame(mouse: new(
        _bounds.Left + p.X * _bounds.Width / Stage.Width, _bounds.Top + p.Y * _bounds.Height / Stage.Height,
        0, state, 0, 0, 0, 0));

    private void Click(Rectangle box)
    {
        Mouse(box.Center, ButtonState.Pressed);
        Mouse(box.Center, ButtonState.Released);
    }

    private Rectangle Field(string label)
    {
        int index = Array.FindIndex(Designer.Rows, row => row.Label == label);
        Assert.True(index >= 0, label);
        return Row(index, Designer.Rows.Length);
    }

    private void Fill(string label, string text)
    {
        Click(Field(label));
        Assert.NotNull(Designer.Prompt);
        foreach (var ch in text) _controls.Type(ch);
        Press(Keys.Enter);
    }

    [Fact]
    public void EncounterAndRewardLabelsSurviveResizingSavingAndStartingATrial()
    {
        _bounds = Stage.Fit(1280, 720);
        Click(Tab((int)Inspector.Enemies));
        Fill("Название", "Ночная смена");
        Fill("Описание", "Страж ждёт сменщика у ворот.");
        Fill("Знак", "@");
        Fill("Код встречи", "watch");
        Assert.Equal("watch", Designer.Hall.Encounter);
        Assert.Equal("[@] Ночная смена", Designer.Rows[0].Value);
        Click(Field("Встреча"));
        var encounter = Assert.Single(Designer.Picker!.Items);
        Assert.Equal("[@] Ночная смена", encounter.Label);
        Assert.Contains("watch", encounter.Detail);
        Assert.Equal("Страж ждёт сменщика у ворот.", encounter.Description);
        Press(Keys.Escape);

        _bounds = Stage.Fit(1920, 1080);
        Click(Tab((int)Inspector.Reward));
        Fill("Название", "Жалованье");
        Fill("Описание", "Монеты завёрнуты в лист караульной книги.");
        Fill("Знак", "#");
        Fill("Код награды", "pay");
        Fill("Лечение, %", "18");
        Assert.Equal("pay", Designer.Exit.Reward);
        Assert.Equal("[#] Жалованье", Designer.Rows[1].Value);
        Click(Field("Награда"));
        var prize = Designer.Picker!.Items[Designer.Highlight];
        Assert.Equal("[#] Жалованье", prize.Label);
        Assert.Contains("pay", prize.Detail);
        Assert.Contains("18%", prize.Detail);
        Assert.Equal("Монеты завёрнуты в лист караульной книги.", prize.Description);
        Press(Keys.Escape);

        Click(Save);
        var saved = ModFile.Read(FileName).Start;
        Assert.Equal(("Ночная смена", "Страж ждёт сменщика у ворот.", "@"),
            (saved.EncounterInfo.Name, saved.EncounterInfo.Description, saved.EncounterInfo.Symbol));
        var info = saved.Exits[0].RewardInfo;
        Assert.Equal(("Жалованье", "Монеты завёрнуты в лист караульной книги.", "#"),
            (info.Name, info.Description, info.Symbol));
        Press(Keys.F6);
        Assert.Equal("[@] Ночная смена", Browser.EncounterTitle);
        for (int i = 0; i < 30 && Browser.Orders != null; i++) Press(Keys.Enter);
        Assert.Equal("[#] Жалованье", Browser.RewardTitle);
        Press(Keys.Enter);
        Assert.Equal(info, Browser.Run!.LastRewardInfo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryResourceFieldIsVisibleAndHasItsOwnClickTarget(bool reward)
    {
        var tab = reward ? Inspector.Reward : Inspector.Enemies;
        Click(Tab((int)tab));
        int count = Designer.Rows.Length;
        var fields = Enumerable.Range(0, count).Select(i => Row(i, count)).ToArray();
        foreach (var box in fields)
        {
            Assert.True(box.Top > Tab((int)tab).Bottom);
            Assert.True(box.Bottom < 641);
            Assert.Single(fields, other => other.Intersects(box));
            Assert.True(box.Contains(Arrow(box, 1)));
            Assert.True(box.Contains(Arrow(box, -1)));
        }
        Fill("Знак", "!!");
        Assert.NotNull(Designer.Error);
        Assert.NotNull(Designer.Prompt);
        Assert.False(Designer.Dirty);
        Press(Keys.Escape);
        Fill("Описание", new string('Я', 120));
        Assert.Null(Designer.Error);
        Assert.Equal(new string('Я', 120), Designer.Guidance);
        Press(Keys.LeftControl, Keys.Z);
        Assert.False(Designer.Dirty);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhenTwoCopiesShareANameOnlyTheUnusedCodeCanBeDeleted(bool reward)
    {
        Click(Tab((int)(reward ? Inspector.Reward : Inspector.Enemies)));
        string original = reward ? Designer.Exit.Reward : Designer.Hall.Encounter;
        Click(Field("Создать копию"));
        string copy = reward ? Designer.Exit.Reward : Designer.Hall.Encounter;
        Assert.NotEqual(original, copy);
        Click(Field(reward ? "Награда" : "Встреча"));
        var choices = Designer.Picker!.Items;
        var active = choices[Designer.Highlight];
        Assert.Equal(choices[0].Label, active.Label);
        Assert.Contains(copy, active.Detail);
        Assert.Contains(original, choices[0].Detail);
        Press(Keys.Escape);

        Click(Tab((int)Inspector.Pack));
        Click(Field(reward ? "Удалить награду" : "Удалить встречу"));
        Assert.Equal(choices[0], Assert.Single(Designer.Picker!.Items));
        Press(Keys.Enter);
        Assert.Contains(original, Designer.Confirmation!.Question);
        Press(Keys.Enter);
        var ids = reward ? Designer.Source.Rewards.Select(r => r.Id) : Designer.Source.Encounters.Select(e => e.Id);
        Assert.DoesNotContain(original, ids);
        Assert.Contains(copy, ids);
    }

    [Fact]
    public void TypedDraftPlaysWithoutWritingAndReturnsToTheInspector()
    {
        byte[] before = File.ReadAllBytes(FileName);
        Fill("Название", "Серебряный мост");
        Assert.Equal("Серебряный мост", Designer.Hall.Name);
        Assert.True(Designer.Dirty);
        Press(Keys.Tab);
        Assert.Equal(Inspector.Enemies, Designer.Tab);
        Click(Field("Вид"));
        int index = Array.FindIndex(Designer.Picker!.Items, o => o.Enemy == EnemyKind.Bear);
        Click(Option(index, Designer.Picker.Items.Length));
        Fill("Жизнь", "17");
        Click(Arrow(Field("Сила"), 1));
        Click(Tab((int)Inspector.Reward));
        Fill("Золото", "246");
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
    public void CancellingReloadOrClosePreservesUnsavedHallEdits()
    {
        Fill("Код зала", "Нельзя");
        Assert.NotNull(Designer.Error);
        Assert.NotNull(Designer.Prompt);
        Press(Keys.Escape);
        Assert.False(Designer.Dirty);
        Fill("Название", "Палата");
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
        Click(Field("Создать копию"));
        Click(Field("Добавить врага"));
        Assert.Equal(2, Designer.Encounter.Enemies.Length);
        Click(Tab((int)Inspector.Reward));
        Click(Field("Создать копию"));
        Fill("Золото", "299");
        Click(Prev);
        Assert.Single(Designer.Encounter.Enemies);
        Assert.NotEqual("299", Assert.Single(Designer.Rows, row => row.Label == "Золото").Value);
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

    [Fact]
    public void TheTalentTabLinksALessonToAnExitAndFollowsItsParentOnTheMap()
    {
        _bounds = Stage.Fit(1280, 720);
        Press(Keys.T);
        Click(Field("Новая группа"));
        Fill("Название", "Доспехи");
        Click(Field("Новый талант"));
        Fill("Название", "Шлем");
        Fill("Код таланта", "helm");
        Fill("Очки на пробу", "3");
        Fill("Цена", "2");
        Click(Field("Эффект"));
        Press(Keys.Enter);
        var effect = Designer.Picker!.Items[1].Detail;
        Click(Option(1, Designer.Picker.Items.Length));
        Click(Field("Выходы"));
        Click(Option(0, 2));
        Click(Save);

        var pack = ModFile.Read(FileName);
        var lesson = pack.Start.Exits[0].Talent!;
        Assert.Equal(3, pack.Budget);
        Assert.Equal(("helm", "Шлем", "Доспехи", 2), (lesson.Id, lesson.Name, lesson.Group, lesson.Cost));
        Assert.Equal(WorkshopCatalog.Effects[effect!], lesson.Effect);
        Assert.Null(pack.Start.Exits[1].Talent);

        Click(Field("Новый талант"));
        var child = Designer.SelectedTalent!.Id;
        Click(Field("Входы"));
        Press(Keys.Enter);
        Click(TalentCard(0, 0, 1));
        Assert.Equal("helm", Designer.SelectedTalent!.Id);
        Click(TalentCard(2, 0, 1));
        Assert.Equal(child, Designer.SelectedTalent!.Id);
        Press(Keys.LeftControl, Keys.Z);
        Assert.Empty(Designer.SelectedTalent!.Parents);
        Press(Keys.LeftControl, Keys.Y);
        Assert.Equal("helm", Assert.Single(Designer.SelectedTalent!.Parents));

        Click(Field("Правка групп"));
        Click(Field("Новая группа"));
        Assert.Empty(TalentCards(Designer));
        Press(Keys.PageUp);
        Assert.Equal(2, TalentCards(Designer).Count());
        Click(TalentCards(Designer).First().Box);
        Assert.False(Designer.EditingGroups);
        Assert.Equal("helm", Designer.SelectedTalent!.Id);
    }
}
