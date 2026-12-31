using System.Text;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class GateStoryReplayTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("botd-names-");
    private SaveStore Store => new(Path.Combine(_root.FullName, "run.sqlite"));
    public void Dispose() => _root.Delete(true);

    [Theory]
    [InlineData(StoryChoice.Give, "Фёдор · два гвоздя рядом", "Анна получила табличку сына.",
        "— Федя, да нагнись ты. Дай я тебя поцелую.")]
    [InlineData(StoryChoice.Keep, "Фёдор · канатчик", "Табличку Феди взяли с собой в собор.",
        "— Постойте, я ему напишу. Он теперь даже колокола не слышит.")]
    [InlineData(StoryChoice.Pass, "Два пустых отверстия", "Табличка осталась под воротами.",
        "— Звать бесполезно. У нас в каждом дворе по Феде. А свист у нас с ним свой.")]
    public void TheGateAnswerAndEpilogueSurviveSwitchingClientsBeforeTheLastBell(
        StoryChoice choice, string inscription, string summary, string line)
    {
        // The same warrior, equipment, combat orders and loot in all three playthroughs.
        var reference = AtlasCheckpoint.Completed();
        var beforeEcho = reference.History.TakeWhile(a => a is not Decision.EnterEcho).ToArray();
        var origin = Store;
        using (var first = CampaignSession.Open(origin))
        {
            Assert.True(first.Start("Глеб", reference.Hero.Class, reference.Seed));
            var input = choice == StoryChoice.Pass ? new ScriptedTerminal("q") :
                new ScriptedTerminal("n", "", choice == StoryChoice.Give ? "1" : "2", "2", "0", "q");
            new CampScreen(new Session(first, new Menu(input), () => { })).Open();
            Assert.Equal(0, input.Remaining);
            var active = first.Current!;
            Assert.Equal(choice == StoryChoice.Pass ? 0 : 1, active.History.Count);
            foreach (var action in beforeEcho.SkipLast(1)) Assert.True(active.Play(action));
            Assert.Equal(choice, active.Names.Gates);
            Assert.Null(active.Story[0].Ending);
            Assert.Equal(16, active.Depth);
            origin.Write(active);
            first.Archive!.Update(active);
            Assert.Null(first.Archive.Error);
        }

        using (var second = CampaignSession.Open(Store))
        {
            var game = new Journey(second, reference.Seed);
            Assert.Equal(Screen.Battle, game.Screen);
            var turn = Assert.IsType<Decision.Act>(beforeEcho[^1]);
            if (turn.Command.TargetsEnemy()) game.Aim(turn.Command.Target);
            if (turn.Command.Kind == ActionKind.Interrupt) game.Interrupt();
            if (turn.Command.Kind == ActionKind.Empower) game.Empower();
            var index = game.Choices.ToList().FindIndex(c => c.Order == turn);
            Assert.True(index >= 0);
            game.Select(index);
            game.Confirm();
            if (game.Screen == Screen.Loot) game.Confirm();
            Assert.Equal(Screen.Crowned, game.Screen);
            var first = Assert.IsType<StoryPage>(game.Choices[game.Selected].Story);
            Assert.Equal((choice, inscription, summary, line), (first.Choice, first.Inscription, first.Summary, first.Dialogue));
            Assert.NotNull(first.Ending);
            Assert.Equal(first, Assert.Single(second.Archive!.Book.Attempts).Story[0]);
            Assert.Null(second.SaveError);
            Assert.Null(second.Archive.Error);
        }

        var saved = Store.Read()!;
        Assert.Equal(saved.Names, Assert.Single(Store.ReadChronicle().Attempts).Names);
        var terminal = new ScriptedTerminal("n", "0", "q") { Width = 120, Height = 36 };
        Assert.Equal(EndAction.Close, Chronicle.End(saved, new Menu(terminal)));
        Assert.Contains(inscription, terminal.Frames[1]);
        Assert.Contains(summary, terminal.Frames[1]);
        var dialogue = terminal.Frames[1].Split('\n').Select(row => row[45..].Trim());
        Assert.Contains(line, string.Join(" ", dialogue));
        var end = saved.Story;
        foreach (var action in reference.History.Skip(beforeEcho.Length)) Assert.True(saved.Play(action));
        Assert.Equal(CampaignState.Completed, saved.State);
        Assert.Equal(reference.ElapsedTicks, saved.ElapsedTicks);
        Assert.Equal(reference.Hero.Gold, saved.Hero.Gold);
        Assert.Equal(reference.Hero.Shards, saved.Hero.Shards);
        Assert.Equal(reference.Hero.Stats(), saved.Hero.Stats());
        Assert.True(saved.Play(new Decision.OpenAtlas()));
        Assert.Equal(end, saved.Story);
        Store.Write(saved);
        Assert.Equal(end, Store.Read()!.Story);
    }

    [Fact]
    public void EveryCombinationOfAnswersReachesTheAtlasWithTheSameHeroAndKeepsItsOwnEnding()
    {
        var source = AtlasCheckpoint.Completed();
        var answers = new[] { StoryChoice.Give, StoryChoice.Keep, StoryChoice.Pass };
        var combinations = from gates in answers
                           from bridges in answers
                           from mines in answers
                           from cathedral in answers
                           select new GateNames(gates, bridges, mines, cathedral);
        HashSet<string> endings = [];
        foreach (var names in combinations)
        {
            var run = Campaign.Start("Глеб", source.Hero.Class, source.Seed);
            foreach (var action in source.History)
            {
                if (action is Decision.Enter && run.Story[^1] is { Options.Length: > 0 } page)
                    Assert.True(run.Play(new Decision.Testimony(page.Chapter, names.Answer(page.Chapter))));
                Assert.True(run.Play(action));
            }
            Assert.Equal(source.ElapsedTicks, run.ElapsedTicks);
            Assert.Equal(source.Hero.Stats(), run.Hero.Stats());
            Assert.Equal((source.Hero.Gold, source.Hero.Shards), (run.Hero.Gold, run.Hero.Shards));
            Assert.True(run.Play(new Decision.OpenAtlas()));
            var restored = SaveFile.Reload(run);
            Assert.NotNull(restored.Atlas);
            Assert.Equal(names, restored.Names);
            Assert.Equal(run.Story, restored.Story);
            Assert.True(endings.Add(string.Join('|', restored.Story.Select(p => p.Ending))));
        }
        Assert.Equal(81, endings.Count);
    }

    [Fact]
    public void DyingInTheAtlasWithOneLifeKeepsAllFourEndingsInTheChronicle()
    {
        var source = AtlasCheckpoint.Open();
        var run = Campaign.Start("Глеб", source.Hero.Class, source.Seed, new RunRules(RunMode.OneLife));
        Assert.True(run.Play(new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give)));
        foreach (var order in source.History) Assert.True(run.Play(order));
        var endings = run.Story;
        Assert.Equal(4, endings.Length);
        Assert.Contains("Дай я тебя поцелую", endings[0].Dialogue);

        // On this route the second fight in the Foundry costs the warrior his only life.
        for (int i = 0; i < 2; i++)
        {
            Assert.True(run.Play(new Decision.Venture(District.Foundry, true)));
            AtlasCheckpoint.Finish(run);
        }
        Assert.Equal(CampaignState.Fallen, run.State);
        Store.WriteChronicle(RunBook.Empty.Record(run));
        var attempt = Assert.Single(Store.ReadChronicle().Attempts);
        Assert.True(attempt.Start.Rules.OneLife);
        Assert.Equal(CampaignState.Fallen, attempt.State);
        Assert.Equal(endings, attempt.Story);
    }

    [Fact]
    public void TheJournalAndChronicleStoreChoicesAndNeverDialogue()
    {
        var order = new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give);
        var run = Campaign.Start("Лис", CharacterClassEnum.Warrior, 104);
        Assert.True(run.Play(order));
        byte[] bytes = DecisionCodec.Encode(run.History);
        Assert.Equal("""[{"action":"testimony","Chapter":"Gates","Choice":"Give"}]""", Encoding.UTF8.GetString(bytes));
        Assert.Equal(order, Assert.Single(DecisionCodec.Decode(bytes)));
        var book = RunBook.Empty.Record(run);
        Store.WriteChronicle(book);
        var names = Store.Sql("SELECT names FROM attempt");
        Assert.Contains("\"Gates\":\"Give\"", names);
        Assert.DoesNotContain("Story", names);
        var copy = Assert.Single(Store.ReadChronicle().Attempts);
        Assert.Equal(run.Names, copy.Names);
        Assert.Equal(run.Story, copy.Story);
    }
}
