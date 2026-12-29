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
        Prayer.None => "Сохранить запасы на следующий бой.",
        Prayer.Return => "Если погибнут все, вернёт к выбору этого боя. Потратится только молитва.",
        Prayer.Protection => "Первый герой, у которого после попадания жизнь упала с более чем 25% до 25% или ниже, получит барьер до 20% жизни. Смертельный удар не спасает.",
        Prayer.Cleansing => "Один раз снимет весь яд, кровь и поджог с первого героя, у которого есть все три раны.",
        Prayer.Respite => "После победы каждый выживший, выпивший последнюю флягу, получит один заряд, если есть место.",
        _ => throw new ArgumentOutOfRangeException(nameof(prayer))
    };
}
