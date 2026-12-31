namespace BossOfTheDungeons.Application.Ports;

// Only Id and Label leave the host. A posted ID is resolved against a fresh
// projection for this seat and revision before passing a decision to the domain.
public sealed record BoardChoice
{
    public string Id { get; init; }
    public string Label { get; }
    internal PartyDecision Decision { get; }
    public BoardChoice(string id, string label, PartyDecision decision) => (Id, Label, Decision) = (id, label, decision);
    public PartyDecision ToDecision() => Decision;
}

public interface IPartyBoard
{
    (string[] Lines, MenuChoice[] Choices) Present(IEnumerable<RoomSection> sections);
    string[] Describe(PartyCampaign run, int seat, int bagPage, string? section);
    IReadOnlyList<MenuChoice> Sections(PartyCampaign run, int seat, int bagPage, string? section);
    int LastBagPage(Character hero);
    IReadOnlyList<BoardChoice> Choices(PartyCampaign run, int seat, int bagPage, string? section);
    string[]? Preview(PartyCampaign run, int seat, BoardChoice choice, int bagPage, string? section);
    IReadOnlyList<MenuChoice> Fittings(PartyCampaign run, int seat, string? section);
    string[]? FittingPreview(PartyCampaign run, int seat, string? section, string id);
}
