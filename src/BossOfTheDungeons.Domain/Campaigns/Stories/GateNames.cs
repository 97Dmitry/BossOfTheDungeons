namespace BossOfTheDungeons.Domain.Campaigns;

// Replays store chapter and choice IDs so a wording change cannot invalidate a saved run.
public enum StoryChapter { Gates, Bridges, Mines, Cathedral }
public enum StoryChoice { None, Give, Keep, Pass }

public readonly record struct GateNames(StoryChoice Gates, StoryChoice Bridges, StoryChoice Mines, StoryChoice Cathedral)
{
    internal static int Floor(StoryChapter chapter) => chapter switch
    {
        StoryChapter.Gates => 1,
        StoryChapter.Bridges => 5,
        StoryChapter.Mines => 9,
        StoryChapter.Cathedral => 13,
        _ => throw new ArgumentOutOfRangeException(nameof(chapter))
    };

    internal StoryChoice Answer(StoryChapter chapter) => chapter switch
    {
        StoryChapter.Gates => Gates,
        StoryChapter.Bridges => Bridges,
        StoryChapter.Mines => Mines,
        StoryChapter.Cathedral => Cathedral,
        _ => throw new ArgumentOutOfRangeException(nameof(chapter))
    };

    public bool CanChoose(int cleared, Decision.Testimony order) =>
        Enum.IsDefined(order.Chapter) && order.Choice is StoryChoice.Give or StoryChoice.Keep or StoryChoice.Pass &&
        cleared == Floor(order.Chapter) - 1 && Answer(order.Chapter) == StoryChoice.None;

    internal GateNames Choose(Decision.Testimony order) => order.Chapter switch
    {
        StoryChapter.Gates => this with { Gates = order.Choice },
        StoryChapter.Bridges => this with { Bridges = order.Choice },
        StoryChapter.Mines => this with { Mines = order.Choice },
        StoryChapter.Cathedral => this with { Cathedral = order.Choice },
        _ => throw new ArgumentOutOfRangeException(nameof(order))
    };

    // Entering a hall closes the conversation even if the opening blow ends the fight
    // and a return prayer sends the party straight back to camp.
    internal GateNames Depart(int cleared)
    {
        foreach (var chapter in GateStory.Chapters)
            if (cleared == Floor(chapter) - 1 && Answer(chapter) == StoryChoice.None)
                return Choose(new(chapter, StoryChoice.Pass));
        return this;
    }

    public bool Valid(int cleared, CampaignState state)
    {
        foreach (var chapter in GateStory.Chapters)
        {
            int before = Floor(chapter) - 1;
            var choice = Answer(chapter);
            if (!Enum.IsDefined(choice)) return false;
            if (cleared < before && choice != StoryChoice.None) return false;
            if ((cleared > before || cleared == before && state != CampaignState.Camp) && choice == StoryChoice.None)
                return false;
        }
        return true;
    }

    public StoryPage[] Read(int cleared, CampaignState state) => GateStory.Read(this, cleared, state);
}

public sealed partial class Campaign
{
    public GateNames Names { get; private set; }
    public StoryPage[] Story => OnWatch || Hero.InParty ? [] : Names.Read(Cleared, State);

    private bool AnswerAtGate(Decision.Testimony order)
    {
        if (OnWatch || Hero.InParty || !Names.CanChoose(Cleared, order)) return false;
        Names = Names.Choose(order);
        return true;
    }
}
