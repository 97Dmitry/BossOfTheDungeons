namespace BossOfTheDungeons.Domain.Battles;

public sealed record Rhythm(string Resource, int Limit, string Name, string Builds, string Effect)
{
    private static readonly Rhythm Warrior = new("Ярость", 3, "Натиск",
        "+1 за «Удар» или защиту. За первое попадание врага по вам или по барьеру за ход ещё +1.",
        "Физические удары ×1,35. Удары лечат на 10% урона. Если враг попал, +2 маны в конце хода.");
    private static readonly Rhythm Shadow = new("Темп", 3, "Мираж",
        "+1 за первую атаку или смену приёма. +1 за критический удар, один раз за ход.",
        "Удары по врагу с любым состоянием ×1,4. Смена приёма возвращает 2 маны в конце хода.");
    private static readonly Rhythm Mage = new("Заряд", 6, "Прилив",
        "+1 за единицу маны, потраченную на приём или реакцию. Доплата за срыв не считается.",
        "+3 маны до оплаты первой усиленной атаки. Магический и огненный урон ударов ×1,2. В конце каждого хода +1 мана.");
    private static readonly Rhythm ShadowMage = new("Сумрак", 4, "Затмение",
        "+1 за каждого врага, пострадавшего от ран или их сбора. Не больше +2 за ход.",
        "Удары хаосом ×1,3. Барьер растёт на 25% урона, который ваши раны наносят врагам.");
    private static readonly Rhythm Rogue = new("Напор", 4, "Налёт",
        "+1 за излом или кровотечение, +1 за убийство. Каждый бонус срабатывает раз за ход.",
        "Удары пробивают блок. По цели с изломом или кровотечением урон ударов ×1,4. За убийство +2 маны в конце хода.");
    private static readonly Rhythm Thief = new("Хитрость", 4, "Подмена",
        "+1 за атаку, ещё +1, если после оплаты осталось не больше половины маны.",
        "+2 маны до оплаты первой усиленной атаки. Первый удар за ход всегда критический, если шанс крита выше нуля.");
    private static readonly Rhythm Paladin = new("Вера", 4, "Обет",
        "+2 за защиту. +1 за удар по цели под шоком, один раз за ход.",
        "В начале хода +12% максимума жизни к барьеру. Пока есть барьер, урон ударов ×1,3.");
    private static readonly Rhythm Ranger = new("Прицел", 3, "Засада",
        "+1 за каждую атаку по той же цели. При смене цели шкала начинается с 1. Защита сохраняет прицел.",
        "Удары по основной цели ×1,5. Если снова атакуете ту же цель, в конце хода получите 2 маны.");

    public static Rhythm For(CharacterClassEnum heroClass) => heroClass switch
    {
        CharacterClassEnum.Warrior => Warrior,
        CharacterClassEnum.Shadow => Shadow,
        CharacterClassEnum.Mage => Mage,
        CharacterClassEnum.ShadowMage => ShadowMage,
        CharacterClassEnum.Rogue => Rogue,
        CharacterClassEnum.Thief => Thief,
        CharacterClassEnum.Paladin => Paladin,
        CharacterClassEnum.Ranger => Ranger,
        _ => throw new ArgumentOutOfRangeException(nameof(heroClass))
    };

    public static int OpeningMana(Character hero, HeroStats stats, Battle state, Command command) =>
        command.Kind == ActionKind.Empower
            ? Math.Min(stats.Mana, state.Mana + (hero.Class switch
            {
                CharacterClassEnum.Mage => 3,
                CharacterClassEnum.Thief => 2,
                _ => 0
            }))
            : state.Mana;

    internal static double HitBonus(CharacterClassEnum heroClass, DamageType type, Enemy target) => heroClass switch
    {
        CharacterClassEnum.Warrior when type == DamageType.PhysicalDamage => 1.35,
        CharacterClassEnum.Shadow when target.Effects.Active.Count > 0 => 1.4,
        CharacterClassEnum.Mage when type is DamageType.MagicalDamage or DamageType.FireDamage => 1.2,
        CharacterClassEnum.ShadowMage when type == DamageType.ChaosDamage => 1.3,
        CharacterClassEnum.Rogue when target.Effects.Has(Status.Fracture) || target.Effects.Has(Status.Bleed) => 1.4,
        _ => 1
    };

    // Called once per paid turn. Reactions spend mana but do not replace the last manual attack.
    internal static int Finish(Character hero, Battle state, Command action,
        IReadOnlyList<BattleEvent> events, int spent, bool lowMana, bool hitShocked, bool pathCharge)
    {
        var heroClass = hero.Class;
        bool attack = action.TargetsEnemy() && !Skill.IsPartyOnly(action.Skill);
        bool changed = attack && action.Skill != state.LastAttack;
        bool alternated = changed && state.LastAttack != null;
        bool repeat = attack && action.Target == state.LastTarget;
        if (attack)
        {
            state.LastAttack = action.Skill;
            state.LastTarget = action.Target;
        }
        bool struck = events.Any(e => e.Kind == EventKind.EnemyStrike);
        if (state.BuffTurns > 0)
        {
            state.BuffTurns--;
            return heroClass switch
            {
                CharacterClassEnum.Warrior when struck => 2,
                CharacterClassEnum.Shadow when changed => 2,
                CharacterClassEnum.Mage => 1,
                CharacterClassEnum.Rogue when events.Any(e => e.Kind == EventKind.Death) => 2,
                CharacterClassEnum.Ranger when repeat => 2,
                _ => 0
            };
        }
        if (heroClass == CharacterClassEnum.Ranger && attack && !repeat) state.Charge = 0;
        int gain = heroClass switch
        {
            CharacterClassEnum.Warrior => (action.Skill == SkillId.Basic &&
                action.Kind is not (ActionKind.Revive or ActionKind.Brace) ? 1 : 0) + (struck ? 1 : 0),
            CharacterClassEnum.Shadow => (changed ? 1 : 0) + (events.Any(e => e.Critical) ? 1 : 0),
            CharacterClassEnum.Mage => spent,
            CharacterClassEnum.ShadowMage => Math.Min(2, events
                .Where(e => e.Kind is EventKind.Ailment or EventKind.Harvest or EventKind.Discharge).Select(e => e.Subject).Distinct().Count()),
            CharacterClassEnum.Rogue => (events.Any(e => e.Kind == EventKind.Afflicted &&
                e.Status is Status.Fracture or Status.Bleed) ? 1 : 0) + (events.Any(e => e.Kind == EventKind.Death) ? 1 : 0),
            CharacterClassEnum.Thief when attack => lowMana ? 2 : 1,
            CharacterClassEnum.Paladin => (state.Guarded ? 2 : 0) + (hitShocked ? 1 : 0),
            CharacterClassEnum.Ranger when attack => 1,
            _ => 0
        };
        if (hero.Has(Discipline.Harmonize) && hero.ActiveSet.Aura != Aura.None && state.Guarded) gain++;
        if (hero.Has(Discipline.Swift) && attack && !repeat) gain++;
        if (hero.Has(Discipline.Rebound) && events.Any(e => e.Kind == EventKind.Reaction)) gain++;
        if (pathCharge || hitShocked && hero.Has(Discipline.Afterglow)) gain++;
        if (alternated && hero.Has(Talent.Counterbeat)) gain++;
        if (spent > 0 && hero.Has(Talent.Ionize)) gain++;
        if (hero.Has(Talent.Scoundrel) && events.Any(e => e.Critical)) gain++;
        if (repeat && hero.Has(Talent.SteadyAim)) gain++;
        if (state.Guarded && hero.Has(Talent.Meditation)) gain++;
        state.Charge = Math.Min(For(heroClass).Limit, state.Charge + gain);
        return 0;
    }
}
