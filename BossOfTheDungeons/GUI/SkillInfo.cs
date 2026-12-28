namespace BossOfTheDungeons.GUI;

internal static class SkillInfo
{
    public const string ReactionPrice = "Реакция тратит ману. Удары и состояния ×0,7 даже при ручном применении.";

    public static void Append(Panel panel, Character hero, SkillPlan plan, Support[]? links = null)
    {
        var skill = Skill.Get(plan.Id);
        string area = plan.Area ? "все цели" : "одна цель";
        string cost = plan.Id == SkillId.Basic ? $"+{hero.ManaGain} м." : Labels.Cost(plan);
        panel.Title($"{skill.Name}  ·  {cost}  ·  {area}");
        string damage = plan.Hits > 1 ? $"{plan.Hits} × {plan.Hit}" : $"{plan.Hit}";
        string composition = plan.Parts[plan.Type] == plan.Hit ? Labels.Damage(plan.Type)
            : string.Join(" + ", DamageParts.Types.Where(t => plan.Parts[t] > 0)
                .Select(t => $"{plan.Parts[t]} {Labels.Damage(t)}"));
        panel.Add($"Сила удара: {damage} ({composition})");
        if (plan.Parts[plan.Type] != plan.Hit) panel.Hint($"Основной тип: {Labels.Damage(plan.Type)}.");
        if (plan.Facet != Facet.None)
        {
            var node = Facets.Describe(plan.Facet);
            panel.Add($"Грань · {node.Name}: {node.Effect}", Tone.Copper);
        }
        var stats = hero.Stats();
        if (plan.Id == SkillId.SteelStrike && stats.GreatCutBonus > 0)
            panel.Add($"С этим оружием по кровоточащей цели: +{stats.GreatCutBonus}% к удару.", Tone.Copper);
        if (plan.NoEffects) panel.Add("Наложение состояний отключено.", Tone.Red);
        else Effects(panel, hero, plan, stats.CriticalChance);
        if (plan.Id == SkillId.Harvest && hero.Has(Talent.Aftertaste))
            panel.Add("Сразу наносит остаток урона ран и оставляет их ещё на ход.");
        else if (skill.Source != null || plan.Id >= SkillId.Hex || plan.Id is SkillId.Lance or SkillId.Harvest or SkillId.Drain ||
            !plan.NoEffects && (plan.Id is SkillId.Plague or SkillId.Storm || plan.Effect == Status.Fracture))
            panel.Add(skill.Description);
        if (plan.Leech > 0) panel.Add($"Похищение здоровья {plan.Leech}%", Tone.Green);
        if (plan.Cull) panel.Add("Казнь при 18% здоровья (хранители: 8%).", Tone.Red);
        links ??= hero.Supports(plan.Id);
        if (links.Length > 0)
            panel.Hint("Связи: " + string.Join(" + ", links.Select(s => Skill.Describe(s).Name)));
        if (links.Any(Skill.IsReaction)) panel.Hint(ReactionPrice);
        if (links.Contains(Support.OnCritical) && hero.Has(Talent.Meteor))
            panel.Add("Метеор отключает криты. Искра не сработает.", Tone.Red);
        if (plan.Cost > stats.Mana) panel.Add("Цена выше доступного запаса маны!", Tone.Red);
        var branch = Talents.Personal(hero.Class).FirstOrDefault(b => b.Skill == plan.Id);
        if (branch != null)
        {
            var learned = branch.Nodes.Where(hero.Has).Select(Talents.Describe).ToArray();
            if (learned.Length == 0) panel.Hint($"Развитие: таланты → {branch.Name}.");
            foreach (var node in learned)
                panel.Add($"{node.Name} · {node.Effect}", Tone.Copper);
        }
    }

    private static void Effects(Panel panel, Character hero, SkillPlan plan, int criticalChance)
    {
        var normal = plan.Inflicts(hero).ToArray();
        Show("При попадании", normal);
        var opening = plan.Inflicts(hero, fullHealth: true).ToArray();
        if (criticalChance > 0)
        {
            var critical = plan.Inflicts(hero, critical: true).ToArray();
            Show("При крите дополнительно", Added(critical));
            Show("Крит по невредимой цели", plan.Inflicts(hero, critical: true, fullHealth: true)
                .Except(critical).Except(opening));
        }
        Show("По горящей цели дополнительно", Added(plan.Inflicts(hero, burning: true)));
        Show("По кровоточащей цели дополнительно", Added(plan.Inflicts(hero, bleeding: true)));
        Show("По отравленной цели дополнительно", Added(plan.Inflicts(hero, poisoned: true)));
        Show("По цели под шоком дополнительно", Added(plan.Inflicts(hero, shocked: true)));
        Show("По цели с изломом дополнительно", Added(plan.Inflicts(hero, fractured: true)));
        Show("По цели с полным здоровьем", Added(opening));
        if (plan.Area) Show("По остальным целям", Added(plan.Inflicts(hero, secondary: true)));

        // Poison stacks. Subtract only the doses already shown for an unconditional hit.
        IEnumerable<Status> Added(IEnumerable<Status> effects)
        {
            var extra = effects.ToList();
            foreach (var existing in normal) extra.Remove(existing);
            return extra;
        }

        void Show(string condition, IEnumerable<Status> statuses)
        {
            string Describe(Status status)
            {
                int power = plan.Power(status);
                string type = status == Status.Burn && plan.ChaosBurn ? " (хаос)" : "";
                return Labels.StatusName(status) + type + (power == 0 ? "" : $" {power}/ход");
            }
            var text = string.Join(", ", statuses.Select(Describe));
            if (text.Length > 0) panel.Add($"{condition}: {text} · {plan.Duration} х.", Tone.Violet);
        }
    }
}
