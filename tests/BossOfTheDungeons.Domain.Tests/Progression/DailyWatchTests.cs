using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class DailyWatchTests
{
    private static readonly DateOnly Start = new(2026, 12, 28);

    [Fact]
    public void RotationIsDeterministicAndUsesEveryClassAndEachNonBossRouteOnce()
    {
        var classes = Enum.GetValues<CharacterClassEnum>();
        var days = Enumerable.Range(0, classes.Length).Select(i => new DailyWatch(Start.AddDays(i))).ToArray();
        Assert.Equal(classes.Order(), days.Select(d => d.HeroClass).Order());
        Assert.Distinct(days.Select(d => d.Seed));
        foreach (var day in days)
        {
            var next = new DailyWatch(day.Day);
            Assert.Equal(day.Seed, next.Seed);
            Assert.Equal(day.Order.ToArray(), next.Order.ToArray());
            Assert.Equal(Route.Boss, day.Order[^1]);
            Assert.Equal([Route.Shelter, Route.Treasury, Route.Altar, Route.Boss], day.Order.Order());
            Assert.DoesNotContain(Route.Secret, day.Order);
        }
    }

    [Fact]
    public void OnlyClearedRecommendedFloorsEarnSealsAndACompletedReplayGivesTheSameResult()
    {
        int victories = 0, losses = 0;
        for (int i = 0; i < 32; i++)
        {
            var watch = new DailyWatch(Start.AddDays(i));
            bool repeat = i % 4 < 2;
            var run = new Expedition(watch.HeroClass, watch.Seed, Strategy.Tactical)
                .PlayWatch(watch, prepare: i % 2 == 0, repeatFirstRoute: repeat);
            if (run.Cleared == 4) victories++;
            if (run.State == CampaignState.Fallen) losses++;
            int seals = Math.Min(3, run.Cleared) - (repeat && run.Cleared >= 2 ? 1 : 0);
            int tempo = run.Cleared == 0 ? 0 : 999 - run.ElapsedTicks;
            var expected = new WatchScore(run.Cleared, seals, run.ElapsedTicks,
                run.Cleared * 10_000 + seals * 1_000 + tempo, run.Cleared + seals);
            Assert.Equal(expected, watch.Score(run));
            Assert.Equal(expected, watch.Evaluate(run.AttemptId, run.History, TestContext.Current.CancellationToken));
            Assert.Null(watch.Evaluate(run.AttemptId, [.. run.History, new Decision.Rest()], TestContext.Current.CancellationToken));
            Assert.Null(watch.Evaluate(run.AttemptId, run.History.SkipLast(1).ToArray(), TestContext.Current.CancellationToken));
            Assert.Throws<ArgumentException>(() => new DailyWatch(watch.Day.AddDays(1)).Score(run));
        }
        Assert.True(victories > 0);
        Assert.True(losses > 0);
    }

    [Fact]
    public void CommandLimitAndCancellationApplyBeforeExecutingUntrustedDecisions()
    {
        var day = new DailyWatch(Start);
        var attempt = Guid.NewGuid();
        Decision[] invalid = [new Decision.Enter(Route.Boss)];
        Assert.Null(day.Evaluate(attempt, invalid, TestContext.Current.CancellationToken));
        Assert.Null(day.Evaluate(Guid.Empty, invalid, TestContext.Current.CancellationToken));
        Assert.Null(day.Evaluate(attempt, [], TestContext.Current.CancellationToken));
        Assert.Null(day.Evaluate(attempt, [null!], TestContext.Current.CancellationToken));
        var canceled = new CancellationToken(canceled: true);
        Assert.Null(day.Evaluate(attempt, new Decision[DailyWatch.Limit + 1], canceled));
        Assert.Throws<OperationCanceledException>(() => day.Evaluate(attempt, invalid, canceled));
    }
}
