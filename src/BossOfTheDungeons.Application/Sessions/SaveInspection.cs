namespace BossOfTheDungeons.Application.Sessions;

/// <summary>Validate the complete replay and its independent chronicle under the same lease.</summary>
public sealed record SaveInspection(int PartySize, int Decisions, int? NetworkRevision, int Attempts, int Records)
{
    public static SaveInspection Check(ICampaignStore store)
    {
        using var session = store.OpenSession();
        return InspectOpenSession(store);
    }

    public static SaveInspection InspectOpenSession(ICampaignStore store)
    {
        var run = store.ReadForReview() ?? throw new InvalidDataException("Нет сохранённого похода.");
        var book = store.ReadChronicle();
        return new(run.Party?.Roster.Count ?? 1, run.Party?.History.Count ?? run.Solo!.History.Count,
            run.Network?.Revision, book.Attempts.Length, book.Records.Length);
    }
}
