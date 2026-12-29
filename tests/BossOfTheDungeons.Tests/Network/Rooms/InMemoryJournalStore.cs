namespace BossOfTheDungeons.Tests.Network;

internal sealed class InMemoryJournalStore(Func<NetworkJournal?> read, Action<NetworkJournal> write)
    : INetworkJournalStore
{
    public void PrepareNetwork() { }
    public NetworkJournal? ReadNetwork() => read();
    public void WriteNetwork(NetworkJournal journal) => write(journal);
}
