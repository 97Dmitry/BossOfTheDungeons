using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Settings;

internal sealed partial class SettingsPanel
{
    private static (string Name, string Hint) Describe(Item item) => item switch
    {
        Item.Music => ("Музыка", "Темы лагеря, залов и хранителей."),
        Item.Effects => ("Эффекты", "Шаги, удары, срывы и звон колокола."),
        Item.Ambience => ("Окружение", "Звуки подземелья меняются от области к области."),
        Item.Mute => ("Отключить звук", "Выбранные уровни громкости останутся прежними."),
        Item.Captions => ("Субтитры", "Показывать короткие подписи к событиям боя."),
        Item.Flashes => ("Ограничить вспышки", "Приглушить яркие вспышки во время боя."),
        Item.Shake => ("Тряска камеры", "Камера вздрагивает при сильных ударах."),
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    public void Draw(Canvas canvas, bool audioAvailable)
    {
        if (!Open) return;
        canvas.Fill(0, 0, Stage.Width, Stage.Height, Ink * .72f);
        var box = new Rectangle(245, 42, 950, 726);
        canvas.Fill(box.X, box.Y, box.Width, box.Height, Ink);
        canvas.Frame(box, Brass, 2);
        box.Inflate(-7, -7);
        canvas.Frame(box, Brass * .6f);
        for (int x = box.Left; x <= box.Right; x += box.Width)
        {
            canvas.Gem(x, box.Top, 6, Gold);
            canvas.Gem(x, box.Bottom, 6, Gold);
        }
        canvas.Light(314, 101, 82, Teal * .26f);
        canvas.Gem(314, 101, 34, Brass);
        canvas.Gem(314, 101, 32, Ink);
        for (int i = -2; i <= 2; i++)
        {
            int height = 17 - Math.Abs(i) * 6;
            canvas.Fill(312 + 7 * i, 101 - height, 4, 2 * height, i == 0 ? Gold : Teal);
        }
        canvas.Label("Звук и доступность", 367, 77, 42, Paper, 565, title: true);
        canvas.Button(CloseButton, _usingPad ? "B   Готово" : "Esc   Готово", false);
        bool silent = !audioAvailable || Options.Muted;
        string status = !audioAvailable ? "Звуковое устройство недоступно. Игра продолжится без звука." :
            Options.Muted ? "Звук отключён. Уровни громкости можно менять." : "Изменения вступают в силу сразу.";
        canvas.Label(status, 290, 137, 23, !audioAvailable ? Coral : Muted, 860);

        Section(175, "ГРОМКОСТЬ", 464);
        Section(451, "ЭКРАН", 395);
        foreach (var item in Items)
        {
            var row = Row((int)item);
            bool selected = _selected == item;
            if (selected)
            {
                canvas.Fill(row.X, row.Y, row.Width, row.Height, new Color(60, 42, 32));
                canvas.Frame(row, Brass);
                canvas.Gem(row.Left, row.Center.Y, 7, Gold);
            }
            canvas.Label(Describe(item).Name, 310, row.Center.Y - 15, 29, selected ? Gold : Paper, 332);
            if (IsSwitch(item)) DrawSwitch(canvas, row.Center.Y, Enabled(item));
            else DrawSlider(canvas, Slider((int)item), Level(item), silent, selected);
        }
        canvas.Fill(288, 663, 864, 1, Brass);
        string hint = SaveFailed ? "Не удалось сохранить. Настройки действуют до выхода из игры." : Describe(_selected).Hint;
        canvas.Label(hint, 720, 678, 25, SaveFailed ? Coral : Paper, 852, true);
        string controls = (_usingPad, IsSwitch(_selected)) switch
        {
            (true, true) => "↑ ↓   Выбор         ← →   Изменить         A   Переключить         B   Готово",
            (true, false) => "↑ ↓   Выбор         ← →   Громкость         B   Готово",
            (false, true) => "↑ ↓   Выбор         ← →   Изменить         Enter   Переключить         Esc   Готово",
            (false, false) => "↑ ↓   Выбор         ← →   Громкость         Home / End   0 / 100%         Esc   Готово"
        };
        canvas.Label(controls, 720, 716, 22, Muted, 852, true);

        void Section(int y, string name, int left)
        {
            canvas.Label(name, 290, y, 22, Gold, left - 310, title: true);
            canvas.Fill(left, y + 12, 1151 - left, 1, Brass);
            canvas.Gem(1151, y + 12, 4, Gold);
        }
    }

    private static void DrawSwitch(Canvas canvas, int y, bool on)
    {
        var accent = on ? Teal : Muted;
        canvas.Frame(new Rectangle(955, y - 14, 80, 28), accent);
        canvas.Fill(on ? 1000 : 960, y - 9, 30, 18, accent);
        canvas.Label(on ? "Вкл." : "Выкл.", 1091, y - 14, 27, accent, 91, true);
    }

    private static void DrawSlider(Canvas canvas, Rectangle rail, int level, bool silent, bool selected)
    {
        var accent = silent ? Muted : selected ? Gold : Teal;
        int y = rail.Center.Y, width = rail.Width * level / 100;
        canvas.Fill(rail.Left, y - 3, rail.Width, 6, Muted * .25f);
        canvas.Fill(rail.Left, y - 3, width, 6, accent);
        for (int step = 0; step <= 10; step++)
            canvas.Fill(rail.X + step * rail.Width / 10, y - 7, 1, 14, Muted * .6f);
        canvas.Gem(rail.Left + width, y, 12, Ink);
        canvas.Gem(rail.Left + width, y, 9, accent);
        canvas.Label($"{level}%", 1091, y - 14, 27, accent, 91, true);
    }
}
