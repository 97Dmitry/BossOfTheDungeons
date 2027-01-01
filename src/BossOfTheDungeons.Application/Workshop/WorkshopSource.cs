namespace BossOfTheDungeons.Application.Workshop;

// Untrusted author input. No external path, dynamic type, texture or code can be
// requested here. Only the compiled HallPack is retained while a test is running.
public sealed record WorkshopSource(int Schema, string Id, string Name, string Start,
    HallSource[] Halls, EncounterSource[] Encounters, RewardSource[] Rewards);

public sealed record HallSource(string Id, string Name, string Description, string Symbol, string Region,
    string[] Hazards, string Encounter, ExitSource[] Exits);

public sealed record ExitSource(string Id, string Name, string Description, string Symbol, string? Target, string Reward);
public sealed record EncounterSource(string Id, string Name, string Description, string Symbol, EnemySource[] Enemies);
public sealed record EnemySource(string Kind, int Life, int Strength);
public sealed record RewardSource(string Id, string Name, string Description, string Symbol,
    int Gold, int Experience, int Shards, int HealPercent);
