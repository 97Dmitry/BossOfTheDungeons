using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal enum Screen
{
    Classes, Camp, Gear, Talents, Battle, Log, Loot, Victory, Defeat, Replace, Error,
    Inspect, Crowned, Completed, Crossroads, Skills, Forge, Shop, Hero, Path,
    Contracts, Atlas, Trial, Review, Archive, Confirmation, Cache, Bargain, Story, PracticeResult,
    PartyPractice, PartyNotes, PartyComparison, PartyResult
}

// Only the selected branch is built. No screen keeps a journal or resolves a decision.
internal sealed record Sheet(Screen Screen, string Title, IReadOnlyList<Choice> Rows, int Selected = 0, int FitPage = 0);

internal sealed record Choice(string Name, string Detail, string? Blocked = null,
    Decision? Order = null, Forecast? Forecast = null, string Hint = "",
    Func<Sheet>? Open = null, Func<int, Choice>? Adjust = null, string? Confirmation = null,
    PlayedTurn? Replay = null, Character? ReplayHero = null)
{
    public Action? OnAccept { get; init; }
    public PracticePoint? Practice { get; init; }
    public PartyPracticePoint? PartyPoint { get; init; }
    public SkillId? PageSkill { get; init; }
    public FacetPreview? Facet { get; init; }
    public Fitting? Fitting { get; init; }
    public bool SharedSlot { get; init; }
    public CampSite? Site { get; init; }
    public StoryPage? Story { get; init; }
    public (int Index, int Count)? Conversation { get; init; }
    public bool ProposesAnswer { get; init; }
    public Crossing? Crossing => Hall?.Visit;
    public Dungeon? Hall { get; init; }

    public static Choice Cycle<T>(IReadOnlyList<T> values, int initial, string hint, Func<T, Choice> show)
    {
        Choice At(int index)
        {
            var row = show(values[index]);
            if (values.Count == 1) return row;
            return row with
            {
                Hint = hint,
                Adjust = delta => At((index + delta % values.Count + values.Count) % values.Count)
            };
        }
        return At(initial);
    }
}
