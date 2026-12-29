using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed partial class PartyCampaignTests
{
    private static PartyCampaign Load(PartyCampaign run)
    {
        using var buffer = new MemoryStream();
        PartyReplay.Write(buffer, run);
        buffer.Position = 0;
        return PartyReplay.Read(buffer);
    }

    // Exercise the real vote, shop, gear and action path all the way to the Atlas.
    private static void Prepare(PartyCampaign run, int seat)
    {
        var hero = run.Heroes[seat];
        bool Choose(Decision decision) => run.Play(seat, new PartyDecision.Personal(seat, decision));
        var build = BuildPairs.Tactical(hero.Class, Ascendancy.Berserker).B.Plan;
        foreach (var talent in build.Priorities)
            if (hero.Points > 0 && Talents.CanReach(talent, hero.Learned))
                Assert.True(Choose(new Decision.Learn(talent)));
        if (run.Cleared == Dungeon.BossInterval)
            Assert.True(Choose(new Decision.Specialize(build.Path)));
        if (hero.Path != Ascendancy.None && hero.PathPoints > 0)
            Assert.True(Choose(new Decision.Train(build.PathOrder![hero.Disciplines.Count])));
        if (hero.LinkSlots > 1 && !hero.Links.ContainsKey(Support.Echo))
            Assert.True(Choose(new Decision.Link(Support.Echo, SkillId.SteelStrike)));
        if (hero.Health < hero.Stats().Life && hero.Gold >= run.RestPrice)
            Assert.True(Choose(new Decision.Rest()));

        int Score(HeroStats stats) => stats.Life + stats.Barrier + stats.Defense.Armor / 2 +
            stats.Defense.Chaos + stats.Defense.Magic + stats.BaseDamage(DamageType.PhysicalDamage) * 4 +
            stats.HitBonus + stats.CriticalChance;
        var bag = hero.Inventory;
        for (int i = bag.Bag.Count - 1; i >= 0; i--)
        {
            var item = bag.Bag[i];
            var slot = bag.PreferredSlot(item);
            if (Score(HeroStats.Calculate(hero, bag.Preview(item, slot))) > Score(hero.Stats()))
                Assert.True(Choose(new Decision.Equip(i, slot)));
            else Assert.True(Choose(new Decision.Trade(i, false)));
        }
    }

    internal static void Win(PartyCampaign run)
    {
        int cleared = run.Cleared;
        while (run.Battle is { } battle)
        {
            int seat = battle.ActiveSeat!.Value;
            var member = battle.Members[seat];
            int target = member.Provoker ?? Enumerable.Range(0, battle.Enemies.Count)
                .Where(i => battle.Enemies[i].Alive).MinBy(i => battle.Enemies[i].Health);
            Command[] options = [Command.Flask, Command.Empower(SkillId.SteelStrike, target),
                Command.Attack(SkillId.SteelStrike, target), Command.Attack(SkillId.Basic, target)];
            var choice = options.First(c => (c.Kind != ActionKind.Flask ||
                member.Life * 5 < run.Heroes[seat].Stats().Life * 3) && battle.Blocked(new(seat, c)) == null);
            Assert.True(run.Play(seat, new PartyDecision.Act(seat, choice)));
        }
        Assert.Equal(cleared + 1, run.Cleared);
    }

    private static void Through(PartyCampaign run, int floor)
    {
        while (run.Cleared < floor)
        {
            for (int i = 0; i < run.Heroes.Count; i++)
                if (run.Alive(i)) Prepare(run, i);
            var route = run.Depth % Dungeon.BossInterval == 0 ? Route.Boss : Route.Treasury;
            Agree(run, new Decision.Enter(route));
            Win(run);
        }
    }

    private static PartyCampaign EchoStart()
    {
        var run = Start(seed: 348);
        Through(run, Dungeon.CampaignDepth);
        Assert.Equal(CampaignState.Crowned, run.State);
        Agree(run, new Decision.EnterEcho());
        return run;
    }

    internal static PartyCampaign AtlasStart()
    {
        var run = EchoStart();
        Through(run, Dungeon.FinalDepth);
        Assert.Equal(CampaignState.Completed, run.State);
        Agree(run, new Decision.OpenAtlas());
        Assert.All(run.Heroes, h => Assert.True(h.Alive));
        return run;
    }

    [Fact]
    public void AtlasVotesPreserveSeparateCargoAndReplayEachExtractionExactlyOnce()
    {
        var run = AtlasStart();
        Agree(run, new Decision.LearnAtlas(AtlasTalent.Supplies));
        int[] gold = [.. run.Heroes.Select(h => h.Gold)];
        var venture = new Decision.Venture(District.Gardens, false);
        var first = run.Scout(0, venture)!;
        var second = run.Scout(1, venture)!;
        Assert.Equal(first.Enemies.Select(e => e.Kind), second.Enemies.Select(e => e.Kind));
        Assert.Equal(first.Enemies.Select(e => e.Health), second.Enemies.Select(e => e.Health));
        Assert.NotEqual(first.Visit!.Prize.Drops[0].Affixes.AsEnumerable(),
            second.Visit!.Prize.Drops[0].Affixes.AsEnumerable());
        var bags = run.Heroes.Select(h => h.Inventory.Bag.Count).ToArray();
        Agree(run, venture);
        Win(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.False(run.Play(new PartyDecision.Personal(0, new Decision.Rest())));
        Assert.False(run.Play(new PartyDecision.Personal(1, new Decision.Trade(0, false))));
        Assert.Equal(gold, run.Heroes.Select(h => h.Gold));
        Assert.Equal(bags, run.Heroes.Select(h => h.Inventory.Bag.Count));
        Assert.All(run.Cargo, cargo => Assert.Equal(3, cargo.Shards));
        Assert.Equal(first.Visit.Prize.Drops[0].Affixes.AsEnumerable(), run.Cargo[0].Drops[0].Affixes);
        Assert.Equal(second.Visit.Prize.Drops[0].Affixes.AsEnumerable(), run.Cargo[1].Drops[0].Affixes);

        run = Load(run);
        var pending = run.Cargo.ToArray();
        Agree(run, new Decision.Extract());
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Extract())));
        var replay = Load(run);
        for (int i = 0; i < run.Heroes.Count; i++)
        {
            Assert.Equal(gold[i] + pending[i].Gold, replay.Heroes[i].Gold);
            Assert.Equal(bags[i] + pending[i].Drops.Length, replay.Heroes[i].Inventory.Bag.Count);
            Assert.Empty(replay.Cargo[i].Drops);
            Assert.Equal(ReturnKind.Extracted, replay.LastReturns[i]!.Kind);
            Assert.Same(replay.LastReturns[i]!.Cargo.Drops[0], replay.Heroes[i].Inventory.Bag[bags[i]]);
            Assert.NotNull(run.GiftId(i, bags[i]));
            Assert.Equal(run.GiftId(i, bags[i]), replay.GiftId(i, bags[i]));
        }
    }

    [Fact]
    public void ContractRequiresEveryPaymentAndOneBrokenPromiseCancelsAllPrizes()
    {
        var run = EchoStart();
        var sign = new Decision.Sign(ContractKind.Pilgrimage, Slot.Helmet);
        int[] shards = [.. run.Heroes.Select(h => h.Shards)];
        run.Heroes[1].Shards = EchoContract.Price - 1;
        Assert.False(run.Play(new PartyDecision.Propose(0, sign)));
        Assert.Equal(shards[0], run.Heroes[0].Shards);
        run.Heroes[1].Shards = shards[1];
        Assert.NotNull(run.Offer(0, sign));
        int number = Propose(run, sign);
        Assert.True(run.Play(new PartyDecision.Confirm(0, number)));
        Assert.Equal(shards, run.Heroes.Select(h => h.Shards));
        Assert.True(run.Play(new PartyDecision.Confirm(1, number)));
        Assert.Equal(shards.Select(s => s - EchoContract.Price), run.Heroes.Select(h => h.Shards));
        Assert.All(run.Contracts, c => Assert.True(c!.Active));
        var prizes = run.Contracts.Select(c => c!.Reward).ToArray();
        Fight(run, Route.Shelter);
        Assert.All(run.Contracts, c => Assert.Equal(1, c!.Wins));
        Agree(run, new Decision.Enter(Route.Shelter));
        Assert.All(run.Contracts, c => Assert.True(c!.Broken));
        Win(run);
        Assert.All(run.Contracts, Assert.Null);
        for (int i = 0; i < prizes.Length; i++)
            Assert.DoesNotContain(prizes[i], run.Heroes[i].Inventory.Bag);
    }

    [Fact]
    public void OneMapOnePayerAndOneSealForAnEntireParty()
    {
        var run = AtlasStart();
        Agree(run, new Decision.LearnAtlas(AtlasTalent.Guides));
        Assert.Equal(0, run.Atlas!.Points);
        int[] gold = [.. run.Heroes.Select(h => h.Gold)];
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.RefundAtlas())));
        var order = new PartyDecision.Propose(0, new Decision.RefundAtlas(), Payer: 1);
        Assert.True(run.Play(order));
        int number = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, number)));
        Assert.Equal(gold, run.Heroes.Select(h => h.Gold));
        Assert.True(run.Play(new PartyDecision.Confirm(1, number)));
        Assert.Equal(gold[0], run.Heroes[0].Gold);
        Assert.Equal(gold[1] - Atlas.RefundPrice, run.Heroes[1].Gold);
        Assert.Equal(1, run.Atlas.Points);
        var orderToGardens = new Decision.Venture(District.Gardens, false);
        for (int stage = 1; stage <= Atlas.Stages; stage++)
        {
            Agree(run, orderToGardens);
            Win(run);
            Assert.Equal(stage, run.Atlas.Encounters);
        }
        run = Load(run);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(District.Gardens, Assert.Single(run.Atlas!.Seals));
        Assert.All(run.LastReturns, trip => Assert.Equal(ReturnKind.Conquered, trip!.Kind));
        Assert.Equal(2, run.Atlas.Points);
    }

    [Fact]
    public void NoSurvivorMeansNoRecoveryOrLootEvenInTheAtlas()
    {
        var run = AtlasStart();
        var order = new Decision.Venture(District.Gardens, false);
        Agree(run, order);
        Win(run);
        var gold = run.Heroes.Select(h => h.Gold).ToArray();
        var bags = run.Heroes.Select(h => h.Inventory.Bag.Count).ToArray();
        Agree(run, order with { Peril = true });
        while (run.Battle is { ActiveSeat: int seat } battle)
        {
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
        }
        Assert.False(run.LastBattle!.Won);
        Assert.Equal(CampaignState.Fallen, run.State);
        Assert.False(run.Play(new PartyDecision.Propose(run.Leader, new Decision.Extract())));
        Assert.False(run.Play(new PartyDecision.Personal(0, new Decision.Rest())));
        run = Load(run);
        Assert.Equal(CampaignState.Fallen, run.State);
        Assert.All(run.Heroes, h => Assert.False(h.Alive));
        Assert.Equal(gold, run.Heroes.Select(h => h.Gold));
        Assert.Equal(bags, run.Heroes.Select(h => h.Inventory.Bag.Count));
        Assert.All(run.Cargo, cargo => Assert.Empty(cargo.Drops));
        Assert.All(run.LastReturns, trip => Assert.Equal(ReturnKind.Lost, trip!.Kind));
    }
}
