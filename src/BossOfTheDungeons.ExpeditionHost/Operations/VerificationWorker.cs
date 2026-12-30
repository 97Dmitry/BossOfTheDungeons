using System.Diagnostics;
using System.Diagnostics.Metrics;
using BossOfTheDungeons.Application.Watch;

namespace BossOfTheDungeons.ExpeditionHost.Operations;

internal sealed record VerificationOptions(int Parallelism);

internal sealed class VerificationWorker(WatchService service, ILogger<VerificationWorker> log,
    TimeProvider clock, VerificationOptions options) : BackgroundService
{
    internal const string MeterName = "BossOfTheDungeons.Watch";
    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Processed = Meter.CreateCounter<long>("watch.verifications");
    private static readonly Histogram<double> Time = Meter.CreateHistogram<double>("watch.transaction.duration", "s");

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(Enumerable.Range(0, options.Parallelism).Select(_ => Consume(stoppingToken)));

    private async Task Consume(CancellationToken stop)
    {
        int delay = 250;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                long start = Stopwatch.GetTimestamp();
                var step = await service.ProcessNextAsync(stop);
                delay = 250;
                if (step != VerificationStep.Empty)
                {
                    if (step is VerificationStep.Deferred or VerificationStep.Failed)
                        log.LogError("Unexpected replay verification failure ({Step})", step);
                    Processed.Add(1, new KeyValuePair<string, object?>("outcome", step.ToString()));
                    Time.Record(Stopwatch.GetElapsedTime(start).TotalSeconds);
                    continue;
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                // SQL errors may contain sensitive details. Retain the job for retry.
                log.LogError("Verification transaction rolled back ({ErrorType})", error.GetType().Name);
                Processed.Add(1, new KeyValuePair<string, object?>("outcome", "rollback"));
                delay = Math.Min(15_000, delay * 2);
            }
            await Task.Delay(TimeSpan.FromMilliseconds(delay), clock, stop);
        }
    }
}
