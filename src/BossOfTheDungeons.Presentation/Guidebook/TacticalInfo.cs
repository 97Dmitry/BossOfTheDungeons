using System.Globalization;

namespace BossOfTheDungeons.Presentation.Guidebook;

// Only current state belongs here. Neither exploration nor a preview advances the clock.
internal static class TacticalInfo
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    public static string Speed(float initiative) => initiative.ToString("F2", Russian);
    public static string Readiness(float initiative, int readiness) =>
        $"И {Speed(initiative)} Г {Math.Min(100, readiness * 100 / Initiative.Threshold)}%";
    public static string Time(int units) => (units / (decimal)Initiative.Tick).ToString("0.###", Russian);

    public static string Duration(Effect effect, int time) =>
        $"{Time(effect.NextAt - time + (effect.Turns - 1) * Initiative.Tick)} т.";

    public static string Phase(Enemy enemy) => Phase(enemy.Phase);
    public static string Phase(int number) => number switch { 3 => "III", 2 => "II", _ => "I" };

    public static void EnemyDetails(Panel panel, Battle battle, Enemy enemy)
    {
        panel.Add($"Инициатива {Speed(enemy.Initiative)} · Готовность {enemy.Readiness}/{Initiative.Threshold}", Tone.Teal);
        panel.Hint($"Энергия {enemy.Energy}/{Enemy.MaxEnergy}");
        if (enemy.Blocking) panel.Add("Блок активен. Урон ударов −65%.", Tone.Red);
        if (enemy.TauntImmune) panel.Add("Невосприимчивость к провокации.", Tone.Teal);
        if (enemy.Boss)
        {
            if (enemy.Marked) panel.Add("Метка срыва действует до следующего действия цели.", Tone.Gold);
            else if (!battle.InterruptSpent)
                panel.Add($"X · метка за {Battle.InterruptCost} маны. Отменяет только тяжёлый приём и исчезает после одного действия цели. Один заряд на бой.", Tone.Gold);
        }
        if (battle.Room.Visit is { Trial: true } trial) TrialRules(panel, trial.District);
        foreach (var slow in enemy.Slows.Active)
            panel.Add($"Замедление −{slow.Percent}% · осталось {Time(slow.Until - battle.Time)} т.", Tone.Violet);
        if (enemy.AllySource is int index)
        {
            var ally = battle.Enemies[index];
            string help = ally.Kind == EnemyKind.Oracle ? "+25% силы удара" : "потеря до 2 маны, если удар отнимет жизнь";
            panel.Add($"Связь · {ally.Name} · {help}. До действия этого врага, не дольше {Time(enemy.AidUntil - battle.Time)} т. Защита отменяет эффект.", Tone.Gold);
        }
        if (enemy.BoostUntil > battle.Time)
        {
            string boost = enemy.Kind == EnemyKind.Kiln ? "Жар · Вспышка" : "Резонанс · Набат";
            panel.Add($"{boost} ×1,25 · осталось {Time(enemy.BoostUntil - battle.Time)} т.", Tone.Red);
        }
    }

    private static void TrialRules(Panel panel, District district)
    {
        panel.Add("Испытание · защита или успешный срыв отменяют добавку.", Tone.Gold);
        bool heart = district == District.Heart;
        if (heart)
            panel.Add("«Забвение» получает эффекты правителей по одному, в обратном порядке побед. После третьего цикл повторяется. Защита и срыв тоже сдвигают очередь.");
        if (heart || district == District.Foundry)
            panel.Add((heart ? "Литейщик" : "Отливка") + " · если на враге нет излома, до удара теряете половину барьера с округлением вниз.");
        if (heart || district == District.Gardens)
            panel.Add((heart ? "Садовница" : "Цветение") + " · если вы отравлены, до удара теряете один заряд фляги.");
        if (heart || district == District.Observatory)
            panel.Add((heart ? "Звездочёт" : "Затмение") + " · сила удара ×1,25, если у вас меньше 3 маны после реакций.");
    }

    public static void HeroDetails(Panel panel, Battle battle, HeroStats stats, bool immune)
    {
        panel.Add($"Инициатива {Speed(battle.HeroInitiative)} · Готовность {battle.HeroReadiness}/{Initiative.Threshold}", Tone.Teal);
        if (immune) panel.Add("Невосприимчивость к провокации.", Tone.Teal);
        if (battle.Provoker is int source)
            panel.Add($"Провокация · основная цель — {battle.Enemies[source].Name}.", Tone.Red);
        foreach (var slow in battle.Slows.Active)
            panel.Add($"Замедление −{stats.EffectiveSlow(slow.Percent)}% · осталось {Time(slow.Until - battle.Time)} т.", Tone.Violet);
    }
}
