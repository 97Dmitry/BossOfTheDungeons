using BossOfTheDungeons.Application.Preferences;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop.Settings;

internal sealed partial class SettingsPanel(FeedbackOptions options)
{
    private enum Item { Music, Effects, Ambience, Mute, Captions, Flashes, Shake }

    private static readonly Item[] Items = Enum.GetValues<Item>();
    private KeyboardState _keys;
    private GamePadState _pad;
    private MouseState _mouse;
    private Item _selected;
    private bool _dragging, _usingPad;

    public FeedbackOptions Options { get; private set; } = options with
    {
        Music = Math.Clamp(options.Music, 0, 100),
        Effects = Math.Clamp(options.Effects, 0, 100),
        Ambience = Math.Clamp(options.Ambience, 0, 100)
    };
    public bool Open { get; private set; }
    public bool SaveFailed { get; set; }
    public static Rectangle OpenButton => new(964, 31, 430, 54);
    internal static Rectangle CloseButton => new(954, 74, 196, 54);
    internal static Rectangle Row(int index) => new(287, 207 + index * 56 + (index >= (int)Item.Captions ? 51 : 0), 866, 52);
    internal static Rectangle Slider(int index) => new(665, Row(index).Y, 370, 52);

    // Keep sampling even outside the modal so a held input cannot become a fresh press on focus or reconnection.
    public bool Read(Rectangle bounds, KeyboardState keys, MouseState mouse, GamePadState pad, bool active, bool home = false)
    {
        if (!active || mouse.LeftButton == ButtonState.Released) _dragging = false;
        bool consumed = active ? Handle(Stage.Map(bounds, mouse.Position), keys, mouse, pad, home) : Open;
        _keys = keys;
        _pad = pad;
        _mouse = mouse;
        return consumed;
    }

    private bool Handle(Point? point, KeyboardState keys, MouseState mouse, GamePadState pad, bool home)
    {
        bool Key(Keys key) => keys.IsKeyDown(key) && _keys.IsKeyUp(key);
        bool Pad(Buttons button) => pad.IsConnected && _pad.IsConnected && pad.IsButtonDown(button) && _pad.IsButtonUp(button);
        bool clicked = mouse.LeftButton == ButtonState.Pressed && _mouse.LeftButton == ButtonState.Released;
        bool toggle = Key(Keys.F9) || Pad(Buttons.RightStick);
        if (!Open)
        {
            if (!toggle && !(home && clicked && point is { } hit && OpenButton.Contains(hit))) return false;
            _usingPad = Pad(Buttons.RightStick);
            Open = true;
            return true;
        }

        if (toggle || Key(Keys.Escape) || Pad(Buttons.B) || clicked && point is { } close && CloseButton.Contains(close))
        {
            _dragging = Open = false;
            return true;
        }

        int wheel = mouse.ScrollWheelValue.CompareTo(_mouse.ScrollWheelValue);
        if (!pad.IsConnected || clicked || wheel != 0 || keys != _keys) _usingPad = false;
        if (_dragging)
        {
            if (point is { } p) Drag(p.X);
            return true;
        }
        if (point is { } cursor && (clicked || wheel != 0 || mouse.Position != _mouse.Position))
        {
            foreach (var item in Items)
            {
                if (!Row((int)item).Contains(cursor)) continue;
                _selected = item;
                if (clicked && IsSwitch(item)) Toggle();
                else if (clicked && HitsSlider(item, cursor))
                {
                    _dragging = true;
                    Drag(cursor.X);
                }
                else if (wheel != 0 && !IsSwitch(item)) Adjust(wheel);
                if (clicked || wheel != 0) return true;
                break;
            }
        }

        bool up = Pad(Buttons.DPadUp) || Pad(Buttons.LeftThumbstickUp);
        bool down = Pad(Buttons.DPadDown) || Pad(Buttons.LeftThumbstickDown);
        bool left = Pad(Buttons.DPadLeft) || Pad(Buttons.LeftThumbstickLeft);
        bool right = Pad(Buttons.DPadRight) || Pad(Buttons.LeftThumbstickRight);
        if (up || down || left || right || Pad(Buttons.A)) _usingPad = true;
        if (up || Key(Keys.Up) || Key(Keys.W)) Move(-1);
        else if (down || Key(Keys.Down) || Key(Keys.S) || Key(Keys.Tab)) Move(1);
        else if (left || Key(Keys.Left) || Key(Keys.A)) Adjust(-1);
        else if (right || Key(Keys.Right) || Key(Keys.D)) Adjust(1);
        else if (IsSwitch(_selected))
        {
            if (Pad(Buttons.A) || Key(Keys.Enter) || Key(Keys.Space)) Toggle();
        }
        else if (Key(Keys.Home) || Key(Keys.End)) SetLevel(Key(Keys.End) ? 100 : 0);
        return true;
    }

    private void Move(int delta) => _selected = Items[((int)_selected + Items.Length + delta) % Items.Length];
    private static bool IsSwitch(Item item) => item >= Item.Mute;

    private static bool HitsSlider(Item item, Point cursor)
    {
        var region = Slider((int)item);
        region.Inflate(12, 0); // Keep the entire thumb clickable at either end.
        return region.Contains(cursor);
    }

    private int Level(Item item) => item switch
    {
        Item.Music => Options.Music,
        Item.Effects => Options.Effects,
        Item.Ambience => Options.Ambience,
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    private bool Enabled(Item item) => item switch
    {
        Item.Mute => Options.Muted,
        Item.Captions => Options.Captions,
        Item.Flashes => Options.ReduceFlashes,
        Item.Shake => Options.Shake,
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    private void Drag(int x)
    {
        var slider = Slider((int)_selected);
        SetLevel((int)MathF.Round(100f * (x - slider.Left) / slider.Width));
    }

    private void SetLevel(int value)
    {
        int level = Math.Clamp(value, 0, 100);
        if (Level(_selected) == level) return;
        Options = _selected switch
        {
            Item.Music => Options with { Music = level },
            Item.Effects => Options with { Effects = level },
            Item.Ambience => Options with { Ambience = level },
            _ => throw new InvalidOperationException()
        };
    }

    private void Adjust(int direction)
    {
        if (!IsSwitch(_selected)) SetLevel(Level(_selected) + direction * 5);
        else if (Enabled(_selected) != (direction > 0)) Toggle();
    }

    private void Toggle() => Options = _selected switch
    {
        Item.Mute => Options with { Muted = !Options.Muted },
        Item.Captions => Options with { Captions = !Options.Captions },
        Item.Flashes => Options with { ReduceFlashes = !Options.ReduceFlashes },
        Item.Shake => Options with { Shake = !Options.Shake },
        _ => throw new InvalidOperationException()
    };
}
