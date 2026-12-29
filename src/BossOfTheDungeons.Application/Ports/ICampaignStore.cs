namespace BossOfTheDungeons.Application.Ports;

public sealed record SavedRun(Campaign? Solo = null, PartyCampaign? Party = null, NetworkJournal? Network = null);

public interface IChronicleStore
{
    string Location { get; }
    RunBook ReadChronicle();
    void WriteChronicle(RunBook book);
    SavedRun? ReadForReview();
}

public interface ICampaignStore : IChronicleStore
{
    IDisposable OpenSession();
    Campaign? Read();
    void Write(Campaign run);
}

public interface IPartyStore : IChronicleStore
{
    void WriteParty(PartyCampaign run);
}
