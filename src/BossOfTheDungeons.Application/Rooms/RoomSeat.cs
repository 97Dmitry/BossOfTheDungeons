using System.Security.Cryptography;

namespace BossOfTheDungeons.Application.Rooms;

// A seat survives a dropped connection. None of its UI state or credentials
// belongs in the replayable party roster.
internal sealed class RoomSeat
{
    public string? Connection { get; private set; }
    public string? Ticket { get; private set; }
    public bool Resumed { get; set; }
    public RoomSignal? Signal { get; set; }
    public int BagPage { get; private set; }
    public string? Section { get; private set; }
    public long Sequence { get; private set; }

    public void Attach(string connection, bool allowReturn)
    {
        Connection = connection;
        Ticket = allowReturn ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) : null;
    }

    public void Disconnect()
    {
        Connection = null;
        Signal = null;
        Section = null;
        Resumed = false;
    }

    public void RevokeReturn() => Ticket = null;
    public void Publish(long sequence) => Sequence = sequence;

    public void OpenSection(string? section, long sequence)
    {
        Section = section;
        Publish(sequence);
    }

    public void Browse(int page, long sequence)
    {
        BagPage = page;
        Publish(sequence);
    }

    public void CloseSection(bool resetBag = false)
    {
        Section = null;
        if (resetBag) BagPage = 0;
    }
}
