namespace BossOfTheDungeons.Domain.Heroes;

public sealed partial class Character
{
    public const int LevelCap = 20;
    public const int MaxFlasks = 3;
    public bool InParty { get; internal set; }
    public RunRules Rules { get; }
    public string Name { get; }
    public CharacterClassEnum Class { get; }
    public Archetype Profile { get; private set; }
    private HashSet<Talent> _learned = [];
    internal SchoolTraining Training { get; private set; } = SchoolTraining.Empty;
    internal ImmutableArray<PathRule> PathRules { get; private set; } = [];
    private HashSet<Discipline> _disciplines = [];
    private readonly HashSet<SkillId> _trophies = [];
    private readonly HashSet<SkillId> _purchased = [];
    public IReadOnlySet<SkillId> Trophies { get; }
    public bool Knows(SkillId skill) => Profile.StartsWith(skill) || _purchased.Contains(skill) || _trophies.Contains(skill);
    internal void Study(SkillId skill)
    {
        if (Skill.OrdinaryFor(this).Contains(skill)) _purchased.Add(skill);
        else if (Grimoire.All.Contains(skill)) _trophies.Add(skill);
        else throw new ArgumentOutOfRangeException(nameof(skill));
    }
    public Inventory Inventory { get; } = new();
    public IReadOnlySet<Talent> Learned { get; private set; }
    public SkillSet ActiveSet { get; private set; }
    public SkillSet? ReserveSet { get; private set; }
    public bool CanSwitchSkills => Level >= SkillSet.UnlockLevel;
    public IReadOnlyList<SkillId> Skills => ActiveSet.Skills;
    public IReadOnlyDictionary<Support, SkillId> Links => ActiveSet.Links;
    public int Gold { get; internal set; } = 32;
    public Keepsake Keepsake { get; internal set; }
    public int Shards { get; internal set; } = 3;
    private readonly Dictionary<DamageType, int> _essences = [];
    public int EssenceCount(DamageType type) => _essences.GetValueOrDefault(type);
    internal void AddEssence(DamageType type, int count) => _essences[type] = EssenceCount(type) + count;
    public int Flasks { get; internal set; } = MaxFlasks;
    public int KillsToCharge { get; internal set; } = 3;
    public Infusion Infusion { get; private set; }
    public Ascendancy Path { get; private set; }
    public IReadOnlySet<Discipline> Disciplines { get; private set; }
    public int PathPoints => Math.Min(GuardiansDefeated, PathTalents.PointLimit) - Disciplines.Count;
    public int Level { get; private set; } = 1;
    public int Experience { get; private set; }
    public int ResistancePenalty { get; internal set; }

    // Rounding after each change would let the hero heal by swapping gear.
    public decimal LifeFraction { get; private set; } = 1;
    public int Health => LifeAt(Stats().Life);
    public bool Alive => LifeFraction > 0;
    public int NextLevel => 40 + 8 * Level;
    private int? _workshopPoints;
    public int Points => _workshopPoints ?? Level - Learned.Count;
    public int RefundCost => Level * 3 + 5;
    public int GuardiansDefeated { get; internal set; }
    public int SkillSlots => GuardiansDefeated >= 2 ? 4 : Level >= 5 ? 3 : 2;
    public int LinkSlots => Level >= 4 ? 2 : 1;
    public int ManaGain => ManaGainWith(Inventory.Equipped.Values);
    public int ManaGainWith(IEnumerable<Item> gear) =>
        (Path == Ascendancy.Raider || Has(Discipline.Feint) ? 5 : 3) - (gear.Any(i => i.Unique == UniqueId.Reaper) ? 1 : 0);
    public int GuardManaGain => GuardManaGainWith(Inventory.Equipped.Values);
    public int GuardManaGainWith(IEnumerable<Item> gear) => Has(Talent.Riposte) ? 0 :
        (gear.Any(i => i.Unique == UniqueId.EmberRing) ? 0 : 3) + (Path == Ascendancy.Raider || Has(Discipline.Balance) ? 2 : 0);
    public int FlaskPercent => HealingWith(Infusion);

    public int HealingWith(Infusion infusion) => Has(Talent.Pact) ? 0 :
        40 + (Has(Talent.Alchemy) ? 15 : 0) - (Wears(Relic.Ink) ? 15 : 0) -
        (infusion == Infusion.None ? 0 : Infusions.HealingPenalty);

    public const int NameLimit = 18;
    public static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= NameLimit &&
        name.All(IsNameCharacter);
    public static bool IsNameCharacter(char c) =>
        c is ' ' or '-' or '_' or '\'' || c <= '\u052F' && char.IsLetterOrDigit(c);

    private Character(string name, CharacterClassEnum heroClass, RunRules rules)
    {
        Rules = rules;
        Name = name;
        Class = heroClass;
        Learned = new ReadOnlySet<Talent>(_learned);
        Disciplines = new ReadOnlySet<Discipline>(_disciplines);
        Trophies = new ReadOnlySet<SkillId>(_trophies);
        Profile = Archetypes.For(heroClass);
        ActiveSet = new SkillSet(1, [Profile.First, Profile.Second]);
    }

    public static Character Create(string name, CharacterClassEnum heroClass, RunRules rules = default)
    {
        if (!ValidName(name)) throw new ArgumentException("Выберите имя от 1 до 18 знаков. Используйте буквы, цифры, пробел, дефис, апостроф и подчёркивание.", nameof(name));
        return new Character(name.Trim(), heroClass, rules);
    }

    public bool Has(Talent talent) => Learned.Contains(talent);
    public bool Has(Discipline discipline) => _disciplines.Contains(discipline);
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

    private bool CanLearn(Talent talent) => !_workshopPoints.HasValue && Talents.CanReach(talent, Learned);

    // In a trial the exit, not the hero's level, pays for each effect.
    internal void BeginWorkshop(int budget) => _workshopPoints = budget;

    internal void LearnWorkshop(Talent effect, int remaining)
    {
        if (!_workshopPoints.HasValue || remaining < 0 || remaining >= _workshopPoints.Value || !Acquire(effect))
            throw new InvalidOperationException("Проверьте цену и доступность таланта на выходе из зала.");
        _workshopPoints = remaining;
    }

    internal bool Learn(Talent talent) => Points > 0 && CanLearn(talent) && Acquire(talent);

    private bool Acquire(Talent talent)
    {
        if (!_learned.Add(talent)) return false;
        Training = TalentSchools.For(_learned);
        return true;
    }

    // A read-only view for stat and skill calculations. Only the talent set differs;
    // the current loadout (including the active set's links and aura) stays in place.
    public Character? PreviewLearning(Talent talent) =>
        CanLearn(talent) ? PreviewTalents(Learned.Append(talent)) : null;

    // A read-only control for paired battles with the same class and loadout.
    internal Character PreviewInitiative(float value)
    {
        var preview = (Character)MemberwiseClone();
        preview.Profile = Profile with { Initiative = value };
        return preview;
    }

    internal Character PreviewTalents(IEnumerable<Talent> talents)
    {
        var preview = (Character)MemberwiseClone();
        preview._learned = [.. talents];
        preview.Learned = new ReadOnlySet<Talent>(preview._learned);
        preview.Training = TalentSchools.For(preview._learned);
        return preview;
    }

    internal bool Refund()
    {
        if (_workshopPoints.HasValue || Learned.Count == 0 || Gold < RefundCost) return false;
        Gold -= RefundCost;
        _learned.Clear();
        Training = SchoolTraining.Empty;
        return true;
    }

    internal bool Specialize(Ascendancy path, int cleared)
    {
        if (cleared < Domain.Campaigns.Dungeon.BossInterval || Path != Ascendancy.None ||
            !Talents.Paths(Class).Contains(path)) return false;
        Path = path;
        return true;
    }

    public Character? PreviewLearning(Discipline choice) =>
        PathTalents.Blocked(this, choice) == null ? PreviewDisciplines(Disciplines.Append(choice)) : null;

    internal Character PreviewDisciplines(IEnumerable<Discipline> choices)
    {
        var preview = (Character)MemberwiseClone();
        preview._disciplines = [.. choices];
        preview.PathRules = PathTalents.RulesFor(preview);
        preview.Disciplines = new ReadOnlySet<Discipline>(preview._disciplines);
        return preview;
    }

    internal bool Train(Discipline choice)
    {
        if (PathTalents.Blocked(this, choice) != null || !_disciplines.Add(choice)) return false;
        PathRules = PathTalents.RulesFor(this);
        return true;
    }

    internal bool RefundPath()
    {
        if (Disciplines.Count == 0 || Gold < PathTalents.RefundPrice) return false;
        Gold -= PathTalents.RefundPrice;
        _disciplines.Clear();
        PathRules = [];
        return true;
    }

    internal bool Infuse(Infusion infusion, int cleared)
    {
        if (infusion == Infusion || !Enum.IsDefined(infusion) || cleared < Infusions.Unlock(infusion)) return false;
        Infusion = infusion;
        return true;
    }

    internal bool SwitchSkills()
    {
        if (!CanSwitchSkills) return false;
        (ActiveSet, ReserveSet) = (ReserveSet ?? ActiveSet.CreateReserve(), ActiveSet);
        return true;
    }

    public Support[] Supports(SkillId skill) => ActiveSet.Supports(skill);
    internal bool Attune(Aura aura) => Auras.For(InParty).Contains(aura) && ActiveSet.Attune(aura);
    internal bool SetSkill(int index, SkillId skill) => ActiveSet.SetSkill(this, index, skill);
    internal bool Link(Support support, SkillId skill) => ActiveSet.Link(this, support, skill);
    internal bool Unlink(Support support) => ActiveSet.Unlink(support, Level);
}
