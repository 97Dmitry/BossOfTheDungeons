using BossOfTheDungeons.Domain.Campaigns;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

internal enum Region { Gates, Bridges, Mines, Cathedral, Crypt, Eclipse, Atlas, Trial, Flooded }

internal sealed class Scenery(SpriteBatch batch, Illustrations art, Canvas canvas)
{
    private float _camera;

    public static Region At(int depth, bool atlas, bool trial) =>
        trial ? Region.Trial : atlas || depth > Dungeon.FinalDepth ? Region.Atlas :
        (Region)((Math.Max(1, depth) - 1) / Dungeon.BossInterval);

    public static Region At(Dungeon? room, Campaign? run, int? editorDepth) =>
        room != null ? At(room.Depth, room.Visit != null, room.Visit?.Trial == true) :
        At(editorDepth ?? run?.DisplayDepth ?? 1, run?.Atlas != null, false);

    public void Track(float cursor, float elapsed, bool still)
    {
        float target = Math.Clamp(cursor / (Stage.Width * .5f) - 1, -1, 1);
        _camera = still ? 0 : MathHelper.Lerp(_camera, target, 1 - MathF.Exp(-4 * elapsed));
    }

    // The stoned deck, far skyline and suspended lanterns have independent depth.
    // The deck stays level with the fighters even when the window is resized.
    public void Draw(Region region, int height, float seconds, bool still, int shake = 0)
    {
        (Texture2D texture, int top, int line, int end, Color accent) = region switch
        {
            Region.Gates => (art.Gate, 0, 715, 865, Canvas.Gold),
            Region.Bridges => (art.Regions, 0, 504, 625, new Color(120, 255, 171)),
            Region.Flooded => (art.Flooded, 0, 657, 809, new Color(99, 245, 196)),
            Region.Mines => (art.Regions, 628, 1143, 1253, new Color(255, 130, 50)),
            Region.Cathedral => (art.Beyond, 0, 505, 625, new Color(255, 163, 205)),
            Region.Crypt => (art.Echo, 0, 518, 625, new Color(113, 210, 255)),
            Region.Eclipse => (art.Echo, 628, 1144, 1253, new Color(255, 102, 79)),
            _ => (art.Beyond, 628, 1155, 1253, region == Region.Trial ? Canvas.Gold : Canvas.Teal)
        };
        int edge = height * (region == Region.Bridges ? 86 : 83) / 100;
        float time = still ? 0 : seconds;
        float pan = still ? 0 : .72f * _camera + .28f * MathF.Sin(.45f * time) - shake * .05f;
        Color tint = region == Region.Trial ? new Color(255, 180, 218) : Color.White;
        int viewHeight = edge;
        int y = 0;
        if (height == Stage.Height) { viewHeight += 58; y -= 58; }
        batch.Draw(texture, new Rectangle(-12 - (int)(pan * 10), y, Stage.Width + 24, viewHeight),
            new Rectangle(0, top, texture.Width, line - top), tint);
        batch.Draw(texture, new Rectangle(-24 - (int)(pan * 22), edge, Stage.Width + 48, height - edge + 1),
            new Rectangle(0, line, texture.Width, end - line), tint);

        for (int i = 0; i < 6; i++)
        {
            float depth = 1 + i % 3;
            int x = (int)(i * 286 - pan * 15 * depth + MathF.Sin(.22f * time + i) * 92);
            int center = edge - 12 - i % 3 * 19;
            batch.Draw(art.Glow, new Rectangle(x - 360, center - 60, 720, 120), accent * .13f);
        }

        if (region == Region.Flooded) Reflections(edge, time, pan);
        bool snow = region is Region.Crypt or Region.Atlas or Region.Trial;
        int count = region == Region.Mines ? 128 : 64;
        for (int i = 0; i < count; i++)
        {
            float depth = (i % 5 + 2) / 7f;
            float age = (i * .318f + time * (.06f + .10f * depth)) % 1;
            int x = (int)(i * 277 % Stage.Width - 41 * pan * depth + 25 * MathF.Sin(i + age * 5));
            int py = (int)((snow ? age : 1 - age) * edge);
            Color color = accent * (.84f * MathF.Sin(MathHelper.Pi * age));
            canvas.Fill(x, py, 1 + i % 3, 2, color);
            canvas.Light(x, py, 5 + (int)(depth * 7), color * .57f);
        }
        Lantern(49, 138, pan, time, accent);
        Lantern(Stage.Width - 51, 196, pan, time + 1.4f, accent);
    }

    // Ripples follow the waterline in the distant layer, behind both combatants.
    private void Reflections(int edge, float time, float pan)
    {
        for (int i = 0; i < 36; i++)
        {
            float phase = time * 2.3f + i * 4.7f;
            int x = (int)(i * 181 % Stage.Width - 10 * pan + 11 * MathF.Sin(phase));
            int y = edge - (i * 19 % (edge / 7)) - 4;
            float strength = .5f + .5f * MathF.Cos(phase);
            canvas.Fill(x, y, (int)(6 + 23 * strength), 1, Canvas.Teal * (.64f * strength));
        }
    }

    private void Lantern(int anchor, int length, float pan, float time, Color color)
    {
        int start = anchor - (int)(pan * 42);
        float sway = MathF.Sin(1.34f * time + anchor) * .046f;
        for (int i = 0; i < length - 8; i += 9)
        {
            int w = i % 2 == 0 ? 3 : 7;
            int x = start + (int)(i * sway);
            var box = new Rectangle(x - w / 2, i, w, 11);
            canvas.Fill(box.X, box.Y, w, 11, Canvas.Ink);
            canvas.Frame(box, Canvas.Brass * .85f);
        }
        int cx = start + (int)(length * sway);
        canvas.Gem(cx, length, 11, Canvas.Ink);
        canvas.Gem(cx, length, 8, Canvas.Brass);
        canvas.Gem(cx, length, 5, color);
        canvas.Gem(cx, length + 19, 3, color);
        canvas.Light(cx, length, 42, color * (.47f + .07f * MathF.Sin(time * 4)));
    }
}
