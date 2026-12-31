using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    internal static Vector2 Direction(KeyboardState keys, GamePadState pad)
    {
        int Down(Keys key) => keys.IsKeyDown(key) ? 1 : 0;
        var stick = pad.ThumbSticks.Left;
        return new Vector2(Down(Keys.D) - Down(Keys.A), Down(Keys.S) - Down(Keys.W))
            + new Vector2(stick.X, -stick.Y);
    }

    private bool HandleCamp(Journey game, Input input)
    {
        var walk = game.Courtyard;
        bool well = game.AtWell != null;
        if (game.AtGate != null && (input.Key(Keys.N) || input.Pad(Buttons.Back) ||
            input.Hit(walk.MapOpen ? CampLayout.MapNames : CampLayout.Names)))
        {
            game.ReadNames();
            return true;
        }
        if (input.Key(Keys.M) || input.Pad(Buttons.Y))
        {
            walk.Map(!walk.MapOpen);
            return true;
        }
        if (well && (input.Key(Keys.X) || input.Pad(Buttons.X)))
        {
            game.Visit(CampSite.Well);
            return true;
        }
        if (walk.MapOpen)
        {
            if (input.Back || input.Hit(Stage.Back)) walk.Map(false);
            else if (input.Clicked && input.Point is { } p)
            {
                foreach (var (site, _, button) in CampLayout.Services)
                    if (button.Contains(p))
                    {
                        game.Visit(site);
                        return true;
                    }
                if (CampLayout.RouteAt(game, p) is not int index) return false;
                game.Select(index);
            }
            else return false;
            return true;
        }
        if (input.Back || input.Hit(CampLayout.Exit)) game.Back();
        else if (input.Hit(CampLayout.Map)) walk.Map(true);
        else if (input.Confirm || input.Key(Keys.E) || input.Hit(CampLayout.Use))
            game.Visit(walk.Nearby(well)?.Site ?? CampSite.Gate);
        else if (input.Clicked && input.Point is { } at) walk.Approach(at, well);
        else if (_stick == 0 && (input.Page != 0 || input.Wheel != 0 ||
            input.Key(Keys.Up) || input.Key(Keys.Down) || input.Left || input.Right ||
            input.Pad(Buttons.DPadUp | Buttons.DPadDown) || input.KeysNow != _keys && Enumerable.Range(0, 9).Any(input.Number)))
        {
            walk.Map(true);
            return false;
        }
        return true;
    }
}
