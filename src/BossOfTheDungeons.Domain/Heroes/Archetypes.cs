namespace BossOfTheDungeons.Domain.Heroes;

public sealed record Archetype(string Name, string Style, string Opening, int Life, int Armor,
    int Strength, int Dexterity, int Intelligence, DamageType BasicType, SkillId First, SkillId Second,
    float Initiative)
{
    public bool StartsWith(SkillId id) => id == First || id == Second;
}

public static class Archetypes
{
    private static readonly ImmutableArray<Archetype> Profiles =
    [
        new("Воин", "Сталь и раны", "Сломайте броню группы Разломом, затем бейте Стальным ударом.",
            100, 10, 10, 4, 1, DamageType.PhysicalDamage, SkillId.SteelStrike, SkillId.Sunder, 9),
        new("Тень", "Яды и добивание", "Наложите яд Двойным ударом и соберите оставшийся урон Отсечением.",
            75, 4, 4, 10, 2, DamageType.PhysicalDamage, SkillId.DoubleStrike, SkillId.Harvest, 11),
        new("Маг", "Пламя и гроза", "Начинает бой с барьером. Грозовая сеть усиливает Огненный шар по всей группе.",
            50, 2, 2, 2, 12, DamageType.MagicalDamage, SkillId.FireBall, SkillId.Storm, 9.5f),
        new("Теневой маг", "Порча и сумрак", "Метка тлена отравляет. Сумерки бьют сильнее по целям, которые теряют здоровье от ран.",
            61, 3, 3, 7, 10, DamageType.ChaosDamage, SkillId.Hex, SkillId.Nightfall, 9.5f),
        new("Разбойник", "Крюк и тесак", "Крюк обходит блок и ломает броню. Рубка ранит всех и сильнее бьёт по излому.",
            88, 7, 9, 8, 2, DamageType.PhysicalDamage, SkillId.Hook, SkillId.Sweep, 10),
        new("Вор", "Дым и кража", "Рассыпьте ядовитый дым. Кража возвращает ману, если на цели уже есть состояние.",
            68, 4, 4, 12, 5, DamageType.PhysicalDamage, SkillId.Filch, SkillId.Smoke, 11),
        new("Паладин", "Клятва и свет", "+15% святого урона. Наложите шок Карой. Освящение даст вам барьер за шок.",
            92, 9, 8, 2, 8, DamageType.PhysicalDamage, SkillId.Smite, SkillId.Sanctuary, 9),
        new("Следопыт", "Лук и прицел", "Пригвоздите врага и удерживайте цель. Залп задевает всех, особенно предыдущую цель.",
            72, 5, 5, 11, 4, DamageType.PhysicalDamage, SkillId.Pin, SkillId.Volley, 10.5f)
    ];

    public static Archetype For(CharacterClassEnum kind) => Enum.IsDefined(kind)
        ? Profiles[(int)kind] : throw new ArgumentOutOfRangeException(nameof(kind));
}
