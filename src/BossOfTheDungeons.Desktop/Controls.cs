using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal enum Playback { None, Skip, Replay }

internal sealed partial class Controls
{
    public void Read(Journey game, Rectangle bounds, KeyboardState keys, MouseState mouse, bool active,
        GamePadState pad = default) => Read(null, game, bounds, keys, mouse, active, pad, false);

    public Playback Read(GameClient client, Rectangle bounds, KeyboardState keys, MouseState mouse, bool active,
        GamePadState pad, bool animating = false) => Read(client, client.Solo, bounds, keys, mouse, active, pad, animating);

    private Playback Read(GameClient? client, Journey? game, Rectangle bounds, KeyboardState keys, MouseState mouse,
        bool active, GamePadState pad, bool animating)
    {
        var input = Sample(bounds, keys, mouse, pad, active);
        bool handled = false;
        if (_drag != null && (game == null || input.Back))
        {
            _drag = null;
            DragPosition = null;
            handled = game != null;
        }
        else if (game != null) HandleDrag(game, bounds, _mouse, mouse, active && !animating, ref handled);

        Playback result = Playback.None;
        if (active && !handled)
        {
            if (client != null && (input.Key(Keys.F8) || input.Pad(Buttons.Start)))
            {
                client.ToggleMotion();
                result = Playback.Skip;
            }
            else if (animating)
            {
                if (input.Clicked || input.Back || input.Confirm) result = Playback.Skip;
            }
            else if (game == null) Menu(client!, input);
            else if (client is { Still: false } && game.Choices[game.Selected].Replay != null &&
                (input.Key(Keys.R) || input.Pad(Buttons.X) || input.Hit(MenuPainter.Replay)))
                result = Playback.Replay;
            else Play(game, input);
        }

        // Even a skipped, unfocused or consumed frame advances all three devices.
        _keys = keys;
        _mouse = mouse;
        return result;
    }

    private void Play(Journey game, Input input)
    {
        if (game.Screen == Screen.Camp && HandleCamp(game, input)) return;
        if (input.Back) { game.Back(); return; }
        bool battle = game.Screen == Screen.Battle;
        if (game.Screen == Screen.Talents && HandleTree(game, input)) return;

        if (game.Choices[game.Selected].Fitting != null && (input.Key(Keys.C) || input.Pad(Buttons.Y))) game.Compare(1);
        else if (input.Confirm || input.Hit(battle ? Stage.Apply : Stage.Accept)) game.Confirm();
        else if (input.Hit(battle ? BattlePainter.ToMenu : Stage.Back)) game.Back();
        else if (input.Move != 0) game.Move(input.Move);
        else if (input.Left || input.Key(Keys.A)) game.Adjust(-1);
        else if (input.Right || input.Key(Keys.D) || game.AdjustHint.Length > 0 && input.Hit(Stage.Adjust)) game.Adjust(1);
        else if (input.Key(Keys.J) || input.Pad(Buttons.Back) || game.HasLog && input.Hit(Stage.Journal)) game.Log();
        else if (input.Key(Keys.I) || input.Pad(Buttons.Y) || battle && input.Hit(BattlePainter.Inspect)) game.Inspect();
        else if (battle && (input.Key(Keys.X) || input.Pad(Buttons.RightShoulder) || input.Hit(Stage.Interrupt))) game.Interrupt();
        else if (battle && (input.Key(Keys.F) || input.Pad(Buttons.X) || input.Hit(Stage.Empower))) game.Empower();
        else if (!battle && input.Page != 0) game.Select(Stage.Page(game.Selected, game.Choices.Count, input.Page));
        else
        {
            if (!input.Clicked && input.KeysNow == _keys) return;
            int count = game.Choices.Count;
            int first = Stage.First(game.Selected, count);
            for (int i = 0; i < count; i++)
            {
                int row = i - first;
                if (input.Number(i) || (battle ? input.Hit(Stage.Skill(i, count)) :
                    row is >= 0 and < 8 && input.Hit(Stage.Option(row))))
                {
                    game.Select(i);
                    return;
                }
            }
            if (!battle || !input.Clicked) return;
            int enemies = game.Run!.Battle!.Enemies.Count;
            for (int i = 0; i < enemies; i++)
                if (input.Hit(Stage.Target(i, enemies))) game.Aim(i);
        }
    }
}
