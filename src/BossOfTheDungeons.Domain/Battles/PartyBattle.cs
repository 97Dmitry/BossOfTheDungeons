using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Domain.Battles;

// Seats never move. Target is an enemy position for attacks and Shout, a hero seat for aid.
public readonly record struct PartyCommand(int Seat, Command Action);
public readonly record struct PartyEvent(int Time, int Seat, BattleEvent Event);
public sealed record PartyForecast(PartyBattle Next, IReadOnlyList<PartyEvent> Events, int ManaCost);

public sealed partial class PartyBattle
{
    private readonly RunRandom _random;
    private readonly HeroStats[] _stats;
    private readonly int[] _shoutReady;
    private readonly int?[] _provokers;
    private List<PartyEvent> _events = [];
    private int _nextEffectId;

    public IReadOnlyList<Character> Heroes { get; }
    public IReadOnlyList<Battle> Members { get; }
    public IReadOnlyList<PartyEvent> Events { get; private set; }
    public HeroStats StatsFor(int seat) => _stats[seat];
    internal bool BelowContractMinimum { get; private set; }
    public Prayer Prayer => Members[0].Prayer;
    public bool PrayerTriggered => Members[0].PrayerTriggered;
    public int? PrayerPayer { get; private init; }
    internal void InvokePrayer(int seat, int amount = 0) =>
        _events.Add(new(Time, seat, Members[seat].InvokePrayer(amount)));

    public Dungeon Room => Members[0].Room;
    public IReadOnlyList<Enemy> Enemies => Room.Enemies;
    public int Time => Members[0].Time;
    public int Round => Members[0].Round;
    public int? ActiveSeat { get; private set; }
    public bool Won => Members.Any(m => m.Life > 0) && !Enemies.Any(e => e.Alive);
    public bool Over => !Members.Any(m => m.Life > 0) || !Enemies.Any(e => e.Alive);
    public int ShoutCooldown(int seat) => Math.Max(0, _shoutReady[seat] - Members[seat].HeroActions);
    public int? ProvokerOf(int enemy) => _provokers[enemy];

    public static bool CanBegin(IReadOnlyList<Character> heroes) =>
        heroes.Count is >= 2 and <= 4 && heroes.All(h => h is { Rules.HasGoal: false }) &&
        heroes.Distinct().Count() == heroes.Count && heroes.Any(h => h.Alive) &&
        heroes.Count(h => h.Alive && h.ActiveSet.Aura == Aura.Challenge) <= 1;

    public static Dungeon Scale(Dungeon room, int seats)
    {
        if (seats is < 2 or > 4) throw new ArgumentOutOfRangeException(nameof(seats));
        int Life(int value) => (value * (5 + 4 * (seats - 1)) + 2) / 5;
        // A fixed roster keeps the same difficulty after a death or a revival.
        // Adjust late Atlas ranks (including the four rulers) only.
        int step = seats switch { 2 => -3, 4 => 8, _ => 0 };
        int power = 100 + ((room.Visit?.Rank ?? 1) - 1) * step;
        return room with
        {
            Enemies = Array.AsReadOnly(room.Enemies.Select(e => e.Copy() with
            {
                Strength = (e.Strength * power + 50) / 100,
                MaxHealth = Life(e.MaxHealth),
                Health = Life(e.Health)
            }).ToArray())
        };
    }

    public static PartyBattle Begin(IReadOnlyList<Character> heroes, Dungeon room, int seed, bool scaleLife = true,
        Prayer prayer = Prayer.None, int? prayerPayer = null)
    {
        if (!CanBegin(heroes)) throw new ArgumentException("В отряде должно быть от 2 до 4 разных героев. Среди живых героев лишь один может выбрать ауру «Вызов».", nameof(heroes));
        if (!room.Enemies.Any(e => e.Alive)) throw new ArgumentException("В зале нет противников.", nameof(room));
        if (!Enum.IsDefined(prayer) || (prayer == Prayer.None ? prayerPayer != null :
            prayerPayer is not int payer || (uint)payer >= heroes.Count || !heroes[payer].Alive))
            throw new ArgumentException("Укажите живого владельца молитвы.", nameof(prayerPayer));
        var party = new PartyBattle(heroes, scaleLife ? Scale(room, heroes.Count) : CopyRoom(room), seed, prayer)
        { PrayerPayer = prayerPayer };
        party.Refresh();
        party.Advance();
        return party;
    }

    private PartyBattle(IReadOnlyList<Character> heroes, Dungeon room, int seed, Prayer prayer)
    {
        Heroes = Array.AsReadOnly(heroes.ToArray());
        _random = new(seed);
        _stats = Heroes.Select(h => h.Stats()).ToArray();
        _shoutReady = new int[Heroes.Count];
        _provokers = new int?[room.Enemies.Count];
        Events = _events.AsReadOnly();
        Members = Array.AsReadOnly(Heroes.Select((hero, seat) =>
            hero.Alive ? Battle.Begin(hero, room) with { Seat = seat, Party = this, Prayer = prayer } :
            new Battle { Room = room, Seat = seat, Party = this, Prayer = prayer }).ToArray());
        BindEffects();
        foreach (int seat in Living())
        {
            if (Heroes[seat].ActiveSet.Aura != Aura.Challenge) continue;
            for (int i = 0; i < Enemies.Count; i++)
                if (Enemies[i].Alive && !Enemies[i].TauntImmune) Provoke(seat, i, SkillId.Basic);
        }
    }

    private static Dungeon CopyRoom(Dungeon room) => room with
    {
        Enemies = Array.AsReadOnly(room.Enemies.Select(e => e.Copy()).ToArray())
    };

    // Clone the shared field exactly once. A forecast may mutate its own effects and death queues.
    private PartyBattle(PartyBattle source)
    {
        Heroes = source.Heroes;
        PrayerPayer = source.PrayerPayer;
        _random = source._random;
        _stats = source._stats;
        _shoutReady = [.. source._shoutReady];
        _provokers = [.. source._provokers];
        _nextEffectId = source._nextEffectId;
        _pending = new(source._pending);
        _groups = source._groups;
        _threat = [.. source._threat];
        ActiveSeat = source.ActiveSeat;
        BelowContractMinimum = source.BelowContractMinimum;
        Events = _events.AsReadOnly();
        var room = CopyRoom(source.Room);
        Members = Array.AsReadOnly(source.Members.Select(m => m with
        {
            Party = this,
            Room = room,
            Slows = m.Slows.Copy(),
            Wounds = m.Wounds.Copy()
        }).ToArray());
        BindEffects();
    }

    internal Battle CopyMember(int seat) => new PartyBattle(this).Members[seat];
    internal int NextEffectId() => ++_nextEffectId;

    private void BindEffects()
    {
        foreach (var enemy in Enemies) enemy.Effects.NextId = NextEffectId;
    }

    private IEnumerable<int> Living() => Enumerable.Range(0, Members.Count).Where(i => Members[i].Life > 0);

    internal TurnResolver Resolver(int seat) => new(Heroes[seat], _stats[seat], Members[seat],
        _random.BattleEvent(StreamId.HeroAction, Room.Depth, seat, Members[seat].HeroActions));

    public string? Blocked(PartyCommand command)
    {
        var (seat, action) = command;
        if (Over) return "Бой завершён.";
        if (ActiveSeat != seat) return "Сейчас ход другого героя.";
        if (!Skill.IsPartyOnly(action.Skill)) return new Combat(Heroes[seat], Members[seat], _random.Seed).Blocked(action);

        if (action.Kind != ActionKind.Attack || !Heroes[seat].Skills.Contains(action.Skill))
            return "Поместите приём в активный набор.";
        if (Members[seat].Mana < Skill.Get(action.Skill).Cost) return "Не хватает маны.";
        int target = action.Target;
        if (action.Skill == SkillId.Shout)
        {
            if (target < 0 || target >= Enemies.Count || !Enemies[target].Alive) return "Выберите живого врага.";
            if (Enemies[target].TauntImmune) return "Этот враг не поддаётся провокации.";
            if (ShoutCooldown(seat) > 0) return "«Окрик» будет доступен через ход.";
            if (Members[seat].Provoker is int required && required != target) return "Выберите провокатора.";
            return null;
        }
        if (target < 0 || target >= Members.Count || target == seat || Members[target].Life == 0)
            return "Выберите другого живого героя.";
        return AidAmount(target, action.Skill) > 0 ? null : "Сейчас помощь не подействует. Выберите другую цель или приём.";
    }

    public PartyForecast? Preview(PartyCommand command)
    {
        if (Blocked(command) != null) return null;
        var copy = new PartyBattle(this);
        int cost = copy.Apply(command);
        return new(copy, copy.Events, cost);
    }

    internal bool Play(PartyCommand command)
    {
        if (Blocked(command) != null) return false;
        // A caller may still be displaying the previous decision.
        _events = [];
        Events = _events.AsReadOnly();
        Apply(command);
        if (command.Action.Kind != ActionKind.Flask) Advance();
        return true;
    }

    private int Apply(PartyCommand command)
    {
        var (seat, action) = command;
        var member = Members[seat];
        var hero = Heroes[seat];
        var stats = _stats[seat];
        if (action.Kind == ActionKind.Flask)
        {
            var flask = FlaskEffect.Preview(hero, stats, member, copy: false)!;
            Report(seat, flask.Events);
            Refresh();
            return 0;
        }

        ActiveSeat = null;
        int cost;
        if (Skill.IsPartyOnly(action.Skill))
        {
            cost = Skill.Get(action.Skill).Cost;
            Assist(seat, action, cost);
        }
        else
        {
            cost = action.TargetsEnemy() ? action.ManaCost(SkillPlan.Build(hero, stats, action.Skill)) : 0;
            var result = Resolver(seat).Resolve(action);
            Report(seat, result.Events);
            if (member.InterruptSpent)
                foreach (var other in Members) other.InterruptSpent = true;
        }
        member.SinceLastAction = [];
        Refresh();
        return cost;
    }

    private int AidAmount(int target, SkillId skill)
    {
        var member = Members[target];
        int max = _stats[target].Life;
        return skill == SkillId.Bandage
            ? Math.Min(max * 12 / 100, Math.Min(max - member.Life, max * Battle.HealingPercentPerTurn / 100 - member.Healed))
            : Math.Min(max * 18 / 100, Math.Min(max / 2 - member.Barrier, max * Battle.BarrierPercentPerTurn / 100 - member.BarrierGained));
    }

    private void Provoke(int seat, int enemy, SkillId skill)
    {
        _provokers[enemy] = seat;
        _events.Add(new(Time, seat, new BattleEvent(EventKind.Provoked, enemy, Skill: skill) { Owner = seat }));
    }

    private void Assist(int seat, Command action, int cost)
    {
        var member = Members[seat];
        var caster = Resolver(seat);
        caster.BeginAction(action);
        Report(seat, caster.Events);
        int target = action.Target;
        member.Mana -= cost;
        if (action.Skill == SkillId.Shout)
        {
            Provoke(seat, target, action.Skill);
            _shoutReady[seat] = member.HeroActions + 2;
        }
        else
        {
            int amount = AidAmount(target, action.Skill);
            var resolver = Resolver(target);
            if (action.Skill == SkillId.Bandage) resolver.Recover(amount);
            else resolver.GrantBarrier(amount);
            var gain = resolver.Events.Single() with { Owner = seat, Skill = action.Skill };
            _events.Add(new(Time, target, gain));
            _threat.Add(new(Time, seat, null, gain.Amount));
        }
        member.Guarded = false;
        int previous = caster.Events.Count;
        caster.FinishAction(action, cost);
        if (caster.Events.Count > previous) Report(seat, caster.Events.Skip(previous).ToArray());
    }
}
