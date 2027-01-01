using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Application.Journals;

public static class PracticeText
{
    public static string Original(BattlePractice practice) =>
        Describe("Запись", practice.Review.Final, practice.Review.Returned);

    public static string Attempt(BattlePractice practice) =>
        Describe("Проба", practice.Battle, practice.Returned);

    private static string Describe(string label, Battle battle, bool returned)
    {
        string outcome = returned ? "Возврат" : battle.Won ? "Победа" : battle.Over ? "Герой пал" : "Бой не завершён";
        return $"{label} · {outcome} · Ходов {battle.HeroActions} · Жизнь {battle.Life} · Мана {battle.Mana} · " +
            $"Заряд {battle.Charge} · Фляга {battle.Flasks}";
    }

    public static string Difference(BattlePractice practice)
    {
        var saved = practice.Review.Final;
        var attempt = practice.Battle;
        if (!saved.Over) return "Запись обрывается до конца боя. Исход в походе неизвестен.";
        if (!attempt.Over) return "Завершите пробу, чтобы сравнить итоги.";
        var changes = new List<string>();
        void Change(string name, int delta)
        {
            if (delta != 0) changes.Add($"{name} {delta:+0;−0}");
        }
        Change("ходы", attempt.HeroActions - saved.HeroActions);
        Change("жизнь", attempt.Life - saved.Life);
        Change("мана", attempt.Mana - saved.Mana);
        Change("фляга", attempt.Flasks - saved.Flasks);
        Change("заряд", attempt.Charge - saved.Charge);
        Change("жизнь врагов", attempt.Enemies.Sum(e => e.Health) - saved.Enemies.Sum(e => e.Health));
        return changes.Count == 0 ? "Число ходов, здоровье и запасы совпали." : "В пробе · " + string.Join(" · ", changes);
    }
}
