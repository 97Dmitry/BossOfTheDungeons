using BossOfTheDungeons.Desktop.Play;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.DesignerLayout;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class DesignerPainter
{
    private void Grid(Rectangle box)
    {
        for (int x = box.Left + 12; x < box.Right; x += 24)
            for (int y = box.Top + 8; y < box.Bottom; y += 24)
                c.Fill(x, y, 2, 2, Muted * .15f);
    }

    private void Port(Point p, Color tint)
    {
        c.Gem(p.X, p.Y, 13, Ink);
        c.Gem(p.X, p.Y, 10, tint);
        c.Gem(p.X, p.Y, 5, Ink);
    }

    private void Path(Vector2 start, Vector2 end, Color color)
    {
        float middle = (start.X + end.X) * .5f;
        var last = start;
        for (int i = 1; i <= 20; i++)
        {
            float t = i * .05f;
            float u = 1 - t;
            var point = u * u * u * start + 3 * t * u * u * new Vector2(middle, start.Y)
                + 3 * t * t * u * new Vector2(middle, end.Y) + t * t * t * end;
            c.Line(last, point, 2, color);
            last = point;
        }
    }

    private void Overview(HallDesigner desk)
    {
        Panel(new(39, 29, 1362, 752), Ink, Brass);
        c.Label(desk.Linking ? $"Куда ведёт «{desk.Exit.Name}»?" : "Схема залов", 73, 52, 36, Gold, 1030, title: true);
        Button(Dismiss, "Esc   Закрыть");
        Grid(new(64, 124, 1314, 540));
        var halls = desk.Source.Halls;
        var nodes = Nodes(desk.Source);
        int focus = desk.Highlight;
        for (int i = 0; i < halls.Length; i++)
        {
            var from = nodes[i];
            foreach (var exit in halls[i].Exits)
            {
                if (exit.Target == null) continue;
                int j = Array.FindIndex(halls, h => h.Id == exit.Target);
                var to = nodes[j];
                var tone = i == focus ? Gold : j == focus ? Teal : Brass * .67f;
                bool forward = from.Left < to.Left;
                if (from.Left != to.Left)
                {
                    float sign = forward ? 1 : -1;
                    var point = new Vector2(forward ? to.Left : to.Right, to.Center.Y);
                    Path(new(forward ? from.Right : from.Left, from.Center.Y), point, tone);
                    c.Line(point, point + new Vector2(-sign * 10, 7), 2, tone);
                    c.Line(point, point + new Vector2(-sign * 10, -7), 2, tone);
                }
                else
                {
                    int x = from.Right + 15;
                    c.Fill(from.Right, from.Center.Y, 15, 2, tone);
                    c.Fill(x, Math.Min(to.Center.Y, from.Center.Y), 2, Math.Abs(to.Center.Y - from.Center.Y) + 1, tone);
                    c.Fill(to.Right, to.Center.Y, 15, 2, tone);
                    c.Gem(to.Right + 4, to.Center.Y, 4, tone);
                }
            }
        }
        if (desk.Linking && input.Pointer is { } cursor)
        {
            var source = nodes[desk.HallIndex];
            Path(new(source.Right, source.Center.Y), cursor.ToVector2(), Teal);
            Port(cursor, Teal);
        }
        for (int i = 0; i < nodes.Length; i++)
        {
            var box = nodes[i];
            var hall = halls[i];
            bool current = i == desk.HallIndex;
            bool selected = i == focus;
            bool hover = Over(box);
            Panel(box, selected ? Umber : current || hover ? Pine : Slate, selected ? Gold : current || hover ? Teal : Brass);
            string label = hall.Id == desk.Source.Start ? "Вход" : $"Зал {i + 1}";
            c.ShortLabel($"{label}   ·   {hall.Id}", box.Center.X, box.Center.Y - 25, 18, current ? Teal : Muted, box.Width - 16, true);
            c.ShortLabel($"{hall.Symbol}  {hall.Name}", box.Center.X, box.Center.Y - 4, 23, selected ? Gold : Paper, box.Width - 14, true, true);
        }
        if (desk.Linking) Button(End, "Del   Конец пути");
        var paths = halls[focus].Exits.Select(e => $"{e.Name} → {desk.Destination(e)?.Name ?? "конец"}");
        c.Paragraph(desk.Error ?? string.Join("    ·    ", paths), desk.Linking ? 349 : 78, 691,
            desk.Linking ? 1004 : 1274, 22, desk.Error != null ? Coral : Teal, 73);
    }

    private void Options(HallDesigner desk, DraftPicker picker, float time, bool still)
    {
        Panel(new(39, 29, 1362, 752), Ink, Brass);
        c.Label(picker.Title, 73, 52, 36, Gold, 497, title: true);
        c.Label("Стрелки   Выбрать     ·     Enter   Применить", 601, 62, 22, Teal, 531);
        Button(Dismiss, "Esc   Закрыть");
        int count = picker.Items.Length;
        int start = desk.Highlight / Capacity * Capacity;
        var shown = picker.Items[desk.Highlight];
        for (int i = start; i < Math.Min(count, start + Capacity); i++)
        {
            var option = picker.Items[i];
            var box = Option(i - start, count);
            if (Over(box)) shown = option;
            bool active = i == desk.Highlight;
            Panel(box, active ? Umber : Over(box) ? Pine : Slate, active ? Gold : Over(box) ? Teal : Brass * .6f);
            int x = box.Left + 17;
            if (option.Enemy is { } enemy)
            {
                actors.Enemy(enemy, false, box.Left + 53, box.Bottom - 7, box.Height - 12, time, still);
                x += 82;
            }
            int width = box.Right - x - 15;
            c.ShortLabel(option.Label, x, box.Center.Y - (option.Detail == null ? 14 : 27), 25, active ? Gold : Paper, width, title: true);
            if (option.Detail != null) c.Paragraph(option.Detail, x, box.Center.Y + 4, width, 20, Muted, box.Height / 2 - 5);
        }
        if (shown.Description != null)
        {
            int width = count > Capacity ? 756 : 1280;
            c.Label(shown.Label, 74, 665, 23, Gold, width, title: true);
            if (shown.Detail != null) c.Label(shown.Detail, 74, 691, 20, Teal, width);
            c.Paragraph(shown.Description, 74, 715, width, 22, Paper, 55);
        }
        else if (shown.Detail != null) c.Paragraph(shown.Detail, 74, 691, 756, 22, Teal, 76);
        if (count <= Capacity) return;
        Button(PreviousPage, "←");
        Button(NextPage, "→");
        c.Label($"{start / Capacity + 1} / {(count - 1) / Capacity + 1}", 995, 704, 24, Paper, 133, true);
    }

    public void ConfirmClose()
    {
        c.Fill(0, 0, Stage.Width, Stage.Height, Ink * .84f);
        Question("Закрыть игру без сохранения правок?");
    }

    private void Question(string question)
    {
        Panel(new(266, 228, 908, 360), Ink, Brass);
        c.Label("Подтверждение", 320, 266, 36, Gold, 797, title: true);
        c.Paragraph(question, 322, 345, 788, 28, Paper, 126);
        Button(Cancel, "Esc   Отмена");
        Button(Accept, "Enter   Подтвердить", true);
    }

    private void Dialog(HallDesigner desk)
    {
        if (desk.Confirmation is { } question) { Question(question.Question); return; }
        Panel(new(266, 228, 908, 360), Ink, Brass);
        if (desk.Prompt is { } field)
        {
            c.Label(field.Label, 321, 249, 33, Gold, 782, title: true);
            c.Label(field.Hint, 322, 304, 21, Muted, 785);
            Panel(new(321, 346, 798, 104), input.SelectedAll ? Pine : Slate, Teal);
            c.Paragraph(input.DraftText, 340, 359, 760, 25, Paper, 82);
            string hint = input.SelectedAll ? "Чтобы заменить выделенный текст, начните печатать. Стрелки ← → снимают выделение."
                : "Ctrl+A   Выделить всё      ·      Ctrl+V   Вставить";
            c.Label(desk.Error ?? hint, 321, 463,
                21, desk.Error == null ? Muted : Coral, 790);
        }
        Button(Cancel, "Esc   Отмена");
        Button(Accept, "Enter   Подтвердить", true);
    }
}
