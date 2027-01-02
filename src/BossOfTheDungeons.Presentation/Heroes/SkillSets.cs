namespace BossOfTheDungeons.Presentation.Heroes;

internal static class SkillSets
{
    private static string Number(SkillSet set) => set.Number == 1 ? "I" : "II";
    public static string Name(SkillSet set) => $"Набор {Number(set)}";

    public static void Open(Session session)
    {
        var hero = session.Hero;
        if (!hero.CanSwitchSkills) return;
        string action = hero.ReserveSet == null ? "Создать и включить II" : $"Включить набор {Number(hero.ReserveSet)}";
        int[] changed = hero.ReserveSet is { } reserve
            ? Enumerable.Range(0, Math.Max(hero.Skills.Count, reserve.Skills.Count))
                .Where(i => Different(hero.ActiveSet, reserve, i)).ToArray()
            : [];
        string summary = changed.Length == 0 ? "совпадает" : "смена: " + string.Join(", ", changed.Select(i => i + 1));
        if (hero.ReserveSet != null && hero.ActiveSet.Aura != hero.ReserveSet.Aura && changed.Length == 0)
            summary = "смена ауры";
        var runes = new Panel();
        if (hero.ReserveSet is { } other && hero.ActiveSet.Aura != other.Aura)
            GearInfo.RuneChanges(runes, hero.Stats(),
                HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, other.Aura), explain: false);
        var page = new Page("Наборы умений", [new(action)], _ => Compact(hero, summary, runes))
        {
            Draw = view => Draw(view, hero, changed, summary),
            Tag = runes.Count == 0 ? "СМЕНА В ЛАГЕРЕ · БЕСПЛАТНО" : string.Join(" · ", runes.Select(r => r.Text)),
            Footer = $"Enter {action}   Esc назад"
        };
        if (session.Menu.Choose(page) == 0) session.Play(new Decision.SwitchSkills());
    }

    private static bool Different(SkillSet active, SkillSet reserve, int slot)
    {
        if (slot >= active.Skills.Count || slot >= reserve.Skills.Count) return true;
        var id = active.Skills[slot];
        if (reserve.Skills[slot] != id || active.FacetOf(id) != reserve.FacetOf(id)) return true;
        var current = active.Supports(id);
        var other = reserve.Supports(id);
        return current.Length != other.Length || current.Any(s => !other.Contains(s));
    }

    private static Panel Compact(Character hero, string summary, Panel runes)
    {
        var panel = new Panel();
        panel.AddRange(runes);
        Append(hero.ActiveSet, "сейчас");
        if (hero.ReserveSet is { } reserve) Append(reserve, $"резерв · {summary}");
        else
        {
            panel.Space();
            panel.Title("Набор II · копия первого");
            panel.Add("У каждого набора свои умения, связи, грани и аура. В лагере смена набора бесплатна.");
        }
        return panel;

        void Append(SkillSet set, string state)
        {
            var stats = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, set.Aura);
            panel.Title($"{Name(set)} · {state}");
            if (set.Aura != Aura.None) panel.Add($"{Auras.Describe(set.Aura).Name} · Мана {stats.Mana}", Tone.Blue);
            for (int i = 0; i < hero.SkillSlots; i++)
            {
                if (i >= set.Skills.Count)
                {
                    panel.Add($"{i + 1}. Свободное место", Tone.Dim);
                    continue;
                }
                var id = set.Skills[i];
                var links = set.Supports(id);
                var plan = SkillPlan.Preview(hero, stats, id, links, set.FacetOf(id));
                string hit = plan.Hits > 1 ? $"{plan.Hits}×{plan.Hit}" : $"{plan.Hit}";
                bool expensive = plan.Cost > stats.Mana;
                string details = expensive ? $"! Мана {plan.Cost} > {stats.Mana}" : $"{hit} {Labels.Cost(plan)}";
                panel.Add($"{i + 1}. {Skill.Get(id).Name}  {details}", expensive ? Tone.Red : Tone.Paper);
                panel.Add($"  {plan.TargetDescription} · {Links(links)}", Tone.Teal);
                if (plan.Facet != Facet.None)
                {
                    string spent = SkillPreview.Spent(plan) is { } wound ? $" · Расход · {wound}" : "";
                    panel.Add($"  {Facets.Describe(plan.Facet).Name}{spent}", Tone.Copper);
                }
            }
        }
    }

    private static string Links(Support[] links) => links.Length == 0 ? "Без поддержек"
        : string.Join(" + ", links.Select(link => Skill.Describe(link).Name));

    private static void Draw(Layout view, Character hero, int[] changed, string summary)
    {
        view.Heading(view.Wide ? view.Page.Tag : "");
        if (!view.Wide)
        {
            if (view.Bottom < 15) view.Controls = "Enter сменить  [ ] текст  Esc назад";
            view.Details(0, 1, view.Width, view.Bottom - 1);
            return;
        }

        var c = view.Screen;
        int width = (view.Width - 1) / 2;
        int step = (view.Bottom - 3) / hero.SkillSlots;
        int top = 1 + (view.Bottom - 3 - step * hero.SkillSlots) / 2;
        Column(hero.ActiveSet, 0, "СЕЙЧАС", Tone.Gold);
        int right = view.Width - width;
        if (hero.ReserveSet is { } reserve) Column(reserve, right, $"РЕЗЕРВ · {summary}", Tone.Teal);
        else
        {
            int mid = view.Bottom / 2;
            c.Text(right, mid - 2, width, "Набор II · копия первого", Tone.Teal, true);
            c.Text(right, mid, width, "Настраивайте умения, связи,", Tone.Paper, true);
            c.Text(right, mid + 1, width, "грани и ауру в каждом наборе.", Tone.Paper, true);
            c.Text(right, mid + 3, width, "Набор I — для хранителей,", Tone.Dim, true);
            c.Text(right, mid + 4, width, "набор II — для боёв с группами.", Tone.Dim, true);
        }

        void Column(SkillSet set, int x, string state, Tone tone)
        {
            var stats = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, set.Aura);
            c.Fill(x, top, width, step * hero.SkillSlots + 2, Tone.Slate);
            c.Text(x, top, width, $"{Name(set)} · {state}", tone, true);
            c.Text(x, top + 1, width, $"{Auras.Describe(set.Aura).Name} · Мана {stats.Mana}", Tone.Blue, true);
            for (int slot = 0; slot < hero.SkillSlots; slot++)
            {
                int y = top + 2 + slot * step;
                bool different = changed.Contains(slot);
                if (different) c.Fill(x, y, width, step, Tone.Raised);
                c.Rule(x + 2, y, width - 4, different ? tone : Tone.Edge);
                if (slot >= set.Skills.Count)
                {
                    c.Text(x, y + step / 2, width, $"{slot + 1}. Свободное место", Tone.Dim, true);
                    continue;
                }
                var id = set.Skills[slot];
                var links = set.Supports(id);
                var plan = SkillPlan.Preview(hero, stats, id, links, set.FacetOf(id));
                int row = y + (step - 3) / 2;
                int inset = 2;
                if (width >= 46 && step >= 5)
                {
                    var (icon, accent) = SkillScene.Emblem(id);
                    int scale = width >= 60 && step >= 9 ? 2 : 1;
                    int size = scale * icon.Width;
                    icon.Paint(c, x + 2 + size / 2, y + (step + scale * icon.Height - 1) / 2, accent, Tone.Gold, scale);
                    inset += size + 2;
                }
                int w = width - inset - 1;
                string facet = plan.Facet == Facet.None ? "" : $" · {Facets.Describe(plan.Facet).Name}";
                c.Text(x + inset, row, w, $"{slot + 1}. {Skill.Get(id).Name}{facet}", tone);
                bool expensive = plan.Cost > stats.Mana;
                string price = expensive ? $"! Мана {plan.Cost} > {stats.Mana}" : Labels.Cost(plan);
                string? spent = SkillPreview.Spent(plan);
                string target = $"{price} · {plan.TargetDescription}";
                if (spent != null && step < 4) target += $" · −{spent}";
                c.Text(x + inset, row + 1, w, target, expensive ? Tone.Red : Tone.Paper);
                string hits = Skill.IsPartyOnly(id) ? "Вручную" : $"{plan.Hits}×{plan.Hit}";
                c.Text(x + inset, row + 2, w, $"{hits} · {Links(links)}", Tone.Teal);
                if (spent != null && step >= 4) c.Text(x + inset, row + 3, w, $"Расход · {spent}", Tone.Copper);
            }
        }
    }
}
