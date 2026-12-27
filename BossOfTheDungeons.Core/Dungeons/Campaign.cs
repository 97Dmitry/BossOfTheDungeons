using BossOfTheDungeons.Shopping;

namespace BossOfTheDungeons.Dungeons;

public enum CampaignState { Camp, Fighting, Fallen, Crowned, Completed }

public sealed class Campaign
{
    private readonly List<Decision> _history = [];
    public IReadOnlyList<Decision> History { get; }
    public int Seed { get; }
    public Character Hero { get; }
    public Shop Shop { get; } = new();
    public int Cleared { get; private set; }
    public int Crafts { get; private set; }
    public int Turns { get; private set; }
    public int Kills { get; private set; }
    public bool EnteredEcho { get; private set; }
    public EchoContract? Contract { get; private set; }
    public bool OffersContracts => State == CampaignState.Camp && EnteredEcho &&
        Cleared % Dungeon.BossInterval == 0 && Contract == null;
    public Battle? Battle { get; private set; }
    public Rewards? LastRewards { get; private set; }
    public PlayedTurn? LastAction { get; private set; }
    public Forecast? LastTurn => LastAction?.Result;
    public int Depth => Math.Min(Dungeon.FinalDepth, Cleared + 1);
    public int DisplayDepth => State == CampaignState.Crowned ? Cleared : Depth;
    public int RestPrice => 12 + Depth * 2;
    private RunRandom Random => new(Seed);

    public CampaignState State => !Hero.Alive ? CampaignState.Fallen
        : Cleared == Dungeon.FinalDepth ? CampaignState.Completed
        : Cleared == Dungeon.CampaignDepth && !EnteredEcho ? CampaignState.Crowned
        : Battle == null ? CampaignState.Camp : CampaignState.Fighting;

    private Campaign(Character hero, int seed)
    {
        Hero = hero;
        Seed = seed;
        History = _history.AsReadOnly();
    }

    public static Campaign Start(string name, CharacterClassEnum heroClass, int seed)
    {
        var hero = Character.Create(name, heroClass);
        var run = new Campaign(hero, seed);
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Common, []));
        hero.Inventory.Equip(0, Slot.Weapon1);
        hero.Inventory.Backpack.Add(ItemGenerator.Generate(run.Random.For(StreamId.Start), 1, ItemRate.Magical));
        hero.Link(Support.Thrift, hero.Skills[0]);
        run.Shop.Refresh(run.Random.For(StreamId.Shop), 1);
        return run;
    }

    public bool Play(Decision decision)
    {
        bool accepted = State switch
        {
            CampaignState.Fighting when decision is Decision.Act turn => Act(turn.Command),
            CampaignState.Crowned when decision is Decision.EnterEcho => EnteredEcho = true,
            CampaignState.Camp => AtCamp(decision),
            _ => false
        };
        if (accepted) _history.Add(decision);
        return accepted;
    }

    private bool AtCamp(Decision decision) => decision switch
    {
        Decision.Enter d => Enter(d.Route),
        Decision.Sign d => Sign(d),
        Decision.Rest => Rest(),
        Decision.Infuse d => Hero.Infuse(d.Infusion, Cleared),
        Decision.Learn d => Hero.Learn(d.Talent),
        Decision.Refund => Hero.Refund(),
        Decision.Specialize d => Hero.Specialize(d.Path, Cleared),
        Decision.Train d => Hero.Train(d.Choice, Cleared),
        Decision.Inscribe d => Inscribe(d.Index, d.Sigil),
        Decision.SwitchSkills => Hero.SwitchSkills(),
        Decision.Shape d => Hero.Level >= Facets.UnlockLevel && Hero.ActiveSet.Shape(d.Skill, d.Facet),
        Decision.Attune d => Hero.Level >= Auras.UnlockLevel && Hero.ActiveSet.Attune(d.Aura),
        Decision.SetSkill d => Hero.SetSkill(d.Index, d.Skill),
        Decision.Link d => Hero.Link(d.Support, d.Skill),
        Decision.Unlink d => Hero.Unlink(d.Support),
        Decision.Buy d => Shop.Buy(Hero, d.Index),
        Decision.Trade d => Shop.Trade(Hero, d.Index, d.Salvage),
        Decision.Equip d => Hero.Inventory.Equip(d.Index, d.Slot),
        Decision.Unequip d => Hero.Inventory.Unequip(d.Slot),
        Decision.Forge d => Forge(d.Index, d.Replace),
        Decision.Transfer d => Transfer(d),
        _ => false
    };

    public Dungeon Scout(Route route) => Dungeon.Generate(Random, Depth, route);

    public EchoContract? Offer(Decision.Sign order) =>
        OffersContracts ? EchoContract.Offer(Random, Depth, order) : null;

    private bool Sign(Decision.Sign order)
    {
        if (Hero.Shards < EchoContract.Price || Offer(order) is not { } contract) return false;
        Hero.Shards -= EchoContract.Price;
        Contract = contract;
        return true;
    }

    private bool Enter(Route route)
    {
        if (!Dungeon.Routes(Depth).Contains(route)) return false;
        Battle = Battle.Begin(Hero, Scout(route), Contract);
        Contract = Battle.Contract;
        LastRewards = null;
        LastAction = null;
        return true;
    }

    private bool Act(Command command)
    {
        var before = Battle!;
        var forecast = new Combat(Hero, before, Seed).Preview(command);
        if (forecast == null) return false;

        LastAction = new PlayedTurn(before, command, forecast);
        Battle = forecast.Next;
        Contract = Battle.Contract;
        if (command.Kind != ActionKind.Flask) Turns++;
        Kills += forecast.Events.Count(e => e.Kind == EventKind.Death);
        if (!Battle.Over) return true;

        Hero.EndFight(Battle.Life, Battle.Flasks, Battle.KillsToCharge);
        if (Battle.Won)
        {
            LastRewards = Rewards.Roll(Random.For(StreamId.Loot, Depth, (int)Battle.Room.Route), Battle.Room);
            if (Battle.Room.Route == Route.Boss)
            {
                var drops = new List<SkillId>();
                foreach (var guardian in Battle.Enemies.Where(e => e.Boss))
                {
                    var dice = Random.For(StreamId.Grimoire, Depth, (int)guardian.Kind);
                    if (Grimoire.Roll(guardian.Kind, Hero.Trophies, dice) is { } skill) drops.Add(skill);
                }
                LastRewards = LastRewards with { Trophies = [.. drops] };
            }
            if (Contract is { Fulfilled: true })
                LastRewards = LastRewards with { Drops = [.. LastRewards.Drops, Contract.Reward] };
            LastRewards.Grant(Hero);
            if (Battle.Room.LeavesSeal) Hero.ResistancePenalty += Dungeon.SealPenalty;
            Cleared++;
            Shop.Refresh(Random.For(StreamId.Shop, Cleared), Depth);
        }
        if (Contract is { Active: false }) Contract = null;
        Battle = null;
        return true;
    }

    private bool Rest()
    {
        var life = Hero.Stats().Life;
        if (Hero.Gold < RestPrice || Hero.LifeAt(life) == life) return false;
        Hero.Gold -= RestPrice;
        Hero.ChangeHealth(life / 2, life);
        return true;
    }

    private bool Inscribe(int index, Sigil rune)
    {
        var bag = Hero.Inventory.Backpack;
        if (Cleared < Sigils.UnlockFloor || Hero.Shards < Sigils.Cost || index < 0 || index >= bag.Count ||
            !Sigils.All.Contains(rune) || !Sigils.Accepts(bag[index]) || bag[index].Sigil == rune) return false;
        bag[index] = bag[index] with { Sigil = rune };
        Hero.Shards -= Sigils.Cost;
        return true;
    }

    private bool Forge(int index, int? replace)
    {
        var bag = Hero.Inventory.Backpack;
        if (index < 0 || index >= bag.Count) return false;
        var item = bag[index];
        int cost = replace == null ? item.UpgradeCost : ItemGenerator.ReforgeCost;
        if (item.Relic != Relic.None || Hero.Shards < cost) return false;
        var dice = Random.For(StreamId.Forge, Depth, Crafts);
        if (replace is int affix)
        {
            if (affix < 0 || affix >= item.Affixes.Length || item.Affixes[affix].Bound) return false;
            bag[index] = ItemGenerator.Reforge(dice, item, affix);
        }
        else
        {
            if (!item.CanUpgrade) return false;
            bag[index] = ItemGenerator.Upgrade(dice, item);
        }
        Hero.Shards -= cost;
        Crafts++;
        return true;
    }

    private bool Transfer(Decision.Transfer action)
    {
        var bag = Hero.Inventory.Backpack;
        if (Hero.Shards < TransferPlan.Cost || action.Donor == action.Index ||
            action.Index < 0 || action.Index >= bag.Count || action.Donor < 0 || action.Donor >= bag.Count)
            return false;
        var plan = TransferPlan.Options(bag[action.Index], bag[action.Donor])
            .FirstOrDefault(p => p.Source == action.Source && p.Replace == action.Replace);
        if (plan == null) return false;
        bag[action.Index] = plan.Result;
        bag.RemoveAt(action.Donor);
        Hero.Shards -= TransferPlan.Cost;
        Crafts++;
        return true;
    }
}
