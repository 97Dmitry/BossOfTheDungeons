using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.Xna.Framework;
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
    public void RewindingAConversationInCampAndTheArchiveNeverReopensTheChoice()
    {
        var store = new MemoryCampaignStore();
        using var session = CampaignSession.Open(store);
        Assert.True(session.Start("Искра", CharacterClassEnum.Mage, 37));
        var run = session.Current!;
        string question = run.Story[0].Dialogue;
        var answer = new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give);
        Assert.Equal(DecisionStatus.Accepted, session.Play(answer).Status);
        string reply = run.Story[0].Dialogue;
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Treasury)).Status);
        while (run.Battle is { } battle)
            Assert.Equal(DecisionStatus.Accepted,
                session.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))).Status);
        string latest = run.Story[0].Dialogue;
        Assert.Distinct(new[] { question, reply, latest });
        var game = new Journey(session, 37);
        int writes = store.CheckpointAttempts;
        game.ReadNames();
        ReadBack();
        game.Back();
        game.Archive();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == StoryBook.Title));
        game.Confirm();
        game.Confirm();
        ReadBack();
        Assert.Equal(writes, store.CheckpointAttempts);
        Assert.Equal(answer, Assert.Single(run.History.OfType<Decision.Testimony>()));

        void ReadBack()
        {
            var input = new Controls();
            string Dialogue() => game.Choices[game.Selected].Story!.Dialogue;
            Assert.Equal(latest, Dialogue());
            input.Read(game, Stage.Fit(1280, 720), new KeyboardState(Keys.Left), default, true);
            Assert.Equal(reply, Dialogue());
            input.Read(game, Stage.Fit(1920, 1080), new KeyboardState(Keys.Home), default, true);
            Assert.Equal(question, Dialogue());
            Assert.Null(game.Choices[game.Selected].Order);
            Assert.Empty(game.Choices[game.Selected].Story!.Options);
            input.Read(game, Stage.Fit(1920, 1080), new KeyboardState(Keys.End), default, true);
            Assert.Equal(latest, Dialogue());
            Assert.Equal(Screen.Story, game.Screen);
        }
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
        var input = new Controls();
        var size = Stage.Fit(1280, 720);
        GamePadState Pad(Buttons key = 0) => new(Vector2.Zero, Vector2.Zero, 0, 0, key);
        input.Read(game, size, default, default, true, Pad());
        input.Read(game, size, default, default, true, Pad(Buttons.Y));
        Assert.Equal(StoryMoment.Meeting, game.Choices[0].Story!.Moment);
        input.Read(game, size, default, default, true, Pad(Buttons.X));
        Assert.Equal(StoryMoment.Return, game.Choices[0].Story!.Moment);
        game.Confirm();
        Assert.Equal(StoryChapter.Bridges, game.Choices[0].Story!.Chapter);
        game.Select(1);
        input.Read(game, size, new KeyboardState(Keys.End), default, true);
        Assert.Equal(Screen.Story, game.Screen);
        Assert.Equal(1, game.Selected);
        Assert.Equal(run.Story[^1].Options[1].Consequence, game.Choices[1].Detail);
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
        var input = new Controls();
        int decisions = run.History.Count;
        for (int i = 0; i < game.Choices.Count; i++)
        {
            game.Select(i);
            var ending = game.Choices[i].Story!;
            game.Adjust(-1);
            Assert.Equal(StoryMoment.Return, game.Choices[i].Story!.Moment);
            Assert.Null(game.Choices[i].Story!.Ending);
            Click(StoryPainter.First, 1280, 720);
            Assert.Equal(StoryMoment.Meeting, game.Choices[i].Story!.Moment);
            Click(StoryPainter.Next, 1920, 1080);
            Assert.Equal(StoryMoment.Answer, game.Choices[i].Story!.Moment);
            Click(StoryPainter.Previous, 1280, 720);
            Assert.Equal(StoryMoment.Meeting, game.Choices[i].Story!.Moment);
            Click(StoryPainter.Latest, 1920, 1080);
            Assert.Equal(i, game.Selected);
            Assert.Same(ending, game.Choices[i].Story);
        }
        Assert.Equal(decisions, run.History.Count);
        game.Back();
        game.Select(0);
        game.Confirm();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.True(run.EnteredEcho);
        game.ReadNames();
        Assert.Equal(run.Story[0].Ending, game.Choices[0].Story!.Ending);

        void Click(Rectangle target, int width, int height)
        {
            var point = target.Center;
            var mouse = new MouseState(point.X * width / Stage.Width, point.Y * height / Stage.Height,
                0, ButtonState.Pressed, 0, 0, 0, 0);
            var bounds = Stage.Fit(width, height);
            input.Read(game, bounds, default, mouse, true);
            input.Read(game, bounds, default, default, true);
        }
    }
}
