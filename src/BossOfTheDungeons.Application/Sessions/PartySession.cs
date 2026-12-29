namespace BossOfTheDungeons.Application.Sessions;

// A caller already holding the save's session lock sends the number of decisions
// it has seen. Retrying a lost reply must never execute the decision twice.
public sealed class PartySession(PartyCampaign run, IPartyStore store)
{
    public RunArchive Archive { get; } = new(store);
    public bool Unsaved { get; private set; }

    public bool Play(int sender, int position, PartyDecision decision)
    {
        if (decision == null || decision.Seat != sender || position < 0 || position > run.History.Count) return false;
        if (position < run.History.Count)
        {
            if (run.History[position] != decision) return false;
            if (Unsaved) Save();
            return true;
        }
        if (Unsaved || !run.Play(sender, decision)) return false;
        Save();
        return true;
    }

    public void Save()
    {
        Unsaved = true;
        store.WriteParty(run);
        Unsaved = false;
        Archive.Update(run);
    }
}
