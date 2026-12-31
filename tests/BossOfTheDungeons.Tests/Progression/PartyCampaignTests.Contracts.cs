using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Progression;

public sealed partial class PartyCampaignTests
{
    [Theory]
    [InlineData(Route.Treasury, Route.Shelter, false)]
    [InlineData(Route.Shelter, Route.Altar, true)]
    public void RoutesTakenWhileASignerIsDeadDetermineRewardsAfterRevivalAndReplay(
        Route second, Route third, bool fulfilled)
    {
        var run = LostWarriorInTheEcho();
        var prizes = run.Contracts.Select(c => c!.Reward).ToArray();
        Prepare(run, 0);
        Agree(run, new Decision.Enter(second));
        Assert.All(run.Contracts, contract =>
        {
            Assert.Equal([Route.Treasury, second], contract!.Visited);
            Assert.Equal(!fulfilled, contract.Broken);
        });
        Win(run);
        Assert.Null(run.LastRewards[1]);
        Assert.True(run.Play(new PartyDecision.Revive(0, 1, Rescue.Seal)));
        int number = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, number)));
        Assert.True(run.Play(new PartyDecision.Confirm(1, number)));
        Assert.True(run.Alive(1));
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Rest())));
        Fight(run, third);

        if (!fulfilled) Assert.Equal(453, run.History.Count);
        var replay = PartyHistory.Reload(run);
        Assert.Equal(run.History, replay.History);
        foreach (var campaign in new[] { run, replay })
        {
            Assert.All(campaign.Contracts, Assert.Null);
            for (int i = 0; i < prizes.Length; i++)
            {
                var drops = campaign.LastRewards[i]!.Drops;
                Assert.Equal(fulfilled, drops.Any(item => item.Type == prizes[i].Type &&
                    item.Level == prizes[i].Level && item.Affixes.SequenceEqual(prizes[i].Affixes)));
            }
        }
    }

    internal static PartyCampaign LostWarriorInTheEcho(StoryChoice? answer = null)
    {
        // Seed 5 offers a seal on floor 16. Only journalled actions
        // change the heroes, so the exact death and revival can be replayed.
        var run = Start(seed: 5);
        if (answer != null) Agree(run, new Decision.Testimony(StoryChapter.Gates, answer.Value));
        Through(run, Dungeon.CampaignDepth - 1);
        Assert.True(run.Play(new PartyDecision.Personal(0, new Decision.BuyRescue(Rescue.Seal))));
        Through(run, Dungeon.CampaignDepth);
        Agree(run, new Decision.EnterEcho());
        Agree(run, new Decision.Sign(ContractKind.Pilgrimage, Slot.Helmet));

        foreach (var slot in run.Heroes[1].Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Unequip(slot))));
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.Attune(Aura.Challenge))));
        Agree(run, new Decision.Enter(Route.Treasury));
        while (run.Alive(1) && run.Battle is { ActiveSeat: int seat } battle)
        {
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            var order = battle.Members[seat].Guarded ? Command.Attack(SkillId.Basic, target) : Command.Guard;
            Assert.True(run.Play(new PartyDecision.Act(seat, order)));
        }
        Win(run);
        Assert.True(run.Alive(0));
        Assert.False(run.Alive(1));
        return run;
    }

    [Theory]
    [InlineData(ContractKind.Abstinence)]
    [InlineData(ContractKind.Haste)]
    public void EverySignatureSharesTheBattleClockAndTheSameViolation(ContractKind kind)
    {
        var run = EchoStart();
        var order = new Decision.Sign(kind, Slot.Helmet);
        var first = run.Offer(0, order)!;
        var last = run.Offer(1, order)!;
        var agreement = PartyContract.Sign([first, null, last]).Enter(Route.Shelter);
        var team = Start(3);
        var battle = PartyBattle.Begin(team.Heroes, team.Scout(Route.Shelter), team.Seed, scaleLife: false);
        var before = agreement.Observe(battle, drank: false);
        Assert.True(before.Active);
        Assert.Null(before.Signatures[1]);
        Assert.Same(first.Reward, before.Signatures[0]!.Reward);
        Assert.Same(last.Reward, before.Signatures[2]!.Reward);

        if (kind == ContractKind.Haste)
            battle.Members[0].Time = EchoContract.TurnLimit * Initiative.Tick + 1;
        var after = before.Observe(battle, drank: kind == ContractKind.Abstinence);
        Assert.True(before.Active);
        Assert.False(after.Active);
        Assert.Null(after.Signatures[1]);
        foreach (int seat in new[] { 0, 2 })
        {
            Assert.True(after.Signatures[seat]!.Broken);
            Assert.Equal(battle.Time, after.Signatures[seat]!.Time);
            Assert.Null(after.Prize(seat));
        }
    }
}
