using BossOfTheDungeons.Desktop.Play;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class RoomPainter
{
    public const int ReportRows = 11;
    public static Rectangle Compare => new(666, 746, 256, 48);
    public static Rectangle Details => new(939, 746, 228, 48);
    public static Rectangle Previous => new(60, 733, 218, 48);
    public static Rectangle Next => new(292, 733, 218, 48);
    public static Rectangle CloseReport => new(1004, 727, 376, 58);

    private void PracticeButtons(Journey game)
    {
        c.Button(BattlePainter.Retry, "T   Заново", false);
        if (game.CanUndoParty) c.Button(BattlePainter.Undo, "U   Отменить", false);
    }

    public void DrawReport(Journey game)
    {
        bool finished = game.Screen == Screen.PartyResult;
        c.Fill(0, 0, Stage.Width, Stage.Height, Ink * .77f);
        if (finished) PracticeButtons(game);
        c.Label("Проба отряда   ·   Без сохранения", 720, 20, 24, Muted, 466, true);
        c.Label(game.Title, 720, 67, 43, Gold, 1210, true, true);
        var box = new Rectangle(54, 138, 1332, 562);
        c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .92f);
        c.Frame(box, Brass, 2);
        int count = game.Choices.Count;
        int first = Math.Clamp(game.Selected - ReportRows / 2, 0, Math.Max(count - ReportRows, 0));
        int split = game.Screen == Screen.PartyNotes ? -1 : game.PartyPractice!.Practice.Run.Heroes.Count + 1;
        for (int i = first; i < Math.Min(count, first + ReportRows); i++)
        {
            int y = box.Y + 24 + (i - first) * 48;
            bool selected = i == game.Selected;
            if (selected) c.Gem(79, y + 15, 5, Gold);
            bool heading = split > 0 && (i == 0 || i == split);
            if (heading) c.Fill(90, y - 5, 1260, 40, (i == 0 ? Gold : Teal) * .14f);
            var tone = heading ? i == 0 ? Gold : Teal : selected ? Teal : Paper;
            c.Label(game.Choices[i].Detail, 98, y, 26, tone, 1252, title: heading);
        }
        if (count > ReportRows)
        {
            c.Button(Previous, "↑   Выше", false);
            c.Button(Next, "↓   Ниже", false);
            c.Label($"{first + 1}–{first + ReportRows} / {count}", 720, 745, 26, Muted, 325, true);
        }
        c.Button(CloseReport, finished ? "Enter   К разбору" : "Esc   К бою", true);
    }
}
