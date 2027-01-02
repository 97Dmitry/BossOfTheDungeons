using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Settings;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class MenuPainter(BattlePainter actors, Canvas c)
{
    private static readonly string Brand = $"BOSS OF THE DUNGEONS     ·     {typeof(MenuPainter).Assembly.GetName().Version!.Major}";
    private readonly FittingPainter _fitting = new(actors, c);
    private readonly TalentChartPainter _chart = new(actors, c);
    private readonly GrowthPainter _growth = new(actors, c);
    private readonly RoutePainter _route = new(c);
    private readonly StoryPainter _story = new(c);
    public static Rectangle Practice => new(698, 10, 235, 48);
    public static Rectangle ContinueBattle => new(944, 10, 200, 48);
    public static Rectangle Replay(Journey game) => game.CanContinueBattle
        ? new(1155, 10, 251, 48) : new(1020, 10, 386, 48);
    public static Rectangle Extra => Stage.Adjust;

    private void List(string title, IReadOnlyList<Choice> choices, int selected, bool home = false,
        Journey? recording = null, bool still = false, bool talents = false)
    {
        c.Fill(0, 0, Stage.Width, Stage.Height, Ink * .24f);
        c.Fill(0, 0, 665, Stage.Height, Ink * .89f);
        c.Fill(664, 0, 1, Stage.Height, Brass);
        if (talents)
        {
            c.Button(TalentMap.Overview, "O   Карта", true);
            c.Button(TalentMap.Crossings, "K   Переходы", false);
            c.Button(TalentMap.ShowAvailable, "V   Доступные", false);
        }
        else c.Label(recording?.RecordingLabel ?? (home ? Brand : "СОБОР БЕЗЫМЯННЫХ"), 78, 42, 25, Gold, 536, title: true);
        c.Label(title, 75, 83, 48, Paper, 538, title: true);
        c.Fill(78, 154, 532, 1, Brass);
        c.Gem(78, 154, 5, Gold);
        c.Gem(610, 154, 5, Gold);
        int first = Stage.First(selected, choices.Count);
        bool turns = recording?.IsTurnList == true;
        for (int row = 0; row < 8 && first + row < choices.Count; row++)
        {
            var rect = Stage.Option(row);
            int i = first + row;
            var option = choices[i];
            bool current = i == selected;
            Color tone = current ? Gold : option.Blocked == null ? Paper : Muted * .68f;
            if (current)
            {
                c.Fill(rect.X, rect.Y, rect.Width, rect.Height, new Color(60, 42, 32));
                c.Frame(rect, Brass);
                c.Gem(rect.X, rect.Center.Y, 7, Gold);
            }
            c.Label($"{(turns ? i : i + 1):D2}", 111, rect.Y + 15, 24, current ? Gold : Muted, 41, true);
            if (option.Fitting is { } fitting)
            {
                actors.Equipment(fitting.Item, new(169, rect.Center.Y), 44);
                c.Label(option.Name, 204, rect.Y + 11, 29, current ? Gold : Paper, 390, title: current);
            }
            else c.Label(option.Name, 150, rect.Y + 11, 30, tone, 445, title: current);
        }
        string position = turns ? selected == 0 ? "Начало" : $"Ход {selected} / {choices.Count - 1}" :
            $"{selected + 1} / {choices.Count}";
        string action = recording?.RecordingAction(still) ?? "Подтвердить";
        c.Label(c.Hints($"{position}     ↑ ↓  Выбор     Enter  {action}"), 78, 712, 23, Muted, 532);
    }

    private void Card(Choice choice, string heading, string label, int top, bool services = false)
    {
        c.Fill(698, top, 708, 707 - top, Ink * .94f);
        c.Frame(new Rectangle(698, top, 708, 707 - top), Brass);
        c.Label(heading, 1052, top + 16, 32, Gold, 650, true, true);
        c.Paragraph(choice.Facet?.Explanation ?? choice.Detail, 735, top + 62, 632, 25, Paper, maxHeight: (services ? 481 : 560) - top);
        if (services)
            foreach (var (site, name, button) in CampLayout.Services)
                c.Button(button, name, choice.Site == site);
        if (choice.Blocked != null) c.Label(choice.Blocked, 1052, 646, 27, Coral, 650, true);
        else c.Button(Stage.Accept, label, true);
    }

    private void Bottom(string text)
    {
        c.Fill(700, 732, 460, 40, Ink * .8f);
        c.Label(text, 930, 739, 23, Paper, 435, true);
    }

    public void Draw(Journey game, float time, bool still, string? watch, Point? drag = null)
    {
        if (game.Filter is { } filter)
        {
            TalentMap.DrawSearch(c, game, filter);
            return;
        }
        if (game.TalentChart is { } chart)
        {
            _chart.Draw(game, chart, time, still);
            return;
        }
        var run = game.Run;
        bool classes = game.Screen == Screen.Classes;
        var chosen = game.Choices[game.Selected];
        var hero = classes ? (CharacterClassEnum)game.Selected : game.ReviewHero?.Class ?? run?.Hero.Class;
        bool map = game.Screen == Screen.Camp;
        List(map ? $"Карта · {game.Title}" : game.Title, game.Choices, game.Selected,
            recording: game.RecordedRoom == null ? null : game, still: still, talents: game.Screen == Screen.Talents);
        if (map && game.AtGate is { } page) StoryPainter.Plaque(c, page, map: true);
        if (game.Choices.Count > 8 && game.Notice == null)
            c.Label(game.Screen == Screen.Talents
                ? c.Hints("Tab   Обзор групп") : DisciplineMap.Visible(game)
                    ? c.Hints("← →   Ветвь      R   Сброс очков") : c.Hints("PgUp / PgDn   Листать список"), 78, 745, 21, Muted, 532);
        if (game.HasLog) c.Button(Stage.Journal, "J   Журнал", false);
        if (watch != null && (chosen.Replay == null || still) && !game.CanPractice && game.Practice == null)
        {
            c.Fill(681, 14, 510, 40, Ink * .9f);
            c.Label(watch, 936, 20, 23, Teal, 498, true);
        }
        if (!map && chosen.Story != null)
        {
            _story.Draw(chosen.Story, chosen, game.AcceptLabel);
            c.Button(Stage.Back, game.CanGoBack ? "Esc   Назад" : "Esc   В меню", false);
            return;
        }
        if (chosen.Fitting is { } fitting)
        {
            _fitting.Draw(game, fitting, time, still, drag);
            c.Button(Stage.Back, "Esc   Назад", false);
            if (game.AdjustHint.Length > 0) c.Button(Stage.Adjust, $"← →   {game.AdjustHint}", false);
            else Bottom(EquipmentMenu.SlotName(fitting.Slot));
            return;
        }
        bool inspect = game.Screen == Screen.Inspect;
        int top = chosen.Detail.Length switch { > 310 => 316, > 170 => 382, _ => 441 };
        if (_route.Draw(game, chosen)) top = 369;
        else if (_growth.Draw(game, time, still)) top = 384;
        else if (hero is { } id && game.Screen != Screen.Error)
        {
            var profile = Archetypes.For(id);
            if (inspect && (game.Practice?.Battle ?? run?.Battle)?.Enemies[game.Target] is { } foe)
            {
                c.Label($"Сила {foe.Strength}  ·  Здоровье {foe.Health}/{foe.MaxHealth}", 1052, 63, 26, Gold, 645, true);
                actors.Enemy(foe.Kind, foe.Enraged, 1052, top - 8, top - 108, time, still);
            }
            else
            {
                var confirmed = game.Screen == Screen.Confirmation ? game.Choices.FirstOrDefault(row => row.Order != null)?.Order : null;
                bool crypt = confirmed is Decision.Enter { Route: Route.Secret };
                var traveller = game.Screen == Screen.Bargain || confirmed is Decision.Bargain ? run?.Trade : null;
                string caption = crypt ? Bestiary.Get(EnemyKind.Tollkeeper).Name : traveller != null ? traveller.Name :
                    game.Practice != null ? $"Проба хода   ·   {profile.Name}" :
                    game.RecordedRoom != null && game.ReviewHero is { } actor ? $"{actor.Name}   ·   {profile.Name}" :
                    classes || run == null ? profile.Style : $"{run.Hero.Name}   ·   Ур. {run.Hero.Level}";
                c.Label(caption, 1052, 69, 32, Gold, 675, true, true);
                if (!classes && run != null && game.Practice == null)
                    c.Label($"Золото {run.Hero.Gold}   ·   Осколки {run.Hero.Shards}   ·   Фляга ×{run.Battle?.Flasks ?? run.Hero.Flasks}",
                        1052, 103, 23, Paper, 640, true);
                c.Light(1053, top - 150, 248, new Color(78, 167, 193) * .75f);
                if (traveller != null)
                    actors.Traveller(traveller, top - 16, top - 148, time, still);
                else if (crypt)
                    actors.Enemy(EnemyKind.Tollkeeper, false, 1052, top - 16, top - 148, time, still);
                else if (classes) ClassPreview(id, top, time, still);
                else actors.Hero(id, 1052, top - 16, top - 148, time, still);
            }
        }
        string heading = map && run!.Atlas == null ? $"Этаж {run.DisplayDepth}   ·   {chosen.Name}" : chosen.Name;
        Card(chosen, heading, game.RecordingAction(still), top, map);
        c.Button(Stage.Back, map ? "Esc   Во двор" : game.CanGoBack ? "Esc   Назад" : $"Esc   {game.ExitLabel}", false);
        if (game.CanPractice) c.Button(Practice, "T   Проба хода", false);
        if (game.CanContinueBattle) c.Button(ContinueBattle, "G   Доиграть", false);
        if (!still && chosen.Replay != null) c.Button(Replay(game), "R   Повторить ход", false);
        else if (still && game.CanReplayTurn) c.Button(Replay(game), "F8   Включить движение", false);
        if (game.AdjustHint.Length > 0) c.Button(Stage.Adjust, $"← →   {game.AdjustHint}", false);
        else if (game.Screen == Screen.Talents)
        {
            c.Button(TalentMap.Home, "Home   Ветвь класса", false);
            c.Button(TalentMap.Search, "F   Поиск", false);
        }
        else if (classes) Bottom(game.Rules.Name);
        else if (game.Practice != null) Bottom("Проба хода   ·   Без сохранения");
        else if (run != null) Bottom($"Здоровье {run.Battle?.Life ?? run.Hero.Health}/{run.Hero.Stats().Life}   ·   Сид {run.Seed}");
    }

    private void ClassPreview(CharacterClassEnum hero, int top, float time, bool still)
    {
        int size = Math.Min(222, top - 160);
        actors.ClassPortrait(hero, new(897 - size / 2, (top + 94 - size) / 2, size, size), time, still);
        actors.Hero(hero, 1184, top - 16, top - 135, time, still);
    }

    public void Landing(GameClient client, Controls input, float time)
    {
        var net = client.Network;
        var page = client.Page;
        var rows = net?.Choices ?? page.Rows;
        int selected = net?.Selected ?? page.Selected;
        var chosen = rows[selected];
        bool home = net == null && page.Title == "Собор безымянных";
        List(net?.Title ?? page.Title, rows, selected, home);
        if (rows.Count > 8 && net?.Notice == null)
            c.Label(c.Hints("PgUp / PgDn   Листать список"), 78, 745, 21, Muted, 532);
        if ((net?.Prompt ?? page.Prompt) is { } prompt)
        {
            c.Fill(698, 196, 708, 511, Ink * .96f);
            c.Frame(new Rectangle(698, 196, 708, 511), Brass);
            c.Label(prompt, 1052, 223, 35, Gold, 635, true, true);
            c.Paragraph(chosen.Detail, 732, 293, 632, 26, Paper, 138);
            var field = new Rectangle(730, 447, 642, 64);
            c.Fill(field.X, field.Y, field.Width, field.Height, Ink);
            c.Frame(field, Teal);
            string value = input.DisplayText(net?.IsSecret ?? false);
            int first = Math.Clamp(value.IndexOf('│') - 32, 0, Math.Max(0, value.Length - 40));
            c.Label(value.Substring(first, Math.Min(value.Length - first, 40)), 744, 463, 27, Paper, 609);
            c.Label(c.Hints("Ctrl+V   Вставить        Ctrl+A   Заменить всё"), 1052, 539, 23, Muted, 632, true);
            c.Button(Stage.Accept, "Продолжить", true);
        }
        else if (net?.Story is { } story)
            _story.Draw(story, chosen, net.Busy ? "Подождите…" : chosen.Name);
        else
        {
            if (home)
            {
                c.Button(SettingsPanel.OpenButton, input.UsingPad ? "R3   Звук и доступность" : "F9   Звук и доступность", false);
                actors.Hero(CharacterClassEnum.Warrior, 907, 407, 271, time, client.Still);
                actors.Hero(CharacterClassEnum.Mage, 1146, 426, 308, time, client.Still);
            }
            bool classes = net?.Title == "Класс героя" && selected < 8;
            int top = chosen.Detail.Length > 165 ? (classes ? 326 : 220) : 433;
            if (classes) ClassPreview((CharacterClassEnum)selected, top, time, client.Still);
            Card(chosen, chosen.Name, net == null ? "Выбрать" : net.Busy ? "Подождите…" : "Подтвердить", top);
        }
        c.Button(Stage.Back, home ? "Esc   Выйти" : "Esc   Назад", false);
        if (net?.ClipboardText != null) c.Button(Extra, "Ctrl+C   Скопировать", false);
        else if (net?.CanPreview == true) c.Button(Extra, "P   Предпросмотр", false);
        else Bottom(c.Hints(client.Still ? "F8   Включить движение" : "F8   Отключить движение"));
    }
}
