using BossOfTheDungeons.Desktop.Rendering.Ranged;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class Canvas(SpriteBatch batch, Illustrations art, Controls input)
{
    public bool ReduceFlashes { get; set; }
    public static readonly Color Ink = new(7, 13, 24), Paper = new(252, 240, 212),
        Muted = new(178, 194, 203), Gold = new(248, 200, 116), Brass = new(151, 110, 63),
        Coral = new(255, 142, 113), Teal = new(107, 230, 209);

    public void Fill(int x, int y, int w, int h, Color color)
    {
        if (w > 0 && h > 0) batch.Draw(art.Pixel, new Rectangle(x, y, w, h), color);
    }

    public void Light(int x, int y, int radius, Color tint) =>
        batch.Draw(art.Glow, new Rectangle(x - radius, y - radius, radius * 2, radius * 2), tint);

    public void Portrait(Rectangle area, Rectangle cell) =>
        batch.Draw(art.Witnesses, area, cell, Color.White);

    public void Brush(BrushKind kind, Vector2 start, Vector2 end, float width, Color tint) =>
        Stroke(art.Brushes, BrushAtlas.Source(kind), start, end, width, tint);

    public void Fire(Vector2 tail, Vector2 root, float width, float time, float gain, bool jet = false) =>
        Stroke(art.Flames, FlameAtlas.Source(jet, time), tail, root, width, Color.White * gain);

    private void Stroke(Texture2D atlas, Rectangle source, Vector2 start, Vector2 end, float width, Color tint)
    {
        var axis = end - start;
        if (width <= 0 || tint.A == 0 || axis.LengthSquared() < .01f) return;
        batch.Draw(atlas, start, source, tint, MathF.Atan2(axis.Y, axis.X),
            new Vector2(0, source.Height * .5f), new Vector2(axis.Length() / source.Width, width / source.Height),
            SpriteEffects.None, 0);
    }

    public void Line(Vector2 start, Vector2 end, int thickness, Color tint)
    {
        var d = end - start;
        batch.Draw(art.Pixel, start, null, tint, MathF.Atan2(d.Y, d.X), Vector2.Zero,
            new Vector2(d.Length(), thickness), SpriteEffects.None, 0);
    }

    public void Frame(Rectangle r, Color color, int t = 1)
    {
        Fill(r.X, r.Y, r.Width, t, color);
        Fill(r.X, r.Bottom - t, r.Width, t, color);
        Fill(r.X, r.Y + t, t, r.Height - 2 * t, color);
        Fill(r.Right - t, r.Y + t, t, r.Height - 2 * t, color);
    }

    public void Gem(int x, int y, int radius, Color color)
    {
        batch.Draw(art.Pixel, new Vector2(x, y - radius), null, color, MathHelper.PiOver4, Vector2.Zero,
            radius * 1.414f, SpriteEffects.None, 0);
    }

    // Keep user-authored names legible in small graph nodes. The inspector
    // provides the full text when the field is opened.
    public void ShortLabel(string text, int x, int y, int size, Color tint, int maxWidth, bool center = false, bool title = false)
    {
        var font = (title ? art.Title : art.Text).GetFont(17);
        if (font.MeasureString(text).X > maxWidth)
        {
            int lo = 0, hi = text.Length;
            while (hi > lo + 1)
            {
                int mid = (hi + lo) / 2;
                if (font.MeasureString(text[..mid] + "…").X <= maxWidth) lo = mid;
                else hi = mid;
            }
            text = text[..lo] + "…";
        }
        Label(text, x, y, size, tint, maxWidth, center, title);
    }

    // Coordinates use the top of the line box, independent of Cyrillic ascenders.
    public void Label(string text, int x, int y, int size, Color tint, int maxWidth, bool center = false, bool title = false)
    {
        var font = (title ? art.Title : art.Text).GetFont(size);
        var width = font.MeasureString(text).X;
        float scale = Math.Min(1, maxWidth / Math.Max(1f, width));
        var point = new Vector2(center ? MathF.Round(x - width * scale / 2) : x,
            y + MathF.Round(size * (1 - scale) / 2));
        batch.DrawString(font, text, point + Vector2.UnitY * 2, Color.Black * (.85f * tint.A / 255f), scale: new Vector2(scale));
        batch.DrawString(font, text, point, tint, scale: new Vector2(scale));
    }

    public void Paragraph(string text, int x, int y, int maxWidth, int size, Color tint, int maxHeight)
    {
        int rows = maxHeight / (size + 2);
        var font = art.Text.GetFont(size);
        var lines = new List<string>();
        string line = "";
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string word = token;
            // Invitations and paths can span the whole card without a single space.
            if (font.MeasureString(word).X > maxWidth)
            {
                if (line.Length > 0) lines.Add(line);
                line = "";
                while (word.Length > 1 && font.MeasureString(word).X > maxWidth)
                {
                    int lo = 1, hi = word.Length;
                    while (hi > lo + 1)
                    {
                        int mid = (hi + lo) / 2;
                        if (font.MeasureString(word[..mid]).X <= maxWidth) lo = mid;
                        else hi = mid;
                    }
                    lines.Add(word[..lo]);
                    word = word[lo..];
                }
            }
            string joined = line == "" ? word : line + " " + word;
            if (line.Length > 0 && font.MeasureString(joined).X > maxWidth)
            {
                lines.Add(line);
                line = word;
            }
            else line = joined;
        }
        lines.Add(line);
        if (lines.Count > rows && size > 16)
        {
            Paragraph(text, x, y, maxWidth, Math.Max(16, size - 2), tint, maxHeight);
            return;
        }
        for (int i = 0; i < Math.Min(lines.Count, rows); i++)
        {
            var value = i == rows - 1 && lines.Count > rows ? lines[i] + "…" : lines[i];
            Label(value, x, y + i * (size + 2), size, tint, maxWidth);
        }
    }

    public string Hints(string text) => input.Hints(text);

    public void Button(Rectangle box, string text, bool active)
    {
        var accent = active ? Gold : Muted;
        Fill(box.X, box.Y, box.Width, box.Height, active ? new Color(65, 42, 27) : Ink);
        Frame(box, active ? Brass : Muted * .5f);
        box.Inflate(-4, -4);
        Frame(box, accent * .7f);
        Label(Hints(text), box.Center.X, box.Center.Y - 15, 29, accent, box.Width - 20, true, true);
    }
}
