using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private bool HandleTree(Journey game, Input input)
    {
        if (game.Filter is { } filter)
        {
            if (input.Back || input.Hit(Stage.Back)) game.EndTalentSearch(cancel: true);
            else
            {
                Edit(input, input.KeysNow.IsKeyDown(Keys.LeftControl) || input.KeysNow.IsKeyDown(Keys.RightControl));
                int delta = input.Page != 0 ? input.Page * filter.Visible : input.Scroll;
                bool toggle = input.Key(Keys.Tab) || input.Pad(Buttons.Back) || input.Hit(TalentMap.Available);
                filter.Update(game, Text, DisplayText(false), delta, toggle);
                if (input.Submit || input.Hit(Stage.Accept)) game.EndTalentSearch(cancel: false);
                else if (input.Clicked)
                    for (int i = 0; i < filter.Visible; i++)
                        if (input.Hit(TalentMap.Match(i)))
                        {
                            game.Select(filter.Matches[filter.First + i]);
                            game.EndTalentSearch(cancel: false);
                            break;
                        }
            }
            return true;
        }
        bool map = game.TalentChart != null;
        if (input.Key(Keys.F) || input.Pad(Buttons.LeftStick) ||
            input.Hit(map ? TalentChartPainter.Search : TalentMap.Search)) game.BeginTalentSearch();
        else if (input.Key(Keys.V) || input.Pad(Buttons.RightShoulder) ||
            input.Hit(map ? TalentChartPainter.Available : TalentMap.ShowAvailable)) game.BeginTalentSearch(availableOnly: true);
        else if (input.Key(Keys.Home) || input.Pad(Buttons.Back) ||
            input.Hit(map ? TalentChartPainter.Home : TalentMap.Home)) game.GoToClassBranch();
        else if (input.Key(Keys.O) || input.Key(Keys.Tab) || input.Pad(Buttons.LeftShoulder))
        {
            if (map) game.CloseTalentChart(cancel: false);
            else game.OpenTalentChart();
        }
        else if (game.TalentChart is { } chart) NavigateChart(game, chart, input);
        else if (input.Hit(TalentMap.Overview)) game.OpenTalentChart();
        else if (input.Key(Keys.K) || input.Hit(TalentMap.Crossings)) game.OpenTalentChart(links: true);
        else if (input.Key(Keys.Q) || input.Pad(Buttons.X) || input.Hit(TalentMap.LeftLink)) game.FollowLink(-1);
        else if (input.Key(Keys.E) || input.Pad(Buttons.Y) || input.Hit(TalentMap.RightLink)) game.FollowLink(1);
        else if (input.Key(Keys.OemPlus) || input.Key(Keys.Add) || input.Pad(Buttons.RightTrigger)) game.ZoomTalents(1);
        else if (input.Key(Keys.OemMinus) || input.Key(Keys.Subtract) || input.Pad(Buttons.LeftTrigger)) game.ZoomTalents(-1);
        else if (input.Point is not { } p || !TalentMap.Bounds.Contains(p)) return false;
        else if (input.Wheel != 0) game.ZoomTalents(input.Wheel);
        else if (!input.Clicked) return false;
        else if (TalentMap.Previous.Contains(p)) game.Adjust(-1);
        else if (TalentMap.Next.Contains(p)) game.Adjust(1);
        else if (TalentMap.Shrink.Contains(p)) game.ZoomTalents(-1);
        else if (TalentMap.Expand.Contains(p)) game.ZoomTalents(1);
        else
        {
            int count = Talents.Branches[game.BranchIndex].Nodes.Length;
            for (int i = 0; i < count; i++)
                if (TalentMap.Tile(i, game.TalentZoom).Contains(p))
                {
                    game.Select(game.BranchIndex * count + i);
                    break;
                }
        }
        return true;
    }
}
