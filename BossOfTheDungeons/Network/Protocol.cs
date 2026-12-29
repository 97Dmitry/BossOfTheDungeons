using System.Text.Json.Serialization;
using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Network;

// The transport accepts only these requests. A choice is a key in the server's
// current menu, never a serialized command, price, sender or game object.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record JoinRequest(string Name, CharacterClassEnum Class,
    [property: JsonRequired] int Protocol = 2, [property: JsonRequired] int Rules = Replay.CurrentVersion,
    [property: JsonRequired] int Edition = Replay.CurrentRevision,
    string? Ticket = null, int Seen = 0, TransferStamp? Recovery = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record GameRequest(Guid Attempt, int Generation, int Revision, Guid Id, string Action,
    bool Preview = false);

internal sealed record MenuChoice(string Id, string Label);
internal sealed record RoomView(Guid Attempt, int Generation, int Revision, long Sequence, int Seat,
    string[] Lines, MenuChoice[] Choices, string? Ticket = null, Guid? LastRequest = null, int? LastAppliedAt = null,
    TransferStamp? Offer = null, bool Transferred = false);

internal sealed record JournalBlock(int Length, byte[] Bytes)
{
    internal const int Limit = 4 * 1024 * 1024;
    internal const int Size = 72 * 1024;
}

internal interface IHandoffEndpoint
{
    JournalBlock? Download(string connection, TransferStamp stamp, int offset);
    TransferStamp? Ready(string connection, TransferStamp stamp);
    bool Acknowledge(string connection, TransferStamp stamp);
}

internal sealed record Reply(bool Accepted, string Message, RoomView? State = null, Guid? Id = null,
    string[]? Preview = null, int? AppliedAt = null);

internal interface IPartyEndpoint
{
    event Action<string, RoomView>? Updated;
    Reply Join(string connection, JoinRequest request);
    Reply Send(string connection, GameRequest request);
    void Leave(string connection);
}
