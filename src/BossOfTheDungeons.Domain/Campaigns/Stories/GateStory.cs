namespace BossOfTheDungeons.Domain.Campaigns;

public enum StoryMood { Waiting, Relief, Grief }
public enum StoryMoment { Meeting, Answer, Return, Ending }

public sealed record StoryOption(string Label, string Consequence, Decision.Testimony Order);

public sealed record StoryPage(StoryChapter Chapter, int Floor, string Title, string Speaker,
    string Inscription, string Dialogue, string Summary, string? Ending, StoryOption[] Options)
{
    public StoryChoice Choice { get; init; }
    public StoryMood Mood { get; init; }
    public StoryMoment Moment { get; init; }
    internal StoryPage? Previous { get; init; }

    public string Caption => Moment switch
    {
        StoryMoment.Meeting => "Первая встреча",
        StoryMoment.Answer => "Ответ",
        StoryMoment.Return => "После боя",
        StoryMoment.Ending => "Развязка",
        _ => throw new ArgumentOutOfRangeException(nameof(Moment))
    };

    public StoryPage[] Conversation()
    {
        Stack<StoryPage> pages = new();
        for (StoryPage? page = this; page != null; page = page.Previous)
            pages.Push(page);
        return [.. pages];
    }
}

public static partial class GateStory
{
    internal static readonly ImmutableArray<StoryChapter> Chapters = [.. Enum.GetValues<StoryChapter>()];

    private sealed record Fate(string Inscription, string Line, string Scene, StoryMood Mood);
    private sealed record Path(string Label, string Consequence, string Summary, string Inscription,
        string Answer, string NextVisit, Fate Crown, Fate Loss);
    private sealed record Meeting(string Title, string Speaker, string Inscription, string Discovery,
        string Question, Path Give, Path Keep, Path Pass)
    {
        public Path Branch(StoryChoice choice) => choice switch
        {
            StoryChoice.Give => Give,
            StoryChoice.Keep => Keep,
            StoryChoice.Pass => Pass,
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        };
    }

    private static Meeting MeetingFor(StoryChapter chapter) => chapter switch
    {
        StoryChapter.Gates => Nails,
        StoryChapter.Bridges => Ferry,
        StoryChapter.Mines => Lamp,
        StoryChapter.Cathedral => Key,
        _ => throw new ArgumentOutOfRangeException(nameof(chapter))
    };

    public static string Label(Decision.Testimony order) => MeetingFor(order.Chapter).Branch(order.Choice).Label;

    public static StoryOption[] OptionsFor(StoryChapter chapter)
    {
        var meeting = MeetingFor(chapter);
        StoryOption Offer(StoryChoice id)
        {
            var path = meeting.Branch(id);
            return new(path.Label, path.Consequence, new(chapter, id));
        }
        return [Offer(StoryChoice.Give), Offer(StoryChoice.Keep), Offer(StoryChoice.Pass)];
    }

    internal static StoryPage[] Read(GateNames answers, int cleared, CampaignState state)
    {
        List<StoryPage> pages = [];
        foreach (var chapter in Chapters)
        {
            int floor = GateNames.Floor(chapter);
            if (cleared < floor - 1) break;
            var meeting = MeetingFor(chapter);
            var choice = answers.Answer(chapter);
            var question = new StoryPage(chapter, floor, meeting.Title, meeting.Speaker, meeting.Inscription,
                meeting.Question, meeting.Discovery, null, []);
            if (choice == StoryChoice.None && state == CampaignState.Camp && cleared == floor - 1)
            {
                pages.Add(question with { Options = OptionsFor(chapter) });
                continue;
            }

            var path = meeting.Branch(choice == StoryChoice.None ? StoryChoice.Pass : choice);
            var page = question with
            {
                Previous = question,
                Moment = StoryMoment.Answer,
                Choice = choice,
                Inscription = path.Inscription,
                Dialogue = path.Answer,
                Summary = path.Summary
            };
            if (cleared >= floor)
                page = page with { Previous = page, Moment = StoryMoment.Return, Dialogue = path.NextVisit };

            // Once the bell falls, even a later death in the Echo cannot undo the ending.
            var fate = cleared >= Dungeon.CampaignDepth ? path.Crown : state == CampaignState.Fallen ? path.Loss : null;
            if (fate != null)
                page = page with
                {
                    Previous = page,
                    Moment = StoryMoment.Ending,
                    Inscription = fate.Inscription,
                    Dialogue = fate.Line,
                    Ending = fate.Scene,
                    Mood = fate.Mood
                };
            pages.Add(page);
        }
        return [.. pages];
    }
}
