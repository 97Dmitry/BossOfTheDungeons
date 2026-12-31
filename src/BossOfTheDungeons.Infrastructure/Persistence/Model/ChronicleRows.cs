namespace BossOfTheDungeons.Infrastructure.Persistence.Model;

// The archive outlives the active campaign. Counts let the reader distinguish
// an empty collection from a lost row, including the last row in an ordered list.
internal sealed record ChronicleRow(int Version, int Attempts, int Records, int Discoveries)
{
    public int Slot { get; init; } = 1;
}

internal sealed record AttemptRow(int Position, Guid Id, string Start, string Name, string Path, int Decisions,
    int Ticks, int Cleared, int Crowns, int Seals, string State, string? Names, int Returns, int HostGeneration, bool Transferred);

internal sealed record BestTimeRow(int Position, string Group, Guid Id, string Name,
    string Path, int Ticks, string Map, string Talents);

internal sealed record DiscoveryRow(string Category, string Value);
