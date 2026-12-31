using static BossOfTheDungeons.Tests.Simulation.PartyTactics;

namespace BossOfTheDungeons.Tests.Simulation;

// Pair every opening on the same roster, floor and seed. A declined offer
// must not perturb the bot's later choices, enemy actions or random stream.
public sealed class BraceComparisonTests(ITestOutputHelper output)
{
    private enum Opening { Normal, Decline, Guard, Brace }
    private sealed record Result(bool Won, int Fallen, int Flasks, int Actions, int Life);

    private static Result Fight(PartyMember[] roster, int seed, Opening opening)
    {
        var run = PartyCampaign.Start(roster, seed);
        Assert.True(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        var entry = run.Pending!;
        foreach (int i in entry.Required) Assert.True(run.Play(new PartyDecision.Confirm(i, entry.Number)));

        int actor = run.Battle!.ActiveSeat!.Value;
        int partner = (actor + 1) % roster.Length;
        if (opening == Opening.Guard)
            Assert.True(run.Play(new PartyDecision.Act(actor, Command.Guard)));
        if (opening is Opening.Decline or Opening.Brace)
        {
            var offer = new PartyDecision.Brace(actor, partner);
            Assert.NotNull(run.Preview(offer));
            Assert.True(run.Play(offer));
            int number = run.Pending!.Number;
            Assert.True(run.Play(opening == Opening.Decline
                ? new PartyDecision.Decline(partner, number)
                : new PartyDecision.Confirm(partner, number)));
        }
        int flasks = 0;
        while (run.Battle is { } battle)
        {
            var move = Move(battle);
            if (move.Action.Kind == ActionKind.Flask) flasks++;
            Assert.True(run.Play(move));
        }
        var end = run.LastBattle!;
        return new(end.Won, end.Members.Count(m => m.Life == 0), flasks,
            end.Members.Sum(m => m.HeroActions), end.Members.Sum(m => m.Life));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void DecliningJointDefenceLeavesTheTreasuryBattleUnchanged(int size)
    {
        var results = Enum.GetValues<Opening>().ToDictionary(o => o, _ => new List<Result>());
        foreach (var team in Teams)
        {
            var roster = team.Take(size).Select((kind, i) => new PartyMember($"Герой {i + 1}", kind)).ToArray();
            foreach (int seed in Enumerable.Range(81000, 32))
                foreach (var (opening, series) in results)
                    series.Add(Fight(roster, seed, opening));
        }
        Assert.Equal(128, results[Opening.Normal].Count);
        Assert.Equal(results[Opening.Normal].ToArray(), results[Opening.Decline].ToArray());
        foreach (var (opening, series) in results)
            output.WriteLine($"{size} {opening}: won {series.Count(r => r.Won)}, fallen {series.Sum(r => r.Fallen)}, " +
                $"flasks {series.Sum(r => r.Flasks)}, actions {series.Sum(r => r.Actions)}, life {series.Sum(r => r.Life)}");
    }
}
