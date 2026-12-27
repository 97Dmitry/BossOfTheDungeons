namespace BossOfTheDungeons.Units;

public sealed class Character
{
    public const int LevelCap = 20;
    public const int MaxFlasks = 3;
    public string Name { get; }
    public CharacterClassEnum Class { get; }
    private readonly HashSet<Talent> _learned = [];
    private readonly List<SkillId> _skills = [];
    private readonly Dictionary<Support, SkillId> _links = [];
    public Inventory Inventory { get; } = new();
    public IReadOnlySet<Talent> Learned { get; }
    public IReadOnlyList<SkillId> Skills { get; }
    public IReadOnlyDictionary<Support, SkillId> Links { get; }
    public int Gold { get; internal set; } = 32;
    public int Shards { get; internal set; } = 3;
    public int Flasks { get; internal set; } = MaxFlasks;
    public int KillsToCharge { get; internal set; } = 3;
    public Infusion Infusion { get; private set; }
    public Ascendancy Path { get; private set; }
    public int Level { get; private set; } = 1;
    public int Experience { get; private set; }
    public int ResistancePenalty { get; internal set; }

    // Keep an exact fraction across loadout changes; equipping gear never heals by rounding.
    public decimal LifeFraction { get; private set; } = 1;
    public int Health => LifeAt(Stats().Life);
    public bool Alive => LifeFraction > 0;
    public int NextLevel => 40 + 8 * Level;
    public int Points => Level - Learned.Count;
    public int RefundCost => Level * 3 + 5;
    public int SkillSlots => Level >= 5 ? 3 : 2;
    public int LinkSlots => Level >= 4 ? 2 : 1;
    public int FocusGain => Path == Ascendancy.Raider ? 5 : 3;
    public int GuardFocusGain => Has(Talent.Riposte) ? 0 : FocusGain;
    public int FlaskPercent => HealingWith(Infusion);

    public int HealingWith(Infusion infusion) => Has(Talent.Pact) ? 0 :
        40 + (Has(Talent.Alchemy) ? 15 : 0) - (Wears(Relic.Ink) ? 15 : 0) -
        (infusion == Infusion.None ? 0 : Infusions.HealingPenalty);

    public const int NameLimit = 18;
    public static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= NameLimit &&
        name.All(IsNameCharacter);
    public static bool IsNameCharacter(char c) =>
        c is ' ' or '-' or '_' or '\'' || c <= '\u052F' && char.IsLetterOrDigit(c);

    private Character(string name, CharacterClassEnum heroClass)
    {
        Name = name;
        Class = heroClass;
        Learned = new ReadOnlySet<Talent>(_learned);
        Skills = _skills.AsReadOnly();
        Links = new ReadOnlyDictionary<Support, SkillId>(_links);
        _skills.AddRange(heroClass switch
        {
            CharacterClassEnum.Warrior => [SkillId.SteelStrike, SkillId.Sunder],
            CharacterClassEnum.Shadow => [SkillId.DoubleStrike, SkillId.Harvest],
            CharacterClassEnum.Mage => [SkillId.FireBall, SkillId.Storm],
            _ => throw new ArgumentOutOfRangeException(nameof(heroClass))
        });
    }

    public static Character Create(string name, CharacterClassEnum heroClass)
    {
        if (!ValidName(name)) throw new ArgumentException("Недопустимое имя.", nameof(name));
        return new Character(name.Trim(), heroClass);
    }

    public bool Has(Talent talent) => Learned.Contains(talent);
    public bool Wears(Relic relic) => Inventory.Equipped.Values.Any(i => i.Relic == relic);
    public HeroStats Stats() => HeroStats.Calculate(this, Inventory.Equipped.Values);
    public int LifeAt(int maximum) => Alive ? Math.Max(1, (int)Math.Round(maximum * LifeFraction)) : 0;

    internal int ChangeHealth(int amount, int maximum)
    {
        if (!Alive || amount == 0) return 0;
        var before = LifeAt(maximum);
        var after = Math.Clamp(before + amount, 0, maximum);
        LifeFraction = (decimal)after / maximum;
        return after - before;
    }

    internal void EndFight(int life, int flasks, int killsToCharge)
    {
        LifeFraction = (decimal)life / Stats().Life;
        Flasks = flasks;
        KillsToCharge = killsToCharge;
    }

    internal void GainExperience(int amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        Experience += amount;
        while (Level < LevelCap && Experience >= NextLevel)
        {
            Experience -= NextLevel;
            Level++;
        }
        if (Level == LevelCap) Experience = 0;
    }

    internal bool Learn(Talent talent) =>
        Points > 0 && Talents.CanReach(talent, Learned) && _learned.Add(talent);

    internal bool Refund()
    {
        if (Learned.Count == 0 || Gold < RefundCost) return false;
        Gold -= RefundCost;
        _learned.Clear();
        return true;
    }

    internal bool Specialize(Ascendancy path, int cleared)
    {
        if (cleared < Dungeons.Dungeon.BossInterval || Path != Ascendancy.None ||
            !Talents.Paths(Class).Contains(path)) return false;
        Path = path;
        return true;
    }

    internal bool Infuse(Infusion infusion, int cleared)
    {
        if (infusion == Infusion || !Enum.IsDefined(infusion) || cleared < Infusions.Unlock(infusion)) return false;
        Infusion = infusion;
        return true;
    }

    internal bool SetSkill(int index, SkillId skill)
    {
        if (index < 0 || index >= SkillSlots || index > Skills.Count || Skills.Contains(skill) ||
            !Skill.Available(Level).Contains(skill)) return false;
        if (index == Skills.Count) _skills.Add(skill);
        else
        {
            foreach (var support in Supports(Skills[index])) _links.Remove(support);
            _skills[index] = skill;
        }
        return true;
    }

    public Support[] Supports(SkillId skill) =>
        Links.Where(pair => pair.Value == skill).Select(pair => pair.Key).ToArray();

    internal bool Link(Support support, SkillId skill)
    {
        var current = Supports(skill);
        if (!Skills.Contains(skill) || current.Length >= LinkSlots ||
            !Skill.Compatible(support, skill, current, Level)) return false;
        Unlink(support);
        _links[support] = skill;
        return true;
    }

    internal bool Unlink(Support support)
    {
        if (!_links.Remove(support, out var skill)) return false;
        // Rot may depend on a burn supplied by Kindling.
        if (support == Support.Kindling && Supports(skill).Contains(Support.Rot) &&
            !Skill.Compatible(Support.Rot, skill, [], Level)) _links.Remove(Support.Rot);
        return true;
    }
}
