using System.Security.Cryptography;
using System.Text.Json;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;

namespace BossOfTheDungeons.Infrastructure.Persistence.Serialization;

internal static class TransferBoundary
{
    private static string Checksum<T>(T value) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, DecisionCodec.Options)));

    // Only the checksum is persisted. Keep ordered sets and numeric game values
    // independent of the current UI language, single-file launch path and clock.
    public static string Digest(PartyCampaign run)
    {
        static string Gear(Item i) => Checksum(new
        {
            i.Type,
            i.Weapon,
            i.Level,
            i.Rarity,
            i.Affixes,
            i.Relic,
            i.Sigil,
            i.Unique,
            i.Refined,
            i.TemperedAffix
        });
        static object? Loadout(SkillSet? set) => set == null ? null : new
        {
            set.Number,
            set.Aura,
            set.Skills,
            Facets = set.Skills.Select(set.FacetOf),
            Links = set.Links.OrderBy(p => p.Key)
        };
        var battle = run.Battle;
        return Checksum(new
        {
            run.State,
            run.Cleared,
            run.Depth,
            run.Leader,
            run.ElapsedTicks,
            run.Returns,
            run.LastReturned,
            run.PrayersTriggered,
            run.Atlas?.Alarm,
            run.Atlas?.Crowns,
            run.Atlas?.TripTurns,
            run.Atlas?.Active,
            Seals = run.Atlas?.Seals.Order(),
            Talents = run.Atlas?.Talents.Order(),
            Cargo = run.Cargo.Select(r => new
            {
                r.Gold,
                r.Experience,
                r.Shards,
                r.HealPercent,
                r.Trophies,
                r.RescueItems,
                r.Essences,
                Drops = r.Drops.Select(Gear)
            }),
            Heroes = run.Heroes.Select(h => new
            {
                h.LifeFraction,
                h.Level,
                h.Experience,
                h.Gold,
                h.Shards,
                h.Flasks,
                h.KillsToCharge,
                h.Resurrections,
                h.Path,
                h.Keepsake,
                h.Infusion,
                Learned = h.Learned.Order(),
                Disciplines = h.Disciplines.Order(),
                Active = Loadout(h.ActiveSet),
                Reserve = Loadout(h.ReserveSet),
                Trophies = h.Trophies.Order(),
                Bag = h.Inventory.Bag.Select(Gear),
                Equipped = h.Inventory.Equipped.OrderBy(p => p.Key).Select(p => new { p.Key, Item = Gear(p.Value) }),
                Prayers = Prayers.All.Select(h.Count),
                Essences = Enum.GetValues<DamageType>().Select(h.EssenceCount),
                Sparks = h.Count(Rescue.Spark),
                Seals = h.Count(Rescue.Seal)
            }),
            battle?.Time,
            battle?.Round,
            battle?.ActiveSeat,
            battle?.Prayer,
            battle?.PrayerTriggered,
            battle?.PrayerPayer,
            Members = battle?.Members.Select(m => new
            {
                m.Life,
                m.Mana,
                m.Flasks,
                m.Drank,
                m.Barrier,
                m.Charge,
                m.KillsToCharge,
                m.HeroActions,
                m.HeroReadiness,
                m.InterruptSpent,
                m.Guarded,
                m.Raised,
                Wounds = m.Wounds.Active
            }),
            Enemies = battle?.Enemies.Select(e => new { e.Kind, e.Health, e.Readiness, e.Energy, e.Phase, e.Effects.Active }),
            Events = (battle ?? run.LastBattle)?.Events
        });
    }
}
