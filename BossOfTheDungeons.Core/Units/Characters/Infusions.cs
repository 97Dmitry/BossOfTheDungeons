namespace BossOfTheDungeons.Units;

public enum Infusion { None, Rust, Mirror, Ash, Chime }

public static class Infusions
{
    public const int HealingPenalty = 15;
    public const int ExtensionLimit = 5;

    public static int Unlock(Infusion infusion) => infusion switch
    {
        Infusion.None => 0,
        Infusion.Rust => Dungeons.Dungeon.BossInterval,
        Infusion.Mirror => Dungeons.Dungeon.BossInterval * 2,
        Infusion.Ash => Dungeons.Dungeon.BossInterval * 3,
        Infusion.Chime => Dungeons.Dungeon.CampaignDepth,
        _ => throw new ArgumentOutOfRangeException(nameof(infusion))
    };

    public static Node Describe(Infusion infusion) => infusion switch
    {
        Infusion.None => new("Чистая вода", "Обычная сила лечения. Без дополнительного эффекта."),
        Infusion.Rust => new("Ржавчина Ключника", "Накладывает излом на всех врагов на 3 хода."),
        Infusion.Mirror => new("Зеркало Вдовы", "Каждое снятое с вас состояние переходит ко всем врагам с той же силой и оставшейся длительностью."),
        Infusion.Ash => new("Пепел Горна", "Гасит поджоги на врагах. Оставшийся урон от огня превращается в ваш барьер до 60% максимума здоровья."),
        Infusion.Chime => new("Отзвук Звонаря", $"Продлевает кровь, яд и поджог у всех врагов на 2 хода, максимум до {ExtensionLimit}."),
        _ => throw new ArgumentOutOfRangeException(nameof(infusion))
    };
}
