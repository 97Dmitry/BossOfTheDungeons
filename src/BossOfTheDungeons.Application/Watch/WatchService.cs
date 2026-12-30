using BossOfTheDungeons.Domain.Watch;

namespace BossOfTheDungeons.Application.Watch;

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
