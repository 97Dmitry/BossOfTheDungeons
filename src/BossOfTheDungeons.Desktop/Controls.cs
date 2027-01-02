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
        if (!active || animating || game?.TalentChart == null || game.Filter != null)
            _chartPress = _dragAnchor = null;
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
            if (client?.Browser is { ClosePending: true } open)
            {
                if (input.Back || input.Hit(DesignerLayout.Cancel)) open.AnswerClose(false);
                else if (input.Submit || input.Hit(DesignerLayout.Accept)) open.AnswerClose(true);
            }
            else if (client != null && (input.Key(Keys.F8) || input.Pad(Buttons.Start) ||
                !animating && client.Still && game?.CanReplayTurn == true && input.Hit(MenuPainter.Replay(game))))
            {
                client.ToggleMotion();
                result = Playback.Skip;
            }
            else if (animating)
            {
                if (input.Clicked || input.Back || input.Confirm) result = Playback.Skip;
            }
            else if (client?.Browser is { } editor)
            {
                if (editor.Orders != null) Fight(editor, input);
                else if (editor.Designer is { } designer)
                    Design(editor, designer, input, mouse.LeftButton == ButtonState.Released &&
                        _mouse.LeftButton == ButtonState.Pressed);
                else Browse(editor, input);
            }
            else if (game == null) Menu(client!, input);
            else if (client is { Still: false } && game.Choices[game.Selected].Replay != null &&
                (input.Key(Keys.R) || input.Pad(Buttons.X) || input.Hit(MenuPainter.Replay(game)) ||
                    game.CanReplayTurn && (input.Confirm || input.Hit(Stage.Accept))))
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
        if (game.Screen == Screen.Talents && HandleTree(game, input)) return;
        if (input.Back) { game.Back(); return; }
        if (DisciplineMap.Visible(game))
        {
            int refund = game.Choices.Count - 1;
            if (input.Key(Keys.R) || input.Pad(Buttons.X)) { game.Select(refund); return; }
            if (input.Left || input.Right || input.Key(Keys.A) || input.Key(Keys.D))
            {
                int delta = input.Left || input.Key(Keys.A) ? -1 : 1;
                game.Select(DisciplineMap.Shift(game.Selected, delta, refund));
                return;
            }
            if (input.Clicked)
                for (int i = 0; i < refund; i++)
                    if (input.Hit(DisciplineMap.Tile(i))) { game.Select(i); return; }
        }
        if (game.PartyPractice != null) { PlayParty(game, input); return; }
        if (game.CanPractice && (input.Key(Keys.T) || input.Pad(Buttons.Y) || input.Hit(MenuPainter.Practice)))
        {
            game.StartPractice();
            return;
        }
        if (game.CanContinueBattle && (input.Key(Keys.G) || input.Pad(Buttons.RightTrigger) || input.Hit(MenuPainter.ContinueBattle)))
        {
            game.StartPractice(continueBattle: true);
            return;
        }
        if (game.Practice != null && game.Screen is Screen.Battle or Screen.PracticeResult)
        {
            if (input.Key(Keys.T) || input.Pad(Buttons.LeftTrigger) || input.Hit(BattlePainter.Retry))
            {
                game.RetryPractice();
                return;
            }
            if (input.Key(Keys.U) || input.Pad(Buttons.LeftShoulder) || input.Hit(BattlePainter.Undo))
            {
                game.UndoPractice();
                return;
            }
            if (game.Screen == Screen.PracticeResult)
            {
                if (input.Key(Keys.J) || input.Pad(Buttons.Back) || input.Hit(Stage.Journal)) game.Log();
                else if (input.Confirm || input.Hit(BattlePainter.ToReview)) game.Back();
                return;
            }
        }
        if (game.Screen == Screen.Battle) { Fight(game, input); return; }
        if (game.Choices[game.Selected].Conversation is { } line)
        {
            if (input.Key(Keys.Home) || input.Pad(Buttons.Y) || input.Hit(StoryPainter.First))
            {
                game.Adjust(-line.Index);
                return;
            }
            if (input.Key(Keys.End) || input.Pad(Buttons.X) || input.Hit(StoryPainter.Latest))
            {
                game.Adjust(line.Count - 1 - line.Index);
                return;
            }
            if (input.Hit(StoryPainter.Previous)) { game.Adjust(-1); return; }
            if (input.Hit(StoryPainter.Next)) { game.Adjust(1); return; }
        }

        if (game.Choices[game.Selected].Fitting != null && (input.Key(Keys.C) || input.Pad(Buttons.Y))) game.Compare(1);
        else if (input.Confirm || input.Hit(Stage.Accept)) game.Confirm();
        else if (input.Hit(Stage.Back)) game.Back();
        else if (input.Move != 0) game.Move(input.Move);
        else if (input.Left || input.Key(Keys.A)) game.Adjust(-1);
        else if (input.Right || input.Key(Keys.D) || game.AdjustHint.Length > 0 && input.Hit(Stage.Adjust)) game.Adjust(1);
        else if (input.Key(Keys.J) || input.Pad(Buttons.Back) || game.HasLog && input.Hit(Stage.Journal)) game.Log();
        else if (input.Key(Keys.I) || input.Pad(Buttons.Y)) game.Inspect();
        else if (input.Page != 0) game.Select(Stage.Page(game.Selected, game.Choices.Count, input.Page));
        else
        {
            if (!input.Clicked && input.KeysNow == _keys) return;
            int count = game.Choices.Count;
            int first = Stage.First(game.Selected, count);
            for (int i = 0; i < count; i++)
            {
                int row = i - first;
                if (input.Digit(game.IsTurnList ? i : i + 1) || row is >= 0 and < 8 && input.Hit(Stage.Option(row)))
                {
                    game.Select(i);
                    return;
                }
            }
        }
    }

    private void Fight(IBattleInput game, Input input)
    {
        if (input.Back || input.Hit(BattlePainter.ToMenu)) game.Back();
        else if (input.Confirm || input.Hit(Stage.Apply)) game.Confirm();
        else if (input.Move != 0) game.Move(input.Move);
        else if (input.Left || input.Key(Keys.A)) game.Adjust(-1);
        else if (input.Right || input.Key(Keys.D)) game.Adjust(1);
        else if (game is Journey solo && (input.Key(Keys.J) || input.Pad(Buttons.Back) || input.Hit(Stage.Journal))) solo.Log();
        else if (game is Journey live && (input.Key(Keys.I) || input.Pad(Buttons.Y) || input.Hit(BattlePainter.Inspect))) live.Inspect();
        else if (input.Key(Keys.X) || input.Pad(Buttons.RightShoulder) || input.Hit(Stage.Interrupt)) game.Interrupt();
        else if (input.Key(Keys.F) || input.Pad(Buttons.X) || input.Hit(Stage.Empower)) game.Empower();
        else if (input.Clicked || input.KeysNow != _keys)
        {
            var board = game.Orders!;
            int count = board.Choices.Count;
            for (int i = 0; i < count; i++)
            {
                if (!input.Number(i) && !input.Hit(Stage.Skill(i, count))) continue;
                game.Select(i);
                return;
            }
            int enemies = board.Battle.Enemies.Count;
            for (int i = 0; i < enemies; i++)
                if (input.Hit(Stage.Target(i, enemies))) game.Aim(i);
        }
    }

    private static void Browse(HallBrowser editor, Input input)
    {
        if (input.Back || input.Hit(HallPainter.Back)) editor.Back();
        else if (input.Key(Keys.F2) || input.Pad(Buttons.X) || input.Hit(HallPainter.Edit)) editor.Design();
        else if (input.Confirm || input.Hit(HallPainter.Accept)) editor.Confirm();
        else if (input.Move != 0) editor.Move(input.Move);
        else if (input.Left || input.Key(Keys.A) || input.Hit(HallPainter.Prev)) editor.Adjust(-1);
        else if (input.Right || input.Key(Keys.D) || input.Hit(HallPainter.Next)) editor.Adjust(1);
        else if (input.Key(Keys.F5) || input.Pad(Buttons.Y) || input.Hit(HallPainter.Reload)) editor.Reload();
        else
        {
            for (int i = 0; i < editor.Current.Exits.Length; i++)
                if (input.Number(i) || input.Hit(HallPainter.Exit(i))) editor.Select(i);
        }
    }
}
