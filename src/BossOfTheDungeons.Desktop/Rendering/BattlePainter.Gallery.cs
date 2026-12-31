using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class BattlePainter
{
    public void ClassPortrait(CharacterClassEnum hero, Rectangle area, float time, bool still)
    {
        int index = (int)hero;
        var texture = art.Frames.Get(index < 4 ? "PortraitsOne" : "PortraitsTwo");
        int frame = Frames.Portrait(time, still);
        var source = new Rectangle(frame * texture.Width / 4 + 3, index % 4 * texture.Height / 4 + 3,
            texture.Width / 4 - 6, texture.Height / 4 - 6);
        batch.Draw(texture, area, source, Color.White);
        c.Frame(area, Brass);
        if (area.Width < 40) return;
        area.Inflate(4, 4);
        c.Frame(area, Gold);
        c.Gem(area.Center.X, area.Bottom, 6, Teal);
    }

    // Each lit point follows a painted detail (e.g. the coin, the vial or the bow).
    private readonly record struct Accent(int X, int Y, Color Tone);

    private static readonly Accent[] Highlights =
    [
        new(141, 110, Coral), new(81, 170, Gold), new(125, 68, Gold),
        new(138, 108, Color.MediumPurple), new(56, 205, Color.Violet), new(150, 69, Teal),
        new(210, 170, Color.Orange), new(56, 165, Color.Aquamarine), new(72, 196, Color.Orchid),
        new(206, 166, Color.YellowGreen), new(138, 39, Color.Orange), new(218, 73, Color.MediumPurple),
        new(42, 137, Paper), new(100, 54, Gold), new(215, 187, Gold),
        new(213, 147, Gold), new(205, 159, Color.Orange), new(64, 117, Teal),
        new(139, 43, Gold), new(154, 30, Gold), new(228, 81, Gold),
        new(181, 159, Teal), new(212, 56, Gold), new(61, 189, Teal)
    ];

    public void Portrait(Ascendancy path, float time, bool still)
    {
        const int x = 732, y = 88;
        int cell = (int)path - 1;
        var accent = Highlights[cell];
        var frame = new Rectangle(x, y, 256, 256);
        var crop = new Rectangle(256 * (cell % 6) + 2, 256 * (cell / 6) + 2, 252, 252);
        c.Light(frame.Center.X, frame.Center.Y, 242, accent.Tone * .4f);
        batch.Draw(art.Paths, frame, crop, Color.White);
        frame.Inflate(2, 2);
        c.Frame(frame, accent.Tone);
        frame.Inflate(5, 5);
        c.Frame(frame, Brass, 2);
        foreach (int side in new[] { frame.Left, frame.Right })
        {
            c.Gem(side, frame.Top, 6, Gold);
            c.Gem(side, frame.Bottom, 6, Gold);
        }
        if (still) return;

        int fx = x + accent.X, fy = y + accent.Y;
        float pulse = .5f + .5f * MathF.Sin(3.1f * time + cell);
        c.Light(fx, fy, 75, accent.Tone * (.18f + .55f * pulse));
        c.Light(fx, fy, 17, Paper * (.52f * pulse));
        for (int i = 0; i < 13; i++)
        {
            float age = (time * (.43f + .05f * (i % 5)) + i * .38197f) % 1;
            float drift = MathF.Sin(3 * age + 2.64f * i);
            int px = fx + (int)(drift * (12 + 45 * age)), py = fy - (int)(110 * age);
            if (!frame.Contains(px, py)) continue;
            var tint = accent.Tone * MathF.Sin(age * MathF.PI);
            c.Light(px, py, 9 + i % 4, tint * .6f);
            c.Gem(px, py, 1 + i % 3, tint);
        }
    }

    public void BookIcon(SkillId skill, Rectangle box) => art.Skill(batch, Command.Attack(skill), box, true);
}
