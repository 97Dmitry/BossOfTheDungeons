namespace BossOfTheDungeons.Application.Watch;

public sealed record PriorSubmission(WatchReceipt Receipt, bool SamePayload);
public readonly record struct SubmissionCounts(long Total, long Pending);

public static class AdmissionPolicy
{
    private const int DailyLimit = 64;
    private const int PendingLimit = 3;

    // Evaluate a single account snapshot under the store's lock. A retry of an
    // accepted submission remains idempotent after midnight or at either limit.
    public static AdmissionResult Decide(Submission entry, DateOnly today, PriorSubmission? prior, SubmissionCounts counts)
    {
        if (prior != null)
            return prior.Receipt.Day == entry.Day && prior.SamePayload
                ? new(Admission.Duplicate, prior.Receipt) : new(Admission.Conflict);
        if (entry.Day != today) return new(Admission.Expired);
        if (counts.Total >= DailyLimit || counts.Pending >= PendingLimit) return new(Admission.Full);
        return new(Admission.Created, new(entry.Attempt, entry.Day, ReceiptState.Pending, null));
    }
}
