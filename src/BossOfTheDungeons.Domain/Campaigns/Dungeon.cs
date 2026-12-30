namespace BossOfTheDungeons.Domain.Campaigns;

public enum Route { Shelter, Treasury, Altar, Boss, Secret }
public enum Hazard { Fury, Vitality, Drought, Miasma, Silence, Shackles }

public sealed record Dungeon(int Depth, Route Route, IReadOnlyList<Hazard> Hazards, IReadOnlyList<Enemy> Enemies)
{
    public const int CampaignDepth = 16;
    public const int FinalDepth = 24;
    public const int BossInterval = 4;
    public const int SealPenalty = 7;
    public const int SecretDepth = 6;
    public bool LeavesSeal => Route == Route.Boss && Depth < CampaignDepth;
    public Crossing? Visit { get; init; }
    public string Location => Visit?.Name ?? (Route == Route.Secret ? Describe(Route, Depth).Name : Region(Depth));
    public Hunt? Hunt { get; init; }
    public bool TwinGate => Route == Route.Boss && Depth > CampaignDepth && Visit == null;
    private static readonly string[] Regions =
        ["Ржавые врата", "Паучьи мосты", "Пепельные шахты", "Собор безымянных", "Эхо: склеп имён", "Эхо: сердце звона"];
    private static readonly EnemyKind[] Bosses = [EnemyKind.Keeper, EnemyKind.Widow, EnemyKind.Kiln, EnemyKind.Ringer];

    public static string Region(int depth) => Regions[RegionIndex(depth)];
    private static int RegionIndex(int depth) => (depth - 1) / BossInterval;

    public static Node Describe(Route route, int depth) => route switch
    {
        Route.Shelter => new("Тихий ход", "Один предмет"),
        Route.Treasury => new("Сокровищница", "Два предмета"),
        Route.Altar => new("Алтарь охоты", "Редкая вещь или реликвия"),
        Route.Secret => new("Затопленный склеп", "Тайный проход под мостом. Сборщик долгов охраняет реликвию. Победа откроет седьмой этаж без печати."),
        Route.Boss when depth > CampaignDepth => new("Парные врата", "Два хранителя. Если после своего действия у хранителя осталось не больше половины жизни, его атаки усиливаются на 25%. Выживший наследует эффект павшего для всех ударов. За победу вы получите реликвию и редкий предмет, полностью восстановите жизнь и заряды фляги."),
        Route.Boss => new("Врата хранителя", "Если после своего действия у хранителя осталось не больше половины жизни, начинается вторая фаза. Его атаки усиливаются на 25%. За победу вы получите реликвию и редкий предмет, полностью восстановите жизнь и заряды фляги."),
        _ => throw new ArgumentOutOfRangeException(nameof(route))
    };

    public static Node Describe(Hazard hazard) => hazard switch
    {
        Hazard.Fury => new("Ярость", "+25% силы атак врагов."),
        Hazard.Vitality => new("Живучесть", "+30% здоровья врагов."),
        Hazard.Drought => new("Засуха", "Нельзя использовать флягу."),
        Hazard.Miasma => new("Миазмы", "В начале боя вы отравлены на 3 такта."),
        Hazard.Silence => new("Тишина", "Вы начинаете бой с половиной доступной маны."),
        Hazard.Shackles => new("Оковы", "В начале боя на вас накладывается шок на 3 такта."),
        _ => throw new ArgumentOutOfRangeException(nameof(hazard))
    };

    public static Route[] Routes(int depth, bool secretUnlocked = false) => depth switch
    {
        SecretDepth when secretUnlocked => [Route.Shelter, Route.Treasury, Route.Altar, Route.Secret],
        _ when depth % BossInterval == 0 => [Route.Boss],
        _ => [Route.Shelter, Route.Treasury, Route.Altar]
    };

    public static string Gate(int seed, int depth)
    {
        if (depth is < 1 or > FinalDepth) throw new ArgumentOutOfRangeException(nameof(depth));
        int gate = (RegionIndex(depth) + 1) * BossInterval;
        return string.Join(" и ", Guardians(new RunRandom(seed), gate).Select(kind => Bestiary.Get(kind).Name));
    }

    private static EnemyKind[] Guardians(RunRandom streams, int depth)
    {
        if (depth <= CampaignDepth) return [Bosses[RegionIndex(depth)]];
        // Rebuild the same permutation at both gates. The Ringer always returns at the last gate.
        var order = Bosses[..^1];
        streams.For(StreamId.Twins).Shuffle(order);
        return depth == FinalDepth ? [order[2], EnemyKind.Ringer] : order[..2];
    }

    internal static Dungeon Generate(RunRandom streams, int depth, Route route)
    {
        if (depth is < 1 or > FinalDepth) throw new ArgumentOutOfRangeException(nameof(depth));
        if (!Routes(depth, secretUnlocked: true).Contains(route)) throw new ArgumentException("Проход закрыт.", nameof(route));
        if (route == Route.Secret)
        {
            var keeper = new Enemy
            {
                Kind = EnemyKind.Tollkeeper,
                Health = 720,
                MaxHealth = 720,
                Strength = 34,
                Defense = Bestiary.Get(EnemyKind.Tollkeeper).Defense
            };
            return new(depth, route, [], [keeper]);
        }
        var random = streams.For(StreamId.Passage, depth, (int)route);
        int seals = route switch { Route.Altar => 2, Route.Treasury => 1, _ => 0 };
        if (depth > CampaignDepth) seals++;
        var hazards = Enum.GetValues<Hazard>();
        random.Shuffle(hazards);
        hazards = hazards[..seals];
        bool boss = route == Route.Boss;
        var guardians = boss ? Guardians(streams, depth) : [];
        int count = boss ? guardians.Length : depth == 1 ? 1 : random.Next(2, depth > 3 ? 4 : 3);
        var enemies = new List<Enemy>(count);
        var hunt = route == Route.Altar ? Hunt.At(streams, depth) : null;
        var roster = Enum.GetValues<EnemyKind>().Where(k => !Bestiary.Get(k).Boss)
            .Take(Math.Min(8, 3 + depth)).ToArray();
        random.Shuffle(roster);
        for (int i = 0; i < count; i++)
        {
            var kind = boss ? guardians[i] : roster[i];
            Trait trait = !boss && (route == Route.Altar && i == 0 || depth > 5 && random.Next(5) == 0)
                ? (Trait)random.Next(1, Enum.GetValues<Trait>().Length) : Trait.None;
            // Keep the original roll so all other positions retain their traits.
            if (i == 0 && hunt != null) (kind, trait) = (hunt.Kind, Trait.None);
            var type = Bestiary.Get(kind);
            double life = (22 + depth * 21 + depth * depth * 1.7) * type.LifePercent / 100;
            double strength = 5 + depth * 4 + depth * depth * .048;
            // The campaign curve ends at the coronation. Twin guardians each
            // take a share of the solo boss budget, in addition to the extra seal.
            int act = Math.Min(depth, CampaignDepth) / BossInterval;
            life *= boss ? 2.8 + .25 * act : count switch { 1 => 1.3, 2 => .88, _ => .67 };
            strength *= boss ? 1.15 + .15 * act : count switch { 1 => 1, 2 => .8, _ => .67 };
            if (depth > CampaignDepth)
            {
                life *= boss ? .75 : 1.16;
                strength *= boss ? .69 : 1.12;
            }
            // Faster enemies can act before the first input, including in groups.
            if (depth > 1)
            {
                strength *= depth <= CampaignDepth ? .67 : depth == FinalDepth ? .65 : .62;
                if (boss && depth > CampaignDepth) life *= depth == FinalDepth ? .96 : .86;
            }
            if (hazards.Contains(Hazard.Fury)) strength *= 1.25;
            if (hazards.Contains(Hazard.Vitality)) life *= 1.3;
            if (trait != Trait.None) life *= 1.25;
            if (trait == Trait.Savage) strength *= 1.2;
            var resist = trait == Trait.Insulated ? 20 : 0;
            var defense = new Defense(type.Defense.Armor + depth + (trait == Trait.Plated ? 40 : 0),
                type.Defense.Magic + resist, type.Defense.Chaos + resist);
            int hp = DamageCalculation.Round(life);
            enemies.Add(new Enemy
            {
                Kind = kind,
                Trait = trait,
                Catalyst = i == 0 && hunt != null ? hunt.Catalyst : Catalyst.None,
                Health = hp,
                MaxHealth = hp,
                Defense = defense,
                Strength = DamageCalculation.Round(strength)
            });
        }
        if (hunt == null && depth >= 5 && route != Route.Shelter)
            Hunt.Protect(enemies, streams.For(StreamId.Aura, depth, (int)route));
        return new Dungeon(depth, route, Array.AsReadOnly(hazards), enemies.AsReadOnly())
        { Hunt = hunt };
    }
}
