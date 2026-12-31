namespace BossOfTheDungeons.Tests.Simulation;

public sealed class CacheEconomyTests(ITestOutputHelper output)
{
    private const int First = 81000;
    private const int Count = 128;

    // Snapshot taken after the last shop visit but before paying out the Keeper's prize.
    private sealed record Budget(int Loot, int Sales, int Shop, int Rest, int Fee, int Received,
        int Used, int Gold, int Shards, int Purchases, int Crafts);

    private sealed record Result(bool Offered, bool Affordable, Budget? Gate, bool Won);
    private sealed record Pair(int Seed, Result Pass, Result Open);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompareIncomeAtTheFourthFloorAndKeeperWinsOnMatchedStarts(bool tactical)
    {
        var strategy = tactical ? Strategy.Tactical : Strategy.Equipped;
        output.WriteLine($"Strategy {strategy}, seeds {First} through {First + Count - 1}");
        var all = new List<Pair>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var pairs = new List<Pair>();
            foreach (int seed in Enumerable.Range(First, Count))
            {
                var pass = Play(kind, seed, strategy, open: false);
                // The policies coincide if the hero never has a choice.
                var open = pass.Affordable ? Play(kind, seed, strategy, open: true) : pass;
                pairs.Add(new(seed, pass, open));
            }
            Assert.Contains(pairs, p => p.Pass.Affordable && p.Pass.Won);
            Assert.Contains(pairs, p => p.Pass.Affordable && p.Open.Won);
            Assert.Contains(pairs, p => !p.Pass.Offered);
            Report(kind.ToString(), pairs);
            all.AddRange(pairs);
        }

        Report("All", all);
        var matched = all.Where(p => p.Pass.Affordable && p.Pass.Gate != null && p.Open.Gate != null).ToArray();
        Assert.Contains(matched, p => p.Open.Gate!.Received == 1);
        Assert.Contains(matched, p => p.Open.Gate!.Received == 2);
        Assert.Contains(matched, p => p.Open.Gate!.Shop != p.Pass.Gate!.Shop);
        Assert.Contains(matched, p => p.Open.Gate!.Crafts != p.Pass.Gate!.Crafts);
        foreach (var pair in matched)
        {
            Assert.Equal(pair.Pass.Gate!.Loot, pair.Open.Gate!.Loot);
            Assert.Equal(0, pair.Pass.Gate.Fee);
            Assert.Equal(6, pair.Open.Gate.Fee);
        }
    }

    private void Report(string label, List<Pair> pairs)
    {
        var eligible = pairs.Where(p => p.Pass.Affordable).ToArray();
        var matched = eligible.Where(p => p.Pass.Gate != null && p.Open.Gate != null).ToArray();
        var gained = eligible.Where(p => !p.Pass.Won && p.Open.Won).ToArray();
        var lost = eligible.Where(p => p.Pass.Won && !p.Open.Won).ToArray();
        output.WriteLine($"{label} starts {pairs.Count}, offered {pairs.Count(p => p.Pass.Offered)}, eligible {eligible.Length}, " +
            $"reach {pairs.Count(p => p.Pass.Gate != null)}/{pairs.Count(p => p.Open.Gate != null)}, " +
            $"win {pairs.Count(p => p.Pass.Won)}/{pairs.Count(p => p.Open.Won)}, " +
            $"eligible wins {eligible.Count(p => p.Pass.Won)}/{eligible.Count(p => p.Open.Won)}, " +
            $"gained {gained.Length}, lost {lost.Length}");
        if (pairs.Count == Count && gained.Length + lost.Length > 0)
            output.WriteLine($"{label} gained [{string.Join(',', gained.Select(p => p.Seed))}], " +
                $"lost [{string.Join(',', lost.Select(p => p.Seed))}]");
        output.WriteLine($"{label} matched {matched.Length}, double {matched.Count(p => p.Open.Gate!.Received == 2)}, " +
            $"changed shop spend {matched.Count(p => p.Open.Gate!.Shop != p.Pass.Gate!.Shop)}, " +
            $"changed crafts {matched.Count(p => p.Open.Gate!.Crafts != p.Pass.Gate!.Crafts)}");
        foreach (bool open in new[] { false, true })
        {
            var rows = matched.Select(p => (open ? p.Open : p.Pass).Gate!).ToArray();
            output.WriteLine($"{label} open={open} sums: loot {rows.Sum(b => b.Loot)}, sales {rows.Sum(b => b.Sales)}, " +
                $"shop {rows.Sum(b => b.Shop)}, rest {rows.Sum(b => b.Rest)}, fee {rows.Sum(b => b.Fee)}, " +
                $"received {rows.Sum(b => b.Received)}, used {rows.Sum(b => b.Used)}, gold {rows.Sum(b => b.Gold)}, " +
                $"shards {rows.Sum(b => b.Shards)}, purchases {rows.Sum(b => b.Purchases)}, crafts {rows.Sum(b => b.Crafts)}");
        }
    }

    private static Result Play(CharacterClassEnum kind, int seed, Strategy strategy, bool open)
    {
        var plan = PartyTactics.Plan(kind);
        var run = Campaign.Start("Следопыт", kind, seed);
        var hero = run.Hero;
        int initialGold = hero.Gold, initialShards = hero.Shards;
        int loot = 0, sales = 0, shop = 0, rest = 0, fee = 0, received = 0, used = 0;
        bool offered = false, affordable = false;
        Budget? gate = null;

        void Choose(Decision decision)
        {
            int gold = hero.Gold, shards = hero.Shards;
            Assert.True(run.Play(decision), $"{kind} / {seed} / {run.Depth} / {decision}");
            switch (decision)
            {
                case Decision.Trade: sales += hero.Gold - gold; break;
                case Decision.Buy: shop += gold - hero.Gold; break;
                case Decision.Rest: rest += gold - hero.Gold; break;
                case Decision.Forge: used += shards - hero.Shards; break;
            }
        }

        while (run.State == CampaignState.Camp && run.Cleared < Dungeon.BossInterval)
        {
            if (run.Cache is { } cache)
            {
                Assert.False(offered);
                Assert.Equal(3, run.Depth);
                offered = true;
                affordable = hero.Gold >= cache.Price;
                int gold = hero.Gold, shards = hero.Shards;
                Choose(new Decision.Cache(open));
                fee = open ? cache.Price : 0;
                received = open ? cache.Shards : 0;
                Assert.Equal(cache with { Opened = open }, run.CacheResult);
                Assert.Equal(gold - fee, hero.Gold);
                Assert.Equal(shards + received, hero.Shards);
            }

            PartyRelease.Train(hero, plan, run.Cleared, Choose);
            if (hero.Health * 4 < hero.Stats().Life * 3 && hero.Gold >= run.RestPrice)
                Choose(new Decision.Rest());
            PartyRelease.Refit(hero, run.Shop, run.Cleared, 0, true, Choose);
            // One affordable upgrade per camp. Resolve price ties by slot number.
            var upgrade = hero.Inventory.Equipped.Where(p => p.Value.CanUpgrade && p.Value.UpgradeCost <= hero.Shards)
                .OrderBy(p => p.Value.UpgradeCost).ThenBy(p => p.Key).FirstOrDefault();
            if (upgrade.Value != null)
            {
                Choose(new Decision.Unequip(upgrade.Key));
                int index = hero.Inventory.Bag.Count - 1;
                Choose(new Decision.Forge(index));
                Choose(new Decision.Equip(index, upgrade.Key));
            }

            bool keeper = run.Depth == Dungeon.BossInterval;
            if (keeper)
            {
                Assert.Equal(Route.Boss, Assert.Single(Dungeon.Routes(run.DisplayDepth)));
                Assert.Equal(EnemyKind.Keeper, Assert.Single(run.Scout(Route.Boss).Enemies).Kind);
                Assert.Equal(initialGold + loot + sales - shop - rest - fee, hero.Gold);
                Assert.Equal(initialShards + received - used, hero.Shards);
                gate = new(loot, sales, shop, rest, fee, received, used, hero.Gold, hero.Shards,
                    run.History.OfType<Decision.Buy>().Count(), run.Crafts);
            }
            Choose(new Decision.Enter(keeper ? Route.Boss : Route.Treasury));
            while (run.Battle is { } battle)
                Choose(new Decision.Act(Expedition.Move(hero, battle, seed, strategy)));
            if (!keeper) loot += run.LastRewards?.Gold ?? 0;
        }
        if (open) Assert.True(affordable);
        return new(offered, affordable, gate, run.Cleared == Dungeon.BossInterval);
    }
}
