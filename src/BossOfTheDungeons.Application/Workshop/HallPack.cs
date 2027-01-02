using System.Collections.Immutable;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Application.Workshop;

public sealed record Passage(string Id, string Name, string Description, string Symbol, string? Target,
    Rewards Reward, WorkshopLabel RewardInfo, WorkshopTalent? Talent = null);

public sealed record Hall(string Id, string Name, string Description, string Symbol, int Depth,
    ImmutableArray<Hazard> Hazards, ImmutableArray<Opponent> Enemies, ImmutableArray<Passage> Exits,
    WorkshopLabel EncounterInfo);

// Only the compiler can assemble a playable graph from the author's document.
public sealed class HallPack
{
    internal HallPack(string id, string name, string checksum, string start, ImmutableArray<Hall> halls,
        int budget = 0, ImmutableArray<WorkshopTalent> talents = default)
    {
        Id = id;
        Name = name;
        Checksum = checksum;
        Halls = halls;
        Budget = budget;
        Talents = talents.IsDefault ? [] : talents;
        Start = Find(start);
    }

    public int Schema => WorkshopCatalog.Schema;
    public string Id { get; }
    public string Name { get; }
    public string Checksum { get; }
    public Hall Start { get; }
    public int Budget { get; }
    public ImmutableArray<WorkshopTalent> Talents { get; }
    public ImmutableArray<Hall> Halls { get; }

    public Hall Find(string id) => Halls.Single(h => h.Id == id);
}
