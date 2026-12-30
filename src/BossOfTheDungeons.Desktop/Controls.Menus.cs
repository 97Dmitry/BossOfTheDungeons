using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private object? _editPage;
    private bool _replace;
    private int _caret;
    public string Text { get; private set; } = "";
    public string DisplayText(bool secret) => (secret ? new string('•', Text.Length) : Text).Insert(_caret, "│");

    public void BeginInput(GameClient client)
    {
        object? page = client.Solo != null ? null : client.Network is { } net
            ? net.Prompt == null ? null : net.Choices
            : client.Page.Prompt == null ? null : client.Page;
        if (ReferenceEquals(page, _editPage)) return;
        _editPage = page;
        Text = page == null ? "" : client.Network?.DefaultValue ?? client.Page.Initial;
        _caret = Text.Length;
        _replace = true;
    }

    public void Type(char ch)
    {
        if (_editPage == null || char.IsControl(ch) || char.IsSurrogate(ch)) return;
        if (_replace) { Text = ""; _caret = 0; _replace = false; }
        if (Text.Length < 1024) Text = Text.Insert(_caret++, ch.ToString());
    }

    public void Read(GameClient client, BattlePainter battle, RoomPainter party, Rectangle bounds, KeyboardState keys, MouseState mouse, bool active)
    {
        bool Key(Keys key) => keys.IsKeyDown(key) && _keys.IsKeyUp(key);
        bool clicked = mouse.LeftButton == ButtonState.Pressed && _mouse.LeftButton == ButtonState.Released;
        Point? point = Stage.Map(bounds, mouse.Position);
        bool Hit(Rectangle box) => clicked && point is { } p && box.Contains(p);
        bool ctrl = keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
        var net = client.Network;
        var page = client.Page;

        void Dispatch()
        {
            if (!active) return;
            if (Key(Keys.F8)) { client.ToggleMotion(); battle.Skip(); party.Skip(); return; }
            if (battle.Playing || party.Ending != null)
            {
                if (clicked || Key(Keys.Escape) || Key(Keys.Enter) || Key(Keys.Space))
                {
                    battle.Skip();
                    party.Skip();
                }
                return;
            }
            if (client.Solo is { } game)
            {
                var choice = game.Choices[game.Selected];
                if (!client.Still && choice.Replay is { } turn && (Key(Keys.R) || Hit(MenuPainter.Replay)))
                    battle.Play(turn, (game.ReviewHero ?? game.Run!.Hero).Class);
                else Read(game, bounds, keys, mouse, true);
                return;
            }
            bool room = net is { InRoom: true, Room.Battle: not null };
            if (Key(Keys.Escape) || Hit(room ? RoomPainter.Back : Stage.Back))
            {
                if (net != null) net.Back(); else page.Back();
                return;
            }
            if (_editPage != null)
            {
                if (Key(Keys.Enter) || Hit(Stage.Accept))
                {
                    if (net != null) net.Submit(Text); else page.Submit(Text);
                }
                else if (ctrl && Key(Keys.A)) _replace = true;
                else if (ctrl && Key(Keys.V))
                {
                    foreach (var ch in Clipboard.Read()) Type(ch);
                }
                else if (Key(Keys.Back) || Key(Keys.Delete))
                {
                    if (_replace) { Text = ""; _caret = 0; _replace = false; }
                    else if (Key(Keys.Back) && _caret > 0) Text = Text.Remove(--_caret, 1);
                    else if (Key(Keys.Delete) && _caret < Text.Length) Text = Text.Remove(_caret, 1);
                }
                else if (Key(Keys.Left) || Key(Keys.Right) || Key(Keys.Home) || Key(Keys.End))
                {
                    _replace = false;
                    _caret = Key(Keys.Home) ? 0 : Key(Keys.End) ? Text.Length :
                        Math.Clamp(_caret + (Key(Keys.Left) ? -1 : 1), 0, Text.Length);
                }
                return;
            }
            if (net?.ClipboardText is { } text && (ctrl && Key(Keys.C) || Hit(room ? RoomPainter.Preview : MenuPainter.Extra)))
            {
                Clipboard.Write(text);
                return;
            }
            if (net?.ActionId != null && (Key(Keys.P) || Hit(room ? RoomPainter.Preview : MenuPainter.Extra)))
            {
                net.Preview();
                return;
            }
            if (Key(Keys.Enter) || Key(Keys.Space) || Hit(room ? RoomPainter.Accept : Stage.Accept))
            {
                if (net != null) net.Confirm(); else page.Confirm();
                return;
            }
            int scroll = point != null ? Math.Sign(_mouse.ScrollWheelValue - mouse.ScrollWheelValue) : 0;
            int delta = Key(Keys.Up) || Key(Keys.W) ? -1 : Key(Keys.Down) || Key(Keys.S) ? 1 : scroll;
            if (delta != 0)
            {
                if (net != null) net.Move(delta); else page.Move(delta);
                return;
            }
            int count = net?.Choices.Count ?? page.Rows.Count;
            int selected = net?.Selected ?? page.Selected;
            int first = room ? RoomPainter.First(selected, count) : Stage.First(selected, count);
            for (int i = 0; i < count; i++)
            {
                bool hotkey = i < 9 && (Key(Keys.D1 + i) || Key(Keys.NumPad1 + i));
                int row = i - first;
                if (hotkey || row >= 0 && row < (room ? RoomPainter.Rows : 8) &&
                    Hit(room ? RoomPainter.Option(row) : Stage.Option(row)))
                {
                    if (net != null) net.Select(i); else page.Select(i);
                    return;
                }
            }
        }

        Dispatch();
        _mouse = mouse;
        _keys = keys;
    }
}
