using BossOfTheDungeons.Desktop.Audio;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class CaptionPainter
{
    // Keep the command bar, forecast and initiative order clear. The title
    // remains legible without motion, colour or an active audio device.
    public static void Draw(Canvas canvas, CombatCue cue, bool party, bool battle, bool playing)
    {
        Color accent = cue.Sound switch
        {
            Cue.Phase or Cue.Interrupt => Gold,
            Cue.Heal or Cue.Block or Cue.Revive => Teal,
            Cue.Hit or Cue.Burn or Cue.Death or Cue.Bell => Coral,
            _ => Paper
        };
        bool major = cue.Priority >= 3;
        int width = major ? 608 : 494;
        int centre = battle || party ? Stage.Width / 2 : 1052;
        int y = party ? 196 : playing ? 568 : battle ? 495 : 166;
        var band = new Rectangle(centre - width / 2, y, width, 44);
        canvas.Fill(band.X, y, width, band.Height, Ink * .95f);
        canvas.Frame(band, accent * .82f);
        canvas.Gem(band.Left, y + 22, 6, accent);
        canvas.Gem(band.Right, y + 22, 6, accent);
        canvas.Label(cue.Text, centre, y + 6, 26, major ? accent : Paper, width - 32, true, major);
    }
}
