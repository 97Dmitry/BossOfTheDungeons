using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Application;

public sealed class WatchAssignmentTests
{
    private static readonly DailyWatch Daily = new(new DateOnly(2026, 12, 29));
    private static readonly string[] Order = [.. Daily.Order.Select(route => route.ToString())];
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static WatchAssignment Assignment(string player = "Дозор") =>
        new(player, Daily.Day, Daily.Seed, Daily.HeroClass.ToString(), Order, DailyWatch.Limit, DailyWatch.BossLife);

    [Theory]
    [InlineData("")]
    [InlineData(" Ива")]
    [InlineData("Ива\nЛис")]
    public void AssignmentRejectsBlankPaddedOrMultilinePlayerNames(string player) =>
        Assert.Throws<InvalidDataException>(() => Assignment(player));

    [Fact]
    public void EveryAdvertisedRuleMustMatchTheLocalRotation()
    {
        void Reject(int seed, string heroClass, string[]? order, int limit = DailyWatch.Limit, int life = DailyWatch.BossLife) =>
            Assert.Throws<InvalidDataException>(() => new WatchAssignment("Ива", Daily.Day, seed, heroClass, order, limit, life));

        string hero = Daily.HeroClass.ToString();
        Reject(Daily.Seed ^ 1, hero, Order);
        Reject(Daily.Seed, hero.ToLowerInvariant(), Order);
        Reject(Daily.Seed, hero, null);
        Reject(Daily.Seed, hero, [.. Order.Reverse()]);
        Reject(Daily.Seed, hero, Order, limit: DailyWatch.Limit + 1);
        Reject(Daily.Seed, hero, Order, life: DailyWatch.BossLife + 1);
    }

    [Fact]
    public void OnlyTheAssignedPlayerCanSubmitTheCompletedAttemptAndRetryWithTheSameIdentity()
    {
        var assignment = Assignment();
        var run = new Expedition(Daily.HeroClass, Daily.Seed, Strategy.Tactical)
            .PlayWatch(Daily, prepare: false, repeatFirstRoute: true);
        Assert.Throws<InvalidDataException>(() => assignment.PrepareSubmission(run.Restart(), Token));
        Assert.Throws<InvalidDataException>(() => Assignment("Ива").PrepareSubmission(run, Token));
        var tomorrow = new DailyWatch(Daily.Day.AddDays(1));
        var other = new WatchAssignment(assignment.Player, tomorrow.Day, tomorrow.Seed, tomorrow.HeroClass.ToString(),
            [.. tomorrow.Order.Select(route => route.ToString())], DailyWatch.Limit, DailyWatch.BossLife);
        Assert.Throws<InvalidDataException>(() => other.PrepareSubmission(run, Token));

        var attempt = assignment.PrepareSubmission(run, Token);
        Assert.Equal(Daily.Day, attempt.Day);
        Assert.Equal(run.AttemptId, attempt.AttemptId);
        Assert.Equal<Decision>(run.History, attempt.Decisions);
        var retry = assignment.PrepareSubmission(run, Token);
        Assert.Equal(attempt.AttemptId, retry.AttemptId);
        Assert.Equal<Decision>(attempt.Decisions, retry.Decisions);
    }

    [Fact]
    public void SubmissionIsFrozenAtTheGuardianAndRejectsLaterDecisions()
    {
        var assignment = Assignment();
        var run = Campaign.Start(assignment.Player, Daily.HeroClass, Daily.Seed);
        var playthrough = new Expedition(Daily.HeroClass, Daily.Seed, Strategy.Tactical).Play();
        foreach (var decision in playthrough.History)
        {
            Assert.True(run.Play(decision));
            if (DailyWatch.Finished(run)) break;
        }
        var attempt = assignment.PrepareSubmission(run, Token);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.Equal(run.History.Count - 1, attempt.Decisions.Length);
        Assert.Throws<InvalidDataException>(() => assignment.PrepareSubmission(run, Token));
    }
}
