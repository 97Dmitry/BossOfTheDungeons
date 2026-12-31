using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class GateStoryTests
{
    [Theory]
    [InlineData(1280, 720, false)]
    [InlineData(1920, 1080, true)]
    public void ThePlaqueOpensTheQuestionAndResizingNeverConfirmsAnAnswer(int width, int height, bool map)
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        if (map) game.Visit(CampSite.Gate);
        var input = new Controls();
        var bounds = Stage.Fit(width, height);
        var point = (map ? CampLayout.MapNames : CampLayout.Names).Center;
        var mouse = new MouseState(point.X * width / Stage.Width, point.Y * height / Stage.Height,
            0, ButtonState.Pressed, 0, 0, 0, 0);
        input.Read(game, bounds, default, mouse, true);
        Assert.Equal(Screen.Story, game.Screen);
        var question = Assert.Single(game.Run!.Story);
        Assert.Equal(StoryChapter.Gates, question.Chapter);
        Assert.Equal(question.Title, game.Title);
        Assert.Equal(question.Options.Select(o => o.Order), game.Choices.Select(row => row.Order));
        var enter = new KeyboardState(Keys.Enter);
        input.Read(game, bounds, enter, default, true);
        Assert.Equal(Screen.Confirmation, game.Screen);
        Assert.Equal("Отмена", game.Choices[game.Selected].Name);
        Assert.Contains(question.Options[0].Consequence, game.Choices[1].Detail);
        input.Read(game, Stage.Fit(1600, 1000), enter, default, true);
        Assert.Equal(Screen.Confirmation, game.Screen);
        game.Confirm();
        game.Back();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Equal(map, game.Courtyard.MapOpen);
        Assert.Empty(game.Run.History);
        input.Read(game, bounds, new KeyboardState(Keys.N), default, true);
        Assert.Equal(Screen.Story, game.Screen);
        Assert.Equal(question.Options[0].Order, game.Choices[0].Order);
        Assert.Empty(game.Run.History);
    }

    [Theory]
    [InlineData(StoryChoice.Give)]
    [InlineData(StoryChoice.Keep)]
    [InlineData(StoryChoice.Pass)]
    public void TheSavedAnswerChangesTheConversationAndTheArchiveCannotChooseAgain(StoryChoice choice)
    {
        var store = new MemoryCampaignStore();
        var order = new Decision.Testimony(StoryChapter.Gates, choice);
        string line;
        using (var session = CampaignSession.Open(store))
        {
            var game = new Journey(session, 37);
            game.Confirm();
            Assert.Contains(game.AtGate!.Title, game.Choices[0].Detail);
            game.ReadNames();
            game.Select(game.Choices.ToList().FindIndex(c => c.Order == order));
            game.Confirm();
            Assert.Empty(game.Run!.History);
            game.Select(1);
            game.Confirm();
            Assert.Equal(Screen.Story, game.Screen);
            var result = Assert.Single(game.Choices).Story!;
            Assert.Equal(choice, result.Choice);
            Assert.Empty(result.Options);
            line = result.Dialogue;
            Assert.Equal(order, Assert.Single(game.Run.History));
            game.Back();
            Assert.Equal(result.Inscription, game.AtGate!.Inscription);
            Assert.DoesNotContain(result.Title, game.Choices[0].Detail);
            game.Confirm();
            Assert.Equal(Screen.Battle, game.Screen);
        }
        using var next = CampaignSession.Open(store);
        var run = next.Current!;
        while (run.Battle is { } battle)
            Assert.Equal(DecisionStatus.Accepted,
                next.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))).Status);
        var restored = new Journey(next, 0);
        restored.ReadNames();
        var page = Assert.Single(restored.Choices).Story!;
        Assert.NotEqual(line, page.Dialogue);
        Assert.Equal(choice, page.Choice);
        int saves = store.CheckpointAttempts;
        restored.Archive();
        restored.Select(restored.Choices.ToList().FindIndex(c => c.Name == StoryBook.Title));
        restored.Confirm();
        restored.Confirm();
        Assert.Equal(Screen.Story, restored.Screen);
        var archived = Assert.Single(restored.Choices);
        Assert.Equal(page.Dialogue, archived.Story!.Dialogue);
        Assert.Equal(page.Summary, archived.Detail);
        Assert.Null(archived.Order);
        Assert.Empty(archived.Story.Options);
        restored.Confirm();
        Assert.Equal(saves, store.CheckpointAttempts);
        Assert.Equal(order, Assert.Single(run.History.OfType<Decision.Testimony>()));
    }

    [Fact]
    public void EarlierMeetingsDoNotSpendTheChoiceAtTheFerryOrCloseTheTravellersShop()
    {
        var run = CryptCheckpoint.Before(5);
        var previous = run.History.Count;
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        game.ReadNames();
        Assert.Equal(StoryChapter.Bridges, game.Choices[0].Story!.Chapter);
        game.Select(game.Choices.Count - 1);
        game.Confirm();
        Assert.Equal(StoryChapter.Gates, Assert.Single(game.Choices).Story!.Chapter);
        game.Confirm();
        Assert.Equal(StoryChapter.Bridges, game.Choices[0].Story!.Chapter);
        game.Back();
        game.Visit(CampSite.Well);
        Assert.Equal(Screen.Bargain, game.Screen);
        Assert.Equal(previous, run.History.Count);
    }

    [Theory]
    [InlineData(StoryChoice.Give)]
    [InlineData(StoryChoice.Keep)]
    [InlineData(StoryChoice.Pass)]
    public void TheCrownShowsTheFirstEndingAndKeepsEchoAsThePrimaryAction(StoryChoice answer)
    {
        var reference = EchoCheckpoint.Before();
        var run = reference.Restart();
        foreach (var decision in reference.History.TakeWhile(d => d is not Decision.EnterEcho))
        {
            if (decision is Decision.Enter && run.Story[^1].Options.Length > 0 && answer != StoryChoice.Pass)
                Assert.True(run.Play(new Decision.Testimony(run.Story[^1].Chapter, answer)));
            Assert.True(run.Play(decision));
        }
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Assert.Equal(Screen.Crowned, game.Screen);
        Assert.Equal(run.Story[0].Ending, game.Choices[game.Selected].Story!.Ending);
        Assert.Equal(answer, game.Choices[game.Selected].Story!.Choice);
        Assert.IsType<Decision.EnterEcho>(game.Choices[game.Selected].Order);
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == StoryBook.Title));
        game.Confirm();
        Assert.Equal(Enum.GetValues<StoryChapter>(), game.Choices.Select(c => c.Story!.Chapter));
        Assert.All(game.Choices, c =>
        {
            Assert.NotNull(c.Story!.Ending);
            Assert.Null(c.Order);
        });
        game.Back();
        game.Select(0);
        game.Confirm();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.True(run.EnteredEcho);
        game.ReadNames();
        Assert.Equal(run.Story[0].Ending, game.Choices[0].Story!.Ending);
    }
}
