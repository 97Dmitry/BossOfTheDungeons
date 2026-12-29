using BossOfTheDungeons.Shopping;
using static BossOfTheDungeons.Tests.Simulation.PartyCampaignComparisonTests;

namespace BossOfTheDungeons.Tests.Simulation;

// Reuse the four rosters and the same attack policy as the first-crown pilot.
// Every action, including consent from a fallen player, goes through the game.
internal sealed class PartyRelease(PartyCampaign run, PartyRelease.Arm arm)
{
    internal enum Arm { Complete, NoGifts, NoRescue, Sparks, Frozen }
    internal const int First = 79400;
    internal const int Count = 32;
    internal static readonly int[] Milestones = [16, 24, 34, 44, 54];
    private readonly Build[] _plans = run.Roster.Select(m => Plan(m.Class)).ToArray();
    private readonly Result _result = new();
    private IEnumerable<int> Seats => Enumerable.Range(0, run.Roster.Count);

    internal sealed class Stock
    {
        public int Offered, Affordable, Bought, Used, Left;
    }

    internal sealed class Result
    {
        public int[] Living { get; } = new int[Milestones.Length];
        public int Wins, Crowns, Gifts, GiftValue, GiftGain, SavedFights, RescuedCrowns;
        public Stock[] Items { get; } = [new(), new()];
        public bool Won => Crowns == Atlas.LastRank;
    }

    internal static PartyCampaign Start(int team, int size, int seed) => PartyCampaign.Start(
        Teams[team][..size].Select((kind, i) => new PartyMember($"Отряд {i + 1}", kind)).ToArray(), seed);

    private void Play(PartyDecision decision)
    {
        if (!run.Play(decision.Seat, decision))
            throw new InvalidOperationException($"{arm} {run.Seed}/{run.Depth} {decision}");
    }

    private void Agree(PartyDecision request)
    {
        Play(request);
        var vote = run.Pending!;
        foreach (int i in vote.Required) Play(new PartyDecision.Confirm(i, vote.Number));
    }

    // Score both slots, not just the first blade or ring. No rare page or unique
    // item is needed in any arm. The same score determines whether a gift helps.
    private static int Value(Character hero, HeroStats stats) => stats.Life + stats.Barrier + stats.Defense.Armor / 2 +
        stats.Defense.Chaos + stats.Defense.Magic + stats.BaseDamage(hero.Profile.BasicType) * 5 +
        2 * stats.HitBonus + stats.CriticalChance * 2 + stats.DotBonus / 2 + (int)(stats.Initiative * 20);

    private static (int Gain, Slot Slot) Fit(Character hero, Item item)
    {
        int now = Value(hero, hero.Stats());
        return Inventory.Slots(item).Select(slot =>
            (Value(hero, HeroStats.Calculate(hero, hero.Inventory.Preview(item, slot))) - now, slot))
            .MaxBy(option => option.Item1);
    }

    private void Gifts()
    {
        foreach (int owner in Seats.Where(run.Alive))
        {
            var bag = run.Heroes[owner].Inventory.Bag;
            for (int i = bag.Count - 1; i >= 0; i--)
            {
                var item = bag[i];
                if (item.Unique != UniqueId.None || run.GiftId(owner, i) is not int id) continue;
                var best = Seats.Where(run.Alive).Select(j => (Seat: j, Fit: Fit(run.Heroes[j], item)))
                    .MaxBy(o => o.Fit.Gain);
                if (best.Seat == owner || best.Fit.Gain < 5 ||
                    best.Fit.Gain <= Fit(run.Heroes[owner], item).Gain) continue;
                Agree(new PartyDecision.OfferGift(owner, best.Seat, id));
                var other = run.Heroes[best.Seat].Inventory;
                Play(new PartyDecision.Personal(best.Seat, new Decision.Equip(other.Bag.Count - 1, best.Fit.Slot)));
                _result.Gifts++;
                _result.GiftValue += item.SellPrice;
                _result.GiftGain += best.Fit.Gain;
            }
        }
    }

    internal static void Train(Character hero, Build build, int cleared, Action<Decision> choose)
    {
        foreach (var id in build.Priorities)
            if (hero.Points > 0 && Talents.CanReach(id, hero.Learned)) choose(new Decision.Learn(id));
        if (cleared >= Dungeon.BossInterval && hero.Path == Ascendancy.None)
        {
            choose(new Decision.Specialize(build.Path));
            if (build.Aura != Aura.None) choose(new Decision.Attune(build.Aura));
            choose(new Decision.Unlink(Support.Thrift));
            foreach (var id in build.Skills.Where(id => !hero.Knows(id))) choose(new Decision.BuySkill(id));
            for (int i = 0; i < build.Skills.Length; i++)
                if (i >= hero.Skills.Count || hero.Skills[i] != build.Skills[i])
                    choose(new Decision.SetSkill(i, build.Skills[i]));
        }
        if (hero.Path == Ascendancy.None) return;
        while (hero.PathPoints > 0) choose(new Decision.Train(build.PathOrder![hero.Disciplines.Count]));
        foreach (var (support, skill) in build.Links)
            if (!hero.Links.ContainsKey(support) && hero.Level >= Skill.Unlock(support))
                choose(new Decision.Link(support, skill));
    }

    internal static int Refit(Character hero, Shop shop, int cleared, int reserve, bool update, Action<Decision> choose)
    {
        var bag = hero.Inventory;
        int spent = 0;
        if (update)
        {
            Examine(bag.Bag, false);
            Examine(shop.Products, true);
            if (cleared >= Sigils.UnlockFloor)
            {
                var stats = hero.Stats();
                Sigil[] runes = [stats.Aura == Aura.None ? Sigil.Cistern : Sigil.Flame,
                    stats.HasShield ? Sigil.Bastion : stats.TwoHanded ? Sigil.Anvil : Sigil.Twins, Sigil.Chorus];
                var slots = bag.Equipped.Where(p => Sigils.Accepts(p.Value) && p.Value.Sigil == Sigil.None)
                    .Select(p => p.Key).ToArray();
                foreach (var (rune, slot) in runes.Where(r => !stats.Has(r)).Zip(slots))
                {
                    if (hero.Shards < Sigils.Cost) break;
                    choose(new Decision.Unequip(slot));
                    int index = bag.Bag.Count - 1;
                    choose(new Decision.Inscribe(index, rune));
                    choose(new Decision.Equip(index, slot));
                }
            }
        }
        for (int i = bag.Bag.Count - 1; i >= 0; i--) choose(new Decision.Trade(i, false));
        Assert.All(bag.Equipped.Values, item => Assert.Equal(UniqueId.None, item.Unique));
        return spent;

        void Examine(IReadOnlyList<Item> items, bool buy)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var item = items[i];
                if (item.Unique != UniqueId.None || buy && hero.Gold < item.Price + reserve) continue;
                var (gain, slot) = Fit(hero, item);
                if (gain <= 0) continue;
                if (buy)
                {
                    choose(new Decision.Buy(i));
                    spent += item.Price;
                }
                choose(new Decision.Equip(buy ? bag.Bag.Count - 1 : i, slot));
            }
        }
    }

    private bool Use(Rescue item) => arm != Arm.NoRescue && (arm != Arm.Sparks || item == Rescue.Spark);

    private void Prepare()
    {
        bool update = arm != Arm.Frozen || run.Depth <= 9;
        if (update && arm != Arm.NoGifts) Gifts();
        foreach (int seat in Seats.Where(run.Alive))
        {
            var hero = run.Heroes[seat];
            var shop = run.Shops[seat];
            void Choose(Decision action) => Play(new PartyDecision.Personal(seat, action));
            Train(hero, _plans[seat], run.Cleared, Choose);
            int reserve = Shop.SkillPrice * _plans[seat].Skills.Count(id => !hero.Knows(id));
            if (hero.Health * 4 < hero.Stats().Life * 3 && hero.Gold >= reserve + run.RestPrice)
                Choose(new Decision.Rest());
            if (hero.Keepsake == Keepsake.None && run.Atlas?.Unlocked.Contains(Keepsake.Lens) == true)
                Choose(new Decision.Carry(Keepsake.Lens));
            if (shop.RescueOffer is { } item)
            {
                var counts = _result.Items[(int)item];
                counts.Offered++;
                if (hero.Gold >= Rescues.Price(item) + reserve)
                {
                    counts.Affordable++;
                    if (Use(item))
                    {
                        Choose(new Decision.BuyRescue(item));
                        counts.Bought++;
                    }
                }
            }
            Refit(hero, shop, run.Cleared, reserve, update, Choose);
        }
    }

    private bool Revive(int seat, Rescue item)
    {
        if (!Use(item) || run.Heroes[seat].Count(item) == 0) return false;
        foreach (int other in Seats.Where(i => !run.Alive(i)))
        {
            var request = new PartyDecision.Revive(seat, other, item);
            if (run.Preview(request) == null) continue;
            Agree(request);
            _result.Items[(int)item].Used++;
            return true;
        }
        return false;
    }

    internal static Decision Entry(CampaignState state, int depth, Atlas? map) => state switch
    {
        CampaignState.Crowned => new Decision.EnterEcho(),
        CampaignState.Completed => new Decision.OpenAtlas(),
        _ when map != null => new Decision.Venture(Order[map.Seals.Count], true),
        _ => new Decision.Enter(depth % Dungeon.BossInterval == 0 ? Route.Boss :
            depth < 14 ? Route.Treasury : Route.Shelter)
    };

    private void Step(District? trial = null)
    {
        if (run.State is CampaignState.Camp or CampaignState.Crossroads)
            foreach (int i in Seats.Where(run.Alive))
                while (Revive(i, Rescue.Seal)) { }
        if (run.State == CampaignState.Camp) Prepare();
        var action = trial == null ? Entry(run.State, run.Depth, run.Atlas) : new Decision.Trial(trial.Value);
        Agree(new PartyDecision.Propose(run.Leader, action));
        if (action is not Decision.Encounter) return;
        bool raised = false;
        while (run.Battle is { } battle)
        {
            if (Revive(battle.ActiveSeat!.Value, Rescue.Spark)) raised = true;
            else Play(Move(battle));
        }
        if (run.LastBattle!.Won)
        {
            if (raised) _result.SavedFights++;
            int index = Array.IndexOf(Milestones, run.Cleared);
            if (index >= 0) _result.Living[index] = Seats.Count(run.Alive);
            if (index >= 2 && _result.Items.Any(x => x.Used > 0)) _result.RescuedCrowns++;
        }
    }

    public Result Measure()
    {
        while (run.State != CampaignState.Fallen && run.Atlas?.Complete != true) Step();
        _result.Wins = run.Cleared;
        _result.Crowns = run.Atlas?.Crowns ?? 0;
        foreach (var item in Enum.GetValues<Rescue>())
            _result.Items[(int)item].Left = run.Heroes.Sum(hero => hero.Count(item));
        Assert.Equal(_result.Won, _result.Living[^1] > 0);
        Assert.Equal(_result.Living[^1], Seats.Count(run.Alive));
        return _result;
    }

    public int Trial(District[] order)
    {
        int count = 0;
        foreach (var district in order)
        {
            Step(district);
            if (!run.LastBattle!.Won) break;
            count++;
        }
        Assert.Equal(count == 4, run.Atlas!.TrialComplete);
        return count;
    }
}
