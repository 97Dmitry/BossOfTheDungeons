using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class BattlePainter
{
    internal void DrawEntrance(BossEntrance shot, float seconds, string? hall = null)
    {
        float age = shot.Time, close = 1 - shot.PullBack;
        int bottom = shot.BackdropHeight;
        c.Fill(0, 0, Stage.Width, bottom, Ink * (.49f * close));
        GateSign Sign(int index)
        {
            var (kind, place) = shot.Guardian(index);
            return new(c, place, shot.Age(index), shot.Contact(index), close, kind);
        }
        for (int i = 0; i < shot.Guardians; i++) Sign(i).Behind();
        for (int i = 0; i < shot.Guardians; i++)
        {
            var (kind, place) = shot.Guardian(i);
            Enemy(kind, false, place.X, place.Floor, place.Size, seconds, false, frame: shot.Frame(i));
        }
        for (int i = 0; i < shot.Guardians; i++) Sign(i).Ahead();

        // Mist moves in front of the ankles and the lower ends of the hanging
        // chains. Dissolve it as the camera reveals the battle formation.
        for (int i = 0; i < 13; i++)
        {
            float t = (i * .71f + age * (.19f + i % 4 * .04f)) % 1;
            var p = new Vector2(i * 83 + t * 485, bottom * .85f + 32 * Sin(i + t * 2));
            c.Brush(BrushKind.Mist, p - new Vector2(280, 0), p + new Vector2(280, 0),
                80 + 60 * t, Muted * (.48f * close * Sin(PI * t)));
        }
        for (int i = 0; i < shot.Heroes; i++)
        {
            var (kind, spot) = shot.Hero(i);
            if (spot.X + spot.Size / 2 > 0) Hero(kind, spot.X, spot.Floor, spot.Size, seconds, false);
        }

        float dark = Pose.Ease(.71f, 0, age);
        c.Fill(0, 0, Stage.Width, bottom, Ink * dark);
        if (shot.Title > 0) DrawInscription(shot, hall);
        int bar = (int)MathHelper.Lerp(66, 350, Pose.Ease(.6f, 0, age));
        c.Fill(0, 0, Stage.Width, bar, Ink);
        c.Fill(0, bar, Stage.Width, 1, Brass * close);
        int lip = (int)MathHelper.Lerp(bottom, Stage.Height - bar, close);
        c.Fill(0, lip, Stage.Width, Stage.Height - lip, Ink);
        c.Fill(0, lip, Stage.Width, 1, Brass * close);
        c.Label(c.Hints("Enter   Пропустить"), Stage.Width / 2, 764, 23, Muted, 510, true);
    }

    private void DrawInscription(BossEntrance shot, string? hall)
    {
        float reveal = shot.Title;
        for (int i = 0; i < 87; i++)
            c.Fill(i * 10, 0, 10, shot.BackdropHeight, Ink * (.94f * reveal * Pose.Ease(87, 41, i)));
        var accent = GateSign.Accent(shot.Guardian(0).Kind);
        int x = 81 - (int)((1 - reveal) * 55);
        bool paired = shot.Guardians > 1;
        int top = paired ? 197 : 234;
        c.Label(hall?.ToUpperInvariant() ?? shot.Location, x + 5, top, 26, accent * reveal, 582);
        for (int i = 0; i < shot.Guardians; i++)
            c.Label(Bestiary.Get(shot.Guardian(i).Kind).Name, x, top + 44 + 75 * i,
                paired ? 61 : 74, Paper * reveal, 617, title: true);

        int line = top + (paired ? 219 + 75 * (shot.Guardians - 2) : 159);
        c.Gem(x + 11, line, 9, Gold * reveal);
        c.Gem(x + 11, line, 5, Ink * reveal);
        int length = (int)(527 * reveal);
        c.Fill(x + 22, line, length, 2, Brass * reveal);
        c.Fill(x + 22, line + 5, length * 2 / 3, 1, Brass * (.57f * reveal));
        c.Gem(x + 28 + length, line, 4, accent * reveal);
        c.Label(shot.Hint, x + 4, line + 31, 33, Paper * reveal, 569);
    }
}
