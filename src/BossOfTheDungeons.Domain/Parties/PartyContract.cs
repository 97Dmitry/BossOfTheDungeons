namespace BossOfTheDungeons.Domain.Parties;

// Routes, time and violations belong to the party. Only the promised item
// belongs to a seat. A missing item means that seat never signed.
internal sealed class PartyContract
{
    private readonly EchoContract _progress;
    private readonly ImmutableArray<Item?> _rewards;

    public bool Active => _progress.Active;
    public IReadOnlyList<EchoContract?> Signatures { get; }

    private PartyContract(EchoContract progress, ImmutableArray<Item?> rewards)
    {
        _progress = progress;
        _rewards = rewards;
        Signatures = rewards.Select(item => item == null ? null : progress.WithReward(item)).ToImmutableArray();
    }

    public static PartyContract Sign(ImmutableArray<EchoContract?> offers)
    {
        var terms = offers.First(offer => offer != null)!;
        return new(terms, [.. offers.Select(offer => offer?.Reward)]);
    }

    public PartyContract Enter(Route route) => new(_progress.Enter(route), _rewards);

    public PartyContract Observe(PartyBattle battle, bool drank)
    {
        if (!Active) return this;
        bool violation = _progress.Kind == ContractKind.Abstinence && (drank || battle.BelowContractMinimum);
        return new(_progress.Observe(battle.Time, battle.Won, violation), _rewards);
    }

    public Item? Prize(int seat) => _progress.Fulfilled ? _rewards[seat] : null;
}
