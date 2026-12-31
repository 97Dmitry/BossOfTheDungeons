namespace BossOfTheDungeons.Application.Workshop;

public sealed partial class WorkshopEditor
{
    public string? AddEncounter(int hall)
    {
        var h = Source.Halls[hall];
        string id = NextId("battle", Source.Encounters.Select(e => e.Id));
        var origin = Source.Encounters.Single(e => e.Id == h.Encounter);
        return Change(Source with
        {
            Halls = Put(Source.Halls, hall, h with { Encounter = id }),
            Encounters = [.. Source.Encounters, origin with { Id = id }]
        });
    }

    public string? RemoveEncounter(int encounter)
    {
        string id = Source.Encounters[encounter].Id;
        if (Source.Halls.FirstOrDefault(h => h.Encounter == id) is { } user)
            return $"Встреча назначена залу «{user.Name}». Сначала замените её.";
        return Change(Source with { Encounters = Without(Source.Encounters, encounter) });
    }

    public string? RenameEncounter(int encounter, string id)
    {
        var old = Source.Encounters[encounter];
        return Change(Source with
        {
            Encounters = Put(Source.Encounters, encounter, old with { Id = id }),
            Halls = [.. Source.Halls.Select(h => h.Encounter == old.Id ? h with { Encounter = id } : h)]
        });
    }

    public string? AddEnemy(int encounter) =>
        Roster(encounter, [.. Source.Encounters[encounter].Enemies, new("guard", 30, 5)]);

    public string? RemoveEnemy(int encounter, int enemy) =>
        Roster(encounter, Without(Source.Encounters[encounter].Enemies, enemy));

    public string? SetEnemy(int encounter, int enemy, EnemySource value) =>
        Roster(encounter, Put(Source.Encounters[encounter].Enemies, enemy, value));

    private string? Roster(int encounter, EnemySource[] enemies) =>
        Change(Source with
        {
            Encounters = Put(Source.Encounters, encounter, Source.Encounters[encounter] with { Enemies = enemies })
        });

    public string? AddReward(int hall, int exit)
    {
        var h = Source.Halls[hall];
        var door = h.Exits[exit];
        string id = NextId("reward", Source.Rewards.Select(r => r.Id));
        var origin = Source.Rewards.Single(r => r.Id == door.Reward);
        return Change(Source with
        {
            Halls = Put(Source.Halls, hall, h with { Exits = Put(h.Exits, exit, door with { Reward = id }) }),
            Rewards = [.. Source.Rewards, origin with { Id = id }]
        });
    }

    public string? SetReward(int reward, RewardSource value)
    {
        string old = Source.Rewards[reward].Id;
        return Change(Source with
        {
            Rewards = Put(Source.Rewards, reward, value),
            Halls = old == value.Id ? Source.Halls : [.. Source.Halls.Select(h => h with
            {
                Exits = [.. h.Exits.Select(e => e.Reward == old ? e with { Reward = value.Id } : e)]
            })]
        });
    }

    public string? RemoveReward(int reward)
    {
        string id = Source.Rewards[reward].Id;
        if (Source.Halls.FirstOrDefault(h => h.Exits.Any(e => e.Reward == id)) is { } user)
            return $"Награда используется в зале «{user.Name}». Сначала замените её.";
        return Change(Source with { Rewards = Without(Source.Rewards, reward) });
    }
}
