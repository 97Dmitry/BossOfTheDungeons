namespace BossOfTheDungeons.Units;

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

    public int BaseDamage(DamageType type) => Power + type switch
    {
        DamageType.PhysicalDamage => Math.Max(Strength, Dexterity) / 2,
        DamageType.MagicalDamage or DamageType.FireDamage => Intelligence / 2,
        DamageType.HolyDamage => (Strength + Intelligence) / 4,
        DamageType.ChaosDamage => (Intelligence + Dexterity) / 4,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static HeroStats Calculate(Character hero, IEnumerable<Item> equipment, Aura? selected = null)
    {
        var aura = selected ?? hero.ActiveSet.Aura;
        var items = equipment.ToArray();
        var uniques = UniqueId.None;
        foreach (var item in items)
            if (item.RequiredPath == Ascendancy.None || item.RequiredPath == hero.Path) uniques |= item.Unique;
        var active = Sigils.Active(items, aura);
        bool Has(Sigil rune) => (active & rune) != 0;
        var modifiers = items.SelectMany(i => i.Affixes.Append(i.Base)).ToLookup(m => m.Stat, m => m.Value);
        int Sum(ItemPropertyType stat) => modifiers[stat].Sum();
        int Bonus(Talent talent, int value) => hero.Has(talent) ? value : 0;
        bool Wears(Relic relic) => items.Any(i => i.Relic == relic);
        var profile = hero.Profile;
        int hp = profile.Life, armor = profile.Armor;
        int str = profile.Strength, dex = profile.Dexterity, intelligence = profile.Intelligence;
        int addedStrength = Sum(ItemPropertyType.Strength) + Bonus(Talent.Might, 6)
            + Bonus(Talent.IronFrame, 4) + Bonus(Talent.SeaLegs, 4);
        str += addedStrength;
        dex += Sum(ItemPropertyType.Dexterity) + Bonus(Talent.Agility, 6)
            + Bonus(Talent.Nimble, 4) + Bonus(Talent.Rigging, 5) + Bonus(Talent.Feather, 4) + Bonus(Talent.Archer, 5);
        intelligence += Sum(ItemPropertyType.Intelligence) + Bonus(Talent.Insight, 6)
            + Bonus(Talent.Scholar, 4) + Bonus(Talent.Nocturne, 5);
        hp += (hero.Level - 1) * 8 + addedStrength * 2 + Sum(ItemPropertyType.Life)
            + Bonus(Talent.Vigor, 20) + Bonus(Talent.Blood, 10) + Bonus(Talent.Resolve, 16);
        if (hero.Has(Talent.Bastion)) hp = hp * 125 / 100;
        if (hero.Has(Talent.Needle)) hp = hp * 85 / 100;
        if (Wears(Relic.Furnace)) hp = hp * 85 / 100;
        armor += Sum(ItemPropertyType.Armor) + Bonus(Talent.Plates, 25) + Bonus(Talent.Rivets, 20);
        if (hero.School == Discipline.ShieldVow) armor += 55;
        var magic = intelligence + Sum(ItemPropertyType.MagicResistance) + Bonus(Talent.Shelter, 18)
            - (Wears(Relic.Rod) ? 20 : 0) - hero.ResistancePenalty;
        var chaos = dex / 2 + Sum(ItemPropertyType.ChaosResistance) + Bonus(Talent.Shelter, 18)
            + Bonus(Talent.Venom, 22) - (Wears(Relic.Cinder) ? 15 : 0) - hero.ResistancePenalty;
        if (Has(Sigil.Bastion)) magic += 12;
        var defense = new Defense(hero.Has(Talent.Conduit) ? 0 : armor, Math.Min(75, magic), Math.Min(75, chaos));
        int barrier = hero.Class switch
        {
            CharacterClassEnum.Mage => 12 + hero.Level * 2,
            CharacterClassEnum.ShadowMage => 7 + hero.Level,
            _ => 0
        };
        barrier += hp * (Bonus(Talent.Conduit, 40) + (Wears(Relic.Furnace) ? 30 : 0)) / 100;
        bool shield = items.Any(i => i.Weapon == WeaponItemTypeEnum.Shield);
        if (hero.Has(Talent.Shieldcraft) && shield)
            barrier += defense.Armor * 60 / 100;
        if (Has(Sigil.Bastion)) barrier += defense.Armor / 2;
        if (Has(Sigil.Unarmed)) barrier += hp * 18 / 100;
        if (hero.Keepsake == Keepsake.Lens) barrier += hp * 30 / 100;
        if (hero.School == Discipline.AstralBody) barrier += hp * 22 / 100;
        if (hero.School == Discipline.Choir && aura != Aura.None) barrier += hp * 18 / 100;
        if (hero.Has(Talent.Halo)) barrier += hp * 12 / 100;
        int mana = 7 + intelligence / 4 + Sum(ItemPropertyType.Mana) + Bonus(Talent.Reservoir, 3)
            - (Wears(Relic.Bell) ? 2 : 0) + Bonus(Talent.Outbreak, -2)
            + Bonus(Talent.DeepWell, 2) + Bonus(Talent.Pockets, 2);
        if (Has(Sigil.Cistern)) mana += 3;
        if (hero.School == Discipline.Reserve) mana += 3;
        if (hero.Keepsake == Keepsake.Bellows) mana -= 2;
        mana = Math.Max(1, mana);
        bool cantor = hero.Path == Ascendancy.Cantor && aura != Aura.None;
        int reserved = Math.Min(mana - 1, Auras.Describe(aura).Reserve - (cantor ? 1 : 0));
        int power = 5 + hero.Level + Math.Max(str, Math.Max(dex, intelligence)) / 2 + Sum(ItemPropertyType.Power);
        if (Has(Sigil.Unarmed)) power += 10 + hero.Level;
        int hit = Sum(ItemPropertyType.HitDamage) + Bonus(Talent.Edge, 18) + Bonus(Talent.Blood, 8)
            + Bonus(Talent.Distill, -25) + Bonus(Talent.Bastion, -15) - (Wears(Relic.Salt) ? 20 : 0)
            + (hero.Path == Ascendancy.Raider ? 15 : 0);
        bool heavy = items.Any(i => i.Weapon == WeaponItemTypeEnum.TwoHanded);
        if (heavy) hit += Bonus(Talent.Heavy, 28);
        if (Has(Sigil.Anvil)) hit += 18;
        if (Has(Sigil.Cistern)) hit += 12;
        if (cantor) hit += 20;
        int cost = Bonus(Talent.Overload, 1);
        bool dual = items.Count(i => i.Weapon == WeaponItemTypeEnum.OneHanded) == 2;
        if (dual) cost += Bonus(Talent.TwinBlades, -1);
        int dot = Sum(ItemPropertyType.Affliction) + Bonus(Talent.Blight, 25) + Bonus(Talent.Venom, 15)
            + Bonus(Talent.Spores, 18);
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
        int multiplier = 160 + Bonus(Talent.Ambush, 60) + Bonus(Talent.Hawkeye, 35)
            + (dual && hero.Mastery == Discipline.Paired ? 45 : 0);
        return new HeroStats(hp, mana - reserved, barrier, defense, str, dex, intelligence, power, hit, dot,
            hero.Has(Talent.Meteor) ? 0 : Math.Min(85, crit), multiplier, cost, reserved, active, aura, uniques)
        {
            Added = new(Sum(ItemPropertyType.AddedPhysical), Sum(ItemPropertyType.AddedMagic),
                Sum(ItemPropertyType.AddedChaos), Sum(ItemPropertyType.AddedFire), Sum(ItemPropertyType.AddedHoly)),
            Increased = new(Sum(ItemPropertyType.PhysicalDamage), Sum(ItemPropertyType.MagicDamage),
                Sum(ItemPropertyType.ChaosDamage), Sum(ItemPropertyType.FireDamage),
                Sum(ItemPropertyType.HolyDamage) + (hero.Class == CharacterClassEnum.Paladin ? 15 : 0)),
            PoisonOnHit = Sum(ItemPropertyType.PoisonOnHit),
            GreatCutBonus = Bonus(Talent.GreatCut, heavy ? 65 : 25),
            ShieldLineBarrier = Bonus(Talent.ShieldLine, hp * 9 / 100 + (shield ? defense.Armor / 5 : 0)),
            Blast = DeathBlast.For(hero, Wears(Relic.Bell))
        };
    }
}
