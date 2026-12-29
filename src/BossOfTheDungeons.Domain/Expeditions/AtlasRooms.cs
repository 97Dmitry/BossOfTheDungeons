namespace BossOfTheDungeons.Domain.Expeditions;

internal static class AtlasRooms
{
    internal static Dungeon Generate(RunRandom random, int encounter, Decision.Venture order, int rank,
        int stage, int alarm, IReadOnlySet<SkillId> known, int seals = 0, bool tactical = false,
        ImmutableArray<District> trialOrder = default, RunRandom? loot = null)
    {
        var district = order.District;
        var dice = random.For(StreamId.AtlasRoom, (int)district, encounter);
        // The second encounter on a direct route is a ruler room, including loot and hazards.
        var route = order.Route.GetValueOrDefault();
        bool trial = !trialOrder.IsDefault;
        bool ruler = trial || district == District.Heart || stage == route.Battles;
        var prize = Loot(loot ?? random, encounter, order, ruler, rank, tactical);
        var visit = new Crossing(district, rank, stage, order.Peril, alarm, prize)
        {
            Route = route,
            Trial = trial,
            TrialOrder = trial ? trialOrder : []
        };
        var kinds = Residents(district, ruler ? Atlas.Stages : stage, dice);
        Hazard[] hazards = Enum.GetValues<Hazard>();
        dice.Shuffle(hazards);
        int count = !ruler && stage == 2 || district == District.Heart ? 1 : 0;
        hazards = hazards[..(count + (order.Peril ? 1 : 0))];
        var enemies = new List<Enemy>();
        for (int i = 0; i < kinds.Length; i++)
        {
            var trait = !ruler && i == 0 && stage == 2 ? (Trait)dice.Next(1, 5) : Trait.None;
            enemies.Add(Spawn(kinds[i], trait, i, visit, hazards, seals, tactical));
        }
        Hunt.Protect(enemies, random.For(StreamId.AtlasAura, (int)district, encounter));
        var room = new Dungeon(Dungeon.FinalDepth + encounter, ruler ? Route.Boss : Route.Treasury,
            Array.AsReadOnly(hazards), enemies.AsReadOnly())
        { Visit = visit };
        if (trial && district != District.Heart)
            prize = prize with { Gold = 60, Shards = 4, HealPercent = Atlas.Recovery };
        else
            prize = prize.WithEnemyDrops(loot ?? random, room, known);
        return room with { Visit = visit with { Prize = prize } };
    }

    private static EnemyKind[] Residents(District district, int stage, Dice dice)
    {
        if (district == District.Heart || stage == Atlas.Stages) return [Atlas.Ruler(district)];
        var (captain, left, right) = district switch
        {
            District.Foundry => (EnemyKind.Cinderling, EnemyKind.Revenant, EnemyKind.Chimera),
            District.Gardens => (EnemyKind.Briar, EnemyKind.Leech, EnemyKind.Viper),
            District.Observatory => (EnemyKind.Wisp, EnemyKind.Oracle, EnemyKind.Guard),
            _ => throw new ArgumentOutOfRangeException(nameof(district))
        };
        if (dice.Next(2) != 0) (left, right) = (right, left);
        return stage == 1 ? [captain, left] : [captain, left, right];
    }

    private static Enemy Spawn(EnemyKind kind, Trait trait, int position, Crossing visit, Hazard[] hazards, int seals, bool tactical)
    {
        var type = Bestiary.Get(kind);
        var (life, power) = visit.District == District.Heart ? (11500.0, 256.0)
            : visit.Ruler ? (8200.0, 232.0)
            : visit.Stage == 1 ? (2100.0, 139.0) : (1700.0, 112.0);
        life *= type.LifePercent / 100.0 * (1 + Atlas.EnemyLifeBonus(visit.Rank, seals) / 100.0);
        power *= (1 + Atlas.EnemyPowerBonus(visit.Rank, seals, tactical) / 100.0) * (1 + .01 * Atlas.AlarmPower * visit.Alarm);
        if (tactical)
        {
            life *= visit.Ruler ? .67 : .80;
            power *= .76;
        }
        if (visit.Route.Direct && visit.Ruler && visit.Peril) power *= 1 + AtlasRoute.DirectBreachPower / 100.0;
        if (visit.Trial)
        {
            power *= 1 + Atlas.TrialPowerBonus / 100.0;
            life *= 1 + Atlas.TrialLifeBonus / 100.0;
        }
        if (hazards.Contains(Hazard.Fury)) power *= 1.25;
        if (hazards.Contains(Hazard.Vitality)) life *= 1.3;
        if (trait != Trait.None) life *= 1.25;
        if (trait == Trait.Savage) power *= 1.2;
        int resist = trait == Trait.Insulated ? 20 : 0;
        if (visit.Route.Siege) life *= 1.2;
        int hp = DamageCalculation.Round(life);
        return new Enemy
        {
            Kind = kind,
            Trait = trait,
            Health = hp,
            MaxHealth = hp,
            Strength = DamageCalculation.Round(power),
            Defense = new Defense(type.Defense.Armor + Dungeon.FinalDepth + (trait == Trait.Plated ? 40 : 0),
                type.Defense.Magic + resist, type.Defense.Chaos + resist),
            Step = position % type.Pattern.Length
        };
    }

    private static Rewards Loot(RunRandom random, int encounter, Decision.Venture order, bool final, int rank,
        bool tactical)
    {
        var district = order.District;
        // Changing the stake only appends a modifier. Never roll a different base or book page.
        var dice = random.For(StreamId.AtlasLoot, (int)district, encounter);
        ItemTypeEnum[] choices = district switch
        {
            District.Foundry => [ItemTypeEnum.Weapon],
            District.Gardens => [ItemTypeEnum.Amulet, ItemTypeEnum.Ring, ItemTypeEnum.Belt],
            District.Observatory => [ItemTypeEnum.Helmet, ItemTypeEnum.Gloves, ItemTypeEnum.Armor, ItemTypeEnum.Boots],
            _ => Enum.GetValues<ItemTypeEnum>()
        };
        var type = choices[dice.Next(choices.Length)];
        WeaponItemTypeEnum? weapon = type == ItemTypeEnum.Weapon ? (WeaponItemTypeEnum)dice.Next(3) : null;
        Modifier[] premium = [new(ItemPropertyType.Life, 36, 1), new(ItemPropertyType.HitDamage, 21, 1),
            new(ItemPropertyType.Affliction, 36, 1), new(ItemPropertyType.Power, 5, 1)];
        var item = new Item(type, weapon, ItemGenerator.LevelCap, ItemRate.Rare, [premium[dice.Next(premium.Length)]]);
        for (int i = 0; i < (order.Peril ? 3 : 2); i++) item = ItemGenerator.Upgrade(dice, item, tactical: tactical);
        return new Rewards((final ? 100 : 50) + rank * 10 + (order.Peril ? 60 : 0), 0,
            (final ? 5 : 2) + (order.Peril ? 4 : 0), final ? 100 : Atlas.Recovery, [item]);
    }
}
