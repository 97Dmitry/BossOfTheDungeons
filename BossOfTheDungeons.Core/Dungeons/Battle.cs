namespace BossOfTheDungeons.Dungeons;

public enum ActionKind { Attack, Guard, Flask }

public readonly record struct Command(ActionKind Kind, SkillId Skill = SkillId.Basic, int Target = 0)
{
    public static Command Attack(SkillId skill, int target = 0) => new(ActionKind.Attack, skill, target);
    public static Command Guard => new(ActionKind.Guard);
    public static Command Flask => new(ActionKind.Flask);
}

public enum EventKind
{
    Strike, Ailment, Afflicted, Death, Explosion, Execution, Harvest, Leech, Reflection,
    EnemyStrike, EnemyBlocked, EnemyHeal, Enrage, Resonance, Barrier, Wound, WoundDamage, Recharge, Guard, Flask, Collapse,
    Reaction, ReactionMissed, Inherit, Cleanse, Focus, Extinguish, Extend
}

// The subject is the index in the encounter roster. Defeated enemies keep their indices.
public readonly record struct BattleEvent(EventKind Kind, int Subject = -1, int Amount = 0,
    Status? Status = null, bool Critical = false, SkillId Skill = SkillId.Basic);

public sealed record Forecast(Battle Next, IReadOnlyList<BattleEvent> Events)
{
    public int DamageTo(int index) => Events.Where(e => e.Subject == index && e.Kind is
        EventKind.Strike or EventKind.Ailment or EventKind.Explosion or EventKind.Execution or
        EventKind.Harvest or EventKind.Reflection).Sum(e => e.Amount);
}

public sealed record Battle
{
    public const int RoundLimit = 30;
    public required Dungeon Room { get; init; }
    public EchoContract? Contract { get; internal set; }
    public int Life { get; internal set; }
    public int Barrier { get; internal set; }
    public int Focus { get; internal set; }
    public int Flasks { get; internal set; }
    public int KillsToCharge { get; internal set; }
    public int Round { get; internal set; } = 1;
    public bool Guarded { get; internal set; }
    public bool Drank { get; internal set; }
    public Effects Wounds { get; init; } = new();
    public IReadOnlyList<Enemy> Enemies => Room.Enemies;
    public bool Won => Life > 0 && Enemies.All(e => !e.Alive);
    public bool Over => Life == 0 || Won;

    public static Battle Begin(Character hero, Dungeon room, EchoContract? contract = null)
    {
        var stats = hero.Stats();
        var battle = new Battle
        {
            Room = room,
            Contract = contract?.Enter(room.Route),
            Life = hero.LifeAt(stats.Life),
            Barrier = stats.Barrier,
            Focus = room.Hazards.Contains(Hazard.Silence) ? stats.Focus / 2 : stats.Focus,
            Flasks = hero.Flasks,
            KillsToCharge = hero.KillsToCharge
        };
        if (room.Hazards.Contains(Hazard.Miasma))
            battle.Wounds.Apply(Status.Poison, 3 + room.Depth / 2, 3);
        if (room.Hazards.Contains(Hazard.Shackles)) battle.Wounds.Apply(Status.Shock, 0, 3);
        return battle;
    }

    // Only clone the mutable part of a battle, never the hero, stash or world.
    internal Battle Copy() => this with
    {
        Room = Room with { Enemies = Array.AsReadOnly(Enemies.Select(e => e.Copy()).ToArray()) },
        Wounds = Wounds.Copy()
    };
}
