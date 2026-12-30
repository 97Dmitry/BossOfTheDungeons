using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class MenuPainter(SpriteBatch batch, Illustrations art, Canvas c)
{
    public void Draw(Journey game)
    {
        var run = game.Run;
        bool classes = game.Screen == Screen.Classes;
        var chosen = game.Choices[game.Selected];
        var hero = classes ? (CharacterClassEnum)game.Selected : run?.Hero.Class;
        c.Fill(0, 0, Stage.Width, Stage.Height, Ink * .30f);
        c.Fill(0, 0, 665, Stage.Height, Ink * .89f);
        c.Fill(664, 0, 1, Stage.Height, Brass);
        c.Label("СОБОР БЕЗЫМЯННЫХ", 78, 42, 25, Gold, 536, title: true);
        c.Label(game.Title, 75, 83, 48, Paper, 538, title: true);
        c.Fill(78, 154, 532, 1, Brass);
        c.Gem(78, 154, 5, Gold);
        c.Gem(610, 154, 5, Gold);

        int first = Stage.First(game.Selected, game.Choices.Count);
        for (int row = 0; row < 8 && first + row < game.Choices.Count; row++)
        {
            var rect = Stage.Option(row);
            int i = first + row;
            var option = game.Choices[i];
            bool current = i == game.Selected;
            Color tone = current ? Gold : option.Blocked == null ? Paper : Muted * .68f;
            if (current)
            {
                c.Fill(rect.X, rect.Y, rect.Width, rect.Height, new Color(60, 42, 32));
                c.Frame(rect, Brass);
                c.Gem(rect.X, rect.Center.Y, 7, Gold);
            }
            c.Label($"{i + 1:D2}", 111, rect.Y + 15, 24, current ? Gold : Muted, 41, true);
            c.Label(option.Name, 150, rect.Y + 11, 30, tone, 445, title: current);
        }
        c.Label($"{game.Selected + 1} / {game.Choices.Count}     ↑ ↓  Выбор     Enter  Подтвердить",
            78, 712, 23, Muted, 532);

        bool log = game.Screen is Screen.Loot or Screen.Defeat or Screen.Victory;
        if (log) c.Button(Stage.Journal, "J   Журнал", false);
        if (hero is { } id && game.Screen != Screen.Error)
        {
            var profile = Archetypes.For(id);
            string caption = classes ? profile.Style : $"{run!.Hero.Name}   ·   Ур. {run.Hero.Level}";
            c.Label(caption, 1052, 69, 32, Gold, 675, true, true);
            if (!classes)
                c.Label($"Золото {run!.Hero.Gold}   ·   Осколки {run.Hero.Shards}   ·   Фляга ×{run.Battle?.Flasks ?? run.Hero.Flasks}",
                    1052, 103, 23, Paper, 640, true);
            c.Light(1053, 292, 248, new Color(78, 167, 193) * .75f);
            art.Hero(batch, id, 1052, 420, 283);
        }

        string heading = classes ? chosen.Name : game.Screen == Screen.Camp ? $"Этаж {run!.DisplayDepth}   ·   {chosen.Name}" : game.Title;
        c.Fill(698, 441, 708, 266, Ink * .94f);
        c.Frame(new Rectangle(698, 441, 708, 266), Brass);
        c.Label(heading, 1052, 458, 32, Gold, 650, true, true);
        c.Paragraph(chosen.Detail, 735, 503, 632, 25, Paper, maxHeight: 120);
        if (chosen.Blocked != null) c.Label(chosen.Blocked, 1052, 646, 27, Coral, 650, true);
        else c.Button(Stage.Accept, game.Screen switch
        {
            Screen.Classes => "Начать поход",
            Screen.Log => "Вернуться",
            Screen.Gear => "Надеть",
            Screen.Talents => "Изучить",
            _ when chosen.Order is Decision.Enter => "Войти в зал",
            _ => chosen.Name
        }, true);

        bool back = game.Screen is Screen.Gear or Screen.Talents or Screen.Loot or Screen.Log or Screen.Replace ||
            classes && run != null;
        c.Button(Stage.Back, back ? "Esc   Назад" : "Esc   Выйти", false);
        string info = game.Screen switch
        {
            Screen.Classes => "Первый регион   ·   4 этажа",
            _ when run != null => $"Здоровье {run.Battle?.Life ?? run.Hero.Health}/{run.Hero.Stats().Life}   ·   Сид {run.Seed}",
            _ => ""
        };
        if (game.Screen == Screen.Gear && chosen.Hint.Length > 0) c.Button(Stage.Adjust, $"← →   {chosen.Hint}", false);
        else
        {
            c.Fill(700, 732, 460, 40, Ink * .8f);
            c.Label(info, 930, 739, 23, Paper, 435, true);
        }
    }
}
