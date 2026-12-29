using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class PartyOwnershipReplayTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-doses-");
    public void Dispose() => _folder.Delete(true);

    private static PartyDecision.Act Choose(PartyBattle battle, bool drink = false)
    {
        int seat = battle.ActiveSeat!.Value;
        var member = battle.Members[seat];
        bool Can(Command action) => battle.Blocked(new(seat, action)) == null;
        if (drink && member.Life < 60 && Can(Command.Flask)) return new(seat, Command.Flask);
        int target = member.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
        Command[] choices = [Command.Interrupt(SkillId.DoubleStrike, target), Command.Attack(SkillId.DoubleStrike, target),
            Command.Attack(SkillId.Basic, target)];
        return new(seat, choices.First(Can));
    }

    private static PartyCampaign MarkKeeper()
    {
        PartyMember[] roster = [.. Enumerable.Range(1, 3).Select(i => new PartyMember($"Тень {i}", CharacterClassEnum.Shadow))];
        var run = PartyCampaign.Start(roster, 3);
        for (int floor = 1; floor < Dungeon.BossInterval; floor++)
        {
            PartyCampaignTests.Agree(run, new Decision.Enter(Route.Shelter));
            while (run.Battle is { } battle)
            {
                var act = Choose(battle);
                Assert.True(run.Play(act.Seat, act));
            }
            Assert.Equal(floor, run.Cleared);
        }
        PartyCampaignTests.Agree(run, new Decision.Enter(Route.Boss));
        Assert.Equal(EnemyKind.Keeper, Assert.Single(run.Battle!.Enemies).Kind);
        for (int i = 0; i < 2; i++)
        {
            var act = Choose(run.Battle);
            Assert.True(run.Play(act.Seat, act));
        }
        Assert.True(run.Battle.Enemies[0].Marked);
        Assert.All(run.Battle.Members, m => Assert.True(m.InterruptSpent));
        return run;
    }

    private PartyCampaign Reload(PartyCampaign run)
    {
        var store = new SaveStore(Path.Combine(_folder.FullName, "party.json"));
        using (store.OpenSession()) store.WriteParty(run);
        using var session = store.OpenSession();
        var copy = store.ReadParty()!;
        Assert.Equal(run.AttemptId, copy.AttemptId);
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.Leader, copy.Leader);
        Compare(run.Battle!, copy.Battle!);
        return copy;
    }

    private static void Compare(PartyBattle expected, PartyBattle actual)
    {
        Assert.Equal((expected.Time, expected.Round, expected.ActiveSeat), (actual.Time, actual.Round, actual.ActiveSeat));
        Assert.Equal(expected.Events, actual.Events);
        var left = Assert.Single(expected.Enemies);
        var right = Assert.Single(actual.Enemies);
        Assert.Equal((left.Health, left.Marked, left.Readiness, left.Energy), (right.Health, right.Marked, right.Readiness, right.Energy));
        Assert.Equal(left.Effects.Active, right.Effects.Active);
        for (int i = 0; i < expected.Members.Count; i++)
        {
            var a = expected.Members[i];
            var b = actual.Members[i];
            Assert.Equal((a.Life, a.HeroReadiness, a.Mana, a.Flasks, a.InterruptSpent, a.Charge),
                (b.Life, b.HeroReadiness, b.Mana, b.Flasks, b.InterruptSpent, b.Charge));
            Assert.Equal(a.Wounds.Active, b.Wounds.Active);
            Assert.Equal(a.SinceLastAction.AsEnumerable(), b.SinceLastAction);
        }
    }

    private static PartyBattle Continue(PartyCampaign run, PartyCampaign copy, PartyDecision.Act act)
    {
        var order = new PartyCommand(act.Seat, act.Action);
        var preview = run.Battle!.Preview(order)!;
        Assert.Equal(preview.Events, copy.Battle!.Preview(order)!.Events);
        Assert.True(run.Play(act.Seat, act));
        Assert.True(copy.Play(act.Seat, act));
        Assert.Equal(run.State, copy.State);
        var battle = copy.Battle ?? copy.LastBattle!;
        Compare(run.Battle ?? run.LastBattle!, battle);
        return battle;
    }

    [Fact]
    public void PendingSharedMarkAndForeignDosesSurviveSavingBetweenTiedHeroes()
    {
        var run = MarkKeeper();
        var copy = Reload(run);
        var battle = copy.Battle!;
        Assert.Equal(2, battle.ActiveSeat);
        Assert.Null(battle.Preview(new(2, Command.Interrupt(SkillId.Basic))));
        var doses = battle.Enemies[0].Effects.Active.ToArray();
        Assert.Equal([1, 1, 0, 0], doses.Select(e => e.Owner));
        var harvest = new PartyDecision.Act(2, Command.Attack(SkillId.Harvest));
        var result = Continue(run, copy, harvest);
        var spent = Assert.Single(result.Events, p => p.Event.Kind == EventKind.Harvest);
        Assert.Equal(2, spent.Event.Owner);
        Assert.Equal(doses, spent.Event.Spent);
        Assert.Empty(result.Enemies[0].Effects.Active);
        Assert.False(result.Enemies[0].Marked);
        Assert.All(result.Members, m => Assert.True(m.InterruptSpent));
        Assert.Single(result.Events, p => p.Event.Kind == EventKind.Interrupted);
    }

    [Fact]
    public void TheFallenCasterKeepsCreditAfterReloadAndTheSurvivorsCanWin()
    {
        var run = MarkKeeper();
        const int fallen = 1;
        bool interrupted = false;
        while (run.Battle is { } battle && run.Alive(fallen))
        {
            var act = Choose(battle);
            Assert.True(run.Play(act.Seat, act));
            interrupted |= battle.Events.Any(p => p.Event.Kind == EventKind.Interrupted);
        }
        Assert.True(interrupted);
        var copy = Reload(run);
        Assert.False(copy.Alive(fallen));
        var paused = copy.Battle!;
        Assert.False(paused.Enemies[0].Marked);
        Assert.All(paused.Members, m => Assert.True(m.InterruptSpent));
        var doses = paused.Enemies[0].Effects.Active;
        Assert.Equal(Effects.PoisonCap, doses.Count);
        Assert.All(doses, effect => Assert.Equal(Status.Poison, effect.Kind));
        Assert.Equal([0, 0, 2, 2, fallen, fallen], doses.Select(e => e.Owner));
        Assert.Distinct(doses.Select(e => e.Id));

        int paid = 0;
        while (run.Battle is { } current)
        {
            var act = Choose(current, drink: true);
            Assert.NotEqual(fallen, act.Seat);
            var next = Continue(run, copy, act);
            Assert.Equal(0, next.Members[fallen].Life);
            Assert.Equal(0, next.Members[fallen].HeroReadiness);
            paid += next.Events.Count(p => p.Event is { Kind: EventKind.Ailment, Owner: fallen, Amount: > 0 });
        }
        Assert.Equal(2, paid);
        Assert.Equal(Dungeon.BossInterval, copy.Cleared);
        Assert.True(copy.LastBattle!.Won);
        Assert.False(copy.Alive(fallen));
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.Heroes.Select(h => (h.Health, h.Gold, h.Experience)), copy.Heroes.Select(h => (h.Health, h.Gold, h.Experience)));
    }
}
