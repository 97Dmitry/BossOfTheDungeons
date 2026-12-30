namespace BossOfTheDungeons.Domain.Campaigns;

public enum Prayer { None, Return, Protection, Cleansing, Respite }

public static class Prayers
{
    public const int UnlockDepth = 5;
    public static ImmutableArray<Prayer> All { get; } =
        [Prayer.Return, Prayer.Protection, Prayer.Cleansing, Prayer.Respite];

    public static int Price(Prayer prayer) => prayer switch
    {
        Prayer.None => 0,
        Prayer.Return => 600,
        Prayer.Protection => 320,
        Prayer.Cleansing => 280,
        Prayer.Respite => 240,
        _ => throw new ArgumentOutOfRangeException(nameof(prayer))
    };

    public static string Name(Prayer prayer) => prayer switch
    {
        Prayer.None => "Без молитвы",
        Prayer.Return => "О возврате",
        Prayer.Protection => "О защите",
        Prayer.Cleansing => "Об очищении",
        Prayer.Respite => "О передышке",
        _ => throw new ArgumentOutOfRangeException(nameof(prayer))
    };

    public static string Description(Prayer prayer) => prayer switch
    {
        Prayer.None => "Начать бой, не тратя молитву.",
        Prayer.Return => "Если все герои погибнут, вы вернётесь к выбору боя. Потратите только молитву.",
        Prayer.Protection => "Если до удара врага у героя было больше 25% жизни, а после осталось 25% или меньше, он получит барьер до 20% от максимума жизни. Молитва сработает один раз за бой. От смертельного удара молитва не спасёт.",
        Prayer.Cleansing => "Если на герое одновременно действуют яд, кровотечение и поджог, молитва снимет все три вида ран. Сработает один раз за бой.",
        Prayer.Respite => "После победы выжившие герои, которые потратили последний заряд фляги в этом бою, получат по заряду. Полная фляга не пополнится.",
        _ => throw new ArgumentOutOfRangeException(nameof(prayer))
    };
}
