namespace BossOfTheDungeons.Infrastructure.Persistence.Model;

// One file contains one campaign. A request can contain several votes, so
// its decisions have their own ordinal within the committed revision.
internal sealed record CampaignRow(Guid Attempt, string Kind, int Version, int Revision, int Seed,
    int PartySize, int? HistoryLength, string? Mode, string? Challenge)
{
    public int Slot { get; init; } = 1;
}

internal sealed record HeroRow(int Seat, Guid Attempt, string Name, string Class);

internal sealed record OwnerRow(Guid Attempt, int Format, int Generation, int Host, string Status,
    string? Transfer, int Revision, string Digest);

internal sealed record CommitRow(int Revision, Guid Attempt, int Seat, Guid RequestId, string ActionId);

internal sealed record DecisionRow(Guid Attempt, int? Revision, int Position, string Payload)
{
    public long Id { get; private set; }
}
