using BossOfTheDungeons.Application.Preferences;
using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Settings;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class SettingsTests
{
    private static readonly Rectangle Size = Stage.Fit(1440, 810);

    [Fact]
    public void TheMixerKeepsThreeIndependentLevelsEvenWhenMuted()
    {
        var panel = new SettingsPanel(new(Music: -4, Effects: 105, Ambience: 3));
        Assert.Equal(new FeedbackOptions(0, 100, 3), panel.Options);
        void Press(Keys key)
        {
            Assert.True(panel.Read(Size, new KeyboardState(key), default, default, true));
            Assert.True(panel.Read(Size, default, default, default, true));
        }
        Press(Keys.F9);
        Press(Keys.Left);
        Press(Keys.Right);
        Press(Keys.Down);
        Press(Keys.Right);
        Press(Keys.Left);
        Press(Keys.Down);
        Press(Keys.Left);
        Press(Keys.Down);
        Press(Keys.Enter);
        Assert.Equal(new FeedbackOptions(5, 95, 0, Muted: true), panel.Options);
        Press(Keys.Up);
        Press(Keys.End);
        Press(Keys.Down);
        Press(Keys.Space);
        Assert.Equal(new FeedbackOptions(5, 95, 100), panel.Options);
        Press(Keys.Down);
        Press(Keys.Left);
        Press(Keys.Down);
        Press(Keys.Right);
        Press(Keys.Down);
        Press(Keys.Enter);
        Assert.Equal(new FeedbackOptions(5, 95, 100, Captions: false, ReduceFlashes: true, Shake: false), panel.Options);
    }

    [Fact]
    public void OpeningAndClosingOverCombatConsumesInputWithoutSkippingOrSpendingATurn()
    {
        using var client = new GameClient(Launch.Parse(["--demo"])!);
        var run = client.Solo!.Run!;
        int count = run.History.Count;
        var panel = new SettingsPanel(new());
        var controls = new Controls();
        void Frame(KeyboardState keys, bool animating)
        {
            bool consumed = panel.Read(Size, keys, default, default, true);
            Assert.Equal(Playback.None, controls.Read(client, Size, keys, default, !consumed, default, animating));
        }

        Frame(new(Keys.F9, Keys.Enter), true);
        Frame(new(Keys.F9), true);
        Assert.True(panel.Open);
        Frame(new(Keys.Escape, Keys.Enter), true);
        Assert.False(panel.Open);
        Frame(new(Keys.Escape, Keys.Enter), false);
        Assert.Equal(count, run.History.Count);
        Assert.Same(run, client.Solo!.Run);
        Frame(default, false);
        Frame(new(Keys.Enter), false);
        Assert.Equal(count + 1, run.History.Count);
    }

    [Fact]
    public void ConnectingOrRefocusingWithHeldKeysDoesNotChangeSettings()
    {
        var panel = new SettingsPanel(new());
        void Read(Buttons buttons = 0, bool active = true) => panel.Read(Size, default, default,
            new GamePadState(Vector2.Zero, Vector2.Zero, 0, 0, buttons), active);
        Read(Buttons.RightStick);
        Assert.False(panel.Open);
        Read();
        Read(Buttons.RightStick);
        Read(Buttons.RightStick);
        Assert.True(panel.Open);
        Read(Buttons.DPadRight, active: false);
        Read(Buttons.DPadRight);
        Assert.Equal(new FeedbackOptions(), panel.Options);
        Read();
        Read(Buttons.DPadLeft);
        Assert.Equal(new FeedbackOptions(Music: 50), panel.Options);
        Read(Buttons.DPadUp);
        Read(Buttons.A);
        Read(Buttons.A);
        Assert.False(panel.Options.Shake);
        Read(Buttons.B);
        Assert.False(panel.Open);
    }

    [Fact]
    public void TheVolumeThumbReachesBothLimitsAndTheWheelMovesFivePointsBack()
    {
        var panel = new SettingsPanel(new());
        panel.Read(Size, new KeyboardState(Keys.F9), default, default, true);
        var slider = SettingsPanel.Slider(2);
        void Read(int x, int wheel, bool clicked) =>
            panel.Read(Size, default, new MouseState(x, slider.Center.Y, wheel,
                clicked ? ButtonState.Pressed : ButtonState.Released, default, default, default, default), default, true);
        Read(slider.Right + 7, 0, true);
        Assert.Equal(100, panel.Options.Ambience);
        Read(slider.Right, 0, false);
        Read(slider.Right, -120, false);
        Assert.Equal(95, panel.Options.Ambience);
        Read(slider.Left - 7, -120, true);
        Assert.Equal(0, panel.Options.Ambience);
        Read(slider.Left, 0, false);
        Assert.Equal(5, panel.Options.Ambience);
    }

    [Fact]
    public void ClickingAndDraggingInALetterboxedWindowKeepsTheOriginalChannelAndIgnoresBars()
    {
        var size = Stage.Fit(720, 600);
        var panel = new SettingsPanel(new());
        bool Read(Point p, bool down, bool home = false, bool active = true)
        {
            var mouse = new MouseState(size.X + p.X / 2, size.Y + p.Y / 2, 0,
                down ? ButtonState.Pressed : ButtonState.Released, default, default, default, default);
            return panel.Read(size, default, mouse, default, active, home);
        }
        var button = SettingsPanel.OpenButton.Center;
        Assert.False(Read(button, true));
        Read(button, false);
        Assert.True(Read(button, true, home: true));
        Assert.True(panel.Open);
        Read(button, false);
        var track = SettingsPanel.Slider(1);
        Read(track.Center, true);
        Assert.Equal(new FeedbackOptions(Effects: 50), panel.Options);
        Read(new(track.Right + 42, track.Y + 80), true);
        Assert.Equal(100, panel.Options.Effects);
        Read(new(track.X, -16), true);
        Assert.Equal(100, panel.Options.Effects);
        Read(new(track.X, track.Y), true, active: false);
        Read(new(track.X, track.Y), true);
        Assert.Equal(100, panel.Options.Effects);
        Read(track.Center, false);
        Read(SettingsPanel.Row(4).Center, true);
        Assert.Equal(new FeedbackOptions(Effects: 100, Captions: false), panel.Options);
        Read(default, false);
        Assert.True(Read(SettingsPanel.CloseButton.Center, true));
        Assert.False(panel.Open);
    }
}
