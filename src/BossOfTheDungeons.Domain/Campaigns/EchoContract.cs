namespace BossOfTheDungeons.Domain.Campaigns;

public enum ContractKind { Pilgrimage, Abstinence, Haste }

// Immutable progress is shared by the camp, forecasts and historical battles.
public sealed record EchoContract
{
    public const int Price = 4;
    public const int Rooms = Dungeon.BossInterval - 1;
    public const int TurnLimit = 10;
    public const int LifePercent = 50;

    public static int MinimumLife(int maximum) => (maximum * LifePercent + 99) / 100;

    public Decision.Sign Order { get; }
    public ContractKind Kind => Order.Kind;
    public Item Reward { get; private init; }
    public ImmutableArray<Route> Visited { get; private init; } = [];
    public int Wins { get; private init; }
    public int Time { get; private init; }
    private int Elapsed { get; init; }
    public int Turns { get; private init; }
    public bool Broken { get; private init; }
    public bool Fulfilled => !Broken && Wins == Rooms;
    public bool Active => !Broken && !Fulfilled;

    private EchoContract(Decision.Sign order, Item reward) => (Order, Reward) = (order, reward);

    internal EchoContract WithReward(Item reward) => this with { Reward = reward };

    public static IEnumerable<Decision.Sign> Options(ContractKind kind)
    {
        foreach (var slot in Enum.GetValues<Slot>())
        {
            if (slot is Slot.Weapon1 or Slot.Weapon2)
            {
                yield return new(kind, slot, WeaponItemTypeEnum.OneHanded);
                yield return new(kind, slot, slot == Slot.Weapon1 ? WeaponItemTypeEnum.TwoHanded : WeaponItemTypeEnum.Shield);
            }
            else yield return new(kind, slot);
        }
    }

    internal static EchoContract? Offer(RunRandom random, int depth, Decision.Sign order)
    {
        if (!Enum.IsDefined(order.Kind) || !Options(order.Kind).Contains(order)) return null;
        var type = order.Slot switch
        {
            Slot.Helmet => ItemTypeEnum.Helmet,
            Slot.Gloves => ItemTypeEnum.Gloves,
            Slot.Boots => ItemTypeEnum.Boots,
            Slot.Armor => ItemTypeEnum.Armor,
            Slot.Belt => ItemTypeEnum.Belt,
            Slot.Ring1 or Slot.Ring2 => ItemTypeEnum.Ring,
            Slot.Amulet => ItemTypeEnum.Amulet,
            Slot.Weapon1 or Slot.Weapon2 => ItemTypeEnum.Weapon,
            _ => throw new ArgumentOutOfRangeException(nameof(order))
        };
        // Changing the requested slot never rerolls the modifiers.
        var dice = random.For(StreamId.Contract, depth, (int)order.Kind);
        var prefix = order.Kind switch
        {
            ContractKind.Pilgrimage => new Modifier(ItemPropertyType.Power, 5, 1),
            ContractKind.Abstinence => new Modifier(ItemPropertyType.Life, 36, 1),
            ContractKind.Haste => new Modifier(ItemPropertyType.HitDamage, 21, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(order))
        };
        var item = new Item(type, order.Weapon, depth + Rooms, ItemRate.Magical, [prefix]);
        item = ItemGenerator.Upgrade(dice, item, universalOnly: true);
        return new(order, ItemGenerator.Upgrade(dice, item, universalOnly: true));
    }

    public bool BreaksOn(Route route) => Active && Kind == ContractKind.Pilgrimage && Visited.Contains(route);

    internal EchoContract Enter(Route route) => this with
    {
        Visited = [.. Visited, route],
        Broken = Broken || BreaksOn(route)
    };

    // In v12 only elapsed time counts. At the exact deadline a ready
    // participant (or a due wound) can still deliver the winning hit.
    internal EchoContract Observe(Battle next, int maximumLife, bool drank = false, bool awaitingInput = false)
        => Observe(next.Time, next.Won, next.Life == 0 || Kind == ContractKind.Abstinence &&
            (drank || !awaitingInput && next.Life < MinimumLife(maximumLife)));

    // The party uses one elapsed time and a violation by any participant.
    internal EchoContract Observe(int battleTime, bool won, bool violation)
    {
        if (!Active) return this;
        int time = Elapsed + battleTime;
        int wins = Wins + (won ? 1 : 0);
        bool broken = violation || Kind == ContractKind.Haste && (time > TurnLimit * Initiative.Tick ||
            time == TurnLimit * Initiative.Tick && won && wins < Rooms);
        return this with
        {
            Time = time,
            Elapsed = won ? time : Elapsed,
            Turns = (time + Initiative.Tick - 1) / Initiative.Tick,
            Wins = wins,
            Broken = broken
        };
    }

    internal EchoContract Advance(Command command, Battle next, int maximumLife)
    {
        if (!Active) return this;
        int turns = Turns + (command.Kind == ActionKind.Flask ? 0 : 1);
        int wins = Wins + (next.Won ? 1 : 0);
        bool broken = next.Life == 0 || Kind switch
        {
            // Check the resolved turn, after leech and wounds, before any victory healing.
            ContractKind.Abstinence => command.Kind == ActionKind.Flask || next.Life < MinimumLife(maximumLife),
            ContractKind.Haste => turns >= TurnLimit && wins < Rooms,
            _ => false
        };
        return this with { Turns = turns, Wins = wins, Broken = broken };
    }
}
