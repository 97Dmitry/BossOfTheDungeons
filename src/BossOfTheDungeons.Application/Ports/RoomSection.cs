namespace BossOfTheDungeons.Application.Ports;

// The room decides which controls a seat can use. The presenter receives
// only the keys it may display, never a connection, return ticket or journal.
public abstract record RoomSection
{
    private RoomSection() { }

    public sealed record Warning(bool Stopped, string? Message) : RoomSection;
    public sealed record Admission(PartyMember Member, string Code, string Allow, string Deny) : RoomSection;
    public sealed record Lobby(IReadOnlyList<PartyMember?> Roster, IReadOnlyList<bool> Confirmed,
        string? Ready, string? Reset) : RoomSection;
    public sealed record Host(string Name, int Generation, Guid Attempt) : RoomSection;
    public sealed record Applied(string Actor, int Revision, string? Action) : RoomSection;
    public sealed record Field(string[] Lines, string[] Absent) : RoomSection;
    public sealed record Pause(string[] Ready, string? Resume) : RoomSection;
    public sealed record Vote(string? Confirm, string? Decline) : RoomSection;
    public sealed record Actions(string? Back, string? PreviousPage, string? NextPage,
        MenuChoice[] Sections, MenuChoice[] Choices) : RoomSection;
    public sealed record TransferTargets((string Key, string Name)[] Targets) : RoomSection;
    public sealed record Offering(string Name, int Revision, string? Receive, string? Cancel) : RoomSection;
    public sealed record Transferred(string Name, int Generation, string? Recover) : RoomSection;
}
