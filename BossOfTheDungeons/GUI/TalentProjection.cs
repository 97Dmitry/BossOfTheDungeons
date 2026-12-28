namespace BossOfTheDungeons.GUI;

internal static class TalentProjection
{
    public static void Append(Panel panel, Character hero, SkillId id, Talent talent)
    {
        if (!hero.Skills.Contains(id))
        {
            panel.Add("Нет в активном наборе. Талант сохранится до возвращения приёма.", Tone.Red);
            return;
        }
        var before = SkillPlan.Build(hero, hero.Stats(), id);
        if (before.NoEffects) panel.Add($"Подавлены состояния: {Skill.Describe(Support.Brutality).Name}.", Tone.Red);
        if (SkillPlan.PreviewLearning(hero, talent) is not { } after) return;

        void Change(string name, int oldValue, int newValue, string unit = "", bool lowerIsBetter = false)
        {
            if (oldValue == newValue) return;
            bool better = lowerIsBetter ? newValue < oldValue : newValue > oldValue;
            panel.Add($"{name} {oldValue} → {newValue}{unit}", better ? Tone.Teal : Tone.Red);
        }
        if (before.Area != after.Area)
            panel.Add(after.Area ? "одна цель → все цели" : "все цели → одна цель", Tone.Copper);
        if (before.Type != after.Type)
            panel.Add($"Тип удара: {Labels.Damage(before.Type)} → {Labels.Damage(after.Type)}", Tone.Violet);
        Change("Мана", before.Cost, after.Cost, lowerIsBetter: true);
        Change("Удар", before.Hit, after.Hit);
        Change("Ударов", before.Hits, after.Hits);
        Change("Похищение", before.Leech, after.Leech, "%");
        Change("Бонус крита", before.ExtraCriticalChance, after.ExtraCriticalChance, " п. п.");
        Change("Барьер", before.TalentBarrierPercent, after.TalentBarrierPercent, "%");
        if (after.NoEffects) return;

        var existing = before.Inflicts(hero).ToArray();
        var effects = after.Inflicts(hero).ToArray();
        foreach (var effect in effects.Distinct())
        {
            string name = Labels.StatusName(effect);
            int oldCount = existing.Count(s => s == effect);
            if (oldCount == 0) panel.Add($"При попадании: {name}", Tone.Violet);
            else if (effect == Status.Poison) Change("Доз яда", oldCount, effects.Count(s => s == effect));
            Change(name, oldCount == 0 ? 0 : before.Power(effect), after.Power(effect), " за ход");
        }
        if (effects.Length > 0) Change("Длительность", before.Duration, after.Duration, " х.");
    }
}
