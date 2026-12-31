using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// All draw and hit regions are in the same logical coordinates.
internal static class Stage
{
    public const int Width = 1440, Height = 810;

    public static Rectangle Fit(int width, int height)
    {
        if (width <= 0 || height <= 0) return Rectangle.Empty;
        double scale = Math.Min((double)width / Width, (double)height / Height);
        int w = (int)Math.Round(Width * scale), h = (int)Math.Round(Height * scale);
        return new Rectangle((width - w) / 2, (height - h) / 2, w, h);
    }

    public static Point? Map(Rectangle bounds, Point cursor) => bounds.Contains(cursor)
        ? new Point((cursor.X - bounds.X) * Width / bounds.Width, (cursor.Y - bounds.Y) * Height / bounds.Height)
        : null;

    public static Rectangle Empower => new(953, 757, 201, 46);
    public static Rectangle Interrupt => new(1182, 757, 212, 46);
    public static Rectangle Adjust => new(700, 727, 460, 48);
    public static Rectangle Apply => new(1182, 649, 212, 68);
    public static Rectangle Journal => new(1202, 12, 193, 42);
    public static Rectangle Back => new(1180, 727, 218, 48);
    public static Rectangle Accept => new(828, 629, 438, 62);
    public static Rectangle Option(int row) => new(72, 179 + row * 62, 544, 56);
    public static int Page(int selection, int total, int delta, int rows = 8) =>
        Math.Clamp(selection + delta * rows, 0, total - 1);
    public static int First(int selection, int total) => Math.Clamp(selection - 4, 0, Math.Max(total - 8, 0));
    public static Rectangle Skill(int slot, int count) => count switch
    {
        <= 5 => new(40 + slot * 102, 639, 90, 90),
        6 => new(40 + slot * 87, 639, 76, 90),
        _ => new(40 + slot * 75, 639, 68, 90)
    };

    // Slots are fixed even after a death. Never pack the surviving targets to the left.
    public static int EnemyX(int slot, int count) => count switch
    {
        1 => 1090,
        2 => 886 + slot * 357,
        _ => 655 + slot * 310
    };

    public static Rectangle Target(int slot, int count)
    {
        int half = count > 2 ? 145 : 162;
        return new(EnemyX(slot, count) - half, 110, half * 2, 463);
    }
}
