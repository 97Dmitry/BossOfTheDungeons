using BossOfTheDungeons.Domain.Watch;

namespace BossOfTheDungeons.Application.Watch;

public enum ReceiptState { Pending, Verified, Rejected, Failed }
public enum VerificationStep { Empty, Verified, Rejected, Deferred, Failed }
public enum Admission { Created, Duplicate, Conflict, Expired, Full, Disabled }
public sealed record WatchReceipt(Guid Attempt, DateOnly Day, ReceiptState State, WatchScore? Score);
public sealed record Entry(string Player, int Points, int Floors, int Seals, int Ticks, int Damage);
public sealed record Standings(DateOnly Day, int Participants, int Damage, IReadOnlyList<Entry> Leaders);
public sealed record Submission(string Player, Guid Attempt, DateOnly Day, byte[] Payload);
public sealed record AdmissionResult(Admission Outcome, WatchReceipt? Receipt = null);

public interface IWatchStore
{
    Task<AdmissionResult> AdmitAsync(Submission entry, DateOnly today, CancellationToken token);
    Task<WatchReceipt?> LookupAsync(string player, Guid attempt, CancellationToken token);
    Task<Standings> LeadersAsync(DateOnly day, int limit, CancellationToken token);
    // The store locks one pending row until both the receipt and ranking are durable.
    Task<VerificationStep> ProcessOneAsync(Func<Submission, WatchScore?> verify, CancellationToken token);
}
