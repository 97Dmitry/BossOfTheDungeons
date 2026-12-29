namespace BossOfTheDungeons.Application.Ports;

// A transfer receipt covers both the committed prefix and the reproduced game.
// The very same canonical encoding must be used at both ends of a handoff.
public interface IJournalIntegrity
{
    string Digest(NetworkJournal journal);
    string TransferDigest(NetworkJournal journal, TransferStamp stamp, PartyCampaign boundary);
}

public interface IJournalFormat : IJournalIntegrity
{
    byte[] Encode(NetworkJournal journal);
    NetworkJournal Decode(byte[] bytes);
}
