using System.Security.Cryptography;
using System.Text.Json;

namespace BossOfTheDungeons.Persistence;

internal enum HostStatus { Active, Waiting, Transferred }

internal sealed record TransferStamp(Guid Id, Guid AttemptId, int Revision, int Generation, int From, int To, string Digest);

internal sealed partial record NetworkJournal
{
    private static string Checksum<T>(T value) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Replay.Options)));

    // The source is frozen by the room while this independent copy is offered.
    // The durable owner changes only when both sides write their transition.
    public NetworkJournal PrepareTransfer(int to, Guid id)
    {
        if (Status != HostStatus.Active || id == Guid.Empty || Transfer?.Id == id ||
            Generation == int.MaxValue || to == HostSeat || (uint)to >= Roster.Count)
            throw new InvalidDataException("Нельзя начать передачу этому участнику.");
        var stamp = new TransferStamp(id, AttemptId, Revision, Generation + 1, HostSeat, to, "");
        return this with { Status = HostStatus.Waiting, Transfer = Seal(stamp) };
    }

    public NetworkJournal Relinquish(TransferStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        if (Status == HostStatus.Transferred && stamp == Transfer) return this;
        if (PrepareTransfer(stamp.To, stamp.Id).Transfer != stamp)
            throw new InvalidDataException("Получатель подтвердил другую передачу.");
        return this with { Status = HostStatus.Transferred, Transfer = stamp };
    }

    // Only call after receiving explicit permission over the authenticated link.
    // Possession of a Waiting file alone does not grant permission to continue.
    public NetworkJournal Activate(TransferStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        if (stamp != Transfer || Status == HostStatus.Transferred)
            throw new InvalidDataException("Разрешение не соответствует ожидаемой передаче.");
        if (Status == HostStatus.Active) return this;
        return this with { Status = HostStatus.Active, Generation = stamp.Generation, HostSeat = stamp.To };
    }

    // A stale active in-memory instance cannot write through a durable release.
    // The caller holds the session lock across the read, check and replacement.
    internal bool CanReplace(NetworkJournal previous)
    {
        if (previous.Status == HostStatus.Transferred) return false;
        if (previous.Status == HostStatus.Waiting)
            return Status == HostStatus.Active && Transfer != null && previous.Activate(Transfer).Digest == Digest;
        if (Status == HostStatus.Transferred)
            return Transfer != null && previous.Relinquish(Transfer).Digest == Digest;
        if (Status != HostStatus.Active || Revision <= previous.Revision) return false;
        var prefix = this with { Commits = [.. Commits.Take(previous.Revision)] };
        return previous.Digest == prefix.Digest;
    }

    private void ValidateOwner()
    {
        if (Transfer is not { } stamp)
        {
            if (Generation != 1 || HostSeat != 0 || Status != HostStatus.Active)
                throw new InvalidDataException("В журнале отсутствуют данные передачи.");
            return;
        }
        bool active = Status == HostStatus.Active;
        if (!Enum.IsDefined(Status) || stamp.Id == Guid.Empty || stamp.AttemptId != AttemptId ||
            stamp.Generation < 2 || stamp.Generation == 2 && stamp.From != 0 ||
            (uint)stamp.From >= Roster.Count || (uint)stamp.To >= Roster.Count || stamp.From == stamp.To ||
            (uint)stamp.Revision > Revision || !active && stamp.Revision != Revision ||
            HostSeat != (active ? stamp.To : stamp.From) ||
            Generation != (active ? stamp.Generation : stamp.Generation - 1) ||
            Seal(stamp) != stamp)
            throw new InvalidDataException("Получатель, ревизия или состояние передачи не совпали.");
    }

    // A previous activation remains verifiable even after more turns and deaths.
    // Bind the receipt to the exact prefix and its independently replayed result.
    private TransferStamp Seal(TransferStamp stamp)
    {
        var run = ReplayThrough(stamp.Revision);
        if (!run.Alive(stamp.To)) throw new InvalidDataException("Новый хост должен быть жив.");
        string digest = Checksum(new
        {
            NetworkVersion = CurrentVersion,
            Version = PartyReplay.CurrentVersion,
            Revision = PartyReplay.CurrentRevision,
            Stamp = stamp with { Digest = "" },
            Seed,
            Roster,
            Commits = Commits.Take(stamp.Revision),
            State = Boundary(run)
        });
        return stamp with { Digest = digest };
    }

    // Only the checksum is persisted. Keep ordered sets and numeric game values
    // independent of the current UI language, single-file launch path and clock.
    private static string Boundary(PartyCampaign run)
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
