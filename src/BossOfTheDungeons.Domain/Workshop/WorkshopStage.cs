namespace BossOfTheDungeons.Domain.Workshop;

public sealed record WorkshopLabel(string Name, string Description, string Symbol);

// Passages point directly to the next immutable stage. A room replay uses the
// same graph even if the author edits the source while the party is fighting.
public sealed record WorkshopStage(string Id, string Name, string Description, WorkshopEncounter Encounter,
    ImmutableArray<WorkshopExit> Exits, WorkshopLabel EncounterInfo, int Budget = 0);

public sealed record WorkshopExit(string Id, string Name, string Description, string Symbol,
    Rewards Reward, WorkshopStage? Next, WorkshopLabel RewardInfo, WorkshopTalent? Talent = null);
