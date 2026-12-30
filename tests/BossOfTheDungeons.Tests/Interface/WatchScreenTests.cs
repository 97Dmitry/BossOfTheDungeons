using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Presentation.Watch;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class WatchScreenTests
{
    private static readonly DailyWatch Watch = new(new DateOnly(2026, 12, 29));
    private const string Alias = "Сапсан";

    private static Campaign? Play(MemoryCampaignStore store, ScriptedTerminal terminal)
    {
        var result = WatchScreen.Play(new Menu(terminal), store, Watch, Alias);
        Assert.Equal(0, terminal.Remaining);
        return result;
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void BriefingExplainsTheDayAndTheRouteWithoutStartingAnAttempt(int width, int height)
    {
        var store = new MemoryCampaignStore();
        var terminal = new ScriptedTerminal("]", "]", "]", "]", "]", "0") { Width = width, Height = height };
        Assert.Null(Play(store, terminal));
        string frames = string.Join('\n', terminal.Frames);
        Assert.Contains("Дозор · 29.12.2026", frames);
        Assert.Contains("Начать Дозор", frames);
        Assert.Contains(Labels.Class(Watch.HeroClass), frames);
        Assert.Contains(Watch.Seed.ToString(), frames);
        Assert.Contains(DailyWatch.Limit.ToString(), frames);
        Assert.Contains("1–3", frames);
        Assert.Contains("999", frames);
        for (int i = 0; i < Watch.Order.Length; i++)
            Assert.Contains($"{i + 1}. {Dungeon.Describe(Watch.Order[i], i + 1).Name}", frames);
        Assert.Null(store.Journal);
        Assert.Null(store.Chronicle);
        Assert.Equal(0, store.CheckpointAttempts);
    }

    [Fact]
    public void ExitAndResumePreserveTheAttemptAndContinueFromTheFirstBattle()
    {
        var store = new MemoryCampaignStore();
        var start = new ScriptedTerminal("1", "e", "q");
        Assert.Null(Play(store, start));
        Assert.Contains("печатей 0/3", start.Frames[1]);
        var before = store.Read()!;
        Assert.True(Watch.Matches(before));
        Assert.Equal(Alias, before.Hero.Name);
        Assert.Equal(CampaignState.Fighting, before.State);
        Assert.Equal(new Decision.Enter(Route.Shelter), Assert.Single(before.History));
        var resume = new ScriptedTerminal("1", "1", "q");
        Assert.Null(Play(store, resume));
        Assert.Contains("Продолжить", resume.Frames[0]);
        var after = store.Read()!;
        Assert.Equal(before.AttemptId, after.AttemptId);
        Assert.Equal(before.History[0], after.History[0]);
        Assert.Equal(new Decision.Act(Command.Attack(SkillId.Basic)), after.History[1]);
        Assert.Single(store.ReadChronicle().Attempts);
    }

    [Fact]
    public void OnlyExplicitReplacementCreatesANewAttempt()
    {
        var store = new MemoryCampaignStore();
        Assert.Null(Play(store, new ScriptedTerminal("1", "e", "q")));
        var original = store.Read()!;
        var journal = store.Journal;
        var chronicle = store.Chronicle;
        var cancel = new ScriptedTerminal("2", "enter");
        Assert.Null(Play(store, cancel));
        Assert.Contains("Предыдущая попытка будет заменена", cancel.Frames[1]);
        Assert.Same(journal, store.Journal);
        Assert.Same(chronicle, store.Chronicle);

        Assert.Null(Play(store, new ScriptedTerminal("2", "2", "q")));
        var replacement = store.Read()!;
        Assert.True(Watch.Matches(replacement));
        Assert.Equal(Alias, replacement.Hero.Name);
        Assert.NotEqual(original.AttemptId, replacement.AttemptId);
        Assert.Empty(replacement.History);
        Assert.Equal(2, store.ReadChronicle().Attempts.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SharedSaveDirectoryRejectsADifferentProfileBeforeShowingTheAttempt(bool finished)
    {
        var store = new MemoryCampaignStore("shared.sqlite");
        if (finished) store.Write(FinishWatch());
        else Assert.Null(Play(store, new ScriptedTerminal("1", "e", "q")));
        var journal = store.Journal;
        var chronicle = store.Chronicle;
        var terminal = new ScriptedTerminal();
        Assert.Throws<InvalidDataException>(() =>
            WatchScreen.Play(new Menu(terminal), store, Watch, "Ласточка"));
        Assert.Empty(terminal.Frames);
        Assert.Same(journal, store.Journal);
        Assert.Same(chronicle, store.Chronicle);
        Assert.Equal(Alias, store.Read()!.Hero.Name);
    }

    [Fact]
    public void ForeignCampaignsAreRejectedBeforeAnyPromptOrWrite()
    {
        var otherDay = new DailyWatch(Watch.Day.AddDays(-1));
        var pastGuardian = GuardianVictory();
        Assert.True(pastGuardian.Play(new Decision.Enter(Route.Shelter)));
        Campaign[] foreign =
        [
            pastGuardian,
            Campaign.Start("Другой", Watch.HeroClass, Watch.Seed),
            Campaign.Start(Alias, otherDay.HeroClass, Watch.Seed),
            Campaign.Start(Alias, Watch.HeroClass, otherDay.Seed),
            Campaign.Start(Alias, Watch.HeroClass, Watch.Seed, new RunRules(RunMode.OneLife))
        ];
        foreach (var run in foreign)
        {
            var store = new MemoryCampaignStore();
            store.Write(run);
            var terminal = new ScriptedTerminal();
            var journal = store.Journal;
            Assert.Throws<InvalidDataException>(() => Play(store, terminal));
            Assert.Empty(terminal.Frames);
            Assert.Same(journal, store.Journal);
            Assert.Null(store.Chronicle);
            Assert.Equal(1, store.CheckpointAttempts);
        }
    }

    [Fact]
    public void FailedCheckpointIsRetriedAndCannotBeSubmitted()
    {
        var store = new MemoryCampaignStore { FailJournalWrites = true };
        var terminal = new ScriptedTerminal("1", "q");
        Assert.Throws<IOException>(() => Play(store, terminal));
        Assert.Contains("Ошибка сохранения", terminal.Frames[^1]);
        Assert.Equal(2, store.CheckpointAttempts);
        Assert.Null(store.Journal);
        Assert.Null(store.Chronicle);
        store.FailJournalWrites = false;
        Assert.Null(Play(store, new ScriptedTerminal("1", "q")));
        Assert.NotNull(store.Read());
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void CompletedAttemptRequiresFreshConsentEveryTimeItIsOpened(int width, int height)
    {
        var run = FinishWatch();
        Assert.Equal(CampaignState.Fallen, run.State);
        var score = Watch.Score(run);
        var store = new MemoryCampaignStore();
        store.Write(run);
        var journal = store.Journal;
        ScriptedTerminal Open(string answer) => new("1", "]", "]", "]", answer) { Width = width, Height = height };
        var decline = Open("enter");
        Assert.Null(Play(store, decline));
        Assert.Contains("Открыть итог", decline.Frames[0]);
        string summary = string.Join('\n', decline.Frames.Skip(1));
        Assert.Contains("Отправить решения", summary);
        Assert.Contains(Alias, summary);
        Assert.Contains("Хроника", summary);
        Assert.Contains($"Очки {score.Points}", summary);
        Assert.Contains($"урон {score.Damage}", summary);
        Assert.Same(journal, store.Journal);

        var submitted = Play(store, Open("2"));
        Assert.NotNull(submitted);
        Assert.Equal(run.AttemptId, submitted.AttemptId);
        Assert.Equal(run.History, submitted.History);
        Assert.Equal(score, Watch.Evaluate(submitted.AttemptId, submitted.History, TestContext.Current.CancellationToken));
        Assert.Null(Play(store, Open("0")));
        Assert.Same(journal, store.Journal);
        Assert.Equal(1, store.CheckpointAttempts);
    }

    [Fact]
    public void DefeatingTheGuardianSavesTheFinalTurnAndOpensTheSubmissionPromptImmediately()
    {
        var victory = GuardianVictory();
        var before = victory.Restart();
        foreach (var decision in victory.History.SkipLast(1))
            Assert.True(before.Play(decision));
        var last = Assert.IsType<Decision.Act>(victory.History[^1]);
        var view = new BattleView(before.Hero, before.Battle!, before.Seed, 0);
        int choice = view.IndexOfAction(last.Command) + 1;
        Assert.True(choice > 0);
        var store = new MemoryCampaignStore();
        store.Write(before);
        var terminal = new ScriptedTerminal("1", choice.ToString(), "2");
        var submitted = Play(store, terminal);
        Assert.NotNull(submitted);
        Assert.Contains("Итог Дозора", terminal.Frames[^1]);
        Assert.Equal(victory.History, submitted.History);
        Assert.Equal(victory.History, store.Read()!.History);
        Assert.Equal(2, store.CheckpointAttempts);
    }

    private static Campaign GuardianVictory()
    {
        var expedition = new Expedition(Watch.HeroClass, Watch.Seed, Strategy.Tactical).Play();
        var run = Campaign.Start(Alias, Watch.HeroClass, Watch.Seed);
        foreach (var decision in expedition.History)
        {
            Assert.True(run.Play(decision));
            if (DailyWatch.Finished(run)) break;
        }
        Assert.Equal(DailyWatch.Target, run.Cleared);
        return run;
    }

    private static Campaign FinishWatch()
    {
        var run = Campaign.Start(Alias, Watch.HeroClass, Watch.Seed);
        while (!DailyWatch.Finished(run))
        {
            Decision decision = run.Battle is { } battle
                ? new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))
                : new Decision.Enter(Watch.Order[run.Cleared]);
            Assert.True(run.Play(decision));
        }
        return run;
    }
}
