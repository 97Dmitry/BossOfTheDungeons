namespace BossOfTheDungeons.Domain.Heroes;

internal enum Trigger
{
    Full, Wounded, Dying, Boss, Blocking, Alone, Crowd, Clean, Marked, Mixed,
    Bleed, Fracture, Poison, Burning, Shock, Sepsis, Plasma, Desperate, LowMana,
    Guarded, Barrier, Single, Area, Series, Basic, Costly, Spell, Change, Repeat, Reaction, Critical
}

internal enum Benefit { Damage, Leech, Ward, Mana, Pierce, IgnoreBlock }

internal readonly record struct Technique(Talent Source, Trigger Trigger, Benefit Benefit, int Value);

internal static partial class TalentSchools
{
    private sealed record Lesson(Talent Id, Node Text, ImmutableArray<Modifier> Modifiers, Technique? Technique);

    private sealed class School(string name, params Lesson[] choices)
    {
        public Lesson[] Lessons => choices;
        public TalentBranch Branch => new(name, choices[0].Id, choices[1].Id, choices[2].Id,
            choices[3].Id, choices[4].Id, choices[5].Id);
    }

    private static readonly School[] Schools = Curriculum();
    private static readonly Dictionary<Talent, Lesson> Lessons = Schools.SelectMany(s => s.Lessons).ToDictionary(l => l.Id);
    internal static ImmutableArray<TalentBranch> Branches { get; } = [.. Schools.Select(s => s.Branch)];

    internal static Node Describe(Talent id) => Lessons.TryGetValue(id, out var lesson)
        ? lesson.Text : throw new ArgumentOutOfRangeException(nameof(id));

    private static Lesson Train(Talent id, string name, Modifier first, Modifier? second = null)
    {
        string effect = second == null ? $"{first}." : $"{first}, {second}.";
        return new(id, new(name, effect), second == null ? [first] : [first, second], null);
    }

    private static Lesson OnHit(Talent id, string name, Trigger trigger, Benefit benefit, int value, Modifier? cost = null)
    {
        string condition = trigger switch
        {
            Trigger.Full => "У цели полное здоровье",
            Trigger.Wounded => "Цель уже ранена",
            Trigger.Dying => "У цели не больше трети здоровья",
            Trigger.Boss => "Цель — хранитель",
            Trigger.Blocking => "Цель блокирует удар",
            Trigger.Alone => "Остался один враг",
            Trigger.Crowd => "В бою хотя бы два врага",
            Trigger.Clean => "На цели нет состояний",
            Trigger.Marked => "На цели есть состояние",
            Trigger.Mixed => "На цели разные состояния",
            Trigger.Bleed => "Цель истекает кровью",
            Trigger.Fracture => "На цели есть излом",
            Trigger.Poison => "Цель отравлена",
            Trigger.Burning => "Цель горит",
            Trigger.Shock => "На цели есть шок",
            Trigger.Sepsis => "Цель отравлена и истекает кровью",
            Trigger.Plasma => "Цель горит и под шоком",
            Trigger.Desperate => "У вас не больше половины здоровья",
            Trigger.LowMana => "У вас не больше половины маны",
            Trigger.Guarded => "Вы под защитой",
            Trigger.Barrier => "У вас есть барьер",
            Trigger.Single => "Атака по одной цели",
            Trigger.Area => "Атака по площади",
            Trigger.Series => "В приёме несколько попаданий",
            Trigger.Basic => "Обычная атака",
            Trigger.Costly => "Приём стоит от 4 маны",
            Trigger.Spell => "Приём стоит ману",
            Trigger.Change => "Вы сменили приём",
            Trigger.Repeat => "Вы повторили приём",
            Trigger.Reaction => "Удар в ответ",
            Trigger.Critical => "Критический удар",
            _ => throw new ArgumentOutOfRangeException(nameof(trigger))
        };
        string result = benefit switch
        {
            Benefit.Damage => $"+{value}% урона попаданием",
            Benefit.Leech => $"возвращаете здоровье в размере {value}% урона",
            Benefit.Ward => $"барьер в {value}% запаса здоровья раз за ход",
            Benefit.Mana => $"+{value} маны раз за ход",
            Benefit.Pierce => "удар игнорирует броню и сопротивления",
            Benefit.IgnoreBlock => "удар проходит сквозь блок",
            _ => throw new ArgumentOutOfRangeException(nameof(benefit))
        };
        var text = $"{condition} — {result}." + (cost == null ? "" : $" Всегда {cost}.");
        return new(id, new(name, text), cost == null ? [] : [cost], new(id, trigger, benefit, value));
    }

    // Rebuild only on purchase or preview. A hit never scans the full catalogue.
    internal static SchoolTraining For(IEnumerable<Talent> learned)
    {
        var modifiers = ImmutableArray.CreateBuilder<Modifier>();
        var techniques = ImmutableArray.CreateBuilder<Technique>();
        foreach (var id in learned)
        {
            if (!Lessons.TryGetValue(id, out var lesson)) continue;
            modifiers.AddRange(lesson.Modifiers);
            if (lesson.Technique is { } technique) techniques.Add(technique);
        }
        return new(modifiers.ToImmutable(), techniques.ToImmutable());
    }
}

internal readonly record struct SchoolTraining(ImmutableArray<Modifier> Modifiers, ImmutableArray<Technique> Techniques)
{
    internal static SchoolTraining Empty => new([], []);
}
