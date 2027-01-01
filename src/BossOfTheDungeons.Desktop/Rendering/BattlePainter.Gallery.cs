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

    public void Portrait(Ascendancy path, float time, bool still)
    {
        var portrait = PathPortrait.For(path);
        var sheet = art.Frames.Get(portrait.Sheet);
        var crop = portrait.Source(sheet.Width, sheet.Height, time, still);
        var frame = new Rectangle(732, 88, 256, 256);
        c.Light(frame.Center.X, frame.Center.Y, 242, portrait.Accent * .4f);
        batch.Draw(sheet, frame, crop, Color.White);
        frame.Inflate(2, 2);
        c.Frame(frame, portrait.Accent);
        frame.Inflate(5, 5);
        c.Frame(frame, Brass, 2);
        foreach (int side in new[] { frame.Left, frame.Right })
        {
            c.Gem(side, frame.Top, 6, Gold);
            c.Gem(side, frame.Bottom, 6, Gold);
        }
    }

    public void BookIcon(SkillId skill, Rectangle box) => art.Skill(batch, Command.Attack(skill), box, true);
}
