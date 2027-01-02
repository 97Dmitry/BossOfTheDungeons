using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Expeditions;

namespace BossOfTheDungeons.Application.Rooms.Contracts;

// Public combat data only. Never serialize a PartyBattle: it references each
// character's inventory, the encounter's prize and mutable resolver state.
public sealed record RoomEffect(Status Kind, int Power, int Turns, int? Owner);
public sealed record RoomSignal(int Seat, int? Enemy, bool Ready);
public sealed record RoomBrace(int Seat, int Partner, int Cost, int ActorBarrier, int PartnerBarrier);
public sealed record RoomHero(int Seat, string Name, CharacterClassEnum Class, int Life, int MaxLife,
    int Mana, int Barrier, float Initiative, int Readiness, bool Guarded, bool Online, RoomEffect[] Effects);
public sealed record RoomEnemy(int Index, string Name, EnemyKind Kind, int Health, int MaxHealth,
    int Phase, float Initiative, int Readiness, bool Blocking, RoomEffect[] Effects);
public sealed record RoomEvent(int Time, int Seat, EventKind Kind, int Subject, int Amount,
    Status? Status, SkillId Skill, bool Critical, int? Owner, Move? ExecutedMove = null)
{
    public Discipline Source { get; init; }
    public int? ProtectedSeat { get; init; }
    public int? PrimaryTarget { get; init; }
    public int HitIndex { get; init; }
    public int Remaining { get; init; }
}
public sealed record RoomBattle(int Depth, int Round, int Time, int? ActiveSeat, RoomHero[] Heroes,
    RoomEnemy[] Enemies, RoomEvent[] Events, bool Atlas, bool Trial, District? District)
{
    private const int EventLimit = 48;

    public RoomSignal[] Signals { get; init; } = [];
    public RoomBrace? Brace { get; init; }
    public int? DeclinedBy { get; init; }

    // Rendering a remote frame must never index the sprite sheets with a
    // malformed enum or use an out-of-range actor as an array position.
    public bool ValidFor(int seat)
    {
        static bool ValidEffects(RoomEffect[] effects) => effects != null &&
            effects.All(e => e != null && Enum.IsDefined(e.Kind));

        return Depth > 0 && (Atlas || Depth <= Dungeon.FinalDepth) &&
            (District == null || Enum.IsDefined(District.Value)) &&
            Heroes is { Length: >= 2 and <= 4 } && (uint)seat < Heroes.Length &&
            (ActiveSeat == null || (uint)ActiveSeat.Value < Heroes.Length) &&
            Heroes.Select((h, i) => h != null && h.Seat == i && Character.ValidName(h.Name) &&
                Enum.IsDefined(h.Class) && h.MaxLife > 0 && h.Life >= 0 && h.Life <= h.MaxLife &&
                ValidEffects(h.Effects)).All(ok => ok) &&
            Enemies is { Length: >= 1 and <= 3 } && Enemies.Select((e, i) => e != null && e.Index == i &&
                Enum.IsDefined(e.Kind) && e.Name == Bestiary.Get(e.Kind).Name && e.Phase is >= 1 and <= 3 &&
                e.MaxHealth > 0 && e.Health >= 0 && e.Health <= e.MaxHealth && ValidEffects(e.Effects)).All(ok => ok) &&
            ValidCoordination() &&
            Events is { Length: <= EventLimit } && Events.All(e => e != null && Enum.IsDefined(e.Kind) && ValidEffect(e) &&
                (e.Kind != EventKind.Braced || (uint)e.Seat < Heroes.Length &&
                    (uint)e.Subject < Heroes.Length && e.Seat != e.Subject && e.Amount == BracePlan.ManaCost) &&
                Enum.IsDefined(e.Skill) && (e.ExecutedMove == null || Enum.IsDefined(e.ExecutedMove.Value)) &&
                (e.Status == null || Enum.IsDefined(e.Status.Value)));
    }

    private bool ValidEffect(RoomEvent entry)
    {
        if (entry.PrimaryTarget is int target &&
            (entry.Kind != EventKind.Strike || (uint)target >= Enemies.Length || (uint)entry.Subject >= Enemies.Length))
            return false;
        // Cleave can repeat a four-hit series on the second target.
        if (entry.HitIndex is < 0 or > 7 || entry.HitIndex != 0 && entry.PrimaryTarget == null) return false;
        if (entry.Kind == EventKind.Discharge)
        {
            if ((uint)entry.Seat >= Heroes.Length || entry.Owner != entry.Seat ||
                (uint)entry.Subject >= Enemies.Length || entry.Critical || entry.ExecutedMove != null ||
                entry.Amount <= 0 || entry.Source != Discipline.None || entry.ProtectedSeat != null) return false;
            return (entry.Skill, entry.Status) switch
            {
                (SkillId.FireBall, Status.Burn) or (SkillId.SteelStrike, Status.Bleed) => entry.Remaining == 0,
                (SkillId.DoubleStrike, Status.Poison) => entry.Remaining is >= 0 and < Effects.PoisonCap,
                _ => false
            };
        }
        if (entry.Remaining != 0) return false;
        if (entry.Kind != EventKind.PathEffect)
            return entry.Source == Discipline.None && entry.ProtectedSeat == null;
        if ((uint)entry.Seat >= Heroes.Length || entry.Owner != entry.Seat ||
            (uint)entry.Subject >= Enemies.Length || entry.ExecutedMove != null ||
            entry.Skill != SkillId.Basic || entry.Critical) return false;
        if (entry.Status != null && (entry.Status != Status.Poison || PathTalents.Bonus(entry.Source) != PathBonus.Burn))
            return false;
        if (entry.ProtectedSeat is { } partner && ((uint)partner >= Heroes.Length || partner == entry.Seat ||
            entry.Source is not (Discipline.Intercept or Discipline.StandFirm))) return false;
        return entry.Source switch
        {
            Discipline.Intercept or Discipline.StandFirm => entry.Amount >= 0,
            Discipline.ShieldRim or Discipline.IronRim or Discipline.Aftershock => entry.Amount > 0,
            Discipline.ShieldHook => entry.Amount == 1,
            Discipline.Relief or Discipline.LightningRod or Discipline.Thunderclap => entry.Amount is 1 or 2,
            _ => PathTalents.ValidContribution(entry.Source, entry.Amount)
        };
    }

    private bool ValidCoordination()
    {
        bool Available(int i) => (uint)i < Heroes.Length && Heroes[i] is { Life: > 0, Online: true };
        if (DeclinedBy is int seat && (!Available(seat) || Brace != null)) return false;
        if (Signals == null || Signals.Length > Heroes.Length) return false;
        int seen = 0;
        foreach (var signal in Signals)
        {
            if (signal == null || !Available(signal.Seat) || (seen & (1 << signal.Seat)) != 0 ||
                signal.Enemy == null && !signal.Ready ||
                signal.Enemy is int enemy && ((uint)enemy >= Enemies.Length || Enemies[enemy].Health <= 0))
                return false;
            seen |= 1 << signal.Seat;
        }
        bool Defender(int i, int barrier, int cost) => Available(i) && Heroes[i].Mana >= cost &&
            barrier > 0 && barrier <= (long)Heroes[i].MaxLife * BracePlan.BarrierPercent / 100 &&
            Heroes[i].Barrier >= 0 && barrier <= Heroes[i].MaxLife / 2 - Heroes[i].Barrier;
        return Brace == null || Brace.Seat == ActiveSeat && Brace.Partner != Brace.Seat &&
            Brace.Cost == BracePlan.ManaCost && Defender(Brace.Seat, Brace.ActorBarrier, Brace.Cost) &&
            Defender(Brace.Partner, Brace.PartnerBarrier, Brace.Cost);
    }

    internal static RoomBattle Capture(PartyBattle battle, Func<int, bool> present, bool includeEvents = true)
    {
        static RoomEffect[] Effects(Effects source) =>
            [.. source.Active.Select(e => new RoomEffect(e.Kind, e.Power, e.Turns, e.Owner))];

        var heroes = battle.Members.Select((m, seat) =>
        {
            var hero = battle.Heroes[seat];
            return new RoomHero(seat, hero.Name, hero.Class, m.Life, battle.StatsFor(seat).Life,
                m.Mana, m.Barrier, m.HeroInitiative, m.HeroReadiness, m.Guarded, present(seat), Effects(m.Wounds));
        });
        var enemies = battle.Enemies.Select((e, index) => new RoomEnemy(index, e.Name, e.Kind, e.Health,
            e.MaxHealth, e.Phase, e.Initiative, e.Readiness, e.Blocking, Effects(e.Effects)));
        var events = includeEvents ? VisibleEvents(ProjectEvents(battle).ToArray()) : [];
        var visit = battle.Room.Visit;
        return new(battle.Room.Depth, battle.Round, battle.Time, battle.ActiveSeat, [.. heroes],
            [.. enemies], events, visit != null, visit?.Trial == true, visit?.District);
    }

    // A long reaction can fill the tail with wounds and enemy responses. Preserve every
    // impact of the two casts, then use the remaining slots for the latest events.
    internal static RoomEvent[] VisibleEvents(RoomEvent[] events)
    {
        if (events.Length <= EventLimit) return events;
        static bool Impact(RoomEvent e) => e.Kind is EventKind.Strike or EventKind.Reaction or EventKind.Discharge;
        int skip = events.Length - EventLimit;
        var visible = new RoomEvent[EventLimit];
        int position = 0;
        foreach (var entry in events)
        {
            if (skip > 0 && !Impact(entry))
            {
                skip--;
                continue;
            }
            visible[position++] = entry;
            if (position == EventLimit) break;
        }
        return visible;
    }

    private static IEnumerable<RoomEvent> ProjectEvents(PartyBattle battle)
    {
        BattleEvent? enemyMove = null;
        foreach (var (time, seat, entry) in battle.Events)
        {
            if (entry.Kind == EventKind.EnemyMove) enemyMove = entry;
            var move = entry.Kind == EventKind.EnemyStrike && enemyMove is { } source && source.Subject == entry.Subject
                ? source.ExecutedMove : entry.ExecutedMove;
            yield return new(time, seat, entry.Kind, entry.Subject, entry.Amount, entry.Status,
                entry.Skill, entry.Critical, entry.Owner, move)
            {
                Source = entry.Source,
                ProtectedSeat = entry.ProtectedSeat,
                PrimaryTarget = entry.PrimaryTarget,
                HitIndex = entry.HitIndex,
                Remaining = entry.Remaining
            };
        }
    }
}
