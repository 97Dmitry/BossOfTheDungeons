using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Application.Workshop;

// Keep the exact pack that was compiled on entry. Only accepted inputs,
// never forecasts or reward amounts, become replay decisions.
public sealed class WorkshopRun(HallPack pack, int seed)
{
    private readonly WorkshopTrial _trial = new(seed, Encounter(pack.Start), pack.Budget);
    private readonly List<WorkshopStep> _steps = [];
    public HallPack Pack { get; } = pack;
    public int Seed { get; } = seed;
    public Hall Current { get; private set; } = pack.Start;
    public Character Hero => _trial.Hero;
    public WorkshopProgress Progress => _trial.Progress;
    public Battle Battle => _trial.Battle;
    public PlayedTurn? LastAction => _trial.LastAction;
    public Rewards? LastReward => _trial.LastReward;
    public WorkshopLabel? LastRewardInfo { get; private set; }
    public bool Finished => _trial.Finished;
    public WorkshopJournal Journal => new(Pack.Id, Pack.Schema, Pack.Checksum, Seed, [.. _steps]);

    public bool Play(Command command)
    {
        if (!_trial.Play(command)) return false;
        _steps.Add(new(Current.Id, command, null));
        return true;
    }

    public bool Take(string exitId)
    {
        var exit = Current.Exits.FirstOrDefault(e => e.Id == exitId);
        if (exit == null) return false;
        var next = exit.Target == null ? null : Pack.Find(exit.Target);
        if (!_trial.Take(exit.Reward, next == null ? null : Encounter(next), exit.Talent)) return false;
        LastRewardInfo = exit.RewardInfo;
        _steps.Add(new(Current.Id, null, exit.Id));
        if (next != null) Current = next;
        return true;
    }

    private static WorkshopEncounter Encounter(Hall hall) => new(hall.Depth, hall.Hazards, hall.Enemies);
}
