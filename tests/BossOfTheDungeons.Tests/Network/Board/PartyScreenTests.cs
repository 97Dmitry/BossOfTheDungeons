using BossOfTheDungeons.Tests.Interface;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void MovingBetweenAnswersShowsTheCostBeforeTheLeaderProposesOne(int width, int height)
    {
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var board = new PartyBoard();
        var choices = board.Choices(run, 0, section: RoomStory.Section).Select(c => new MenuChoice(c.Id, c.Label)).ToArray();
        var view = new RoomView(run.AttemptId, 1, 0, 3, 0, board.Describe(run, 0, section: RoomStory.Section),
            choices, Story: RoomStory.Capture(run, RoomStory.Section));
        var page = PartyTerminal.PageFor(view, null, null);
        foreach (bool ascii in new[] { false, true })
        {
            string Show(string id) => Layout.Render(page, Array.FindIndex(choices, c => c.Id == id),
                0, width, height, false, ascii: ascii).Text;
            var give = Show("name:Gates:Give");
            Assert.Contains("Анна прибьёт её к воротам.", give);
            Assert.DoesNotContain("Табличка останется у вас", give);
            Assert.Contains("Табличка останется у вас", Show("name:Gates:Keep"));
            Assert.Contains("Табличку смоет дождём.", Show("name:Gates:Pass"));
        }
        Assert.Empty(run.History);
        Assert.Null(run.Pending);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheFirstPageOfTheVoteShowsTheChoiceBeforeTheHostReceipt(int width, int height)
    {
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var order = new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, order)));
        var board = new PartyBoard();
        var (lines, choices) = board.Present([
            new RoomSection.Host("Лис", 2, run.AttemptId),
            new RoomSection.Applied("Ива", 1, "skill:Cover"),
            new RoomSection.Field(board.Describe(run, 1), []),
            new RoomSection.Vote("yes-1", "no-1")]);
        var view = new RoomView(run.AttemptId, 2, 1, 2, 1, lines, choices, Story: RoomStory.Capture(run, null));
        var page = PartyTerminal.PageFor(view, null, null);
        Assert.NotNull(page.Aside?.Invoke(0));
        foreach (bool ascii in new[] { false, true })
        {
            var frame = Layout.Render(page, 0, 0, width, height, false, ascii: ascii);
            Assert.Contains("Предлагает", frame.Text);
            Assert.Contains("табличку", frame.Text);
            Assert.Contains("Анна", frame.Text);
            Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
        }
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void PausesForecastsAndLongMenusFitAndNeverWriteRemoteEscapes(int width, int height)
    {
        var view = new RoomView(Guid.NewGuid(), 2, 84, 121, 3,
            ["Пауза. Передача хоста", "Союзник\x1b[2J", new string('Я', 140), "Завершение проверки"],
            [.. Enumerable.Range(0, 101).Select(i => new MenuChoice($"a{i}", $"Умение {i}\u202e"))],
            Ticket: "private", LastRequest: Guid.NewGuid(), LastAppliedAt: 82);
        var page = PartyTerminal.PageFor(view, "Внимание\x1b", ["Урон 42\x1b"]);
        foreach (bool ascii in new[] { false, true })
        {
            var top = Layout.Render(page, 100, 0, width, height, false, ascii: ascii);
            Assert.Contains("Пауза", top.Text);
            Assert.Contains("Прогноз", top.Text);
            Assert.Contains("Умение 100", top.Text);
            Assert.Equal(top, Layout.Render(page, 100, 0, width, height, false, ascii: ascii));
            var bottom = Layout.Render(page, 100, top.MaxScroll, width, height, false, ascii: ascii);
            Assert.Contains("Ваш запрос", bottom.Text);
            foreach (var frame in new[] { top, bottom })
            {
                Assert.DoesNotContain("private", frame.Text);
                Assert.DoesNotContain('\x1b', frame.Text);
                Assert.DoesNotContain('\u202e', frame.Text);
                Assert.Equal(height, frame.Text.Split('\n').Length);
                Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
            }
        }
        var waiting = PartyTerminal.PageFor(view with { Choices = [] }, null, null);
        Assert.Contains("Ожидание", Layout.Render(waiting, 0, 0, width, height, false).Text);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void HandoffShowsTheRecipientAndConsequencesBeforeConfirmation(int width, int height)
    {
        var view = new RoomView(Guid.NewGuid(), 1, 84, 121, 0,
            ["Предлагает · Герой 2", "Ход · Герой 1"],
            [new("handoff:1", "Передать хост · Лада"), new("cancel", "Назад")]);
        var page = PartyTerminal.PageFor(view, null, null);
        var terminal = new ScriptedTerminal("]", "]", "0") { Width = width, Height = height };
        Assert.Equal(-1, new Menu(terminal).Choose(page));
        Assert.Contains("Передать хост · Лада", terminal.Frames[0]);
        Assert.Contains("Начало передачи отменит голосование.", terminal.Frames[0]);
        Assert.Contains("Enter", terminal.Frames[0]);
        Assert.Contains(terminal.Frames, f => f.Contains("историю решений"));
        Assert.Matches(@"только\s+с\s+новой\s+копии\.", terminal.Frames[^1]);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData("6", true)]
    [InlineData("7", false)]
    public void MainMenuReturnsTheNetworkRoleAndReleasesSoloFileBeforeConnection(string input, bool host)
    {
        var folder = Directory.CreateTempSubdirectory("botd-title-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "solo.sqlite"));
            var game = new Game(new Menu(new ScriptedTerminal(input) { Width = 42, Height = 16 }), store, null);
            Assert.Equal(0, game.Run());
            Assert.Equal(host, game.NetworkHost);
            using var session = store.OpenSession();
            Assert.False(Path.Exists(store.Location));
            Assert.DoesNotContain(TitleScreen.Start(null, null, false).Options,
                option => option.Label is "Создать игру" or "Подключиться");
        }
        finally { folder.Delete(true); }
    }
}
