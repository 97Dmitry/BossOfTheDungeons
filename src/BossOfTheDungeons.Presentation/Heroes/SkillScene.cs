namespace BossOfTheDungeons.Presentation.Heroes;

internal static class SkillScene
{
    public static string Summary(SkillPlan plan)
    {
        if (Skill.IsPartyOnly(plan.Id)) return $"Вручную  {Labels.Cost(plan)}";
        string hit = plan.Hits == 1 ? $"{plan.Hit}" : $"{plan.Hits}×{plan.Hit}";
        return $"Сила {hit}  {Labels.Cost(plan)}";
    }

    public static void Loadout(Layout view, Character hero)
    {
        view.Heading();
        string sets = hero.CanSwitchSkills ? " F наборы" : "";
        bool manual = view.Choice < hero.Skills.Count && Skill.IsPartyOnly(hero.Skills[view.Choice]);
        string facet = !manual && hero.Level >= Facets.UnlockLevel && view.Choice < hero.Skills.Count ? " E грань" : "";
        string aura = hero.Level >= Auras.UnlockLevel ? " C аура" : "";
        string keys = $"R смена{facet}{aura}{sets}";
        view.Controls = view.Width >= 87
            ? $"←→ выбор   Enter поддержки   {keys}   [ ] текст  ?  Esc назад"
            : view.Width >= keys.Length + 14 ? $"Enter связи {keys}" : $"{keys} [ ]";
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
            c.Text(x, row + 1, w, Summary(plan), plan.Cost > stats.Mana ? Tone.Red : Tone.Paper, true);
            if (Skill.IsPartyOnly(id))
            {
                c.Text(x, row + 2, w, "Без поддержек", Tone.Dim, true);
                continue;
            }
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

    public static Portrait Portrait(SkillId id)
    {
        var (image, color) = Emblem(id);
        return new(image, color, Tone.Gold);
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
        SkillId.Bulwark => (Bastion, Tone.Blue),
        SkillId.Ram => (Hammer, Tone.Copper),
        SkillId.Fetters => (Chain, Tone.Blue),
        SkillId.Needles => (Pins, Tone.Green),
        SkillId.Bloodletting => (Lancet, Tone.Red),
        SkillId.Web => (Cobweb, Tone.Teal),
        SkillId.Crucible => (Furnace, Tone.Ember),
        SkillId.Sparks => (Flare, Tone.Gold),
        SkillId.Cauterize => (Brand, Tone.Ember),
        SkillId.Overtone => (Fork, Tone.Violet),
        SkillId.Vespers => (Chime, Tone.Blue),
        SkillId.Requiem => (Skull, Tone.Violet),
        SkillId.Hex => (Hex, Tone.Green),
        SkillId.Nightfall => (Moon, Tone.Violet),
        SkillId.Hook => (Hook, Tone.Steel),
        SkillId.Sweep => (Cutlass, Tone.Red),
        SkillId.Filch => (Purse, Tone.Copper),
        SkillId.Smoke => (Smoke, Tone.Green),
        SkillId.Smite => (Sun, Tone.Ember),
        SkillId.Sanctuary => (Chapel, Tone.Blue),
        SkillId.Pin => (Arrow, Tone.Teal),
        SkillId.Volley => (Volley, Tone.Green),
        SkillId.EmberWard => (EmberWard, Tone.Ember),
        SkillId.DistillVenom => (Alembic, Tone.Green),
        SkillId.Slow => (Hourglass, Tone.Blue),
        SkillId.HeavyAir => (HeavyAir, Tone.Violet),
        SkillId.Shout => (Horn, Tone.Gold),
        SkillId.Bandage => (Bandage, Tone.Green),
        SkillId.Cover => (Shield, Tone.Teal),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static readonly Sprite Horn = new("""
        ......+..*
        .....+*...
        ...++**.+.
        .++***+...
        .+**+*+.++
        ..++..+...
        ..+*+..+*.
        ...++.....
        """);
    private static readonly Sprite Bandage = new("""
        ......ooo.
        .....o**+o
        ....o**++o
        ...o++**o.
        ..o**++o..
        .o++**o...
        o**++o....
        .ooo......
        """);
    private static readonly Sprite Shield = new("""
        ....++....
        .+++**+++.
        .+**++**+.
        .+*++++*+.
        .+**++**+.
        ..+****+..
        ...+**+...
        ....++....
        """);
    private static readonly Sprite Hourglass = new("""
        .++++++++.
        .o******o.
        ..o****o..
        ...o**o...
        ...o*+o...
        ..o.*..o..
        .o.****.o.
        .++++++++.
        """);
    private static readonly Sprite HeavyAir = new("""
        ......oo..
        ..oo.o++o.
        .o++o++++o
        o*+******o
        .oooooooo.
        .+..+..+..
        o+oo+oo+o.
        .o..o..o..
        """);
    private static readonly Sprite EmberWard = new("""
        ....**....
        ..oo++oo..
        .o..*...o.
        .o.++.*.o.
        .o.+**+.o.
        ..o++++o..
        ...o++o...
        ....oo....
        """);
    private static readonly Sprite Alembic = new("""
        ...oooo...
        ....++..*.
        .*..++....
        ...+..+...
        ..+.*..+..
        .o++++++o.
        .o++**++o.
        ..oooooo..
        """);
    private static readonly Sprite Hex = new("""
        .+......+.
        ..*....*..
        ..++oo++..
        .++o++o++.
        +..+**+..+
        ...oooo...
        ..*....*..
        .+......+.
        """);
    private static readonly Sprite Moon = new("""
        ...oooo...
        ..o++.....
        .o++....*.
        .o++..*...
        .o+++....+
        ..o++++++.
        ...ooooo..
        +........+
        """);
    private static readonly Sprite Hook = new("""
        ......ooo.
        ......o*o.
        ......++..
        .o....++..
        .oo...++..
        .o+...++..
        ..o+++o...
        ...ooo....
        """);
    private static readonly Sprite Cutlass = new("""
        ........oo
        ......ooo+
        ....ooo++.
        ...oo+++..
        .+.o++....
        ..**......
        .*..+.....
        o.........
        """);
    private static readonly Sprite Purse = new("""
        ..o.+.o...
        ...o+o....
        ...***....
        ..+ooo+...
        .++o+o++..
        .++ooo++..
        ..+++++.*.
        .....*..oo
        """);
    private static readonly Sprite Smoke = new("""
        ....++.oo.
        .oo+..++..
        .++..o....
        ....++..+.
        .....*....
        ....oo....
        ...o++o...
        ...oooo...
        """);
    private static readonly Sprite Sun = new("""
        .+..o...+.
        ..*.o..*..
        ...ooo....
        +*oo*oo*++
        ...ooo....
        ..*.o..*..
        .+..o...+.
        ....o.....
        """);
    private static readonly Sprite Chapel = new("""
        ....*.....
        ...***....
        ....*.....
        ...o+o....
        ..o+++o...
        .o++o++o..
        ..o+*+o...
        ..o+*+o...
        """);
    private static readonly Sprite Arrow = new("""
        .....ooooo
        .......ooo
        ......o+.o
        .....o+..o
        ....o+....
        .+.o+.....
        .**+......
        +++.......
        """);
    private static readonly Sprite Volley = new("""
        .o..o..o..
        .+..+..+..
        .+..*..+..
        .+..+..+..
        .+..+..+..
        o*o.+.o*o.
        .*.o*o.*..
        ....*.....
        """);

    private static readonly Sprite Bastion = new("""
        ....oo....
        .+++oo+++.
        .o++**++o.
        .o+****+o.
        .o++**++o.
        ..o+**+o..
        ...oooo...
        ....oo....
        """);
    private static readonly Sprite Hammer = new("""
        ..oo...o..
        .oooo+oo..
        .++++ooo..
        .o..+oo...
        ...**..o..
        ..**......
        .**.......
        oo........
        """);
    private static readonly Sprite Chain = new("""
        .....+ooo.
        .....o..o.
        ...o.*.oo.
        ..o.**+...
        ...+**.o..
        .oo.*.o...
        .o..o.....
        .ooo+.....
        """);
    private static readonly Sprite Pins = new("""
        ....*..*..
        ...o..o..*
        ..o..o..o.
        .+..o..o..
        ...+..o...
        .+...+....
        .......+..
        ....+.....
        """);
    private static readonly Sprite Lancet = new("""
        ......oo*.
        .....oo*..
        ....oo*...
        ..*oo*....
        ...**..+..
        ..*..*.+..
        .o....+o+.
        .......+..
        """);
    private static readonly Sprite Cobweb = new("""
        +...+...+
        .o++*++o.
        .+o.+.o+.
        .+.*o*.+.
        +*+ooo+*+
        .+.*o*.+.
        .o++*++o.
        +...+...+
        """);
    private static readonly Sprite Furnace = new("""
        .....+....
        ...+.+..+.
        ..+.*o++..
        .+*ooo**+.
        oooooooooo
        .++#++#++.
        ..++++++..
        ...o..o...
        """);
    private static readonly Sprite Flare = new("""
        +...*....o
        .+..o..o..
        ..+.o.o...
        ...ooo....
        **ooooo***
        ...ooo....
        ..o.*..o..
        .o..+....+
        """);
    private static readonly Sprite Brand = new("""
        ...+..+...
        .+++.++...
        .+*o***+..
        ..o....o..
        ..o....o..
        ...oooo...
        ....**....
        ....**....
        """);
    private static readonly Sprite Fork = new("""
        .+o....o+.
        .+o....o+.
        ..o....o..
        .+o....o+.
        ..+oooo+..
        ....**....
        ....**....
        ....oo....
        """);
    private static readonly Sprite Chime = new("""
        ....oo....
        ...++++...
        ..+o..++..
        .++o..+++.
        .++...+++.
        +oooooooo+
        ....**....
        ..+....+..
        """);
    private static readonly Sprite Skull = new("""
        ...oooo...
        .+oooooo+.
        .oo+oo+oo.
        .o##oo##o.
        .+oo##oo+.
        ..+oooo+..
        ...o++o...
        ...*..*...
        """);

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
