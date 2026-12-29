namespace BossOfTheDungeons.Application.Ports;

// The caller owns the session lease. A write may succeed and then throw,
// so the room must be able to read back the durable state.
public interface INetworkJournalStore
{
    // Prepare an empty lobby for its first commit, without publishing a save.
    void PrepareNetwork();
    NetworkJournal? ReadNetwork();
    void WriteNetwork(NetworkJournal journal);
}

public interface IHandoffStore : INetworkJournalStore, IChronicleStore
{
    void CreateNetwork(NetworkJournal journal);
}
