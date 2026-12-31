namespace BossOfTheDungeons.Domain.Campaigns;

public sealed record CampCache(int Price, int Shards, bool? Opened = null)
{
    public const string Name = "Тайник у колодца";
    public const int Floor = 3;

    internal static CampCache? At(int seed, int depth)
    {
        if (depth != Floor) return null;
        var dice = new RunRandom(seed).For(StreamId.Cache, depth);
        return dice.Next(2) == 0 ? new(6, dice.Next(1, 3)) : null;
    }

    internal bool CanOpen(Character hero) => hero.Gold >= Price;

    internal void Grant(Character hero)
    {
        hero.Gold -= Price;
        hero.Shards += Shards;
    }
}

public sealed partial class Campaign
{
    // The party uses its expedition seed instead of a member's shop seed.
    public CampCache? Cache => !OnWatch && !Hero.InParty && CacheResult == null && State == CampaignState.Camp
        ? CampCache.At(Seed, DisplayDepth) : null;
    public CampCache? CacheResult { get; private set; }
    public bool OnWatch { get; private set; }

    internal void BindWatch()
    {
        OnWatch = true;
        Names = default;
        // A replay of Enter outside the watch treats a missed well as declined.
        CacheResult = null;
        TradeResult = null;
    }

    private bool ResolveCache(bool open)
    {
        if (Cache is not { } cache || open && !cache.CanOpen(Hero)) return false;
        if (open) cache.Grant(Hero);
        CacheResult = cache with { Opened = open };
        return true;
    }
}
