using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private Point? _chartPress;
    private Point? _dragAnchor;

    private void NavigateChart(Journey game, TalentOverview chart, Input input)
    {
        if (input.Back || input.Hit(TalentChartPainter.Cancel)) game.Back();
        else if (input.Confirm || input.Hit(TalentChartPainter.Accept)) game.Confirm();
        else if (input.Digit(0) || input.Hit(TalentChartPainter.Reset)) chart.Reset();
        else if (input.Key(Keys.OemPlus) || input.Key(Keys.Add) || input.Pad(Buttons.RightTrigger) ||
            input.Hit(TalentChartPainter.Expand)) chart.Zoom(1, Anchor());
        else if (input.Key(Keys.OemMinus) || input.Key(Keys.Subtract) || input.Pad(Buttons.LeftTrigger) ||
            input.Hit(TalentChartPainter.Shrink)) chart.Zoom(-1, Anchor());
        else if (input.Left || input.Key(Keys.Q)) game.FollowLink(-1);
        else if (input.Right || input.Key(Keys.E)) game.FollowLink(1);
        else if (input.Pad(Buttons.X) || input.Key(Keys.PageUp)) game.ShiftArea(-1);
        else if (input.Pad(Buttons.Y) || input.Key(Keys.PageDown)) game.ShiftArea(1);
        else if (input.Key(Keys.K)) chart.Link = 2;
        else if (input.Scroll != 0 && input.Wheel == 0) game.MoveInChart(input.Scroll);
        else
        {
            int links = Talents.Neighbours(game.CurrentBranch).Length;
            for (int i = 0; i < links; i++)
                if (input.Number(i) || input.Hit(TalentChartPainter.Link(i)))
                {
                    game.TakeLink(i);
                    return;
                }
            for (int i = 0; i < game.CurrentBranch.Nodes.Length; i++)
                if (input.Hit(TalentChartPainter.Row(i)))
                {
                    game.VisitBranch(game.CurrentBranch, i);
                    return;
                }
            PanChart(game, chart, input);
            return;
        }
        _chartPress = _dragAnchor = chart.Pointer = null;

        Point Anchor()
        {
            var selection = chart.Position(game.CurrentBranch.Nodes[game.BranchRow]).ToPoint();
            return TalentOverview.Bounds.Contains(selection) ? selection : TalentOverview.Bounds.Center;
        }
    }

    private void PanChart(Journey game, TalentOverview chart, Input input)
    {
        if (input.Point is not { } point || !TalentOverview.Bounds.Contains(point))
        {
            _chartPress = _dragAnchor = chart.Pointer = null;
            return;
        }

        if (input.Wheel != 0) chart.Zoom(input.Wheel, point);
        if (input.Clicked) _chartPress = point;
        chart.Pointer = point;
        if (_chartPress is not { } press) return;
        // A node under the button is selected only on release. Once the pointer travels
        // four pixels it owns the pan, even if it returns to the same node.
        if (_dragAnchor != null || (point - press).ToVector2().LengthSquared() >= 16)
        {
            chart.Pan(point - (_dragAnchor ?? press));
            _dragAnchor = point;
            chart.Pointer = null;
        }
        if (input.Down) return;
        if (_dragAnchor == null && chart.Hit(point, game.CurrentBranch) is { } talent)
        {
            var branch = Talents.Branches.First(b => b.Nodes.Contains(talent));
            game.VisitBranch(branch, branch.Nodes.IndexOf(talent));
        }
        _chartPress = _dragAnchor = null;
    }
}
