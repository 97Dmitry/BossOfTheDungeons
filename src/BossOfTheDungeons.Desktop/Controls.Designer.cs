using BossOfTheDungeons.Desktop.Play;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using static BossOfTheDungeons.Desktop.Rendering.DesignerLayout;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private Point? _linkOrigin;
    public Point? Pointer { get; private set; }

    private void Design(HallBrowser browser, HallDesigner desk, Input input, bool released)
    {
        Pointer = input.Point;
        bool ctrl = input.KeysNow.IsKeyDown(Keys.LeftControl) || input.KeysNow.IsKeyDown(Keys.RightControl);
        bool shift = input.KeysNow.IsKeyDown(Keys.LeftShift) || input.KeysNow.IsKeyDown(Keys.RightShift);
        if (input.Back)
        {
            if (desk.Modal) desk.Cancel(); else browser.LeaveDesigner();
            _linkOrigin = null;
            return;
        }
        if (desk.Prompt != null)
        {
            if (input.Hit(Cancel)) desk.Cancel();
            else if (input.Submit || input.Hit(Accept)) desk.Submit(Text);
            else Edit(input, ctrl);
            return;
        }
        if (desk.Confirmation is { } question)
        {
            if (input.Hit(Cancel)) desk.Cancel();
            else if (input.Submit || input.Hit(Accept))
            {
                desk.Cancel();
                question.Confirm();
            }
            return;
        }
        if (desk.Graph) { GraphInput(desk, input, released); return; }
        _linkOrigin = null;
        if (desk.Picker is { } picker)
        {
            PickerInput(desk, input, picker.Items.Length);
            return;
        }
        if (input.Hit(Back) || input.Key(Keys.F2)) browser.LeaveDesigner();
        else if (input.Hit(PlayTrial) || input.Key(Keys.F6)) browser.Confirm();
        else if (input.Hit(Save) || ctrl && input.Key(Keys.S)) desk.Save(shift || input.Hit(Save) && desk.Conflict);
        else if (input.Hit(Reload) || input.Key(Keys.F5)) desk.Reload();
        else if (input.Hit(Undo) || ctrl && input.Key(Keys.Z) && !shift) desk.History(false);
        else if (input.Hit(Redo) || ctrl && (input.Key(Keys.Y) || shift && input.Key(Keys.Z))) desk.History(true);
        else if (input.Key(Keys.T)) desk.Inspect(Inspector.Talents);
        else if (desk.Tab != Inspector.Talents && (input.Hit(NewHall) || input.Key(Keys.Insert))) desk.AddHall();
        else if (desk.Tab != Inspector.Talents && input.Hit(NewExit)) desk.AddExit();
        else if (desk.Tab != Inspector.Talents && (input.Hit(Map) || input.Key(Keys.G))) desk.OpenGraph(false);
        else if (desk.Tab == Inspector.Talents && input.Page != 0) desk.ShiftTalent(input.Page);
        else if (desk.Tab != Inspector.Talents && (input.Page != 0 || input.Hit(Prev) || input.Hit(Next)))
            desk.SelectHall(desk.HallIndex + (input.Page != 0 ? input.Page : input.Hit(Prev) ? -1 : 1));
        else if (input.Key(Keys.Tab) || input.Pad(Buttons.X))
            desk.Inspect((Inspector)(((int)desk.Tab + (shift ? TabCount - 1 : 1)) % TabCount));
        else if (input.Move != 0) desk.Focus(desk.Cursor + input.Move);
        else if (input.Confirm) desk.Rows[desk.Cursor].Open();
        else if (input.Left || input.Right) desk.Rows[desk.Cursor].Adjust?.Invoke(input.Left ? -1 : 1);
        else if (input.Clicked) InspectAt(desk, input);
    }

    private void InspectAt(HallDesigner desk, Input input)
    {
        for (int i = 0; i < TabCount; i++)
            if (input.Hit(Tab(i))) { desk.Inspect((Inspector)i); return; }
        for (int i = 0; i < desk.Rows.Length; i++)
        {
            var box = Row(i, desk.Rows.Length);
            if (!input.Hit(box)) continue;
            desk.Focus(i);
            var row = desk.Rows[i];
            if (row.Adjust != null && input.Hit(Arrow(box, -1))) row.Adjust(-1);
            else if (row.Adjust != null && input.Hit(Arrow(box, 1))) row.Adjust(1);
            else row.Open();
            return;
        }
        if (desk.Tab == Inspector.Talents)
        {
            foreach (var (node, box) in TalentCards(desk))
                if (input.Hit(box)) { desk.SelectTalent(node); return; }
            return;
        }
        int count = desk.Encounter.Enemies.Length;
        for (int i = 0; i < count; i++)
            if (input.Hit(Enemy(i, count))) { desk.SelectEnemy(i); return; }
        if (input.Hit(Source)) { desk.Inspect(Inspector.Hall); return; }
        count = desk.Hall.Exits.Length;
        for (int i = 0; i < count; i++)
        {
            var door = Door(i, count);
            if (input.Hit(door))
            {
                desk.SelectExit(i, input.Point!.Value.Y < door.Center.Y ? Inspector.Exit : Inspector.Reward);
                return;
            }
            bool link = input.Hit(Link(i, count));
            if (!link && !input.Hit(Target(i, count))) continue;
            var target = desk.Hall.Exits[i].Target;
            if (link || target == null)
            {
                desk.SelectExit(i, Inspector.Exit);
                desk.OpenGraph(true);
                _linkOrigin = input.Point;
            }
            else desk.SelectHall(Array.FindIndex(desk.Source.Halls, h => h.Id == target));
            return;
        }
    }

    private void GraphInput(HallDesigner desk, Input input, bool released)
    {
        bool dragged = released && _linkOrigin is { } anchor && input.Point is { } p &&
            Vector2.DistanceSquared(p.ToVector2(), anchor.ToVector2()) > 100;
        if (released) _linkOrigin = null;
        if (input.Hit(Dismiss)) desk.Cancel();
        else if (desk.Linking && (input.Key(Keys.Delete) || input.Hit(End) ||
            dragged && End.Contains(input.Point!.Value))) desk.Choose(-1);
        else if (input.Confirm) desk.Choose(desk.Highlight);
        else if (input.Move != 0 || input.Left || input.Right)
            desk.HighlightAt(desk.Highlight + (input.Move != 0 ? input.Move : input.Left ? -1 : 1));
        else if (input.Point is { } point && (input.Clicked || dragged))
        {
            int target = Array.FindIndex(Nodes(desk.Source), box => box.Contains(point));
            if (target >= 0) desk.Choose(target);
        }
    }

    private static void PickerInput(HallDesigner desk, Input input, int count)
    {
        if (input.Hit(Dismiss)) desk.Cancel();
        else if (input.Confirm) desk.Choose(desk.Highlight);
        else if (input.Left || input.Right) desk.HighlightAt(desk.Highlight + (input.Left ? -1 : 1));
        else if (input.Move != 0) desk.HighlightAt(desk.Highlight + Columns(count) * input.Move);
        else if (count > Capacity && (input.Page != 0 || input.Hit(PreviousPage) || input.Hit(NextPage)))
        {
            int move = input.Page != 0 ? input.Page : input.Hit(PreviousPage) ? -1 : 1;
            desk.HighlightAt(Math.Clamp(desk.Highlight + move * Capacity, 0, count - 1));
        }
        else if (input.Clicked)
        {
            int start = desk.Highlight / Capacity * Capacity;
            for (int i = start; i < Math.Min(start + Capacity, count); i++)
                if (input.Hit(Option(i - start, count))) { desk.Choose(i); return; }
        }
    }
}
