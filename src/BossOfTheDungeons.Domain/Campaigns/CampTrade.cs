namespace BossOfTheDungeons.Domain.Campaigns;

// Signed changes describe one hero's share. The seed belongs to the expedition,
// so all voters see the same traveller regardless of the members' personal shops.
public sealed record CampTrade(string Name, string Story, int Gold, int Shards, bool? Accepted = null)
{
    public const int Floor = 5;

    public string Terms => $"Золото {Gold:+0;−0} · Осколки {Shards:+0;−0}";

    internal static CampTrade? At(int seed, int depth)
    {
        if (depth != Floor) return null;
        return new RunRandom(seed).For(StreamId.Traveller, depth).Next(2) == 0
            ? new("Звонарь парома", "Звонарь продаёт три осколка разбитого колокола, чтобы починить паром.", -12, 3)
            : new("Старьёвщик", "Старьёвщик чинит фонарь. Ему нужны два осколка для оправы.", 18, -2);
    }

    public bool CanAccept(Character hero) => hero.Gold >= -Gold && hero.Shards >= -Shards;

    internal void Grant(Character hero)
    {
        hero.Gold += Gold;
        hero.Shards += Shards;
    }
}

public sealed partial class Campaign
{
    private CampTrade? _traveller;
    public CampTrade? Trade => !OnWatch && !Hero.InParty && TradeResult == null && State == CampaignState.Camp
        && DisplayDepth == CampTrade.Floor ? _traveller ??= CampTrade.At(Seed, DisplayDepth) : null;
    public CampTrade? TradeResult { get; private set; }
    public bool SecretUnlocked => CacheResult?.Opened == true || TradeResult?.Accepted == true;
    public Route[] Routes => Dungeon.Routes(DisplayDepth, SecretUnlocked);

    private bool Bargain(bool accept)
    {
        if (Trade is not { } offer || accept && !offer.CanAccept(Hero)) return false;
        if (accept) offer.Grant(Hero);
        TradeResult = offer with { Accepted = accept };
        return true;
    }
}
