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
        panel.Add($"Сила удара: {damage} ({Labels.Damage(plan.Type)})");
        if (plan.Facet != Facet.None)
        {
            var node = Facets.Describe(plan.Facet);
            panel.Add($"Грань · {node.Name}: {node.Effect}", Tone.Copper);
        }
        var stats = hero.Stats();
        if (plan.NoEffects) panel.Add("Наложение состояний отключено.", Tone.Red);
        else Effects(panel, hero, plan, stats.CriticalChance);
        if (skill.Source != null || plan.Id is SkillId.Lance or SkillId.Harvest or SkillId.Drain ||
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
    }

    private static void Effects(Panel panel, Character hero, SkillPlan plan, int criticalChance)
    {
        var normal = plan.Inflicts(hero).ToArray();
        Show("При попадании", normal);
        if (criticalChance > 0)
            Show("При крите дополнительно", plan.Inflicts(hero, critical: true).Except(normal));
        if (hero.Has(Talent.Conductivity))
            Show("По горящей цели дополнительно", plan.Inflicts(hero, burning: true).Except(normal));
        if (hero.ActiveSet.Aura == Aura.Ember)
            Show("По кровоточащей цели дополнительно", plan.Inflicts(hero, bleeding: true).Except(normal));

        void Show(string condition, IEnumerable<Status> statuses)
        {
            string Describe(Status status)
            {
                int power = plan.Power(status);
                return Labels.StatusName(status) + (power == 0 ? "" : $" {power}/ход");
            }
            var text = string.Join(", ", statuses.Select(Describe));
            if (text.Length > 0) panel.Add($"{condition}: {text} · {plan.Duration} х.", Tone.Violet);
        }
    }
}
