namespace BossOfTheDungeons.Domain.Battles;

public enum ActionKind { Attack, Guard, Flask, Interrupt, Empower, Revive, Brace }

public readonly record struct Command(ActionKind Kind, SkillId Skill = SkillId.Basic, int Target = 0)
{
    public static Command Attack(SkillId skill, int target = 0) => new(ActionKind.Attack, skill, target);
    public static Command Interrupt(SkillId skill, int target = 0) => new(ActionKind.Interrupt, skill, target);
    public static Command Empower(SkillId skill, int target = 0) => new(ActionKind.Empower, skill, target);
    public static Command Guard => new(ActionKind.Guard);
    public static Command Flask => new(ActionKind.Flask);

    public bool TargetsEnemy() => Skill is not (SkillId.Bandage or SkillId.Cover) &&
        Kind is ActionKind.Attack or ActionKind.Interrupt or ActionKind.Empower;
    public int ManaCost(SkillPlan plan) => plan.Cost + (Kind == ActionKind.Interrupt ? Battle.InterruptCost : 0);
}

public enum EventKind
{
    Strike, Ailment, Afflicted, Death, Explosion, Execution, Harvest, Leech, Reflection,
    EnemyStrike, EnemyBlocked, EnemyHeal, Enrage, Resonance, Barrier, Wound, WoundDamage, Recharge, Guard, Flask, Collapse,
    Reaction, ReactionMissed, Inherit, Cleanse, Mana, Extinguish, Extend, Interrupted, Empowered, Forget, DrainMana,
    Wave, WaveStopped, Purge, Antidote, WoundSpent, CopiedPoison,
    EnemyMove, Provoked, Marked, MissedInterrupt, ThirdPhase, Boost, Slowed, AidDrain, AidPower, AllyCleanse,
    TrialBarrier, TrialFlask, TrialPower, Prayer, Revived, Braced, PathEffect, Discharge
}

// The subject is the index in the encounter roster. Defeated enemies keep their indices.
public readonly record struct BattleEvent(EventKind Kind, int Subject = -1, int Amount = 0,
    Status? Status = null, bool Critical = false, SkillId Skill = SkillId.Basic, Move? InterruptedMove = null,
    Move? ExecutedMove = null)
{
    public Prayer Prayer { get; init; }
    public int? Owner { get; init; }
    public Discipline Source { get; init; }
    public int? ProtectedSeat { get; init; }
    public int? PrimaryTarget { get; init; }
    public int HitIndex { get; init; }
    public int Remaining { get; init; }
    public IReadOnlyList<Effect> Spent { get; init; } = [];

    internal BattleEvent By(int? owner, params ReadOnlySpan<Effect> spent) => this with
    {
        Owner = owner,
        Spent = spent.IsEmpty || owner == null && Kind != EventKind.Discharge ? [] : new SpentEffects(spent.ToArray())
    };

    // Replayed and previewed turns build separate snapshots of the same doses.
    private sealed class SpentEffects(Effect[] effects) : ReadOnlyCollection<Effect>(effects)
    {
        public override bool Equals(object? obj) => obj is SpentEffects other && this.SequenceEqual(other);
        public override int GetHashCode()
        {
            HashCode hash = new();
            foreach (var effect in this) hash.Add(effect);
            return hash.ToHashCode();
        }
    }
}

public sealed record Forecast(Battle Next, IReadOnlyList<BattleEvent> Events)
{
    public int DamageTo(int index) => Events.Where(e => e.Subject == index && e.Kind is
        EventKind.Strike or EventKind.Ailment or EventKind.Explosion or EventKind.Execution or
        EventKind.Harvest or EventKind.Discharge or EventKind.Reflection).Sum(e => e.Amount);
}

public sealed record Battle
{
    public const int RoundLimit = 30;
    public const int InterruptCost = 2;
    public const int HealingPercentPerTurn = 15;
    public const int BarrierPercentPerTurn = 20;
    public required Dungeon Room { get; init; }
    internal int? Seat { get; init; }
    internal PartyBattle? Party { get; set; }
    public Prayer Prayer { get; internal init; }
    public bool PrayerTriggered { get; internal set; }
    internal bool DrankLastFlask { get; set; }
    internal BattleEvent InvokePrayer(int amount = 0)
    {
        if (Party == null) PrayerTriggered = true;
        else foreach (var member in Party.Members) member.PrayerTriggered = true;
        return new BattleEvent(EventKind.Prayer, Amount: amount) { Prayer = Prayer, Owner = Seat };
    }

    public EchoContract? Contract { get; internal set; }
    public int Life { get; internal set; }
    public int Barrier { get; internal set; }
    public int Mana { get; internal set; }
    public int Charge { get; internal set; }
    public int BuffTurns { get; internal set; }
    public SkillId? LastAttack { get; internal set; }
    public int? LastTarget { get; internal set; }
    public int Flasks { get; internal set; }
    public int KillsToCharge { get; internal set; }
    public int Time { get; internal set; }
    public int HeroReadiness { get; internal set; }
    public float HeroInitiative { get; internal set; }
    public int HeroActions { get; internal set; }
    public SlowEffects Slows { get; init; } = new();
    public IReadOnlyList<BattleEvent> OpeningEvents { get; internal set; } = [];
    // The part of a tied group still to act survives the pause for player input.
    internal ImmutableArray<int> Pending { get; set; } = [];
    internal int Groups { get; set; }
    internal int TicksFinished { get; set; }
    internal int Healed { get; set; }
    internal int BarrierGained { get; set; }
    internal int BarrierCapacity(int maxLife) =>
        Math.Min(maxLife / 2 - Barrier, maxLife * BarrierPercentPerTurn / 100 - BarrierGained);
    internal ImmutableArray<BattleEvent> SinceLastAction { get; set; } = [];
    public int Round { get; internal set; } = 1;
    public int? NextWave => Room.Visit?.NextWave(Round);
    public bool Raised { get; internal set; }
    public bool Guarded { get; internal set; }
    internal bool InterceptSpent { get; set; }
    internal bool AntidoteSpent { get; set; }
    internal bool CanIntercept(Character hero) => Life > 0 && Guarded && !InterceptSpent && hero.Has(Discipline.Intercept);
    public bool Drank { get; internal set; }
    public bool InterruptSpent { get; internal set; }
    public bool InterruptedThisTick { get; internal set; }
    public int? Provoker { get; internal set; }

    internal void ExpireTactics()
    {
        foreach (var enemy in Enemies)
        {
            if (enemy.AidUntil <= Time) enemy.BreakAid();
            if (enemy.BoostUntil <= Time) enemy.BoostUntil = 0;
        }
    }

    public Effects Wounds { get; init; } = new();
    public IReadOnlyList<Enemy> Enemies => Room.Enemies;
    public Enemy? AuraBearer => Enemies.FirstOrDefault(e => e.Alive && e.Catalyst != Catalyst.None);
    public bool Won => Life > 0 && Enemies.All(e => !e.Alive);
    public bool Over => Life == 0 || Won;

    public bool CanEmpower(Character hero) => !Over && BuffTurns == 0 && Charge >= Rhythm.For(hero.Class).Limit;

    // Both guardians share a single opportunity. Mana is checked separately for each skill.
    public bool CanInterrupt(int target) =>
        !InterruptSpent && !Over && target >= 0 && target < Enemies.Count &&
        Enemies[target] is { Alive: true, Boss: true } && (Provoker == null || Provoker == target);

    public static Battle Begin(Character hero, Dungeon room, EchoContract? contract = null)
    {
        var stats = hero.Stats();
        var battle = new Battle
        {
            Room = room,
            HeroInitiative = stats.Initiative,
            Contract = contract?.Enter(room.Route),
            Life = hero.LifeAt(stats.Life),
            Barrier = stats.Barrier,
            Mana = room.Hazards.Contains(Hazard.Silence) ? stats.Mana / 2 : stats.Mana,
            Flasks = hero.Flasks,
            KillsToCharge = hero.KillsToCharge
        };
        if (room.Hazards.Contains(Hazard.Miasma))
            battle.Wounds.Apply(Status.Poison, 3 + Math.Min(room.Depth, Dungeon.FinalDepth) / 2, 3);
        if (hero.Keepsake == Keepsake.Coin) battle.Charge = Rhythm.For(hero.Class).Limit;
        if (room.Hazards.Contains(Hazard.Shackles) || hero.Keepsake == Keepsake.Coin)
            battle.Wounds.Apply(Status.Shock, 0, 3);
        return battle;
    }

    // Only clone the mutable part of a battle, never the hero, stash or world.
    internal Battle Copy() => Party != null ? Party.CopyMember(Seat!.Value) : this with
    {
        Room = Room with { Enemies = Array.AsReadOnly(Enemies.Select(e => e.Copy()).ToArray()) },
        Wounds = Wounds.Copy(),
        Slows = Slows.Copy()
    };
}
