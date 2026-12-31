using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class FittingPainter(BattlePainter actors, Canvas c)
{
    public void Draw(Journey game, Fitting fit, float time, bool still, Point? drag)
    {
        var hero = game.Run!.Hero;
        var choice = game.Choices[game.Selected];
        var target = drag is { } cursor ? FittingLayout.Destination(fit, cursor) : null;
        var destination = fit.Slot;
        c.Fill(698, 69, 708, 286, Ink * .72f);
        c.Light(1052, 222, 225, Teal * .35f);
        actors.TryOn(hero.Class, fit, time, still);
        Slots(FittingLayout.Left, false);
        Slots(FittingLayout.Right, true);

        c.Fill(698, 362, 708, 345, Ink * .97f);
        c.Frame(new(698, 362, 708, 345), Brass);
        c.Label(choice.Name, 1052, 371, 26, Gold, 664, true, true);
        c.Label(fit.Caption, 1052, 404, 21, Paper, 663, true);
        c.Fill(721, 434, 662, 1, Brass);
        var page = fit.Pages[game.FitPage];
        if (page.Right is { } right)
        {
            c.Fill(1051, 445, 1, 170, Brass * .55f);
            Column(page.Left, 718, 318, Gold);
            Column(right, 1070, 318, Teal);
        }
        else Column(page.Left, 718, 668, Teal);
        c.Button(FittingLayout.Previous, "←", false);
        c.Button(FittingLayout.Next, "C   Далее", false);
        c.Fill(1213, 18, 185, 37, Ink * .9f);
        c.Label($"Сравнение   {game.FitPage + 1} / {fit.Pages.Count}", 1305, 24, 21, Paper, 169, true);
        if (choice.Blocked != null) c.Label(choice.Blocked, 1052, 649, 23, Coral, 433, true);
        else c.Button(Stage.Accept, game.AcceptLabel, true);
        if (drag is { } p)
        {
            c.Light(p.X, p.Y, 58, Gold * .7f);
            actors.Equipment(fit.Item, p, 62, .87f);
        }

        void Slots(Slot[] slots, bool right)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                var box = FittingLayout.Box(right, i);
                var old = hero.Inventory.Equipped.GetValueOrDefault(slot);
                bool selected = slot == destination;
                bool removed = old != null && fit.Comparison.Displaced.Contains(slot);
                var stroke = selected ? Teal : removed ? Coral : Brass * .65f;
                c.Fill(box.X, box.Y, box.Width, box.Height, selected ? new Color(19, 57, 57) : Ink * .9f);
                c.Frame(box, target == slot ? Gold : stroke, target == slot ? 3 : selected ? 2 : 1);
                var item = fit.Preview(slot);
                if (item != null) actors.Equipment(item, new(box.Left + 26, box.Center.Y), 42);
                else c.Gem(box.Left + 25, box.Center.Y, 4, Brass);
                c.Label(EquipmentMenu.SlotName(slot), box.X + 52, box.Y + 4, 18, selected ? Teal : Gold, 143);
                c.Label(removed ? "− " + old!.Name : item?.Name ?? "Свободно",
                    box.X + 52, box.Y + 26, 17, removed ? Coral : item == null ? Muted : Paper, 145);
            }
        }
    }

    private void Column(Fitting.Column data, int x, int width, Color accent)
    {
        c.Label(data.Title, x, 443, 22, accent, width, title: true);
        for (int i = 0; i < data.Lines.Count; i++)
        {
            var line = data.Lines[i];
            var color = line.StartsWith("Погаснет") ? Coral : line.StartsWith("Включится") ? Teal : Paper;
            c.Label(line, x, 473 + 24 * i, 20, color, width);
        }
    }
}
