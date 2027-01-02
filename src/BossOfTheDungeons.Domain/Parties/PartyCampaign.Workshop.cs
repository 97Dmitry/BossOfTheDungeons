using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Domain.Parties;

public sealed partial class PartyCampaign
{
    public WorkshopStage? CurrentHall { get; private set; }
    public WorkshopProgress WorkshopProgress { get; private set; }
    public WorkshopLabel? LastRewardInfo { get; private set; }
    private CampaignState? _workshopState;
    private int _workshopCleared;

    private void EnterWorkshop(WorkshopStage hall)
    {
        if (CurrentHall == null)
        {
            WorkshopProgress = new WorkshopProgress(hall.Budget);
            foreach (var hero in Heroes) hero.BeginWorkshop(hall.Budget);
        }
        CurrentHall = hall;
        Begin(hall.Encounter.CreateRoom(), Prayer.None, null);
        // The first entrance belongs to the confirmed roster, not to an action.
        if (History.Count == 0) _battleDecision = 0;
    }

    private void FinishWorkshop(PartyBattle battle)
    {
        if (battle.Won) _workshopCleared++;
        _workshopState = battle.Won ? CampaignState.Crossroads : CampaignState.Fallen;
    }

    // Only the last vote commits the choice. The host resolves the reward
    // and destination from the pinned graph, never from a guest's message.
    private void TakePassage(PartyDecision.Passage decision)
    {
        var exit = CurrentHall!.Exits.Single(e => e.Id == decision.ExitId);
        WorkshopProgress = WorkshopProgress.After(exit.Talent)
            ?? throw new InvalidOperationException("Выход закрыт для отряда.");
        LastRewardInfo = exit.RewardInfo;
        Array.Clear(_lastRewards);
        foreach (int seat in Living)
        {
            if (exit.Talent is { } talent)
                Heroes[seat].LearnWorkshop(talent.Effect, WorkshopProgress.Remaining);
            exit.Reward.Grant(Heroes[seat]);
            _lastRewards[seat] = exit.Reward;
        }
        if (exit.Next == null) _workshopState = CampaignState.Victory;
        else EnterWorkshop(exit.Next);
    }
}
