using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private object? _editPage;
    private bool _replace;
    private int _caret;
    public string Text { get; private set; } = "";
    public bool SelectedAll => _replace && Text.Length > 0;
    public string DraftText
    {
        get
        {
            const int limit = 121;
            string value = DisplayText(false);
            if (value.Length <= limit) return value;
            int start = Math.Clamp(_caret - limit / 2, 0, value.Length - limit);
            return (start > 0 ? "…" : "") + value.Substring(start, limit) + (start + limit < value.Length ? "…" : "");
        }
    }
    public string DisplayText(bool secret) => (secret ? new string('•', Text.Length) : Text).Insert(_caret, "│");

    public void BeginInput(GameClient client)
    {
        var field = client.Browser?.Designer?.Prompt;
        object? page = client.Browser != null ? field :
            client.Solo is { } solo ? solo.Filter :
            client.Network is { } net ? net.Prompt == null ? null : net.Choices
            : client.Page.Prompt == null ? null : client.Page;
        if (ReferenceEquals(page, _editPage)) return;
        _editPage = page;
        Text = page is null or TalentFilter ? "" : field?.Initial ?? client.Network?.DefaultValue ?? client.Page.Initial;
        _caret = Text.Length;
        _replace = true;
    }

    public void Type(char ch)
    {
        if (_editPage == null || char.IsControl(ch) || char.IsSurrogate(ch)) return;
        if (_replace) { Text = ""; _caret = 0; _replace = false; }
        if (Text.Length < (_editPage is TalentFilter ? 32 : 1024)) Text = Text.Insert(_caret++, ch.ToString());
    }

    private void Menu(GameClient client, Input input)
    {
        bool ctrl = input.KeysNow.IsKeyDown(Keys.LeftControl) || input.KeysNow.IsKeyDown(Keys.RightControl);
        var net = client.Network;
        var page = client.Page;
        bool room = net is { InRoom: true, Room.Battle: not null };
        if (input.Back || input.Hit(room ? RoomPainter.Back : Stage.Back))
        {
            if (net != null) net.Back(); else page.Back();
            return;
        }
        if (_editPage != null)
        {
            if (input.Submit || input.Hit(Stage.Accept))
            {
                if (net != null) net.Submit(Text); else page.Submit(Text);
            }
            else Edit(input, ctrl);
            return;
        }

        bool extra = input.Pad(Buttons.Y) || input.Hit(room ? RoomPainter.Preview : MenuPainter.Extra);
        if (net?.ClipboardText is { } text && (ctrl && input.Key(Keys.C) || extra))
        {
            Clipboard.Write(text);
            return;
        }
        if (net?.CanPreview == true && (input.Key(Keys.P) || extra))
        {
            net.Preview();
            return;
        }
        if (input.Confirm || input.Hit(room ? RoomPainter.Accept : Stage.Accept))
        {
            if (net != null) net.Confirm(); else page.Confirm();
            return;
        }
        if (input.Move != 0)
        {
            if (net != null) net.Move(input.Move); else page.Move(input.Move);
            return;
        }
        if (!input.Clicked && input.Page == 0 && input.KeysNow == _keys) return;
        if (input.Clicked && input.Point is { } point && net?.Room is { Battle: not null } view)
        {
            int card = RoomPainter.CardChoice(view, point);
            if (card >= 0)
            {
                net.Select(card);
                return;
            }
        }
        int count = net?.Choices.Count ?? page.Rows.Count;
        int selected = net?.Selected ?? page.Selected;
        if (input.Page != 0)
        {
            int destination = Stage.Page(selected, count, input.Page, room ? RoomPainter.Rows : 8);
            if (net != null) net.Select(destination); else page.Select(destination);
            return;
        }
        int first = room ? RoomPainter.First(selected, count) : Stage.First(selected, count);
        for (int i = 0; i < count; i++)
        {
            int row = i - first;
            if (input.Number(i) || row >= 0 && row < (room ? RoomPainter.Rows : 8) &&
                input.Hit(room ? RoomPainter.Option(row) : Stage.Option(row)))
            {
                if (net != null) net.Select(i); else page.Select(i);
                return;
            }
        }
    }

    private void Edit(Input input, bool ctrl)
    {
        if (ctrl && input.Key(Keys.A) || input.Pad(Buttons.X)) _replace = true;
        else if (ctrl && input.Key(Keys.V) || input.Pad(Buttons.Y))
        {
            foreach (var ch in Clipboard.Read()) Type(ch);
        }
        else if (input.Key(Keys.Back) || input.Key(Keys.Delete))
        {
            if (_replace) { Text = ""; _caret = 0; _replace = false; }
            else if (input.Key(Keys.Back) && _caret > 0) Text = Text.Remove(--_caret, 1);
            else if (input.Key(Keys.Delete) && _caret < Text.Length) Text = Text.Remove(_caret, 1);
        }
        else if (input.Left || input.Right || input.Key(Keys.Home) || input.Key(Keys.End))
        {
            _replace = false;
            _caret = input.Key(Keys.Home) ? 0 : input.Key(Keys.End) ? Text.Length :
                Math.Clamp(_caret + (input.Left ? -1 : 1), 0, Text.Length);
        }
    }
}
