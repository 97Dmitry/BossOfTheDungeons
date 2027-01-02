namespace BossOfTheDungeons.Domain.Heroes;

public readonly record struct Defense(int Armor, int Magic, int Chaos);

public sealed record HeroStats(
    int Life, int Mana, int Barrier, Defense Defense, int Strength, int Dexterity, int Intelligence,
    int Power, int HitBonus, int DotBonus, int CriticalChance, int CriticalMultiplier, int SkillCostModifier,
    int ReservedMana = 0, Sigil ActiveSigils = Sigil.None, Aura Aura = Aura.None, UniqueId Uniques = UniqueId.None)
{
    public bool Has(Sigil sigil) => (ActiveSigils & sigil) != 0;
    public bool Has(UniqueId id) => (Uniques & id) != 0;
    public int GreatCutBonus { get; private init; }
    public int ShieldLineBarrier { get; private init; }
    public DeathBlast Blast { get; private init; }
    public DamageParts Added { get; private init; }
    public DamageParts Increased { get; private init; }
    public int PoisonOnHit { get; private init; }
    public bool HasShield { get; private init; }
    public bool TwoHanded { get; private init; }
    public bool DualWield { get; private init; }
    private float BaseInitiative { get; init; }
    private bool BarrierStride { get; init; }
    public int SlowResistance { get; private init; }
    public float Initiative => InitiativeAt(Barrier);
    public float EffectiveSlow(float slowPercent) => slowPercent * (100 - SlowResistance) / 100;
    public float InitiativeAt(int barrier, float slowPercent = 0) =>
        Domain.Battles.Initiative.Calculate(BaseInitiative + (BarrierStride && barrier > 0 ? .5f : 0),
            EffectiveSlow(slowPercent));

    public int BaseDamage(DamageType type) => Power + type switch
    {
        DamageType.PhysicalDamage => Math.Max(Strength, Dexterity) / 2,
        DamageType.MagicalDamage or DamageType.FireDamage => Intelligence / 2,
        DamageType.HolyDamage => (Strength + Intelligence) / 4,
        DamageType.ChaosDamage => (Intelligence + Dexterity) / 4,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    // 0.8^n applied once to the complete attribute. The fourth seal reaches
    // the floor, including the round-up required for odd base values.
    internal static int AfterSeals(int value, int count) => count switch
    {
        0 => value,
        1 => Math.Max((value + 1) / 2, value * 4 / 5),
        2 => Math.Max((value + 1) / 2, value * 16 / 25),
        3 => Math.Max((value + 1) / 2, value * 64 / 125),
        _ => (value + 1) / 2
    };

    public static HeroStats Calculate(Character hero, IEnumerable<Item> equipment, Aura? selected = null) =>
        Calculate(hero, equipment, selected, hero.Resurrections);

    internal static HeroStats Calculate(Character hero, IEnumerable<Item> equipment, Aura? selected, int resurrections)
    {
        var aura = selected ?? hero.ActiveSet.Aura;
        var items = equipment.ToArray();
        var uniques = UniqueId.None;
        foreach (var item in items)
            if (item.RequiredPath == Ascendancy.None || item.RequiredPath == hero.Path) uniques |= item.Unique;
        var active = Sigils.Active(items, aura);
        bool Has(Sigil rune) => (active & rune) != 0;
        var bonuses = items.SelectMany(i => i.Affixes.Append(i.Base));
        if (!hero.Training.Modifiers.IsEmpty) bonuses = bonuses.Concat(hero.Training.Modifiers);
        var modifiers = bonuses.ToLookup(m => m.Stat, m => m.Value);
        int Sum(ItemPropertyType stat) => modifiers[stat].Sum();
        int Bonus(Talent talent, int value) => hero.Has(talent) ? value : 0;
        bool Wears(Relic relic) => items.Any(i => i.Relic == relic);
        bool shield = items.Any(i => i.Weapon == WeaponItemTypeEnum.Shield);
        bool heavy = items.Any(i => i.Weapon == WeaponItemTypeEnum.TwoHanded);
        bool dual = items.Count(i => i.Weapon == WeaponItemTypeEnum.OneHanded) == 2;
        var profile = hero.Profile;
        int hp = profile.Life, armor = profile.Armor;
        int str = profile.Strength, dex = profile.Dexterity, intelligence = profile.Intelligence;
        int addedStrength = Sum(ItemPropertyType.Strength) + Bonus(Talent.Might, 6)
            + Bonus(Talent.IronFrame, 4) + Bonus(Talent.Haft, 3);
        str += addedStrength;
        dex += Sum(ItemPropertyType.Dexterity) + Bonus(Talent.Agility, 6)
            + Bonus(Talent.Nimble, 4) + Bonus(Talent.Balance, 3) + Bonus(Talent.Archer, 5);
        intelligence += Sum(ItemPropertyType.Intelligence) + Bonus(Talent.Insight, 6)
            + Bonus(Talent.Scholar, 4);
        str = AfterSeals(str, resurrections);
        dex = AfterSeals(dex, resurrections);
        intelligence = AfterSeals(intelligence, resurrections);
        hp += (hero.Level - 1) * 8 + Math.Max(0, str - profile.Strength) * 2 + Sum(ItemPropertyType.Life)
            + Bonus(Talent.Vigor, 20) + Bonus(Talent.Blood, 10) + Bonus(Talent.Resolve, 16);
        if (hero.Has(Talent.Bastion)) hp = hp * 125 / 100;
        if (hero.Has(Talent.Needle)) hp = hp * 85 / 100;
        if (Wears(Relic.Furnace)) hp = hp * 85 / 100;
        armor += Sum(ItemPropertyType.Armor) + Bonus(Talent.Plates, 25) + Bonus(Talent.Rivets, 20);
        if (heavy) armor += Bonus(Talent.Counterweight, 20);
        if (dual) armor += Bonus(Talent.Parry, 30);
        if (hero.Has(Discipline.ShieldVow)) armor += 55;
        int shelter = Bonus(Talent.Shelter, 18) + (shield ? Bonus(Talent.Buckler, 14) : 0);
        var magic = intelligence + Sum(ItemPropertyType.MagicResistance) + shelter + Bonus(Talent.Insulation, 12)
            - (Wears(Relic.Rod) ? 20 : 0) - hero.ResistancePenalty;
        var chaos = dex / 2 + Sum(ItemPropertyType.ChaosResistance) + shelter
            + Bonus(Talent.Venom, 22) - (Wears(Relic.Cinder) ? 15 : 0) - hero.ResistancePenalty;
        if (Has(Sigil.Bastion)) magic += 12;
        var defense = new Defense(hero.Has(Talent.Conduit) ? 0 : Math.Max(0, armor), Math.Min(75, magic), Math.Min(75, chaos));
        int barrier = hero.Class switch
        {
            CharacterClassEnum.Mage => 12 + hero.Level * 2,
            CharacterClassEnum.ShadowMage => 7 + hero.Level,
            _ => 0
        };
        barrier += hp * (Bonus(Talent.Conduit, 40) + (Wears(Relic.Furnace) ? 30 : 0)) / 100;
        if (hero.Has(Talent.Shieldcraft) && shield)
            barrier += defense.Armor * 60 / 100;
        if (Has(Sigil.Bastion)) barrier += defense.Armor / 2;
        if (Has(Sigil.Unarmed)) barrier += hp * 18 / 100;
        if (hero.Keepsake == Keepsake.Lens) barrier += hp * 30 / 100;
        if (hero.Has(Discipline.AstralBody)) barrier += hp * 22 / 100;
        if (hero.Has(Discipline.Choir) && aura != Aura.None) barrier += hp * 18 / 100;
        if (hero.Has(Talent.Halo)) barrier += hp * 12 / 100;
        int mana = 7 + intelligence / 4 + Sum(ItemPropertyType.Mana) + Bonus(Talent.Reservoir, 3)
            - (Wears(Relic.Bell) ? 2 : 0) + Bonus(Talent.Outbreak, -2)
            + Bonus(Talent.DeepWell, 2) + Bonus(Talent.Pockets, 2) + Bonus(Talent.Reflex, 1);
        if (Has(Sigil.Cistern)) mana += 3;
        if (hero.Has(Discipline.Reserve)) mana += 3;
        if (hero.Keepsake == Keepsake.Bellows) mana -= 2;
        mana = Math.Max(1, mana);
        bool cantor = hero.Path == Ascendancy.Cantor && aura != Aura.None;
        int reserved = Math.Min(mana - 1, Auras.Describe(aura).Reserve - (cantor ? 1 : 0));
        int power = 5 + hero.Level + Math.Max(str, Math.Max(dex, intelligence)) / 2 + Sum(ItemPropertyType.Power);
        if (Has(Sigil.Unarmed)) power += 10 + hero.Level;
        if (heavy) power += Bonus(Talent.Haft, 2);
        int hit = Sum(ItemPropertyType.HitDamage) + Bonus(Talent.Edge, 18) + Bonus(Talent.Blood, 8)
            + Bonus(Talent.Pockets, 5) + Bonus(Talent.Envenom, -12)
            + Bonus(Talent.Distill, -25) + Bonus(Talent.Bastion, -15) - (Wears(Relic.Salt) ? 20 : 0)
            + (hero.Path == Ascendancy.Raider ? 15 : 0);
        if (heavy) hit += Bonus(Talent.Heavy, 28) + Bonus(Talent.Counterweight, 15);
        if (dual) hit += Bonus(Talent.PairedFangs, 16);
        if (Has(Sigil.Anvil)) hit += 18;
        if (Has(Sigil.Cistern)) hit += 12;
        if (cantor) hit += 20;
        int cost = Bonus(Talent.Overload, 1);
        if (dual) cost += Bonus(Talent.TwinBlades, -1);
        int dot = Sum(ItemPropertyType.Affliction) + Bonus(Talent.Blight, 25) + Bonus(Talent.Venom, 15)
            + Bonus(Talent.Spores, 12) + Bonus(Talent.PotentWounds, 10) + (dual ? Bonus(Talent.PairedFangs, 16) : 0);
        if (aura == Aura.Miasma) dot += 30;
        if (Has(Sigil.Marrow)) dot += 40;
        if (hero.Keepsake == Keepsake.Seed)
        {
            dot += 55;
            hit -= 20;
        }
        int crit = 5 + dex + Sum(ItemPropertyType.CriticalChance) + Bonus(Talent.Precision, 12)
            + Bonus(Talent.DeadAngle, 8);
        if (Has(Sigil.Twins)) crit += 15;
        if (dual) crit += Bonus(Talent.Balance, 6);
        int multiplier = 160 + Bonus(Talent.Ambush, 60) + Bonus(Talent.Hawkeye, 35)
            + (dual ? Bonus(Talent.TwinFocus, 65) : 0)
            + (dual && hero.Has(Discipline.Paired) ? 45 : 0);
        return new HeroStats(hp, mana - reserved, barrier, defense, str, dex, intelligence, power, hit, dot,
            hero.Has(Talent.Meteor) ? 0 : Math.Min(85, crit), multiplier, cost, reserved, active, aura, uniques)
        {
            BaseInitiative = profile.Initiative + (Sum(ItemPropertyType.Initiative) + Bonus(Talent.Fleet, 30) +
                (shield ? 0 : Bonus(Talent.LightStep, 50)) + Bonus(Talent.Haste, 100)) / 100f,
            BarrierStride = hero.Has(Talent.BarrierStride),
            SlowResistance = Bonus(Talent.SteadyStride, 25),
            HasShield = shield,
            TwoHanded = heavy,
            DualWield = dual,
            Added = new(Sum(ItemPropertyType.AddedPhysical) + Bonus(Talent.SawEdge, 2) + Bonus(Talent.Alloy, 1),
                Sum(ItemPropertyType.AddedMagic) + Bonus(Talent.Scholar, 2) + Bonus(Talent.Alloy, 1) + Bonus(Talent.WeaponSparks, 1),
                Sum(ItemPropertyType.AddedChaos) + Bonus(Talent.Nocturne, 2),
                Sum(ItemPropertyType.AddedFire) + Bonus(Talent.HotCore, 2) + Bonus(Talent.WeaponSparks, 1) +
                    (aura != Aura.None && hero.Has(Discipline.FireHymn) ? 4 : 0),
                Sum(ItemPropertyType.AddedHoly) + Bonus(Talent.Blessing, 2)),
            Increased = new(Sum(ItemPropertyType.PhysicalDamage) + Bonus(Talent.Temper, 16),
                Sum(ItemPropertyType.MagicDamage) + Bonus(Talent.Arc, 22),
                Sum(ItemPropertyType.ChaosDamage) + Bonus(Talent.DarkInk, 18),
                Sum(ItemPropertyType.FireDamage) + Bonus(Talent.Spark, 20),
                Sum(ItemPropertyType.HolyDamage) + Bonus(Talent.Decree, 22) + (hero.Class == CharacterClassEnum.Paladin ? 15 : 0)),
            PoisonOnHit = Sum(ItemPropertyType.PoisonOnHit),
            GreatCutBonus = Bonus(Talent.GreatCut, heavy ? 65 : 25),
            ShieldLineBarrier = Bonus(Talent.ShieldLine, hp * 9 / 100 + (shield ? defense.Armor / 5 : 0)),
            Blast = DeathBlast.For(hero, Wears(Relic.Bell))
        };
    }
}
