namespace BossOfTheDungeons.Application.Workshop;

// Untrusted author input. No external path, dynamic type, texture or code can be
// requested here. Only the compiled HallPack is retained while a test is running.
public sealed record WorkshopSource(int Schema, string Id, string Name, string Start,
    HallSource[] Halls, EncounterSource[] Encounters, RewardSource[] Rewards, TalentTreeSource Tree);

public sealed record TalentTreeSource(int Budget, TalentGroupSource[] Groups, TalentSource[] Nodes)
{
    public TalentSource Find(string id) => Nodes.Single(n => n.Id == id);
    public IEnumerable<TalentSource> ChildrenOf(string id) => Nodes.Where(n => n.Parents.Contains(id));
    public IEnumerable<TalentSource> Exclusions(TalentSource node)
    {
        var opposite = Talents.Rule(WorkshopCatalog.Effects[node.Effect]).Excludes;
        return Nodes.Where(n => n.Id == node.Excludes || WorkshopCatalog.Effects[n.Effect] == opposite);
    }
}
public sealed record TalentGroupSource(string Id, string Name);
public sealed record TalentSource(string Id, string Name, string Group, string Effect, int Cost,
    string[] Parents, string? Excludes = null);

public sealed record HallSource(string Id, string Name, string Description, string Symbol, string Region,
    string[] Hazards, string Encounter, ExitSource[] Exits);

public sealed record ExitSource(string Id, string Name, string Description, string Symbol, string? Target, string Reward, string? Talent = null);
public sealed record EncounterSource(string Id, string Name, string Description, string Symbol, EnemySource[] Enemies);
public sealed record EnemySource(string Kind, int Life, int Strength);
public sealed record RewardSource(string Id, string Name, string Description, string Symbol,
    int Gold, int Experience, int Shards, int HealPercent);
