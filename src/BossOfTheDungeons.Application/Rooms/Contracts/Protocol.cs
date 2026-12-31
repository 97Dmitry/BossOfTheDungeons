namespace BossOfTheDungeons.Application.Rooms.Contracts;

public static class RoomProtocol
{
    public const int Version = 7;
}

// The transport accepts only these requests. A choice is a key in the server's
// current menu, never a serialized command, price, sender or game object.
public sealed record JoinRequest(string Name, CharacterClassEnum Class,
    int Protocol = RoomProtocol.Version, int Rules = RulesEdition.Version,
    int Edition = RulesEdition.Party,
    string? Ticket = null, int Seen = 0, TransferStamp? Recovery = null, ModStamp? Mod = null);

public sealed record GameRequest(Guid Attempt, int Generation, int Revision, Guid Id, string Action,
    long Sequence, bool Preview = false);

public sealed record MenuChoice(string Id, string Label)
{
    // Fittings use the existing preview request and never name a payable command.
    public bool PreviewOnly() => Id.StartsWith("fit:", StringComparison.Ordinal);
}

public sealed record RoomView(Guid Attempt, int Generation, int Revision, long Sequence, int Seat,
    string[] Lines, MenuChoice[] Choices, string? Ticket = null, Guid? LastRequest = null, int? LastAppliedAt = null,
    TransferStamp? Offer = null, bool Transferred = false, RoomBattle? Battle = null,
    RoomBattle? FinalBattle = null, ModStamp? Mod = null, string? HallTitle = null, RoomStory? Story = null)
{
    public GameRequest Request(string action, bool preview = false) =>
        new(Attempt, Generation, Revision, Guid.NewGuid(), action, Sequence, preview);
}

public sealed record JournalBlock(int Length, byte[] Bytes)
{
    public const int Limit = 4 * 1024 * 1024;
    public const int Size = 72 * 1024;
}

public interface IHandoffEndpoint
{
    JournalBlock? Download(string connection, TransferStamp stamp, int offset);
    TransferStamp? Ready(string connection, TransferStamp stamp);
    bool Acknowledge(string connection, TransferStamp stamp);
}

public sealed record Reply(bool Accepted, string Message, RoomView? State = null, Guid? Id = null,
    string[]? Preview = null, int? AppliedAt = null);

public interface IPartyEndpoint
{
    event Action<string, RoomView>? Updated;
    Reply Join(string connection, JoinRequest request);
    Reply Send(string connection, GameRequest request);
    void Leave(string connection);
}
