namespace BossOfTheDungeons.Application.Ports;

public sealed class SavedRun
{
    public Campaign? Solo { get; }
    public PartyCampaign? Party { get; }
    public NetworkJournal? Network { get; }

    public SavedRun(Campaign solo) => Solo = solo;

    public SavedRun(NetworkJournal journal)
    {
        Network = journal;
        Party = journal.Restore();
    }
}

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
