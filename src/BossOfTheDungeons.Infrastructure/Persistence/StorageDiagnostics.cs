using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// Local instrumentation only. Tags have bounded cardinality and never contain
// SQL, parameters, player names, attempt identifiers, paths or stack traces.
internal static class StorageDiagnostics
{
    internal const string Name = "BossOfTheDungeons.Storage";
    private static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("botd.storage.duration", "s");

    internal static T Measure<T>(string operation, Func<T> invoke)
    {
        if (!Source.HasListeners() && !Duration.Enabled) return invoke();
        long started = Stopwatch.GetTimestamp();
        using var activity = Source.StartActivity(operation, ActivityKind.Client);
        TagList tags = new() { { "db.system.name", "postgresql" }, { "db.operation.name", operation } };
        try
        {
            return invoke();
        }
        catch (Exception error)
        {
            tags.Add("error.type", error.GetType().Name);
            activity?.SetStatus(ActivityStatusCode.Error);
            throw;
        }
        finally
        {
            foreach (var tag in tags) activity?.SetTag(tag.Key, tag.Value);
            Duration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, tags);
        }
    }
}
