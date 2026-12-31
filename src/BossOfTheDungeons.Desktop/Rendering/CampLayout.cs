using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class CampLayout
{
    public static Rectangle Map => new(26, 727, 245, 58);
    public static Rectangle Names => new(484, 172, 472, 76);
    public static Rectangle MapNames => new(78, 26, 532, 50);
    public static Rectangle Use => new(895, 727, 289, 58);
    public static Rectangle Exit => new(1203, 727, 215, 58);

    public static readonly (CampSite Site, string Name, Rectangle Button)[] Services =
    [
        (CampSite.Forge, "Кузня", new(724, 555, 208, 49)),
        (CampSite.Market, "Лавка", new(948, 555, 208, 49)),
        (CampSite.Archive, "Хроника", new(1172, 555, 208, 49))
    ];

    public static Rectangle Hall(int index, int count)
    {
        int stride = count == 4 ? 174 : 234;
        return new(count == 1 ? 941 : 706 + index * stride, 239, stride - 12, 113);
    }

    public static int HallCount(Journey game)
    {
        int count = 0;
        while (count < game.Choices.Count && game.Choices[count].Order is Decision.Enter) count++;
        return count;
    }

    public static int? RouteAt(Journey game, Point point)
    {
        int count = HallCount(game);
        for (int i = 0; i < count; i++)
            if (Hall(i, count).Contains(point)) return i;
        return null;
    }
}
