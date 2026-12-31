using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed record Strip(string Sheet, Cell[] Frames);

internal readonly record struct Cell(int X, int Y, int Width, int Height, int Pivot)
{
    public Rectangle Source => new(X, Y, Width, Height);

    // All drawings on a strip use one scale. A crouched character must
    // lose height, and an extended blade must not shrink its wielder.
    public Rectangle Place(Spot spot, float scale, bool mirror = false)
    {
        int pivot = mirror ? Width - Pivot : Pivot;
        return new(spot.X - (int)MathF.Round(pivot * scale), spot.Floor - (int)MathF.Round((Height - 3) * scale),
            (int)MathF.Round(Width * scale), (int)MathF.Round(Height * scale));
    }
}

// Read only the sheets in play. The GPU textures share the lifetime of the
// other illustrations and are reused by the menus, local and network battles.
internal sealed class FrameLibrary(Func<string, Texture2D> read) : IDisposable
{
    private readonly Dictionary<string, Texture2D> _sheets = [];

    // The light matte on Heralds is visible even through its transparent
    // gutters. Suppress it before upload, preserving a soft silhouette.
    internal static void Prepare(string sheet, byte[] pixels)
    {
        int floor = sheet == "Heralds" ? 163 : 12;
        for (int i = 3; i < pixels.Length; i += 4)
            pixels[i] = (byte)Math.Clamp((pixels[i] - floor) * 255 / (244 - floor), 0, 255);
        DefaultColorProcessors.PremultiplyAlpha(pixels);
    }

    public Texture2D Get(string name)
    {
        if (!_sheets.TryGetValue(name, out var texture)) _sheets.Add(name, texture = read(name));
        return texture;
    }

    public void Dispose()
    {
        foreach (var texture in _sheets.Values) texture.Dispose();
        _sheets.Clear();
    }
}
