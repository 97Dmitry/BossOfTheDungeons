using BossOfTheDungeons.Application.Watch;

namespace BossOfTheDungeons.Backend.Tests;

public sealed class AdmissionPolicyTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static Submission Request() => new("Сокол", Guid.NewGuid(), Today, [1]);

    [Theory]
    [InlineData(63, 2, Admission.Created)]
    [InlineData(64, 0, Admission.Full)]
    [InlineData(3, 3, Admission.Full)]
    [InlineData(65, 4, Admission.Full)]
    public void EitherDailyQuotaOrPendingLimitBlocksANewAttempt(int total, int pending, Admission expected)
    {
        var entry = Request();
        var result = AdmissionPolicy.Decide(entry, Today, null, new(total, pending));
        Assert.Equal(expected, result.Outcome);
        if (expected == Admission.Created)
            Assert.Equal(new WatchReceipt(entry.Attempt, Today, ReceiptState.Pending, null), result.Receipt);
        else Assert.Null(result.Receipt);
    }

    [Fact]
    public void OnlyAnIdenticalRetryGetsItsReceiptAfterMidnightEvenAtCapacity()
    {
        var entry = Request();
        var receipt = new WatchReceipt(entry.Attempt, Today, ReceiptState.Rejected, null);
        var tomorrow = Today.AddDays(1);
        var full = new SubmissionCounts(64, 3);
        var matchingRetry = new PriorSubmission(receipt, true);
        Assert.Equal(new AdmissionResult(Admission.Duplicate, receipt),
            AdmissionPolicy.Decide(entry, tomorrow, matchingRetry, full));
        Assert.Equal(Admission.Conflict, AdmissionPolicy.Decide(entry, tomorrow, new(receipt, false), full).Outcome);
        Assert.Equal(Admission.Conflict, AdmissionPolicy.Decide(entry with { Day = tomorrow }, tomorrow, matchingRetry, full).Outcome);
        Assert.Equal(Admission.Expired, AdmissionPolicy.Decide(entry, tomorrow, null, full).Outcome);
    }
}
