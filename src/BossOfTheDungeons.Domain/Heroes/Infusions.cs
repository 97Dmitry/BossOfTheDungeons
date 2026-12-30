namespace BossOfTheDungeons.Domain.Heroes;

public enum Infusion { None, Rust, Mirror, Ash, Chime }

public static class Infusions
{
    public const int HealingPenalty = 15;
    public const int ExtensionLimit = 5;

    public static int Unlock(Infusion infusion) => infusion switch
    {
        Infusion.None => 0,
        Infusion.Rust => Domain.Campaigns.Dungeon.BossInterval,
        Infusion.Mirror => Domain.Campaigns.Dungeon.BossInterval * 2,
        Infusion.Ash => Domain.Campaigns.Dungeon.BossInterval * 3,
        Infusion.Chime => Domain.Campaigns.Dungeon.CampaignDepth,
        _ => throw new ArgumentOutOfRangeException(nameof(infusion))
    };

    public static Node Describe(Infusion infusion) => infusion switch
    {
        Infusion.None => new("Чистая вода", "Лечит в полную силу. Дополнительных эффектов нет."),
        Infusion.Rust => new("Ржавчина Ключника", "Все враги получают излом на 3 такта."),
        Infusion.Mirror => new("Зеркало Вдовы", "Переносит снятые с вас состояния на всех врагов. Сила и оставшийся срок сохраняются. Замедление и провокация не переходят."),
        Infusion.Ash => new("Пепел Горна", "Гасит поджоги на врагах и превращает оставшийся урон в барьер. Предел — 60% вашего максимального здоровья."),
        Infusion.Chime => new("Отзвук Звонаря", $"Продлевает кровотечение, яд и поджог у всех врагов на 2 такта, максимум до {ExtensionLimit} тактов."),
        _ => throw new ArgumentOutOfRangeException(nameof(infusion))
    };
}
