namespace BossOfTheDungeons.Domain.Workshop;

// A trial owns a fresh hero. It cannot grant an exit reward to a campaign
// character, and the trial itself cannot be submitted as a campaign.
public sealed class WorkshopTrial
{
    private readonly int _seed;
    public Character Hero { get; }
    public Battle Battle { get; private set; }
    public PlayedTurn? LastAction { get; private set; }
    public Rewards? LastReward { get; private set; }
    public bool Finished { get; private set; }

    public WorkshopProgress Progress { get; private set; }

    public WorkshopTrial(int seed, WorkshopEncounter opening, int budget = 0)
    {
        _seed = seed;
        Hero = Campaign.Start("Воин", CharacterClassEnum.Warrior, seed).Hero;
        Progress = new WorkshopProgress(budget);
        Hero.BeginWorkshop(budget);
        Battle = Enter(opening);
    }

    private Battle Enter(WorkshopEncounter encounter)
    {
        LastAction = null;
        return Resolve(Combat.Open(Hero, Battle.Begin(Hero, encounter.CreateRoom()), _seed));
    }

    public bool Play(Command command)
    {
        if (Battle.Over) return false;
        var result = new Combat(Hero, Battle, _seed).Commit(command);
        if (result == null) return false;
        LastAction = new PlayedTurn(Battle, command, result);
        Battle = Resolve(result.Next);
        return true;
    }

    // Fast enemies can end the fight before the first player command.
    private Battle Resolve(Battle state)
    {
        if (!state.Over) return state;
        Hero.EndFight(state.Life, state.Flasks, state.KillsToCharge);
        Finished = !state.Won;
        return state;
    }

    public bool Take(Rewards reward, WorkshopEncounter? next, WorkshopTalent? talent = null)
    {
        if (Finished || !Battle.Won || Progress.After(talent) is not { } after) return false;
        if (talent != null) Hero.LearnWorkshop(talent.Effect, after.Remaining);
        Progress = after;
        reward.Grant(Hero);
        LastReward = reward;
        if (next == null) Finished = true;
        else Battle = Enter(next);
        return true;
    }
}
