using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private static bool HandleTree(Journey game, Input input)
    {
        if (input.Key(Keys.OemPlus) || input.Key(Keys.Add) || input.Pad(Buttons.RightTrigger)) game.ZoomTalents(1);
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
