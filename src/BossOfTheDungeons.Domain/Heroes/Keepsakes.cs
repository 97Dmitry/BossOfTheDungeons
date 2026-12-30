namespace BossOfTheDungeons.Domain.Heroes;

public enum Keepsake { None, Bellows, Seed, Lens, Coin }

public static class Keepsakes
{
    public static Keepsake From(District district) => district switch
    {
        District.Foundry => Keepsake.Bellows,
        District.Gardens => Keepsake.Seed,
        District.Observatory => Keepsake.Lens,
        District.Heart => Keepsake.Coin,
        _ => throw new ArgumentOutOfRangeException(nameof(district))
    };

    public static Node Describe(Keepsake keepsake) => keepsake switch
    {
        Keepsake.None => new("Без оберега", "Вы выйдете в город без оберега."),
        Keepsake.Bellows => new("Мехи", "Удары по горящим целям ×1,4. Запас маны −2."),
        Keepsake.Seed => new("Завязь", "Урон от состояний +55%, от ударов −20%."),
        Keepsake.Lens => new("Линза", "В начале боя даёт барьер на 30% здоровья. Убийства не пополняют флягу."),
        Keepsake.Coin => new("Обол", "В начале боя шкала класса полна, но вы под шоком на 3 такта."),
        _ => throw new ArgumentOutOfRangeException(nameof(keepsake))
    };
}
