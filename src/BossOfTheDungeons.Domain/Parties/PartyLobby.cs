using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Domain.Parties;

// The caller supplies the seat assigned to the sender. A vote refers to one exact roster.
public sealed class PartyLobby
{
    private readonly PartyMember?[] _roster;
    private readonly bool[] _confirmed;
    private readonly WorkshopStage? _entry;
    public int Seed { get; }
    public int Revision { get; private set; }
    public IReadOnlyList<PartyMember?> Roster { get; }
    public IReadOnlyList<bool> Confirmed { get; }
    public PartyCampaign? Campaign { get; private set; }

    public PartyLobby(int size, int seed, WorkshopStage? entry = null)
    {
        if (size is < 2 or > 4) throw new ArgumentOutOfRangeException(nameof(size));
        Seed = seed;
        _entry = entry;
        _roster = new PartyMember?[size];
        _confirmed = new bool[size];
        Roster = Array.AsReadOnly(_roster);
        Confirmed = Array.AsReadOnly(_confirmed);
    }

    // Only the agreed roster is recorded. Reopening it must not start another attempt.
    public PartyLobby(PartyCampaign campaign) : this(campaign.Roster.Count, campaign.Seed)
    {
        Campaign = campaign;
        for (int i = 0; i < _roster.Length; i++)
        {
            _roster[i] = campaign.Roster[i];
            _confirmed[i] = true;
        }
    }

    private bool CanEdit(int seat) => Campaign == null && seat >= 0 && seat < _roster.Length;

    public bool Choose(int seat, PartyMember hero)
    {
        if (!CanEdit(seat) || hero == null || !Character.ValidName(hero.Name) ||
            !Enum.IsDefined(hero.Class) || _roster[seat] == hero) return false;
        _roster[seat] = hero;
        ResetVotes();
        return true;
    }

    private void ResetVotes()
    {
        Revision++;
        Array.Clear(_confirmed);
    }

    private bool CanVote(int seat, int revision) => CanEdit(seat) && revision == Revision &&
        _roster.All(hero => hero != null);

    public bool Decline(int seat, int revision)
    {
        if (!CanVote(seat, revision)) return false;
        ResetVotes();
        return true;
    }

    public bool Confirm(int seat, int revision)
    {
        if (!CanVote(seat, revision) || _confirmed[seat]) return false;
        _confirmed[seat] = true;
        if (_confirmed.All(v => v))
            Campaign = PartyCampaign.Start(_roster.Select(hero => hero!).ToArray(), Seed, entry: _entry);
        return true;
    }
}
