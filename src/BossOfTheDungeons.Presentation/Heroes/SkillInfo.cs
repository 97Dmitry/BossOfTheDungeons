namespace BossOfTheDungeons.Presentation.Heroes;

internal static class SkillInfo
{
    public const string ReactionPrice = "Реакция требует маны. Урон ударов и состояний ×0,7 даже при ручном применении.";

    public static void Append(Panel panel, Character hero, SkillPlan plan, Support[]? links = null)
    {
        var skill = Skill.Get(plan.Id);
        string area = plan.Area ? "все цели" : "одна цель";
        string cost = plan.Id == SkillId.Basic ? $"+{hero.ManaGain} м." : Labels.Cost(plan);
        panel.Title($"{skill.Name}  ·  {cost}  ·  {area}");
        if (Skill.IsPartyOnly(plan.Id))
        {
            panel.Add(skill.Description, Tone.Teal);
            panel.Hint("В отряде выберите цель вручную. Этот приём не наносит удара. Поддержки и грани к нему не подходят.");
            return;
        }
        string damage = plan.Hits > 1 ? $"{plan.Hits} × {plan.Hit}" : $"{plan.Hit}";
        string composition = plan.Parts[plan.Type] == plan.Hit ? Labels.Damage(plan.Type)
            : string.Join(" + ", DamageParts.Types.Where(t => plan.Parts[t] > 0)
                .Select(t => $"{plan.Parts[t]} {Labels.Damage(t)}"));
        panel.Add($"Сила удара: {damage} ({composition})");
        if (plan.Parts[plan.Type] != plan.Hit) panel.Hint($"Основной тип: {Labels.Damage(plan.Type)}");
        if (plan.MagicToFire)
        {
            panel.Add(Heat(plan), Tone.Copper);
            panel.Hint("Каждое попадание бьёт сильнее по горящей цели. Для поджога нужен другой эффект.");
        }
        if (plan.BurnToPoison)
            panel.Add(plan.NoEffects ? "Удары ×0,8. Замена поджога отключена." : "Удары ×0,8. Вместо поджога — доза яда.", Tone.Red);
        if (plan.Id != SkillId.Basic && hero.Has(Talent.VenomFocus))
            panel.Hint("Если основная цель уже отравлена, после приёма вы вернёте 1 ману.");
        if (plan.Facet != Facet.None)
        {
            var node = Facets.Describe(plan.Facet);
            panel.Add($"Грань · {node.Name}: {node.Effect}", Tone.Copper);
        }
        var stats = hero.Stats();
        if (stats.GreatCutBonus > 0)
            panel.Add($"С этим оружием по кровоточащей цели: +{stats.GreatCutBonus}% к удару.", Tone.Copper);
        if (plan.NoEffects) panel.Add("Наложение состояний отключено.", Tone.Red);
        else Effects(panel, hero, plan, stats.CriticalChance);
        if (plan.Id is SkillId.Slow or SkillId.HeavyAir)
        {
            if (plan.SlowPercent > 0)
                panel.Add($"Инициатива цели −{plan.SlowPercent}% на {TacticalInfo.Time(plan.SlowDuration)} т. Повторное замедление обновляет срок.", Tone.Violet);
        }
        else if (plan.Id == SkillId.DistillVenom && plan.LifeCost > 0)
            panel.Add("При оплате жизнью обмена нет. Дозы остаются на цели, бонусы за их расход не действуют.", Tone.Red);
        else if (skill.Source != null || plan.Id >= SkillId.Hex || plan.Id is SkillId.Lance or SkillId.Harvest or SkillId.Drain ||
            !plan.NoEffects && (plan.Id is SkillId.Plague or SkillId.Storm || plan.Effect == Status.Fracture))
            panel.Add(skill.Description);
        if (plan.Leech > 0) panel.Add($"Похищение здоровья {plan.Leech}%", Tone.Green);
        if (plan.Cull) panel.Add("Казнь добивает врага, если у него осталось 18% здоровья или меньше. У хранителей порог 8%.", Tone.Red);
        links ??= hero.Supports(plan.Id);
        if (links.Length > 0)
            panel.Hint("Связи: " + string.Join(" + ", links.Select(s => Skill.Describe(s).Name)));
        if (links.Any(Skill.IsReaction)) panel.Hint(ReactionPrice);
        if (links.Contains(Support.OnCritical) && hero.Has(Talent.Meteor))
            panel.Add("«Метеор» исключает критические удары. «Искра» не сработает.", Tone.Red);
        if (plan.Cost > stats.Mana) panel.Add("На это умение не хватит даже полного запаса маны.", Tone.Red);
        if (plan.TalentBarrierPercent > 0) panel.Add($"Барьер от талантов: {plan.TalentBarrierPercent}% здоровья.");
        if (plan.ExtraCriticalChance > 0 && !hero.Has(Talent.Meteor))
            panel.Add($"Шанс крита этого умения: +{plan.ExtraCriticalChance} п. п.");
    }

    internal static string Heat(SkillPlan plan) =>
        $"Магия → огонь{(plan.Parts.Fire == 0 ? " → хаос" : "")}. Без поджога {plan.HitPower(false)}, по горящей цели {plan.HitPower(true)}";

    private static void Effects(Panel panel, Character hero, SkillPlan plan, int criticalChance)
    {
        string unit = "такт";
        string abbreviation = "т.";
        foreach (var group in Conditions(hero, plan, criticalChance).GroupBy(x => x.Condition))
        {
            string Describe(Status status)
            {
                int power = plan.Power(status);
                string type = status == Status.Burn && plan.ChaosBurn ? " (хаос)" : "";
                return Labels.StatusName(status) + type + (power == 0 ? "" : $" {power}/{unit}");
            }
            panel.Add($"{group.Key}: {string.Join(", ", group.Select(x => Describe(x.Effect)))} · {plan.Duration} {abbreviation}",
                Tone.Violet);
        }
    }

    internal static List<(string Condition, Status Effect)> Conditions(Character hero, SkillPlan plan, int criticalChance,
        Item[]? gear = null)
    {
        var result = new List<(string, Status)>();
        if (plan.NoEffects) return result;
        var normal = plan.Inflicts(hero, equipment: gear).ToArray();
        Show("При попадании", normal);
        var opening = plan.Inflicts(hero, fullHealth: true, equipment: gear).ToArray();
        if (criticalChance > 0)
        {
            var critical = plan.Inflicts(hero, critical: true, equipment: gear).ToArray();
            Show("При крите дополнительно", Added(critical));
            Show("Крит по невредимой цели", plan.Inflicts(hero, critical: true, fullHealth: true, equipment: gear)
                .Except(critical).Except(opening));
        }
        Show("По горящей цели дополнительно", Added(plan.Inflicts(hero, burning: true, equipment: gear)));
        Show("По кровоточащей цели дополнительно", Added(plan.Inflicts(hero, bleeding: true, equipment: gear)));
        Show("По отравленной цели дополнительно", Added(plan.Inflicts(hero, poisoned: true, equipment: gear)));
        Show("По цели под шоком дополнительно", Added(plan.Inflicts(hero, shocked: true, equipment: gear)));
        Show("По цели с изломом дополнительно", Added(plan.Inflicts(hero, fractured: true, equipment: gear)));
        Show("По блокирующей цели дополнительно", Added(plan.Inflicts(hero, blocking: true, equipment: gear)));
        Show("По цели с полным здоровьем", Added(opening));
        if (plan.Area) Show("По остальным целям", Added(plan.Inflicts(hero, secondary: true, equipment: gear)));
        return result;

        // Poison stacks. Subtract only the doses already shown for an unconditional hit.
        IEnumerable<Status> Added(IEnumerable<Status> effects)
        {
            var extra = effects.ToList();
            foreach (var existing in normal) extra.Remove(existing);
            return extra;
        }

        void Show(string condition, IEnumerable<Status> statuses)
        {
            foreach (var status in statuses) result.Add((condition, status));
        }
    }
}
