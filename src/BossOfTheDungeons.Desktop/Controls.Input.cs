using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private KeyboardState _keys;
    private MouseState _mouse;
    private bool _connected;
    private Buttons _held, _stick;
    public bool UsingPad { get; private set; }

    // Only help labels go through this translation. Names and typed values remain verbatim.
    public string Hints(string text)
    {
        if (!UsingPad) return text;
        return text switch
        {
            "C   Далее" => "Y   Далее",
            "C   Сравнить" => "X   Сравнить",
            "T   Проба хода" => "Y   Проба хода",
            "G   Доиграть" => "RT   Доиграть",
            "T   Заново" => "LT   Заново",
            "U   Отменить" => "LB   Отменить",
            "F5   Перечитать" => "Y   Перечитать",
            "End   К последней реплике" => "X   К последней реплике",
            "Home   К началу" => "Y   К началу",
            "Q" => "X",
            "E" => "Y",
            "Home   Ветвь класса" => "View   Ветвь класса",
            "Home   К классу" => "View   К классу",
            "O   Карта" => "LB   Карта",
            "K   Переходы" => "Переходы",
            "Tab   Обзор групп" => "LB   Обзор групп",
            "V   Доступные" => "RB   Доступные",
            "Tab   Только доступные" => "View   Только доступные",
            "Tab   Все таланты" => "View   Все таланты",
            "PgUp / PgDn   Класс" => "X / Y   Класс",
            "0   Вся карта" => "Вся карта",
            "+/−   Масштаб     Колесо над узлом" or "+/−   Масштаб     Тяните карту мышью" => "RT / LT   Масштаб",
            "F   Поиск" => "L3   Поиск",
            "−" => "LT",
            "+" => "RT",
            _ => text.Replace("PgUp", "LB").Replace("PgDn", "RB").Replace("+/−", "RT/LT")
                .Replace("Enter ", "A ").Replace("Esc ", "B ").Replace("F8 ", "Start ")
                .Replace("M   ", "Y   ").Replace("E   ", "A   ").Replace("WASD", "Левый стик")
                .Replace("N   ", "View   ")
                .Replace("X   ", "RB   ").Replace("I   ", "Y   ").Replace("J   ", "View   ")
                .Replace("R   ", "X   ").Replace("P   ", "Y   ").Replace("F   ", "X   ")
                .Replace("Ctrl+V ", "Y ").Replace("Ctrl+A ", "X ").Replace("Ctrl+C ", "Y ")
        };
    }

    private readonly record struct Input(KeyboardState KeysNow, KeyboardState Before, Buttons Pressed,
        Point? Point, int Wheel, bool Clicked, bool Down)
    {
        public bool Key(Keys key) => KeysNow.IsKeyDown(key) && Before.IsKeyUp(key);
        public bool Pad(Buttons button) => (Pressed & button) != 0;
        public bool Hit(Rectangle box) => Clicked && Point is { } p && box.Contains(p);
        public bool Back => Key(Keys.Escape) || Pad(Buttons.B);
        public bool Submit => Key(Keys.Enter) || Pad(Buttons.A);
        public bool Confirm => Submit || Key(Keys.Space);
        public bool Left => Key(Keys.Left) || Pad(Buttons.DPadLeft);
        public bool Right => Key(Keys.Right) || Pad(Buttons.DPadRight);
        public int Move => Key(Keys.W) ? -1 : Key(Keys.S) ? 1 : Scroll;
        public int Scroll => Key(Keys.Up) || Pad(Buttons.DPadUp) ? -1 :
            Key(Keys.Down) || Pad(Buttons.DPadDown) ? 1 : -Wheel;
        public int Page => Key(Keys.PageUp) || Pad(Buttons.LeftShoulder) ? -1 :
            Key(Keys.PageDown) || Pad(Buttons.RightShoulder) ? 1 : 0;
        public bool Number(int index) => Digit(index + 1);
        public bool Digit(int digit) => digit < 10 && (Key(Keys.D0 + digit) || Key(Keys.NumPad0 + digit));
    }

    private static readonly Buttons[] Digital =
    [
        Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.Start, Buttons.Back, Buttons.LeftStick,
        Buttons.LeftShoulder, Buttons.RightShoulder,
        Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight
    ];

    private Buttons Held(GamePadState pad)
    {
        if (!pad.IsConnected) return _stick = 0;
        var stick = pad.ThumbSticks.Left;
        float x = Math.Abs(stick.X), y = Math.Abs(stick.Y);
        // Keep one axis until neutral, so diagonal jitter cannot change a slot and a row.
        if (Math.Max(x, y) < .35f) _stick = 0;
        else if (_stick == 0 && Math.Max(x, y) >= .6f)
            _stick = x > y ? stick.X < 0 ? Buttons.DPadLeft : Buttons.DPadRight
                : stick.Y < 0 ? Buttons.DPadDown : Buttons.DPadUp;

        var held = _stick;
        foreach (var button in Digital)
            if (pad.IsButtonDown(button)) held |= button;
        if (pad.Triggers.Left >= .6f) held |= Buttons.LeftTrigger;
        if (pad.Triggers.Right >= .6f) held |= Buttons.RightTrigger;
        return held;
    }

    private Input Sample(Rectangle bounds, KeyboardState keys, MouseState mouse, GamePadState pad, bool active)
    {
        var held = Held(pad);
        // A button already held when a device connects is never a new command.
        var pressed = _connected ? held & ~_held : 0;
        _connected = pad.IsConnected;
        _held = held;
        Point? point = Stage.Map(bounds, mouse.Position);
        bool clicked = point != null && mouse.LeftButton == ButtonState.Pressed && _mouse.LeftButton == ButtonState.Released;
        int wheel = point == null ? 0 : Math.Sign(mouse.ScrollWheelValue - _mouse.ScrollWheelValue);
        if (!_connected) UsingPad = false;
        else if (active && pressed != 0) UsingPad = true;
        else if (active && (clicked || wheel != 0 || keys != _keys && keys.GetPressedKeys().Any(_keys.IsKeyUp)))
            UsingPad = false;
        return new(keys, _keys, pressed, point, wheel, clicked, mouse.LeftButton == ButtonState.Pressed);
    }
}
