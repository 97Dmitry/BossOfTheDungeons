using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Units;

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
        Keepsake.None => new("Без оберега", "Можно снять оберег перед выходом в город."),
        Keepsake.Bellows => new("Мехи", "Удары по горящим целям ×1,4. Запас маны −2."),
        Keepsake.Seed => new("Завязь", "Урон состояниями +55%, урон ударами −20%."),
        Keepsake.Lens => new("Линза", "Барьер в начале боя +30% жизни. Убийства не пополняют флягу."),
        Keepsake.Coin => new("Обол", "Полная шкала класса в начале боя. Начинаете под шоком на 3 хода."),
        _ => throw new ArgumentOutOfRangeException(nameof(keepsake))
    };
}
