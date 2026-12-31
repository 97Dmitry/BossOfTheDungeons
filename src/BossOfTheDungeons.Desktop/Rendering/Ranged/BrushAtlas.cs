using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

// Alpha masks for the SpriteBatch. Shapes share a texture, including their
// translucent edges, so a shower of fragments doesn't need texture switches.
internal static class BrushAtlas
{
    internal const int Length = 192, Width = 96;

    public static Rectangle Source(BrushKind kind) => new(0, (int)kind * Width, Length, Width);

    public static Texture2D Create(GraphicsDevice device)
    {
        var kinds = Enum.GetValues<BrushKind>();
        int height = Width * kinds.Length;
        var pixels = new Color[Length * height];
        foreach (var kind in kinds)
            for (int y = 1; y < Width - 1; y++)
                for (int x = 1; x < Length - 1; x++)
                {
                    float density = Sample(kind, (x + .5f) / Length, 2 * (y + .5f) / Width - 1);
                    pixels[x + Length * (y + Width * (int)kind)] = Color.White * Math.Clamp(density, 0, 1);
                }
        var texture = new Texture2D(device, Length, height);
        texture.SetData(pixels);
        return texture;
    }

    internal static float Sample(BrushKind kind, float u, float v)
    {
        float envelope = 4 * u * (1 - u);
        float edge = Math.Abs(v);
        switch (kind)
        {
            case BrushKind.Shard:
                float span = Math.Min(u / .32f, (1 - u) / .68f);
                return Pose.Ease(span, span - .05f, edge) * (v < 0 ? 1 : .65f);
            case BrushKind.Beam:
                return Pose.Ease(0, .26f, envelope) * MathF.Exp(-5 * edge * edge);
            case BrushKind.Mist:
                float radius = envelope - v * v;
                return Pose.Ease(-.04f, .82f, radius + .29f * Grain(u * 5, v * 3)) *
                    (.72f + .28f * Grain(u * 10, v * 7));
            case BrushKind.Plume:
                float swirl = Grain(5 * u, v * 4) + .43f * Grain(11 * u, 13 * v);
                float body = MathF.Sqrt(envelope) * (.22f + .8f * u);
                float curl = v + (.24f * MathF.Sin(8 * u) + .17f * swirl) * (1 - u);
                float heat = body - Math.Abs(curl) + .19f * swirl;
                return Pose.Ease(-.08f, .18f, heat) * (.86f + .14f * swirl) * Pose.Ease(0, .12f, u);
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    // Smooth deterministic value noise. Evaluate only when building the atlas.
    internal static float Cell(int i, int j)
    {
        uint n = unchecked((uint)(i * 1973 + j * 9277 + 89173));
        n = unchecked((n ^ n >> 9) * 0x9E3779B1u);
        n = unchecked((n ^ n >> 16) * 0x85ebca6bu);
        return (n >> 16) / 32767.5f - 1;
    }

    private static float Grain(float x, float y)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        float tx = Pose.Ease(0, 1, x - i), ty = Pose.Ease(0, 1, y - j);
        return MathHelper.Lerp(MathHelper.Lerp(Cell(i, j), Cell(i + 1, j), tx),
            MathHelper.Lerp(Cell(i, j + 1), Cell(i + 1, j + 1), tx), ty);
    }
}
