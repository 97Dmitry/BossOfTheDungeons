using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private Fitting? _drag;
    public Point? DragPosition { get; private set; }

    private void HandleDrag(Journey game, Rectangle bounds, MouseState previous,
        MouseState current, bool active, ref bool handled)
    {
        DragPosition = null;
        var point = Stage.Map(bounds, current.Position);
        var fit = game.Choices[game.Selected].Fitting;
        if (!active || _drag != fit) _drag = null;
        if (!active) return;

        if (_drag != null)
        {
            if (current.LeftButton == ButtonState.Pressed)
            {
                DragPosition = point;
                handled = true;
                return;
            }
            _drag = null;
            if (point is not { } drop || fit == null) return;
            Choose(drop, fit);
            handled = true;
        }
        else if (current.LeftButton == ButtonState.Pressed && previous.LeftButton == ButtonState.Released
            && point is { } p)
        {
            int count = game.Choices.Count;
            int first = Stage.First(game.Selected, count);
            for (int i = 0; i < 8 && i + first < count; i++)
            {
                if (!Stage.Option(i).Contains(p) || game.Choices[first + i].Fitting is not { } candidate) continue;
                game.Select(first + i);
                _drag = candidate;
                handled = true;
                return;
            }
            if (fit == null) return;
            if (FittingLayout.Previous.Contains(p)) game.Compare(-1);
            else if (FittingLayout.Next.Contains(p)) game.Compare(1);
            else if (!Choose(p, fit)) return;
            handled = true;
        }

        bool Choose(Point destination, Fitting fitting)
        {
            if (FittingLayout.Destination(fitting, destination) is not { } slot) return false;
            if (slot != fitting.Slot && game.AdjustHint.Length > 0) game.Adjust(1);
            return true;
        }
    }
}
