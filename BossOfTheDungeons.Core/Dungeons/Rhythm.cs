namespace BossOfTheDungeons.Dungeons;

public sealed record Rhythm(string Resource, int Limit, string Name, string Builds, string Effect)
{
    private static readonly Rhythm Warrior = new("Ярость", 3, "Натиск",
        "+1 за Удар или защиту. +1 за удар врага, даже в барьер, один раз за ход.",
        "Физические удары ×1,35. Удары лечат на 10% урона. Если враг попал, +2 маны в конце хода.");
    private static readonly Rhythm Shadow = new("Темп", 3, "Мираж",
        "+1 за первую атаку или смену приёма. +1 за критический удар, один раз за ход.",
        "Удары по целям с состоянием ×1,4. Смена атаки возвращает 2 маны в конце хода.");
    private static readonly Rhythm Mage = new("Заряд", 6, "Прилив",
        "+1 за единицу маны, потраченную на приём или реакцию. Доплата за срыв не считается.",
        "+3 маны перед оплатой первого приёма. Магические удары ×1,2. +1 маны в конце каждого хода.");

    public static Rhythm For(CharacterClassEnum heroClass) => heroClass switch
    {
        CharacterClassEnum.Warrior => Warrior,
        CharacterClassEnum.Shadow => Shadow,
        CharacterClassEnum.Mage => Mage,
        _ => throw new ArgumentOutOfRangeException(nameof(heroClass))
    };

    public static int OpeningMana(Character hero, HeroStats stats, Battle state, Command command) =>
        command.Kind == ActionKind.Empower && hero.Class == CharacterClassEnum.Mage
            ? Math.Min(stats.Mana, state.Mana + 3)
            : state.Mana;

    internal static double HitBonus(CharacterClassEnum heroClass, DamageType type, Enemy target) => heroClass switch
    {
        CharacterClassEnum.Warrior when type == DamageType.PhysicalDamage => 1.35,
        CharacterClassEnum.Shadow when target.Effects.Active.Count > 0 => 1.4,
        CharacterClassEnum.Mage when type == DamageType.MagicalDamage => 1.2,
        _ => 1
    };

    // Called once per paid turn. Reactions spend mana but do not replace the last manual attack.
    internal static int Finish(CharacterClassEnum heroClass, Battle state, Command action,
        IReadOnlyList<BattleEvent> events, int spent)
    {
        bool changed = action.TargetsEnemy() && action.Skill != state.LastAttack;
        if (action.TargetsEnemy()) state.LastAttack = action.Skill;
        bool struck = events.Any(e => e.Kind == EventKind.EnemyStrike);
        if (state.BuffTurns > 0)
        {
            state.BuffTurns--;
            return heroClass switch
            {
                CharacterClassEnum.Warrior when struck => 2,
                CharacterClassEnum.Shadow when changed => 2,
                CharacterClassEnum.Mage => 1,
                _ => 0
            };
        }
        int gain = heroClass switch
        {
            CharacterClassEnum.Warrior => (action.Skill == SkillId.Basic ? 1 : 0) + (struck ? 1 : 0),
            CharacterClassEnum.Shadow => (changed ? 1 : 0) + (events.Any(e => e.Critical) ? 1 : 0),
            CharacterClassEnum.Mage => spent,
            _ => 0
        };
        state.Charge = Math.Min(For(heroClass).Limit, state.Charge + gain);
        return 0;
    }
}
