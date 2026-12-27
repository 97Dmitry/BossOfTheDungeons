namespace BossOfTheDungeons.GUI;

internal static class SkillScene
{
    public static string Summary(SkillPlan plan)
    {
        string hit = plan.Hits == 1 ? $"{plan.Hit}" : $"{plan.Hits}×{plan.Hit}";
        return $"Сила {hit}  {Labels.Cost(plan)}";
    }

    public static void Loadout(Layout view, Character hero)
    {
        view.Heading();
        string sets = hero.CanSwitchSkills ? " F наборы" : "";
        view.Controls = view.Width >= 87
            ? $"←→ выбор   Enter поддержки   R сменить умение  {sets}   [ ] текст   ?   Esc назад"
            : $"←→ Enter связи R смена{sets} [ ] Esc";
        if (view.Width / view.Page.Options.Count < 21)
        {
            view.ListAndDetails(1, "УМЕНИЯ", "СВОЙСТВА");
            return;
        }
        int y = Skills(view, hero, view.Choice, selecting: true);
        int width = Math.Min(78, view.Width);
        view.Details((view.Width - width) / 2, y, width, view.Bottom - y,
            view.Description().Select(line => line with { Center = true }));
    }

    public static void Supports(Layout view, Character hero, int slot)
    {
        view.Heading();
        if (!view.Wide || view.Bottom < 20)
        {
            view.Controls = "↑↓ связь ←→ умение R замена [ ] Esc ?";
            view.ListAndDetails(view.Header(1), "ПОДДЕРЖКИ", "ЭФФЕКТ");
            return;
        }
        int y = Skills(view, hero, slot, selecting: false);
        view.Controls = "↑↓ связь   ←→ умение   Enter связать / снять   R замена   [ ]   ?   Esc";
        view.ListAndDetails(y, "ПОДДЕРЖКИ", "ЭФФЕКТ");
    }

    private static int Skills(Layout view, Character hero, int slot, bool selecting)
    {
        var c = view.Screen;
        int count = selecting ? view.Page.Options.Count : hero.Skills.Count;
        int reserve = selecting ? 8 : view.Page.Options.Count + 1;
        int space = view.Bottom - reserve;
        int top = space >= 12 ? 2 : 1;
        // Keep all supports visible before spending spare rows on the emblems.
        int room = space - top - 3 - hero.LinkSlots;
        int size = room >= 8 && c.Width / count >= 26 ? 2 : room >= 4 ? 1 : 0;
        int row = top + 4 * size;
        int bottom = row + 2 + hero.LinkSlots;
        var stats = hero.Stats();
        for (int i = 0; i < count; i++)
        {
            int x = i * c.Width / count;
            int w = (i + 1) * c.Width / count - x - 1;
            bool active = i == slot;
            if (active) c.Fill(x, top, w, bottom - top, Tone.Slate);
            c.Rule(x, bottom, w, active ? Tone.Copper : Tone.Edge);
            if (selecting) view.ChoiceRow(i, x, row, w, center: true);
            if (i >= hero.Skills.Count)
            {
                c.Text(x, row + 1, w, "+", Tone.Teal, true);
                continue;
            }
            var id = hero.Skills[i];
            var plan = SkillPlan.Build(hero, stats, id);
            if (size > 0)
            {
                var (symbol, color) = Emblem(id);
                symbol.Paint(c, x + w / 2, row - 1, color, Tone.Gold, size);
            }
            if (!selecting)
            {
                string name = Skill.Get(id).Name;
                if (active) c.Fill(x, row, w, 1, Tone.Rust);
                c.Text(x, row, w, active ? $"‹ {name} ›" : name, active ? Tone.Gold : Tone.Paper, true);
            }
            c.Text(x, row + 1, w, Summary(plan), plan.Cost > stats.Focus ? Tone.Red : Tone.Paper, true);
            var links = hero.Supports(id);
            for (int s = 0; s < hero.LinkSlots; s++)
            {
                bool filled = s < links.Length;
                string text = filled ? "◆ " + Skill.Describe(links[s]).Name :
                    s == 0 ? "◇ Нет поддержек" : "◇ Свободно";
                c.Text(x, row + 2 + s, w, text, filled ? Tone.Teal : Tone.Dim, true);
            }
        }
        return bottom + 1 + (bottom + 2 <= space ? 1 : 0);
    }

    public static (Sprite, Tone) Emblem(SkillId id) => id switch
    {
        SkillId.SteelStrike => (Sword, Tone.Blue),
        SkillId.DoubleStrike => (Claws, Tone.Teal),
        SkillId.FireBall => (Fire, Tone.Ember),
        SkillId.Sunder => (Quake, Tone.Red),
        SkillId.Storm => (Net, Tone.Blue),
        SkillId.Harvest => (Sickle, Tone.Violet),
        SkillId.Drain => (Drop, Tone.Red),
        SkillId.Lance => (Bolt, Tone.Blue),
        SkillId.Plague => (Rain, Tone.Green),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static readonly Sprite Sword = new("""
        .......oo
        ......oo+
        .....oo+.
        ..*.oo+..
        ..**o+...
        ...**....
        ..#..**..
        .*.......
        """);
    private static readonly Sprite Claws = new("""
        ....o....o
        ...o+...o+
        ..o+...o+.
        .o++..o++.
        .++...++..
        .*.o..*.o.
        #.*..#.*..
        ..........
        """);
    private static readonly Sprite Fire = new("""
        .......++.
        ....++.+..
        ..++**+..+
        .+****+++.
        .+*oo**+..
        .+*oo*+...
        ..+**+....
        ...++.....
        """);
    private static readonly Sprite Quake = new("""
        ....#..#..
        .#+.#..#++
        .++#.*.+#.
        .++.+*..++
        ..+.**o.+.
        ...*oo*...
        .**.o..**.
        *...o....*
        """);
    private static readonly Sprite Net = new("""
        ...+....+.
        .o++++++o.
        .+.+..+.+.
        +++.oo.+++
        .++.oo.++.
        .+.+..+.+.
        .o++++++o.
        .+....+...
        """);
    private static readonly Sprite Sickle = new("""
        ...oooo...
        .oo++++o..
        o+...+oo+.
        ...+oo.++.
        ...oo...+.
        ..**....+.
        .**....+..
        **........
        """);
    private static readonly Sprite Drop = new("""
        ....+....
        ...+++...
        ...+o+...
        ..+oo++..
        .++o++++.
        .++*++++.
        ..+++++..
        ...+++...
        """);
    private static readonly Sprite Bolt = new("""
        .....+oo+
        ....+oo+.
        ...+o+...
        ..+ooooo+
        .++++oo+.
        ....oo+..
        ...o+....
        ..+......
        """);
    private static readonly Sprite Rain = new("""
        ...++++...
        .++oo+++..
        +ooo++++++
        .+++++++#.
        ..+...+...
        .o..+..o+.
        ...o..+...
        +....o..+.
        """);
}
