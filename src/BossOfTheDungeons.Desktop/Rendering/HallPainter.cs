using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class HallPainter(BattlePainter actors, Canvas c)
{
    public const int Height = 492;
    public static Rectangle Edit => new(744, 24, 222, 49);
    public static Rectangle Reload => new(977, 24, 216, 49);
    public static Rectangle Back => new(1204, 24, 199, 49);
    public static Rectangle Accept => new(855, 712, 537, 63);
    public static Rectangle Exit(int row) => new(85, 554 + 56 * row, 623, 49);
    public static Rectangle Prev => new(38, 124, 54, 46);
    public static Rectangle Next => new(391, 124, 54, 46);

    public void Draw(HallBrowser editor, float time, bool still)
    {
        var pack = editor.Pack;
        var hall = editor.Current;
        var run = editor.Run;
        c.Fill(0, 0, Stage.Width, 96, Ink * .95f);
        c.Fill(0, 95, Stage.Width, 1, Brass);
        c.Gem(40, 28, 6, Teal);
        c.Label($"МАСТЕРСКАЯ   /   {pack.Id}   ·   {pack.Checksum[..10]}", 56, 14, 21, Teal, 427);
        c.Label(pack.Name, 33, 39, 43, Paper, 461, title: true);
        c.Label($"Сид {editor.Seed}", 609, 17, 26, Gold, 225, true);
        c.Label(editor.Exporting ? "Запись при выходе" : "Без сохранения", 609, 52, 22, Muted, 225, true);
        if (editor.CanEdit) c.Button(Edit, "F2   Редактор", false);
        if (run == null) c.Button(Reload, "F5   Перечитать", false);
        else c.Label(run.Finished ? "Проба завершена" : "Победа", Reload.Center.X, 29, 29, Teal, 265, true, true);
        c.Button(Back, run == null ? "Esc   Выйти" : "Esc   Сброс", false);

        c.Fill(0, 96, 473, Height - 96, Ink * .94f);
        for (int i = 0; i < 50; i++) c.Fill(473 + 2 * i, 96, 2, Height - 96, Ink * (.94f - i * .0188f));
        int index = pack.Halls.IndexOf(hall) + 1;
        if (run == null && pack.Halls.Length > 1)
        {
            c.Button(Prev, "←", false);
            c.Button(Next, "→", false);
        }
        string role = hall.Id == pack.Start.Id ? "Вход" : "Зал";
        c.Label($"{role}   {index} / {pack.Halls.Length}   ·   {Dungeon.Region(hall.Depth)}", 242, 133, 23, Teal, 280, true);
        string title = $"{hall.Symbol}   {hall.Name}";
        if (hall.Name.Length <= 20) c.Label(title, 40, 184, 41, Gold, 402, title: true);
        else c.Paragraph(title, 40, 176, 402, 30, Gold, 70);
        c.Paragraph(hall.Description, 40, 250, 403, 25, Paper, 128);
        c.Fill(41, 390, 390, 1, Brass);
        c.Gem(39, 390, 4, Gold);
        c.Label(WorkshopText.Dangers(hall), 40, 400, 25, Coral, 417);
        if (hall.Hazards.Length == 1)
            c.Paragraph(Dungeon.Describe(hall.Hazards[0]).Effect, 40, 435, 417, 22, Muted, 52);
        DrawScene(editor, time, still);
        c.Fill(0, Height, Stage.Width, Stage.Height - Height, Ink);
        c.Fill(0, Height, Stage.Width, 2, Brass);
        if (run?.Finished == true) Outcome(run, editor.RewardTitle);
        else Paths(editor);
    }

    private void DrawScene(HallBrowser editor, float time, bool still)
    {
        var hall = editor.Current;
        var run = editor.Run;
        int feet = hall.Depth is >= 5 and <= 8 ? 445 : 429;
        bool fallen = run is { Battle.Won: false };
        if (run == null)
        {
            c.Fill(543, 105, 863, 102, Ink * .9f);
            c.Label(editor.EncounterTitle, 562, 110, 28, Gold, 827, title: true);
            c.Paragraph(hall.EncounterInfo.Description, 562, 145, 827, 23, Paper, 57);
        }
        int maxHeight = feet - (run == null ? 211 : 166);
        if (!fallen)
        {
            bool crowded = run == null && hall.Enemies.Length == 3;
            actors.Hero(CharacterClassEnum.Warrior, run != null ? 909 : crowded ? 641 : 670,
                feet, Math.Min(crowded ? 239 : 279, maxHeight), time, still);
        }
        if (run == null || fallen)
        {
            int count = hall.Enemies.Length;
            for (int i = 0; i < count; i++)
            {
                if (fallen && !run!.Battle.Enemies[i].Alive) continue;
                var foe = hall.Enemies[i];
                int x = count switch { 1 => 1166, 2 => 965 + 297 * i, _ => 887 + 215 * i };
                int size = Math.Min(count switch { 1 => 292, 2 => 238, _ => 197 }, maxHeight);
                actors.Enemy(foe.Kind, fallen && run!.Battle.Enemies[i].Enraged, x, feet, size, time, still);
                c.Fill(x - size / 2, feet + 8, size, 33, Ink * .88f);
                c.Label(Bestiary.Get(foe.Kind).Name, x, feet + 10, 23, Paper, size - 8, true);
            }
        }
        if (run == null) return;
        c.Fill(574, 112, 791, 54, Ink * .93f);
        c.Label($"Воин   ·   Жизнь {run.Hero.Health}   ·   Золото {run.Hero.Gold}   ·   Осколки {run.Hero.Shards}",
            970, 124, 25, Paper, 755, true);
    }

    private void Paths(HallBrowser editor)
    {
        var hall = editor.Current;
        bool preview = editor.Run == null;
        c.Label(preview ? "Выходы после победы" : "Выберите путь", 40, 505, 28, Gold, 455, title: true);
        c.Label("↑ ↓   Выбор", 575, 510, 22, Muted, 129);
        int last = Exit(hall.Exits.Length - 1).Center.Y;
        c.Fill(48, 552, 2, last - 550, Brass);
        c.Gem(49, 552, 5, Gold);
        for (int i = 0; i < hall.Exits.Length; i++)
        {
            var edge = hall.Exits[i];
            var box = Exit(i);
            bool active = i == editor.Selected;
            bool closed = editor.Run?.Progress.Blocked(edge.Talent) != null;
            var tint = closed ? Coral : active ? Gold : Brass;
            c.Fill(49, box.Center.Y, box.Left - 49, 2, tint);
            c.Gem(49, box.Center.Y, active ? 7 : 4, tint);
            if (active) c.Fill(box.X, box.Y, box.Width, box.Height, new Color(65, 42, 27));
            c.Frame(box, tint);
            c.Label(edge.Symbol, box.X + 31, box.Y + 7, 28, tint, 38, true, true);
            c.Label(edge.Name, box.X + 62, box.Y + 8, 26, active ? Gold : Paper, 522, title: active);
            c.Label(closed ? "×" : "›", box.Right - 18, box.Y + 4, 30, tint, 21, true);
        }

        var path = hall.Exits[editor.Selected];
        var blocked = editor.Run?.Progress.Blocked(path.Talent);
        if (editor.Message is { } message && editor.LoadFailed)
            c.Paragraph(message, 757, 518, 632, 26, Coral, 183);
        else if (path.Talent is { } talent)
        {
            int budget = editor.Run?.Progress.Remaining ?? editor.Pack.Budget;
            c.Label($"→   {WorkshopText.Destination(editor.Pack, path)}   ·   {editor.RewardTitle}", 757, 499, 23, Teal, 633);
            c.Label(WorkshopText.Prize(path.Reward), 757, 528, 21, Gold, 633);
            c.Label(WorkshopText.Offer(talent), 757, 556, 24, Gold, 633, title: true);
            c.Paragraph(WorkshopText.Effect(talent), 757, 587, 633, 21, Paper, 65);
            string price = preview ? $"Всего очков — {budget}" : $"Очки   {budget} → {budget - talent.Cost}";
            c.Label(blocked ?? price, 757, 654, 21, blocked == null ? Teal : Coral, 633);
            c.Label(WorkshopText.Requirements(talent), 757, 680, 19, Muted, 633);
        }
        else
        {
            string destination = "→   " + WorkshopText.Destination(editor.Pack, path);
            c.Label(destination, 757, 500, 26, Teal, 633, title: true);
            c.Paragraph(path.Description, 757, 532, 633, 22, Paper, 54);
            c.Label(editor.RewardTitle, 757, 589, 24, Gold, 633, title: true);
            c.Paragraph(path.RewardInfo.Description, 757, 618, 633, 22, Paper, 54);
            c.Label(WorkshopText.Prize(path.Reward), 757, 676, 23, Gold, 633);
        }
        string label = !preview ? "Enter   Пройти" : hall.Id == editor.Pack.Start.Id
            ? "Enter   Начать бой" : $"Enter   С начала · {editor.Pack.Start.Name}";
        c.Button(Accept, blocked == null ? label : "Выход закрыт", blocked == null);
        if (!editor.LoadFailed && editor.Message != null)
            c.Label(editor.Message, 1123, 780, 20, Teal, 524, true);
    }

    private void Outcome(WorkshopRun run, string rewardTitle)
    {
        bool won = run.Battle.Won;
        c.Label(won ? "Путь пройден" : "Герой пал", 720, 526, 45, won ? Gold : Coral, 900, true, true);
        string line = won ? $"{rewardTitle}   ·   {WorkshopText.Prize(run.LastReward!)}" :
            "Попробуйте другой приём или измените встречу.";
        c.Label(line, 720, 600, 29, Paper, 1240, true);
        c.Label("Пробная добыча остаётся в мастерской.", 720, 653, 24, Muted, 1030, true);
        c.Button(Accept, "Enter   К схеме залов", true);
    }
}
