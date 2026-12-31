using System.Globalization;

namespace BossOfTheDungeons.Application.Rooms.Contracts;

// Only the visible scene crosses the wire. The host keeps the choices and
// resolves a menu key against the leader's current section and revision.
public sealed record RoomStory(StoryChapter Chapter, StoryMood Mood, string Title, string Speaker,
    string Inscription, string Dialogue, string Summary, string? Ending, bool Voting)
{
    public const string Section = "names";

    public static string AnswerKey(Decision.Testimony order) => $"name:{order.Chapter}:{order.Choice}";

    public string? Consequence(string actionId) =>
        !Voting && Ending == null && Enum.IsDefined(Chapter) && actionId.StartsWith("name:", StringComparison.Ordinal)
            ? GateStory.OptionsFor(Chapter).FirstOrDefault(o => AnswerKey(o.Order) == actionId)?.Consequence
            : null;

    public static string PageKey(StoryPage page) => $"story.{page.Chapter}.{page.Moment}";

    public static bool IsSection(string? key) =>
        key == Section || key?.StartsWith("story.", StringComparison.Ordinal) == true;

    public static bool CanRead(PartyCampaign run) =>
        run.CurrentHall == null && run.Pending == null &&
        run.State is CampaignState.Camp or CampaignState.Crowned or CampaignState.Completed or CampaignState.Fallen;

    public static StoryPage? Select(StoryPage[] pages, string section)
    {
        if (section == Section) return pages.LastOrDefault();
        return pages.SelectMany(p => p.Conversation()).FirstOrDefault(p => PageKey(p) == section);
    }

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
        if (!voting && !CanRead(run)) return null;
        var page = section switch
        {
            _ when voting => run.Story[^1],
            null when run.State != CampaignState.Camp => run.Story[0],
            { } key when IsSection(key) => Select(run.Story, key),
            _ => null
        };
        if (page == null) return null;
        return new(page.Chapter, page.Mood, page.Title, page.Speaker, page.Inscription,
            page.Dialogue, page.Summary, page.Ending, voting);
    }
}
