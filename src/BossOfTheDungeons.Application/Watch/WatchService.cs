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
    Task<string?> AuthenticateAsync(byte[] keyHash, CancellationToken token);
    Task<AdmissionResult> AdmitAsync(Submission entry, DateOnly today, CancellationToken token);
    Task<WatchReceipt?> LookupAsync(string player, Guid attempt, CancellationToken token);
    Task<Standings> LeadersAsync(DateOnly day, int limit, CancellationToken token);
    // The store locks one pending row until both the receipt and ranking are durable.
    Task<VerificationStep> ProcessOneAsync(Func<Submission, WatchScore?> verify, CancellationToken token);
    Task<bool> ReadyAsync(CancellationToken token);
}

public sealed class WatchService(IWatchStore store, TimeProvider clock, Func<byte[], Decision[]> decode)
{
    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
    public DailyWatch Current => new(Today);
    public Task<AdmissionResult> SubmitAsync(Submission entry, CancellationToken token) =>
        store.AdmitAsync(entry, Today, token);
    public Task<WatchReceipt?> ReceiptAsync(string player, Guid attempt, CancellationToken token) =>
        store.LookupAsync(player, attempt, token);
    public Task<Standings> LeadersAsync(DateOnly? day, int limit, CancellationToken token) =>
        store.LeadersAsync(day ?? Today, limit, token);

    public Task<VerificationStep> ProcessNextAsync(CancellationToken token) =>
        store.ProcessOneAsync(entry => Verify(entry, token), token);

    private WatchScore? Verify(Submission entry, CancellationToken token)
    {
        try
        {
            return new DailyWatch(entry.Day).Evaluate(entry.Attempt, decode(entry.Payload), token);
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or
            InvalidOperationException or IndexOutOfRangeException or OverflowException or KeyNotFoundException)
        {
            // Invalid command parameters are terminal, while cancellation and
            // storage errors must escape so PostgreSQL can roll the job back.
            return null;
        }
    }
}
