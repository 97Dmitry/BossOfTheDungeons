using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Desktop.Rendering;

// Convert public seats into the same local formation as a recorded solo turn.
// Commands, private statistics and damage calculations are deliberately absent.
internal sealed class PartyFilm(RoomBattle? before, RoomBattle battle)
    : CombatFilm(Heroes(before, battle), Enemies(before, battle), Events(battle), null)
{
    internal static Spot HeroSpot(int seat, int count) =>
        new(PartyMotion.Left(seat, count), 431, Math.Min(232, 661 / count));
    internal static Spot EnemySpot(int index, int count) =>
        new(PartyMotion.Right(index, count), 431, Math.Min(241, 663 / count));

    private static Fighter[] Heroes(RoomBattle? before, RoomBattle battle) =>
        [.. battle.Heroes.Select(h =>
        {
            bool fallen = h.Life == 0 && (before != null && (uint)h.Seat < before.Heroes.Length &&
                before.Heroes[h.Seat].Life > 0 || battle.Events.Any(e => e.Seat == h.Seat &&
                e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage or EventKind.Collapse or EventKind.Wave));
            return new Fighter(~h.Seat, h.Name, HeroSpot(h.Seat, battle.Heroes.Length),
                h.Class, default, Hidden: h.Life == 0 && !fallen, Fallen: fallen);
        })];

    private static Fighter[] Enemies(RoomBattle? before, RoomBattle battle) =>
        [.. battle.Enemies.Select(e => new Fighter(e.Index, e.Name, EnemySpot(e.Index, battle.Enemies.Length),
            default, e.Kind, Hidden: e.Health == 0 && !battle.Events.Any(b => b.Kind == EventKind.Death && b.Subject == e.Index),
            Enraged: e.Phase > 1 && (before == null || (uint)e.Index >= before.Enemies.Length || before.Enemies[e.Index].Phase > 1)))];

    private static Beat[] Events(RoomBattle battle)
    {
        var list = new List<Beat>();
        foreach (var e in battle.Events)
        {
            if ((uint)e.Seat >= battle.Heroes.Length) continue;
            if (e.Kind == EventKind.Discharge && e.Status is not (Status.Burn or Status.Bleed or Status.Poison)) continue;
            if (e.Kind == EventKind.Strike && (e.HitIndex is < 0 or >= 48 ||
                e.PrimaryTarget is int slot && (uint)slot >= battle.Enemies.Length)) continue;
            if (e.Kind == EventKind.Braced && ((uint)e.Subject >= battle.Heroes.Length || e.Subject == e.Seat)) continue;
            if (e.Kind == EventKind.Provoked && e.Skill != SkillId.Shout) continue;
            if ((uint)e.Subject >= battle.Enemies.Length && e.Kind is EventKind.Strike or EventKind.EnemyStrike or
                EventKind.EnemyMove or EventKind.Interrupted or EventKind.EnemyBlocked or EventKind.Reaction or
                EventKind.Death or EventKind.Afflicted or EventKind.Ailment or EventKind.Harvest or
                EventKind.Reflection or EventKind.Execution or EventKind.Explosion or EventKind.PathEffect or
                EventKind.Discharge) continue;
            var entry = new BattleEvent(e.Kind, e.Subject, e.Amount, e.Status, e.Critical, e.Skill,
                ExecutedMove: e.ExecutedMove)
            {
                Owner = e.Owner,
                Source = e.Source,
                ProtectedSeat = e.ProtectedSeat,
                PrimaryTarget = e.PrimaryTarget,
                HitIndex = e.HitIndex,
                Remaining = e.Remaining
            };
            list.Add(new(entry, ~e.Seat));
        }
        return [.. list];
    }
}
