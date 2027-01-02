using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.DesignerLayout;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class DesignerPainter(BattlePainter actors, Canvas c, Controls input)
{
    private static readonly Color Slate = new(18, 30, 44), Pine = new(18, 54, 57), Umber = new(58, 42, 30);
    private static readonly string[] Titles = ["Зал", "Враги", "Выход", "Награда", "Набор", "Таланты"];

    private bool Over(Rectangle box) => input.Pointer is { } p && box.Contains(p);

    private void Panel(Rectangle box, Color color, Color border)
    {
        c.Fill(box.X, box.Y, box.Width, box.Height, color);
        c.Frame(box, border);
    }

    private void Button(Rectangle box, string label, bool active = false, bool enabled = true)
    {
        bool focus = enabled && Over(box);
        var accent = !enabled ? Muted * .45f : active ? Gold : focus ? Teal : Paper;
        Panel(box, active ? Umber : focus ? Pine : Slate, active ? Brass : focus ? Teal : Muted * .25f);
        c.Label(label, box.Center.X, box.Center.Y - 13, 24, accent, box.Width - 16, true, active);
    }

    public void Draw(HallDesigner desk, float time, bool still)
    {
        Header(desk);
        if (desk.Tab == Inspector.Talents) TalentBranch(desk);
        else
        {
            Scene(desk, time, still);
            Branch(desk);
        }
        InspectorPanel(desk);
        Status(desk);
        if (!desk.Modal) return;
        c.Fill(0, 0, Stage.Width, Stage.Height, Ink * .84f);
        if (desk.Picker != null) Options(desk, desk.Picker, time, still);
        else if (desk.Graph) Overview(desk);
        else Dialog(desk);
    }

    private void Header(HallDesigner desk)
    {
        c.Fill(0, 0, Stage.Width, 85, Ink);
        c.Fill(0, 84, Stage.Width, 1, Brass);
        var accent = desk.Conflict ? Coral : desk.Dirty ? Gold : Teal;
        c.Gem(31, 24, 6, accent);
        string state = desk.Conflict ? "Конфликт версий" : desk.Dirty ? "Есть правки" : "Файл открыт";
        c.Label($"РЕДАКТОР   /   {state}", 49, 11, 20, accent, 365);
        c.Label(desk.Source.Name, 25, 34, 36, Paper, 390, title: true);
        Button(Undo, "↶", enabled: desk.CanUndo);
        Button(Redo, "↷", enabled: desk.CanRedo);
        Button(Reload, "F5   Обновить");
        Button(Save, desk.Conflict ? "Записать копию" : "Ctrl+S   Сохранить", desk.Dirty);
        Button(PlayTrial, "F6   Пробный бой", !desk.Dirty);
        Button(Back, "Esc   К обзору");
    }

    private void Scene(HallDesigner desk, float time, bool still)
    {
        var hall = desk.Hall;
        c.Fill(0, 85, 286, SceneHeight - 85, Ink * .93f);
        for (int i = 0; i < 80; i++)
            c.Fill(286 + 2 * i, 85, 2, SceneHeight - 85, Ink * (.93f - .0116f * i));
        c.Label(Dungeon.Region(desk.Depth), 31, 110, 23, Teal, 328);
        if (hall.Name.Length <= 18) c.Label(hall.Name, 27, 147, 39, Paper, 355, title: true);
        else c.Paragraph(hall.Name, 29, 141, 342, 29, Paper, 66);
        c.Fill(32, 211, 278, 1, Brass);
        c.Gem(35, 211, 4, Gold);
        string hazards = hall.Hazards.Length == 0 ? "Без условий" :
            string.Join(" · ", hall.Hazards.Select(h => Dungeon.Describe(WorkshopCatalog.Hazards[h]).Name));
        c.Label(hazards, 31, 222, 24, Coral, 325);
        c.ShortLabel(WorkshopText.Title(desk.Encounter.Name, desk.Encounter.Symbol), 31, 258, 23, Teal, 322);
        c.Label($"Сид пробы   {desk.Seed}", 31, 297, 21, Muted, 322);
        var foes = desk.Encounter.Enemies;
        for (int i = 0; i < foes.Length; i++)
        {
            var box = Enemy(i, foes.Length);
            var foe = foes[i];
            var kind = WorkshopCatalog.Enemies[foe.Kind];
            bool focus = desk.Tab == Inspector.Enemies && i == desk.EnemyIndex || Over(box);
            int x = box.Center.X;
            int width = foes.Length == 1 ? 264 : 154;
            if (focus) c.Light(x, 222, 130, Gold * .41f);
            actors.Enemy(kind, false, x, 286, foes.Length switch { 1 => 195, 2 => 163, _ => 146 }, time, still);
            c.Fill(x - width / 2, 286, width, 43, Ink * .89f);
            c.Fill(x - width / 2, 286, width, 1, focus ? Gold : Brass);
            c.Label(Bestiary.Get(kind).Name, x, 288, 18, focus ? Gold : Paper, width - 8, true);
            c.Label($"Жизнь {foe.Life}   Сила {foe.Strength}", x, 308, 17, Teal, width - 9, true);
        }
    }

    private void Branch(HallDesigner desk)
    {
        c.Fill(0, SceneHeight, Divider, 732 - SceneHeight, Ink);
        c.Fill(0, SceneHeight, Divider, 1, Brass);
        Button(Prev, "←");
        Button(Next, "→");
        c.Label($"Зал  {desk.HallIndex + 1} / {desk.Source.Halls.Length}", 143, 360, 22, Paper, 116, true);
        Button(Map, "G   Вся схема");
        Button(NewExit, "+ Выход");
        Button(NewHall, "+ Зал");
        Grid(new(20, 404, 815, 312));
        var origin = Source;
        var hall = desk.Hall;
        bool start = hall.Id == desk.Source.Start;
        int n = hall.Exits.Length;
        for (int i = 0; i < n; i++)
        {
            bool selected = desk.ExitIndex == i;
            var edge = hall.Exits[i];
            var door = Door(i, n);
            var target = Target(i, n);
            var socket = Link(i, n);
            bool hover = Over(door) || Over(socket);
            var tint = hover ? Teal : selected ? Gold : Brass;
            int y = door.Center.Y;
            Path(new(origin.Right, origin.Center.Y), new(door.Left, y), tint);
            c.Fill(door.Right, y, target.Left - door.Right, 2, tint);
            Panel(door, selected ? Umber : Slate, tint);
            c.Label(edge.Symbol, door.Left + 22, y - 16, 29, tint, 27, true, true);
            c.ShortLabel(edge.Name, door.Left + 41, y - 27, 22, selected ? Gold : Paper, door.Width - 49, title: true);
            var prize = desk.PrizeAt(edge);
            string caption = edge.Talent is { } id && desk.Tab != Inspector.Reward
                ? $"{desk.Tree.Find(id).Cost} очк. · {desk.Tree.Find(id).Name}"
                : WorkshopText.Title(prize.Name, prize.Symbol);
            c.ShortLabel(caption, door.Left + 41, y + 2, 20, Teal, door.Width - 49);
            var to = desk.Destination(edge);
            Panel(target, Over(target) ? Pine : Slate, Over(target) ? Teal : Muted * .3f);
            c.Label(to == null ? "ФИНАЛ" : "ПЕРЕЙТИ   →", target.Center.X, y - 26, 17,
                to == null ? Muted : Teal, target.Width - 18, true);
            c.ShortLabel(to?.Name ?? "Конец пути", target.Center.X, y - 2, 23, Paper, target.Width - 16, true);
            Port(socket.Center, Over(socket) ? Teal : tint);
        }
        Panel(origin, Over(origin) ? Pine : Slate, Teal);
        c.Label(start ? "ВХОД" : "ЗАЛ", origin.Center.X, origin.Top + 11, 19, Teal, 189, true);
        c.ShortLabel($"{hall.Symbol}  {hall.Name}", origin.Center.X, origin.Top + 37, 26, Paper, 194, true, true);
        c.ShortLabel(hall.Id, origin.Center.X, origin.Bottom - 36, 20, Muted, 187, true);
        Port(new Point(origin.Right, origin.Center.Y), Teal);
    }

    private void InspectorPanel(HallDesigner desk)
    {
        c.Fill(Divider, 85, Stage.Width - Divider, 646, Ink);
        c.Fill(Divider, 85, 1, 646, Brass);
        for (int i = 0; i < Titles.Length; i++) Button(Tab(i), Titles[i], i == (int)desk.Tab);
        for (int i = 0; i < desk.Rows.Length; i++)
        {
            var box = Row(i, desk.Rows.Length);
            var row = desk.Rows[i];
            bool here = i == desk.Cursor;
            bool hover = Over(box);
            c.Fill(box.X, box.Y, box.Width, box.Height, hover ? Pine : here ? Umber : Slate);
            if (here)
            {
                c.Frame(box, Brass);
                c.Fill(box.X, box.Y, 4, box.Height, Gold);
            }
            c.Label(row.Label, box.X + 13, box.Center.Y - 12, 22, here ? Gold : Muted, 153);
            if (row.Adjust != null)
            {
                Button(Arrow(box, -1), "‹");
                Button(Arrow(box, 1), "›");
                c.ShortLabel(row.Value, box.Left + 358, box.Center.Y - 13, 24, Paper, 264, true);
            }
            else
            {
                c.ShortLabel(row.Value, box.Left + 181, box.Center.Y - 13, 23, Paper, 319);
                c.Label("›", box.Right - 18, box.Center.Y - 18, 31, hover ? Teal : Gold, 19, true);
            }
        }
        c.Paragraph(desk.Guidance, 888, 641, 514, 22, Muted, 78);
    }

    private void Status(HallDesigner desk)
    {
        c.Fill(0, 731, Stage.Width, 79, Ink);
        c.Fill(0, 731, Stage.Width, 1, Brass);
        var issue = desk.Error ?? desk.Invalid ?? (desk.ReadFailed ? desk.Message : null);
        var hint = Over(Undo) ? "Ctrl+Z   Отменить" : Over(Redo) ? "Ctrl+Y   Вернуть" :
            Over(NewHall) ? $"Вставить зал за выходом «{desk.Exit.Name}»" :
            "Чтобы связать залы, нажмите на ромб выхода или перетащите его к другому залу.";
        int n = desk.Hall.Exits.Length;
        if (desk.Tab == Inspector.Talents)
            hint = desk.EditingGroups ? "Выберите группу или добавьте в неё талант." :
                "Выберите соседний талант на схеме. В разделе «Входы» можно добавить или убрать связь.";
        for (int i = 0; desk.Tab != Inspector.Talents && i < n; i++)
        {
            if (!Over(Door(i, n))) continue;
            var prize = desk.PrizeAt(desk.Hall.Exits[i]);
            hint = $"{WorkshopText.Title(prize.Name, prize.Symbol)}   ·   {HallDesigner.PrizeText(prize)}";
        }
        c.Label(issue ?? desk.Message ?? hint, 31, 742, 23, issue == null ? Teal : Coral, 1374);
        var pages = desk.Tab != Inspector.Talents ? "Залы" : desk.EditingGroups ? "Группы" : "Таланты";
        string shortcuts = desk.Conflict
            ? "Файл изменён извне     ·     Ctrl+Shift+S   Записать копию     ·     F5   Перечитать файл"
            : $"Tab   Вкладки     ·     ↑ ↓   Свойства     ·     ← →   Значение     ·     Enter   Изменить     ·     PgUp / PgDn   {pages}     ·     Ctrl+Z / Y   История";
        c.Label(shortcuts, 31, 775, 21, desk.Conflict ? Coral : Muted, 1381);
    }
}
