using static BossOfTheDungeons.Tests.Simulation.PartyTactics;

namespace BossOfTheDungeons.Tests.Simulation;

// A short paired campaign sample. Both arms use the real roster, votes, camp and
// combat commands, even when a party loses its leader before reaching the Atlas.
public sealed class PartyCampaignComparisonTests(ITestOutputHelper output)
{
    private const int First = 79200;
    private const int Count = 8;
    private const int FreezeAfter = 9;
    private static readonly int[] Milestones = [16, 24, 27, 30, 33, 34];

    private sealed record Result(int[] Living, int Last, int Ticks, int Flasks, int RestGold, int GearGold,
        int Replacements, PartyDecision[] Opening)
    {
        public bool Won => Living[^1] > 0;
    }

    private static void Prepare(PartyCampaign run, int seat, Build build, bool update, ref int rest, ref int gear)
    {
        var hero = run.Heroes[seat];
        void Choose(Decision action) => Assert.True(run.Play(seat, new PartyDecision.Personal(seat, action)),
            $"{run.Seed}/{run.Depth}/{seat} {action}");

        foreach (var id in build.Priorities)
            if (hero.Points > 0 && Talents.CanReach(id, hero.Learned)) Choose(new Decision.Learn(id));
        if (run.Cleared == Dungeon.BossInterval)
        {
            Choose(new Decision.Specialize(build.Path));
            if (build.Aura != Aura.None) Choose(new Decision.Attune(build.Aura));
            Choose(new Decision.Unlink(Support.Thrift));
            foreach (var id in build.Skills.Where(id => !hero.Knows(id))) Choose(new Decision.BuySkill(id));
            for (int i = 0; i < build.Skills.Length; i++)
                if (i >= hero.Skills.Count || hero.Skills[i] != build.Skills[i])
                    Choose(new Decision.SetSkill(i, build.Skills[i]));
        }
        if (hero.Path != Ascendancy.None)
        {
            if (hero.PathPoints > 0) Choose(new Decision.Train(build.PathOrder![hero.Disciplines.Count]));
            foreach (var (support, skill) in build.Links)
                if (!hero.Links.ContainsKey(support) && hero.Level >= Skill.Unlock(support))
                    Choose(new Decision.Link(support, skill));
        }

        int reserve = Shop.SkillPrice * build.Skills.Count(id => !hero.Knows(id));
        if (hero.Health * 4 < hero.Stats().Life * 3 && hero.Gold >= reserve + run.RestPrice)
        {
            rest += run.RestPrice;
            Choose(new Decision.Rest());
        }
        var bag = hero.Inventory;
        int Value(HeroStats stats) => stats.Life + stats.Barrier + stats.Defense.Armor / 2 +
            stats.Defense.Chaos + stats.Defense.Magic + stats.BaseDamage(hero.Profile.BasicType) * 4 +
            stats.HitBonus + stats.CriticalChance + stats.DotBonus / 2;
        if (update)
        {
            foreach (bool shop in new[] { false, true })
            {
                var products = shop ? run.Shops[seat].Products : bag.Bag;
                for (int i = products.Count - 1; i >= 0; i--)
                {
                    var item = products[i];
                    if (shop && hero.Gold < item.Price + reserve) continue;
                    var slot = bag.PreferredSlot(item);
                    if (Value(HeroStats.Calculate(hero, bag.Preview(item, slot))) <= Value(hero.Stats())) continue;
                    if (shop)
                    {
                        Choose(new Decision.Buy(i));
                        gear += item.Price;
                    }
                    Choose(new Decision.Equip(shop ? bag.Bag.Count - 1 : i, slot));
                }
            }
        }
        for (int i = bag.Bag.Count - 1; i >= 0; i--) Choose(new Decision.Trade(i, false));
    }

    private static Result Measure(CharacterClassEnum[] roster, int seed, bool update)
    {
        var members = roster.Select((kind, i) => new PartyMember($"Отряд {i + 1}", kind)).ToArray();
        var run = PartyCampaign.Start(members, seed);
        var plans = roster.Select(Plan).ToArray();
        int[] living = new int[Milestones.Length];
        int ticks = 0, flasks = 0, rest = 0, gear = 0, opening = 0;
        while (run.State != CampaignState.Fallen && run.Atlas?.Crowns != 1)
        {
            if (run.State == CampaignState.Camp)
                for (int i = 0; i < roster.Length; i++)
                    if (run.Alive(i)) Prepare(run, i, plans[i], update || run.Depth <= FreezeAfter, ref rest, ref gear);
            Decision decision = run.State switch
            {
                CampaignState.Crowned => new Decision.EnterEcho(),
                CampaignState.Completed => new Decision.OpenAtlas(),
                _ when run.Atlas is { } atlas => new Decision.Venture(Order[atlas.Seals.Count], true),
                _ => new Decision.Enter(run.Depth % Dungeon.BossInterval == 0 ? Route.Boss :
                    run.Depth < 14 ? Route.Treasury : Route.Shelter)
            };
            Assert.True(run.Play(run.Leader, new PartyDecision.Propose(run.Leader, decision)));
            var proposal = run.Pending!;
            foreach (int i in proposal.Required)
                Assert.True(run.Play(i, new PartyDecision.Confirm(i, proposal.Number)));
            if (decision is Decision.EnterEcho or Decision.OpenAtlas) continue;
            while (run.Battle is { } battle)
            {
                var move = Move(battle);
                if (move.Action.Kind == ActionKind.Flask) flasks++;
                Assert.True(run.Play(move.Seat, move));
            }
            ticks += run.LastBattle!.Round;
            if (run.LastBattle.Room.Depth <= FreezeAfter) opening = run.History.Count;
            int index = Array.IndexOf(Milestones, run.Cleared);
            if (run.LastBattle.Won && index >= 0) living[index] = run.Heroes.Count(h => h.Alive);
        }
        int replacements = run.History.Skip(opening).Count(d => d is PartyDecision.Personal { Action: Decision.Equip });
        Assert.Equal(run.Atlas?.Crowns == 1, living[^1] > 0);
        Assert.Equal(living[^1], run.Heroes.Count(h => h.Alive));
        Assert.True(living.SequenceEqual(living.OrderDescending()));
        return new(living, run.LastBattle!.Room.Depth, ticks, flasks, rest, gear, replacements,
            run.History.Take(opening).ToArray());
    }

    [Fact]
    public void ReplacingEquipmentAfterFloorNineGainsMorePartyVictoriesThanItCosts()
    {
        for (int size = 2; size <= 4; size++)
        {
            var upgradedRuns = new List<Result>();
            var frozenRuns = new List<Result>();
            foreach (var team in Teams)
            {
                var roster = team[..size];
                foreach (int seed in Enumerable.Range(First, Count))
                {
                    var upgraded = Measure(roster, seed, true);
                    var frozen = Measure(roster, seed, false);
                    Assert.Equal(upgraded.Opening, frozen.Opening);
                    Assert.Equal(0, frozen.Replacements);
                    upgradedRuns.Add(upgraded);
                    frozenRuns.Add(frozen);
                }
                output.WriteLine($"{string.Join('/', roster)} updated {upgradedRuns.TakeLast(Count).Count(r => r.Won)} " +
                    $"frozen {frozenRuns.TakeLast(Count).Count(r => r.Won)}");
            }
            Assert.Equal(Teams.Length * Count, upgradedRuns.Count);
            Assert.Contains(upgradedRuns, r => r.Replacements > 0);
            Print(size, "updated", upgradedRuns);
            Print(size, "frozen", frozenRuns);
            int gained = upgradedRuns.Zip(frozenRuns).Count(p => p.First.Won && !p.Second.Won);
            int lost = upgradedRuns.Zip(frozenRuns).Count(p => !p.First.Won && p.Second.Won);
            output.WriteLine($"{size} gained {gained} lost {lost}");
            Assert.True(gained > lost, $"Parties of {size} gained {gained} wins and lost {lost} after changing gear.");
        }
    }

    private void Print(int size, string arm, List<Result> rows)
    {
        var totals = Milestones.Select((m, i) =>
            $"{m}={rows.Count(r => r.Living[i] > 0)}/{rows.Sum(r => r.Living[i])}");
        var failures = rows.Where(r => !r.Won).GroupBy(r => r.Last).OrderBy(g => g.Key)
            .Select(g => $"{g.Key}x{g.Count()}");
        output.WriteLine($"{size} {arm} {string.Join(' ', totals)} lost {string.Join(' ', failures)} " +
            $"ticks {rows.Sum(r => r.Ticks)} flasks {rows.Sum(r => r.Flasks)} rest {rows.Sum(r => r.RestGold)} " +
            $"gear {rows.Sum(r => r.GearGold)} changes {rows.Sum(r => r.Replacements)}");
    }
}
