using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private KeyboardState _keys;
    private MouseState _mouse;

    public void Read(Journey game, Rectangle bounds, KeyboardState keys, MouseState mouse, bool active)
    {
        var previous = _keys;
        var last = _mouse;
        _keys = keys;
        _mouse = mouse;
        if (!active) return;

        bool Pressed(Keys key) => keys.IsKeyDown(key) && previous.IsKeyUp(key);
        if (Pressed(Keys.Escape)) game.Back();
        else if (Pressed(Keys.Enter) || Pressed(Keys.Space)) game.Confirm();
        else if (Pressed(Keys.Up) || Pressed(Keys.W)) game.Move(-1);
        else if (Pressed(Keys.Down) || Pressed(Keys.S)) game.Move(1);
        else if (Pressed(Keys.Left) || Pressed(Keys.A)) game.Adjust(-1);
        else if (Pressed(Keys.Right) || Pressed(Keys.D)) game.Adjust(1);
        else if (Pressed(Keys.X)) game.Interrupt();
        else if (Pressed(Keys.F)) game.Empower();
        else if (Pressed(Keys.J)) game.Log();
        else if (Pressed(Keys.I)) game.Inspect();
        else
        {
            for (int i = 0; i < Math.Min(9, game.Choices.Count); i++)
                if (Pressed(Keys.D1 + i) || Pressed(Keys.NumPad1 + i))
                {
                    game.Select(i);
                    return;
                }
            if (Stage.Map(bounds, mouse.Position) is not { } point) return;
            if (mouse.ScrollWheelValue != last.ScrollWheelValue)
            {
                game.Move(mouse.ScrollWheelValue > last.ScrollWheelValue ? -1 : 1);
                return;
            }
            bool clicked = mouse.LeftButton == ButtonState.Pressed && last.LeftButton == ButtonState.Released;
            if (clicked) Pointer(game, point);
        }
    }

    private static void Pointer(Journey game, Point point)
    {
        if (Stage.Journal.Contains(point) && game.HasLog)
        {
            game.Log();
            return;
        }
        int count = game.Choices.Count;
        if (game.Screen == Screen.Battle)
        {
            for (int i = 0; i < count; i++)
                if (Stage.Skill(i, count).Contains(point)) game.Select(i);
            if (Stage.Apply.Contains(point)) game.Confirm();
            else if (BattlePainter.Inspect.Contains(point)) game.Inspect();
            else if (BattlePainter.ToMenu.Contains(point)) game.Back();
            else if (Stage.Empower.Contains(point)) game.Empower();
            else if (Stage.Interrupt.Contains(point)) game.Interrupt();
            else
            {
                int enemies = game.Run!.Battle!.Enemies.Count;
                for (int i = 0; i < enemies; i++)
                    if (Stage.Target(i, enemies).Contains(point)) game.Aim(i);
            }
            return;
        }

        if (Stage.Accept.Contains(point)) game.Confirm();
        else if (Stage.Back.Contains(point)) game.Back();
        else if (game.AdjustHint.Length > 0 && Stage.Adjust.Contains(point)) game.Adjust(1);
        else
        {
            int first = Stage.First(game.Selected, count);
            for (int row = 0; row < Math.Min(8, count); row++)
                if (Stage.Option(row).Contains(point))
                {
                    game.Select(first + row);
                    return;
                }
        }
    }
}
