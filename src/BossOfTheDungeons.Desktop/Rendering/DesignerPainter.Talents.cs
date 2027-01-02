using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop.Play;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.DesignerLayout;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class DesignerPainter
{
    private void TalentBranch(HallDesigner desk)
    {
        c.Fill(0, 85, Divider, 646, Ink);
        Grid(new(18, 191, 813, 450));
        c.Label($"Таланты   ·   {desk.Tree.Nodes.Length}   /   {WorkshopCatalog.MaxTalents}", 33, 108, 36, Gold, 542, title: true);
        c.Label($"Очков на пробу   {desk.Tree.Budget}", 694, 117, 24, Teal, 236, true);
        if (desk.EditingGroups && desk.SelectedGroup is { } group)
        {
            int size = desk.Tree.Nodes.Count(n => n.Group == group.Id);
            c.Label($"{group.Name}   ·   {size}", 32, 191, 26, Paper, 778);
            foreach (var (member, box) in TalentCards(desk))
                TalentBox(member, box, false, Over(box) ? Teal : Brass);
            string hint = size == 0 ? "Добавьте первый талант в группу." :
                size > 12 ? $"Ещё {size - 12} в списке «Талант»." : "Выберите карточку, чтобы перейти к связям таланта.";
            c.Label(hint, 36, 655, 23, Muted, 770);
            return;
        }
        if (desk.SelectedTalent is not { } node)
        {
            c.Paragraph("Создайте группу и добавьте талант. Выберите его свойство, цену и выход из зала, " +
                "на котором герой сможет заплатить за учёбу.", 107, 324, 640, 29, Paper, 198);
            return;
        }
        int count = desk.Tree.ChildrenOf(node.Id).Count();
        c.Label("Входы   ·   любой", 146, 195, 22, Muted, 235, true);
        c.Label($"Открывает   ·   {count}", 708, 195, 22, Muted, 235, true);
        var center = TalentCard(1, 0, 1);
        foreach (var (n, box) in TalentCards(desk))
        {
            bool here = node == n;
            var tone = here ? Gold : Over(box) ? Teal : Brass;
            if (box.Left < center.Left)
                Path(new(box.Right, box.Center.Y), new(center.Left, center.Center.Y), tone);
            if (box.Left > center.Left)
                Path(new(center.Right, center.Center.Y), new(box.Left, box.Center.Y), tone);
            TalentBox(n, box, here, tone);
        }
        if (count > 4) c.Label($"Ещё {count - 4} в списке", 708, 622, 20, Muted, 230, true);
        if (node.Parents.Length == 0) c.Label("Доступен сразу", 146, 416, 22, Teal, 227, true);
        c.Paragraph(WorkshopText.Effect(node), 46, 637, 754, 22, Paper, 57);
        var excluded = desk.Tree.Exclusions(node).Select(n => n.Name).ToArray();
        if (excluded.Length != 0)
            c.Label($"Исключает · {string.Join(", ", excluded)}", 45, 695, 21, Coral, 767);
    }

    private void TalentBox(TalentSource node, Rectangle box, bool selected, Color tone)
    {
        Panel(box, selected ? Umber : Over(box) ? Pine : Slate, tone);
        c.ShortLabel(node.Name, box.Center.X, box.Top + 11, 24, selected ? Gold : Paper, box.Width - 16, true, true);
        c.Label($"{node.Id} · {node.Cost} очк.", box.Center.X, box.Top + 43, 19, Teal, box.Width - 16, true);
    }
}
