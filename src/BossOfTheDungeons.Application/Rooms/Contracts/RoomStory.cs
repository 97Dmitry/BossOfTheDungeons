using System.Globalization;

namespace BossOfTheDungeons.Application.Rooms.Contracts;

// Only the visible scene crosses the wire. The host keeps the choices and
// resolves a menu key against the leader's current section and revision.
public sealed record RoomStory(StoryChapter Chapter, StoryMood Mood, string Title, string Speaker,
    string Inscription, string Dialogue, string Summary, string? Ending, bool Voting)
{
    public const string Section = "names";

    public bool Valid() => Enum.IsDefined(Chapter) && Enum.IsDefined(Mood) &&
        Text(Title) && Text(Speaker) && Text(Inscription) && Text(Dialogue) && Text(Summary) &&
        (Ending == null || !Voting && Text(Ending));

    private static bool Text(string value) => value is { Length: > 0 and <= 512 } &&
        value.All(c => char.GetUnicodeCategory(c) is not (UnicodeCategory.Control
            or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator));

    internal static RoomStory? Capture(PartyCampaign? run, string? section)
    {
        if (run == null || run.CurrentHall != null || run.Battle != null) return null;
        bool voting = run.Pending?.Decision is PartyDecision.Propose { Action: Decision.Testimony };
        bool epilogue = run.State is CampaignState.Fallen or CampaignState.Crowned or CampaignState.Completed;
        if (!voting && (run.Pending != null || !epilogue && section != Section)) return null;
        var pages = run.Story;
        var page = epilogue ? pages[0] : pages[^1];
        return new(page.Chapter, page.Mood, page.Title, page.Speaker, page.Inscription,
            page.Dialogue, page.Summary, page.Ending, voting);
    }
}
