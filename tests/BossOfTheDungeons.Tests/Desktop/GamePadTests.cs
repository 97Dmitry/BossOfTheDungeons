using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public class GamePadTests
{
    [Fact]
    public void BackFromANameOrServerRestoresTheSelectedModeAndTheHomeRow()
    {
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        client.Page.Confirm();
        client.Page.Select(1);
        client.Page.Confirm();
        client.Page.Back();
        Assert.Equal("Одна жизнь", client.Page.Rows[client.Page.Selected].Name);
        client.Page.Back();
        client.Page.Select(2);
        client.Page.Confirm();
        client.Page.Select(1);
        client.Page.Confirm();
        client.Page.Back();
        Assert.Equal("Рейтинг", client.Page.Rows[client.Page.Selected].Name);
        client.Page.Back();
        Assert.Equal("Дозор", client.Page.Rows[client.Page.Selected].Name);
    }

    private static readonly Rectangle Size = Stage.Fit(1440, 810);
    private static GamePadState Pad(Buttons buttons = 0, float x = 0, float y = 0) =>
        new(new Vector2(x, y), Vector2.Zero, 0, 0, buttons);

    [Fact]
    public void TalentLinksAndSearchReturnToTheMapWithoutSpendingPoints()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        var input = new Controls();
        void Press(Buttons buttons) => input.Read(game, Size, default, default, true, Pad(buttons));
        Press(0);
        Press(Buttons.X);
        Assert.Equal(new Decision.Learn(Talent.Temper), game.Choices[game.Selected].Order);
        Press(Buttons.Y);
        Assert.Equal(new Decision.Learn(Talent.Might), game.Choices[game.Selected].Order);
        Press(0);
        Press(Buttons.Y);
        Assert.Equal(new Decision.Learn(Talent.Haft), game.Choices[game.Selected].Order);
        Press(Buttons.LeftStick);
        Assert.NotNull(game.Filter);
        Press(Buttons.B);
        Assert.Null(game.Filter);
        Assert.Equal(Screen.Talents, game.Screen);
        Press(Buttons.Back);
        Assert.Equal(new Decision.Learn(Talent.Might), game.Choices[game.Selected].Order);
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void TheStickAndDPadKeepTheAimedEnemyThroughInspectionResizeAndDisconnection()
    {
        using var session = CampaignSession.Open();
        var game = Launch.Parse(["--demo"])!.Begin(session);
        var input = new Controls();
        int n = game.Run!.History.Count;
        var small = Stage.Fit(1024, 768);
        input.Read(game, Size, default, default, true, Pad());
        input.Read(game, Size, default, default, true, Pad(x: .15f));
        Assert.Equal(0, game.Target);
        input.Read(game, Size, default, default, true, Pad(x: .9f));
        Assert.Equal(1, game.Target);
        input.Read(game, small, default, default, true, Pad(x: .95f));
        Assert.Equal(1, game.Target);
        input.Read(game, small, default, default, true, Pad(Buttons.DPadUp));
        int selected = game.Selected;
        Assert.Equal(0, selected);
        input.Read(game, small, default, default, true, Pad(Buttons.Y));
        Assert.Equal(Screen.Inspect, game.Screen);
        input.Read(game, Size, default, default, true, Pad(Buttons.B));
        Assert.True(input.UsingPad);
        Assert.Equal("LB / RB", input.Hints("PgUp / PgDn"));
        Assert.Equal("A   Ход", input.Hints("Enter   Ход"));
        input.Read(game, Size, default, default, true);
        Assert.Equal("Enter   Ход", input.Hints("Enter   Ход"));
        Assert.False(input.UsingPad);
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal(selected, game.Selected);
        Assert.Equal(1, game.Target);
        Assert.Equal(n, game.Run.History.Count);
        input.Read(game, Size, new KeyboardState(Keys.Down), default, true);
        Assert.Equal(1, game.Selected);
        Assert.Equal(1, game.Target);
    }

    [Fact]
    public void HeldConfirmationCannotPlayOnConnectionRefocusOrWhenSkippingThePreviousFilm()
    {
        using var client = new GameClient(Launch.Parse(["--demo"])!);
        var game = client.Solo!;
        var input = new Controls();
        var run = game.Run!;
        int n = run.History.Count;
        Playback Read(bool active = true, bool playing = false, Buttons held = Buttons.A) =>
            input.Read(client, Size, default, default, active, Pad(held), playing);
        Read();
        Read();
        Read(held: 0);
        Read(active: false);
        Read();
        Read(held: 0);
        Assert.Equal(Playback.Skip, Read(playing: true));
        Read();
        Assert.Equal(n, run.History.Count);
        Read(held: 0);
        Read();
        Read();
        Assert.Equal(n + 1, run.History.Count);
        Assert.Equal(49, run.Battle!.Life);
    }

    [Fact]
    public void LandingNameEntryClassAndCampUseTheSameControllerEdges()
    {
        using var client = new GameClient(Launch.Parse(["--no-save", "--seed", "37"])!);
        var input = new Controls();
        void Read(Buttons press = 0)
        {
            input.Read(client, Size, default, default, true, Pad(press));
            client.Poll();
            input.BeginInput(client);
        }
        Read();
        Read(Buttons.A);
        Read(Buttons.DPadDown);
        Read(Buttons.A);
        Assert.Equal("Имя героя", client.Page.Prompt);
        input.Type('Д');
        input.Type('у');
        input.Type('б');
        Read();
        Read(Buttons.A);
        Read(Buttons.DPadDown);
        Read(Buttons.DPadDown);
        Read();
        Read(Buttons.DPadDown);
        Read(Buttons.A);
        Assert.Equal(Screen.Camp, client.Solo!.Screen);
        var run = client.Solo.Run!;
        Assert.Equal("Дуб", run.Hero.Name);
        Assert.Equal(CharacterClassEnum.Mage, run.Hero.Class);
        Assert.True(run.Rules.OneLife);
        Read(Buttons.A);
        Assert.Empty(run.History);
        Read(Buttons.B);
        Assert.Null(client.Solo);
        Assert.Equal("Новый поход", client.Page.Rows[client.Page.Selected].Name);
    }

    [Fact]
    public void JournalAndMotionButtonsDoNotSpendATurn()
    {
        using var client = new GameClient(Launch.Parse(["--demo"])!);
        var game = client.Solo!;
        var input = new Controls();
        int n = game.Run!.History.Count;
        void Read(Buttons press = 0) => input.Read(client, Size, default, default, true, Pad(press));
        Read();
        Read(Buttons.Back);
        Assert.Equal(Screen.Log, game.Screen);
        Read(Buttons.B);
        Assert.Equal(Screen.Battle, game.Screen);
        Read(Buttons.Start);
        Read(Buttons.Start);
        Assert.True(client.Still);
        Assert.Equal(n, game.Run.History.Count);
    }

    [Fact]
    public void MouseAndControllerCanChangeHandsWithoutSpendingTheItemUntilKeyboardConfirmation()
    {
        var run = Enumerable.Range(0, 100).Select(seed => Campaign.Start("Лис", CharacterClassEnum.Rogue, seed))
            .First(c => Inventory.Slots(c.Hero.Inventory.Bag[0]).Length == 2);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 0);
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Снаряжение"));
        game.Confirm();
        var input = new Controls();
        input.Read(game, Size, default, default, true, Pad());
        var first = Assert.IsType<Decision.Equip>(game.Choices[game.Selected].Order);
        input.Read(game, Size, default, default, true, Pad(Buttons.DPadRight));
        var second = Assert.IsType<Decision.Equip>(game.Choices[game.Selected].Order);
        Assert.NotEqual(first.Slot, second.Slot);
        Assert.True(input.UsingPad);
        var point = Stage.Adjust.Center;
        var click = new MouseState(point.X, point.Y, 0, ButtonState.Pressed, 0, 0, 0, 0);
        input.Read(game, Size, default, click, true, Pad());
        Assert.False(input.UsingPad);
        Assert.Equal(first, game.Choices[game.Selected].Order);
        Assert.Empty(run.History);
        input.Read(game, Stage.Fit(1280, 720), new KeyboardState(Keys.Enter), default, true, Pad());
        Assert.Equal(first, Assert.Single(run.History));
    }

    [Fact]
    public void TheShouldersAndPageKeysNavigateTheSameListWithoutEnteringARoom()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        var input = new Controls();
        input.Read(game, Size, default, default, true, Pad());
        input.Read(game, Size, default, default, true, Pad(Buttons.RightShoulder));
        Assert.Equal(8, game.Selected);
        input.Read(game, Size, new KeyboardState(Keys.PageUp), default, true);
        Assert.Equal(0, game.Selected);
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void BothPageControlsStopAtTheListEndsWithoutOpeningOrExiting()
    {
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        var input = new Controls();
        input.Read(client, Size, default, default, true, Pad());
        input.Read(client, Size, default, default, true, Pad(Buttons.RightShoulder));
        Assert.Equal("Выйти", client.Page.Rows[client.Page.Selected].Name);
        input.Read(client, Size, new KeyboardState(Keys.PageUp), default, true, Pad());
        Assert.Equal("Новый поход", client.Page.Rows[client.Page.Selected].Name);
        Assert.False(client.Exiting);
    }

    [Fact]
    public void TriggerZoomPreservesTheCurrentTalentAndHoldingDoesNotRepeatAfterChangingDevices()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        game.Select(2);
        var selected = game.Choices[game.Selected].Order;
        var input = new Controls();
        input.Read(game, Size, default, default, true, Pad());
        var zoom = new GamePadState(Vector2.Zero, Vector2.Zero, 0, 1, (Buttons)0);
        input.Read(game, Size, default, default, true, zoom);
        Assert.Equal(120, game.TalentZoom);
        input.Read(game, Size, new KeyboardState(Keys.OemMinus), default, true, zoom);
        input.Read(game, Size, default, default, true, zoom);
        Assert.Equal(100, game.TalentZoom);
        Assert.Equal(selected, game.Choices[game.Selected].Order);
        Assert.Empty(game.Run!.History);
    }
}
