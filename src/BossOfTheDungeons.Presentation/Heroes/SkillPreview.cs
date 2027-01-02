namespace BossOfTheDungeons.Presentation.Heroes;

public static class SkillPreview
{
    public static string Cost(SkillPlan plan) => plan.LifeCost > 0 ? $"{plan.LifeCost} здоровья" : $"{plan.Cost} маны";

    public static string Strength(SkillPlan plan) => Skill.IsPartyOnly(plan.Id)
        ? "Вручную" : $"Сила {plan.Hits} × {plan.Hit}";

    public static string? Spent(SkillPlan plan) => plan.Spends switch
    {
        Status.Burn => "поджог",
        Status.Bleed => "кровотечение",
        Status.Poison => "одна доза яда",
        _ => null
    };

    public static string Summary(SkillPlan plan)
    {
        string spent = Spent(plan) is { } wound ? $" Расход · {wound}." : "";
        return $"{Cost(plan)} · {Strength(plan)} · {plan.TargetDescription}.{spent}";
    }

    public static string? ReplacementWarning(SkillSet set, int slot)
    {
        if (slot >= set.Skills.Count) return null;
        var id = set.Skills[slot];
        var losses = new List<string>();
        var facet = set.FacetOf(id);
        if (facet != Facet.None) losses.Add($"грань «{Facets.Describe(facet).Name}»");
        var links = set.Supports(id);
        if (links.Length > 0)
            losses.Add((links.Length == 1 ? "связь " : "связи ") + string.Join(", ", links.Select(s => $"«{Skill.Describe(s).Name}»")));
        if (losses.Count == 0) return null;
        return $"{SkillSets.Name(set)} · «{Skill.Get(id).Name}». Вы потеряете {string.Join(" и ", losses)}. Приём останется в книге.";
    }
}

public sealed record FacetPreview(SkillPlan Before, SkillPlan? After, Facet Selected, int Mana, string? Blocked)
{
    public static FacetPreview Inspect(Character hero, SkillId id, Facet selected)
    {
        var stats = hero.Stats();
        var before = SkillPlan.Build(hero, stats, id);
        var blocked = Facets.Blocked(hero.ActiveSet, id, selected);
        // An incompatible link must not enter a hypothetical attack.
        var after = before.Facet == selected ? before : blocked == null
            ? SkillPlan.Preview(hero, stats, id, hero.Supports(id), selected) : null;
        return new(before, after, selected, stats.Mana, blocked);
    }

    public string Name => Facets.Describe(Selected).Name;
    public string Effect => Facets.Describe(Selected).Effect;
    private string? Payment => After == null ? null : After.LifeCost > 0
        ? $"«Кровная цена» · вместо маны приём отнимет {After.LifeCost} здоровья."
        : After.Cost > Mana ? $"Не хватит маны. Нужно {After.Cost}, максимум {Mana}." : null;
    public string Explanation => $"{Effect} {Payment ?? "Смена грани бесплатна и касается только этого набора."}";

    public string Detail
    {
        get
        {
            string before = $"Сейчас · {SkillPreview.Summary(Before)}";
            if (After == null) return $"{before} {Effect}";
            return $"{before} Выбор · {SkillPreview.Summary(After)} {Explanation}";
        }
    }

    internal void Append(Panel panel, Character hero)
    {
        panel.Add($"Сейчас  {Line(Before)}");
        if (After != null)
        {
            panel.Add($"Выбор   {Line(After)}", Tone.Teal);
            if (Before.Spends != null || After.Spends != null)
                panel.Add($"Расход · {SkillPreview.Spent(Before) ?? "нет"} → {SkillPreview.Spent(After) ?? "нет"}", Tone.Copper);
            if (Payment != null) panel.Add(Payment, Tone.Red);
        }
        panel.Add(Effect, Tone.Teal);
        if (After == null) return;
        panel.Space();
        SkillInfo.Append(panel, hero, After, showFacet: false);

        static string Line(SkillPlan plan) => $"{Labels.Cost(plan)}  {plan.Hits}×{plan.Hit}  {plan.TargetDescription}";
    }
}
