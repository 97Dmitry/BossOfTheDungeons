using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class WellWatchTests
{
    private static readonly DailyWatch Daily = new(new DateOnly(2026, 12, 29));
    private static readonly WatchAssignment Assignment = new("Дозор", Daily.Day, Daily.Seed, Daily.HeroClass.ToString(),
        [.. Daily.Order.Select(route => route.ToString())], DailyWatch.Limit, DailyWatch.BossLife);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // This rotation has a well in an ordinary campaign. Even after paying, every
    // remaining decision in the winning watch journal is still legal there.
    private static (Campaign Completed, Campaign Ordinary) SameDay()
    {
        var completed = new Expedition(Daily.HeroClass, Daily.Seed, Strategy.Tactical)
            .PlayWatch(Daily, prepare: true, repeatFirstRoute: false);
        Assert.Equal(DailyWatch.Target, completed.Cleared);
        var ordinary = completed.Restart();
        foreach (var decision in completed.History)
        {
            if (ordinary.Cleared == 2 && decision is Decision.Enter) break;
            Assert.True(ordinary.Play(decision));
        }
        Assert.NotNull(ordinary.Cache);
        Assert.False(DailyWatch.Finished(ordinary));
        Assignment.ValidateSlot(ordinary);
        return (completed, ordinary);
    }

    [Fact]
    public async Task TheCompletedWatchEndsBeforeTheTravellerEvenAfterReload()
    {
        var (completed, _) = SameDay();
        var store = new MemoryCampaignStore();
        store.Write(completed);
        var run = store.Read()!;
        Assert.NotNull(run.Trade);
        Daily.Bind(run);
        Assert.Null(run.Trade);
        Assert.False(run.Play(new Decision.Bargain(true)));
        Assert.False(run.Play(new Decision.Bargain(false)));
        Assert.Equal(VerificationStep.Verified, await VerifyAsync(run));

        var extended = store.Read()!;
        Assert.True(extended.Play(new Decision.Bargain(false)));
        Assert.False(Daily.Matches(extended));
        Assert.Throws<InvalidDataException>(() => Assignment.ValidateSlot(extended));
        Assert.Equal(VerificationStep.Rejected, await VerifyAsync(extended));
    }

    [Fact]
    public void RebindingInsideTheThirdHallDoesNotInventAnImplicitRefusal()
    {
        var (completed, run) = SameDay();
        Daily.Bind(run);
        Assert.True(run.Play(completed.History[run.History.Count]));
        Assert.NotNull(run.Battle);
        Assert.Null(run.CacheResult);

        var store = new MemoryCampaignStore();
        store.Write(run);
        var restored = store.Read()!;
        Assignment.ValidateSlot(restored);
        Daily.Bind(restored);
        Assert.Null(restored.CacheResult);
        Assert.Equal<Decision>(run.History, restored.History);
    }

    [Fact]
    public void BindingANewOrRestoredAttemptDisablesTheWellWithoutRecordingARefusal()
    {
        var (completed, ordinary) = SameDay();
        var fresh = ordinary.Restart();
        Daily.Bind(fresh);
        foreach (var decision in ordinary.History) Assert.True(fresh.Play(decision));
        Assert.Null(fresh.Cache);

        var store = new MemoryCampaignStore();
        store.Write(fresh);
        var restored = store.Read()!;
        Assignment.ValidateSlot(restored);
        Daily.Bind(restored);
        Assert.Null(restored.Cache);
        Assert.False(restored.Play(new Decision.Cache(true)));
        Assert.False(restored.Play(new Decision.Cache(false)));
        Assert.Equal<Decision>(ordinary.History, restored.History);
        Assert.NotNull(ordinary.Cache);
        foreach (var decision in completed.History.Skip(ordinary.History.Count))
            Assert.True(restored.Play(decision));
        Assert.Null(restored.CacheResult);
        Assert.Equal(Daily.Score(completed), Daily.Score(restored));
        Assert.Equal<Decision>(completed.History, Assignment.PrepareSubmission(restored, Token).Decisions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AWellDecisionBeforeTheGuardianInvalidatesBothSlotAndServerSubmission(bool open)
    {
        var (completed, altered) = SameDay();
        int insertion = altered.History.Count;
        Assert.True(altered.Play(new Decision.Cache(open)));
        Assert.False(DailyWatch.Finished(altered));
        Assert.Throws<InvalidDataException>(() => Assignment.ValidateSlot(altered));
        Assert.Throws<InvalidDataException>(() => Daily.Bind(altered));

        foreach (var decision in completed.History.Skip(insertion)) Assert.True(altered.Play(decision));
        Assert.Equal(DailyWatch.Target, altered.Cleared);
        Assert.True(altered.History.Count < DailyWatch.Limit);
        Assert.Equal<Decision>(completed.History, altered.History.Where(d => d is not Decision.Cache));
        Assert.Throws<InvalidDataException>(() => Assignment.ValidateSlot(altered));
        Assert.Throws<InvalidDataException>(() => Assignment.PrepareSubmission(altered, Token));
        Assert.Equal(VerificationStep.Verified, await VerifyAsync(completed));
        Assert.Equal(VerificationStep.Rejected, await VerifyAsync(altered));
    }

    private static Task<VerificationStep> VerifyAsync(Campaign run)
    {
        var entry = new Submission(run.Hero.Name, run.AttemptId, Daily.Day, DecisionCodec.Encode(run.History));
        Assert.Equal<Decision>(run.History, DecisionCodec.Decode(entry.Payload));
        var service = new WatchService(new PendingAttempt(entry), TimeProvider.System, DecisionCodec.Decode);
        return service.ProcessNextAsync(Token);
    }

    private sealed class PendingAttempt(Submission entry) : IWatchStore
    {
        public Task<VerificationStep> ProcessOneAsync(Func<Submission, WatchScore?> verify, CancellationToken token) =>
            Task.FromResult(verify(entry) == null ? VerificationStep.Rejected : VerificationStep.Verified);

        public Task<AdmissionResult> AdmitAsync(Submission submission, DateOnly today, CancellationToken token) =>
            throw new NotSupportedException();
        public Task<WatchReceipt?> LookupAsync(string player, Guid attempt, CancellationToken token) =>
            throw new NotSupportedException();
        public Task<Standings> LeadersAsync(DateOnly day, int limit, CancellationToken token) =>
            throw new NotSupportedException();
    }
}
