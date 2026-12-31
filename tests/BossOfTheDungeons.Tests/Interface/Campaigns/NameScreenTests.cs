using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class NameScreenTests
{
    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(42, 16, false)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void JumpingFromAnEarlierNameStopsAtTheOpenQuestionWithoutPickingAnAnswer(int width, int height, bool ascii)
    {
        var run = EchoCheckpoint.Before(5);
        var before = run.History.ToArray();
        var terminal = new ScriptedTerminal("a", "т", "", "0", "0") { Width = width, Height = height, Ascii = ascii };

        NameScreen.Open(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет поход.")));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Два гвоздя", terminal.Frames[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("N к вопросу", terminal.Frames[1]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[2]);
        Assert.Contains("Enter к ответам", terminal.Frames[2]);
        Assert.Contains(run.Story[^1].Options[0].Label, terminal.Frames[3]);
        Assert.Equal(before, run.History);
        Assert.Equal(StoryChoice.None, run.Names.Bridges);
    }

    [Fact]
    public void PickingAReplyByNumberKeepsTheConversationOpenUntilTheReaderGoesBack()
    {
        var run = Start();
        Assert.True(run.Play(new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give)));
        var terminal = new ScriptedTerminal("1", "2", "1", "", "0", "0") { Width = 42, Height = 16 };

        NameScreen.Open(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет поход.")));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Федина. Вот две дырки рядом.", terminal.Frames[1]);
        Assert.Contains("Два гвоздя · Анна", terminal.Frames[2]);
        Assert.Contains("Гвозди я из доски вынула", terminal.Frames[2]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[3]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[4]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[5]);
        Assert.Single(run.History);
    }

    [Fact]
    public void AnnasFirstWordsAndBothRepliesRemainInTheChronicleAfterTheBell()
    {
        var run = EchoCheckpoint.Before(1);
        int prefix = run.History.Count;
        Assert.True(run.Play(new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give)));
        foreach (var decision in EchoCheckpoint.Through(17).Skip(prefix).TakeWhile(d => d is not Decision.EnterEcho))
            Assert.True(run.Play(decision));
        var store = new MemoryCampaignStore();
        store.WriteChronicle(RunBook.Empty.Record(run));
        var original = store.Chronicle;
        var terminal = new ScriptedTerminal("1", "n", "1", "s", "s", "n", "0", "0", "q")
        { Width = 120, Height = 36 };

        ArchiveScreen.Open(new Menu(terminal), Reopen(store), () => Assert.Fail());

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Первая встреча", terminal.Frames[3]);
        Assert.Contains("Федина. Вот две дырки рядом.", terminal.Frames[3]);
        Assert.Contains("Гвозди я из доски вынула", terminal.Frames[4]);
        Assert.Contains("С пристани народ идёт", terminal.Frames[5]);
        Assert.Contains("N к последней", terminal.Frames[5]);
        Assert.Contains("Федя, да нагнись ты.", terminal.Frames[6]);
        Assert.DoesNotContain(terminal.Frames, frame => frame.Contains("Вернуть табличку матери", StringComparison.Ordinal));
        Assert.Same(original, store.Chronicle);
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(42, 16, false)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void TheMapAndTheScoutLeadToTheSameConversationWithoutTakingTheDefaultAnswer(int width, int height, bool ascii)
    {
        var run = Start();
        var terminal = new ScriptedTerminal("m", "т", "", "", "", "0", "0", "0", "d", "1", "n", "0", "q")
        { Width = width, Height = height, Ascii = ascii };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет поход."))).Open();
        var frames = terminal.Frames;
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("N Имена на воротах", frames[0]);
        Assert.Contains("N Имена", frames[1]);
        Assert.Contains("Анна", frames[2]);
        Assert.Contains("Два пустых отверстия", frames[2]);
        Assert.Contains("Enter к ответам", frames[2]);
        foreach (var reply in run.Story[0].Options) Assert.Contains(reply.Label, frames[3]);
        Assert.Contains("Изменить решение будет нельзя.", frames[4]);
        Assert.Equal(frames[3], frames[5]);
        Assert.Equal(frames[2], frames[6]);
        Assert.Equal(frames[1], frames[7]);
        Assert.Contains("Ответьте до боя", frames[10]);
        Assert.Equal(frames[2], frames[11]);
        Assert.Contains("Сокровищница", frames[12]);
        Assert.Empty(run.History);
        Assert.All(frames, frame =>
        {
            Assert.Equal(height, frame.Split('\n').Length);
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width));
            Assert.DoesNotContain('\u001b', frame);
        });
    }

    [Theory]
    [InlineData(1, StoryChoice.Give)]
    [InlineData(2, StoryChoice.Keep)]
    [InlineData(3, StoryChoice.Pass)]
    public void AConfirmedAnswerChangesTheInscriptionAndReopeningItCannotCommitAgain(int number, StoryChoice answer)
    {
        var run = Start();
        var reply = run.Story[0].Options[number - 1];
        int checkpoints = 0;
        var terminal = new ScriptedTerminal("11", "", number.ToString(), "2", "0", "n", "", "0", "0", "q")
        { Width = 42, Height = 16 };
        new CampScreen(new Session(run, new Menu(terminal), () => checkpoints++)).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(1, checkpoints);
        Assert.Equal(new Decision.Testimony(StoryChapter.Gates, answer), Assert.Single(run.History));
        var page = Assert.Single(run.Story);
        Assert.Empty(page.Options);
        Assert.Contains(Words(reply.Consequence), Words(terminal.Frames[3]));
        Assert.Contains(Words(page.Inscription), Words(terminal.Frames[4]));
        Assert.Contains(Words(page.Dialogue), Words(terminal.Frames[4]));
        Assert.Equal(terminal.Frames[4], terminal.Frames[6]);
        Assert.DoesNotContain("к ответам", terminal.Frames[7]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(9)]
    [InlineData(13)]
    public void TheCurrentMeetingOpensFirstEvenWhenEarlierAnswersAreArchived(int floor)
    {
        var run = EchoCheckpoint.Before(floor);
        var meeting = run.Story[^1];
        var before = run.History.ToArray();
        var terminal = new ScriptedTerminal("n", "", "2", "0", "0", "0", "q") { Width = 42, Height = 16 };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail())).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(before, run.History);
        Assert.Contains(meeting.Speaker, terminal.Frames[1]);
        Assert.Contains(Words(meeting.Dialogue), Words(terminal.Frames[1]));
        Assert.Contains(meeting.Options[1].Label, terminal.Frames[2]);
        Assert.Contains(Words(meeting.Options[1].Consequence), Words(terminal.Frames[3]));
        Assert.Contains("Изменить решение будет нельзя.", terminal.Frames[3]);
    }

    [Theory]
    [InlineData(StoryChoice.Give)]
    [InlineData(StoryChoice.Keep)]
    [InlineData(StoryChoice.Pass)]
    public void TheArchivePreservesTheGateEpilogueEvenWhenThePlaqueWasSkipped(StoryChoice choice)
    {
        var run = EchoCheckpoint.Before(1);
        int prefix = run.History.Count;
        if (choice != StoryChoice.Pass)
            Assert.True(run.Play(new Decision.Testimony(StoryChapter.Gates, choice)));
        foreach (var action in EchoCheckpoint.Through(17).Skip(prefix))
        {
            if (action is Decision.EnterEcho) break;
            Assert.True(run.Play(action));
        }
        Assert.Equal(CampaignState.Crowned, run.State);
        var first = run.Story[0];
        Assert.Equal(choice, first.Choice);
        var end = new ScriptedTerminal("n", "0", "0") { Width = 120, Height = 36 };
        Assert.Equal(EndAction.Close, Chronicle.End(run, new Menu(end)));
        Assert.Contains(Words(first.Ending!), RightColumn(end.Frames[0]));
        Assert.Equal(end.Frames[0], end.Frames[2]);
        var store = new MemoryCampaignStore();
        store.WriteChronicle(RunBook.Empty.Record(run));
        var original = Assert.IsType<RunBook>(store.Chronicle);
        var archive = new ScriptedTerminal("1", "n", "d", "d", "d", "0", "q") { Width = 120, Height = 36 };
        Assert.Null(ArchiveScreen.Open(new Menu(archive), Reopen(store), () => Assert.Fail()));
        Assert.Equal(0, archive.Remaining);
        Assert.Same(original, store.Chronicle);
        Assert.Contains(Words(first.Summary), RightColumn(archive.Frames[2]));
        Assert.Contains(Words(first.Dialogue), RightColumn(archive.Frames[2]));
        Assert.Contains(first.Inscription, archive.Frames[2]);
        for (int i = 0; i < 4; i++)
        {
            Assert.Contains(Words(run.Story[i].Ending!), RightColumn(archive.Frames[i + 2]));
            Assert.DoesNotContain("к ответам", archive.Frames[i + 2]);
        }
    }

    [Fact]
    public void AnUnansweredQuestionInThePartyArchiveIsReadOnly()
    {
        var run = PartyCampaign.Start([new("Мирон", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var store = new MemoryCampaignStore();
        store.WriteChronicle(RunBook.Empty.Record(run, NetworkJournal.Start(NetworkJournalJson.Instance, run)));
        var terminal = new ScriptedTerminal("1", "т", "1", "0", "0", "q") { Width = 42, Height = 16 };
        ArchiveScreen.Open(new Menu(terminal), Reopen(store), () => Assert.Fail());
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Анна", terminal.Frames[2]);
        Assert.Contains("К списку имён", terminal.Frames[3]);
        Assert.DoesNotContain(terminal.Frames, f => f.Contains("Вернуть табличку матери", StringComparison.Ordinal));
        Assert.Null(store.Journal);
    }

    private static Campaign Start() => Campaign.Start("Мирон", CharacterClassEnum.Warrior, 37);

    private static RunArchive Reopen(MemoryCampaignStore store)
    {
        var archive = new RunArchive(store);
        archive.Load();
        Assert.Null(archive.Error);
        return archive;
    }

    private static string Words(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    // At 120 columns, line breaks in the story also cross the list of names on the left.
    private static string RightColumn(string frame) => Words(string.Concat(frame.Split('\n').Select(s => s[45..])));
}
