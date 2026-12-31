using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

// One periodic flow field for a burning core and an expanding jet. Bake the
// temperature bands once; the GPU only samples the atlas during an attack.
internal static class FlameAtlas
{
    private const int Length = 192, Height = 96, Columns = 6, Frames = 24;
    private static readonly Color Cinder = new(139, 16, 5), Heat = new(255, 66, 3),
        Sun = new(255, 178, 15), WhiteHot = new(255, 250, 189);

    internal static Rectangle Source(bool jet, float seconds)
    {
        int frame = (int)(seconds * 48) % Frames;
        return new(frame % Columns * Length, (frame / Columns + (jet ? Frames / Columns : 0)) * Height, Length, Height);
    }

    public static Texture2D Create(GraphicsDevice device)
    {
        int width = Length * Columns, height = Height * 2 * Frames / Columns;
        var pixels = new Color[width * height];
        for (int i = 0; i < Frames; i++)
        {
            float phase = (float)i / Frames;
            var fire = Source(false, i / 48f);
            var stream = Source(true, i / 48f);
            for (int y = 1; y < Height - 1; y++)
                for (int x = 1; x < Length - 1; x++)
                {
                    float u = (x + .5f) / Length, v = 2 * (y + .5f) / Height - 1;
                    float swirl = Noise(u, v, phase, 4) + .43f * Noise(u, v, phase, 9);
                    float ridges = Noise(u + .046f * swirl, v + .092f * swirl, phase, 13) +
                        .52f * Noise(u, v + .058f * swirl, phase, 29);
                    float turbulence = swirl * .43f + ridges * .25f;
                    float offset = v + .25f * swirl * (1 - u);
                    float fade = Pose.Ease(.02f, .23f, u) * Pose.Ease(1, .84f, Abs(v));
                    float flow = u - Abs(offset) + turbulence * (1.17f - u * .74f);
                    pixels[(fire.Y + y) * width + fire.X + x] = Temperature(
                        flow - 4.1f * Max(0, u - .82f), fade * Pose.Ease(1, .9f, u));
                    float spread = 1.12f - .93f * u;
                    float plume = .42f + .34f * u + 1.18f * turbulence - Abs(offset) / spread;
                    pixels[(stream.Y + y) * width + stream.X + x] = Temperature(
                        plume, fade * Pose.Ease(1, .93f, u));
                }
        }
        var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        return texture;
    }

    private static Color Temperature(float heat, float alpha)
    {
        if (heat <= 0 || alpha <= 0) return Color.Transparent;
        var body = heat switch
        {
            < .25f => Color.Lerp(Cinder, Heat, heat * 4),
            < .48f => Color.Lerp(Heat, Sun, (heat - .25f) / .23f),
            _ => Color.Lerp(Sun, WhiteHot, Pose.Ease(.48f, .83f, heat))
        };
        return body * (Pose.Ease(0, .28f, heat) * alpha);
    }

    private static float Noise(float u, float v, float phase, int period)
    {
        float x = u * period * .68f + phase * period;
        float y = v * period * .63f;
        int i = (int)Floor(x), j = (int)Floor(y);
        float tx = Pose.Ease(0, 1, x - i), ty = Pose.Ease(0, 1, y - j);
        // Wrap only along the stream so an animation loops without a seam.
        int a = (i + period) % period, b = (a + 1) % period;
        return MathHelper.Lerp(MathHelper.Lerp(BrushAtlas.Cell(a, j), BrushAtlas.Cell(b, j), tx),
            MathHelper.Lerp(BrushAtlas.Cell(a, j + 1), BrushAtlas.Cell(b, j + 1), tx), ty);
    }
}
