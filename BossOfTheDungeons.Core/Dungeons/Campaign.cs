using BossOfTheDungeons.Shopping;

namespace BossOfTheDungeons.Dungeons;

public enum CampaignState { Camp, Fighting, Fallen, Crowned, Completed, Crossroads, Victory }

public sealed partial class Campaign
{
    public const int DecisionLimit = 16_384;
    private readonly List<Decision> _history = [];
    public IReadOnlyList<Decision> History { get; }
    public int DecisionsLeft => DecisionLimit - _history.Count;
    public int Seed { get; }
    public Guid AttemptId { get; }
    public RunRules Rules => Hero.Rules;
    public bool Tactical => Hero.Tactical;
    public Character Hero { get; }
    public Shop Shop { get; } = new();
    public int Cleared { get; private set; }
    private int _ordinaryCrafts;
    public int EssenceCrafts { get; private set; }
    public int Crafts => _ordinaryCrafts + EssenceCrafts;
    public int Turns { get; private set; }
    public int Kills { get; private set; }
    public bool EnteredEcho { get; private set; }
    public Atlas? Atlas { get; private set; }
    public EchoContract? Contract { get; private set; }
    public bool OffersContracts => Atlas == null && State == CampaignState.Camp && EnteredEcho &&
        Cleared % Dungeon.BossInterval == 0 && Contract == null;
    public Battle? Battle { get; private set; }
    internal Battle? OpeningDefeat { get; private set; }
    public Rewards? LastRewards { get; private set; }
    public PlayedTurn? LastAction { get; private set; }
    public Forecast? LastTurn => LastAction?.Result;
    public int Depth => Atlas == null ? Math.Min(Dungeon.FinalDepth, Cleared + 1) : Dungeon.FinalDepth + Atlas.Encounters;
    public int DisplayDepth => Cleared == Dungeon.CampaignDepth && !EnteredEcho ? Cleared : Depth;
    public int RestPrice => 12 + Math.Min(Depth, Dungeon.FinalDepth) * 2;
    private RunRandom Random => new(Seed);

    public CampaignState State => !Hero.Alive ? CampaignState.Fallen
        : Rules.NoFlask && Cleared == Dungeon.CampaignDepth ? CampaignState.Victory
        : Rules.SelfReliant && Cleared == Dungeon.FinalDepth ? CampaignState.Victory
        : Rules.OneLife && Atlas is { Crowns: > 0 } ? CampaignState.Victory
        : Atlas == null && Cleared == Dungeon.FinalDepth ? CampaignState.Completed
        : Cleared == Dungeon.CampaignDepth && !EnteredEcho ? CampaignState.Crowned
        : Battle != null ? CampaignState.Fighting
        : Atlas?.Active != null ? CampaignState.Crossroads : CampaignState.Camp;

    private Campaign(Character hero, int seed, Guid attemptId)
    {
        Hero = hero;
        Seed = seed;
        AttemptId = attemptId;
        History = _history.AsReadOnly();
        Encountered = new ReadOnlySet<EnemyKind>(_encountered);
        Witnessed = new ReadOnlySet<EventKind>(_witnessed);
        Collected = new ReadOnlySet<UniqueId>(_collected);
    }

    internal Campaign Restart() => Start(Hero.Name, Hero.Class, Seed, Rules, AttemptId, Tactical);

    public static Campaign Start(string name, CharacterClassEnum heroClass, int seed) =>
        Start(name, heroClass, seed, default(RunRules));

    public static Campaign Start(string name, CharacterClassEnum heroClass, int seed, RunRules rules) =>
        Start(name, heroClass, seed, rules, Guid.NewGuid());

    public static Campaign Start(string name, CharacterClassEnum heroClass, int seed, RunRules rules, Guid attemptId) =>
        Start(name, heroClass, seed, rules, attemptId, tactical: true);

    // The test assembly can reproduce historical benchmarks with their original rules.
    internal static Campaign Start(string name, CharacterClassEnum heroClass, int seed, bool tactical) =>
        Start(name, heroClass, seed, default, Guid.NewGuid(), tactical);

    private static Campaign Start(string name, CharacterClassEnum heroClass, int seed, RunRules rules,
        Guid attemptId, bool tactical)
    {
        if (!rules.Valid) throw new ArgumentOutOfRangeException(nameof(rules));
        if (attemptId == Guid.Empty) throw new ArgumentException("Нет идентификатора попытки.", nameof(attemptId));
        var hero = Character.Create(name, heroClass, tactical, rules);
        var run = new Campaign(hero, seed, attemptId);
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Common, []));
        hero.Inventory.Equip(0, Slot.Weapon1);
        hero.Inventory.Backpack.Add(ItemGenerator.Generate(run.Random.For(StreamId.Start), 1, ItemRate.Magical, tactical: tactical));
        hero.Link(Support.Thrift, hero.Skills[0]);
        run.Shop.Refresh(run.Random.For(StreamId.Shop), 1, tactical);
        return run;
    }

    public bool Play(Decision decision)
    {
        if (DecisionsLeft == 0) return false;
        bool accepted = State switch
        {
            CampaignState.Fighting when decision is Decision.Act turn => Act(turn.Command),
            CampaignState.Crowned when decision is Decision.EnterEcho => EnteredEcho = true,
            CampaignState.Completed when decision is Decision.OpenAtlas => OpenAtlas(),
            CampaignState.Camp or CampaignState.Crossroads when decision is Decision.Venture venture => Depart(Scout(venture)),
            CampaignState.Camp or CampaignState.Crossroads when decision is Decision.Trial trial => Depart(Scout(trial)),
            CampaignState.Crossroads when decision is Decision.SwitchSkills => Hero.SwitchSkills(),
            CampaignState.Crossroads when decision is Decision.Extract => Extract(),
            CampaignState.Camp => AtCamp(decision),
            _ => false
        };
        if (!accepted) return false;
        _history.Add(decision);
        Observe(decision);
        return true;
    }

    private bool AtCamp(Decision decision) => decision switch
    {
        Decision.Enter d when Atlas == null => Enter(d.Route),
        Decision.Carry d when Atlas != null => Carry(d.Keepsake),
        Decision.LearnAtlas d when Atlas != null => Atlas.Learn(d.Talent),
        Decision.RefundAtlas when Atlas != null => Atlas.Refund(Hero),
        Decision.Sign d => Sign(d),
        Decision.Rest => Rest(),
        Decision.Infuse d => Hero.Infuse(d.Infusion, Cleared),
        Decision.Learn d => Hero.Learn(d.Talent),
        Decision.Refund => Hero.Refund(),
        Decision.Specialize d => Hero.Specialize(d.Path, Cleared),
        Decision.Train d => Hero.Train(d.Choice),
        Decision.RefundPath => Hero.RefundPath(),
        Decision.Inscribe d => Inscribe(d.Index, d.Sigil),
        Decision.SwitchSkills => Hero.SwitchSkills(),
        Decision.Shape d => Hero.Level >= Facets.UnlockLevel && Hero.ActiveSet.Shape(d.Skill, d.Facet),
        Decision.Attune d => Hero.Level >= Auras.UnlockLevel && Hero.ActiveSet.Attune(d.Aura),
        Decision.SetSkill d => Hero.SetSkill(d.Index, d.Skill),
        Decision.Link d => Hero.Link(d.Support, d.Skill),
        Decision.Unlink d => Hero.Unlink(d.Support),
        Decision.Buy d => Shop.Buy(Hero, d.Index),
        Decision.BuySkill d => Shop.BuySkill(Hero, d.Skill),
        Decision.Trade d => Shop.Trade(Hero, d.Index, d.Salvage),
        Decision.Equip d => Hero.Inventory.Equip(d.Index, d.Slot),
        Decision.Unequip d => Hero.Inventory.Unequip(d.Slot),
        Decision.Forge d => Forge(d.Index, d.Replace),
        Decision.Refine d => WorkEssence(d.Index, d.Affix, d.Damage),
        Decision.Temper d => WorkEssence(d.Index, d.Affix, null),
        Decision.Transfer d => Transfer(d),
        _ => false
    };

    public Dungeon Scout(Route route) => Dungeon.Generate(Random, Depth, route, Tactical);

    public Dungeon? Scout(Decision.Venture order)
    {
        if (Rules.OneLife && !order.Peril) return null;
        return State is CampaignState.Camp or CampaignState.Crossroads
            ? Atlas?.Scout(Random, order, Hero.Trophies, Tactical) : null;
    }

    public Dungeon? Scout(Decision.Trial order) => State is CampaignState.Camp or CampaignState.Crossroads
        ? Atlas?.Scout(Random, order, Hero.Trophies, Tactical) : null;

    private bool OpenAtlas()
    {
        Atlas = new Atlas();
        return true;
    }

    private bool Carry(Keepsake keepsake)
    {
        if (keepsake == Hero.Keepsake || keepsake != Keepsake.None && !Atlas!.Unlocked.Contains(keepsake))
            return false;
        Hero.Keepsake = keepsake;
        return true;
    }

    private bool Depart(Dungeon? room)
    {
        if (room?.Visit is not { } visit) return false;
        Atlas!.Depart(visit);
        if (visit.Route.Direct && visit.Ruler && Atlas.Has(AtlasTalent.Recovery))
        {
            int max = Hero.Stats().Life;
            Hero.ChangeHealth(max * AtlasRoute.DirectRecovery / 100, max);
        }
        return BeginFight(room);
    }

    private bool Extract()
    {
        Atlas!.Extract(Hero);
        RefreshRefuge();
        return true;
    }

    private void RefreshRefuge() =>
        Shop.Refresh(Random.For(StreamId.AtlasShop, 0, Atlas!.Encounters), ItemGenerator.LevelCap, Tactical);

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
        return BeginFight(Scout(route));
    }

    private bool BeginFight(Dungeon room)
    {
        Battle = Combat.Open(Hero, Battle.Begin(Hero, room, Contract), Seed);
        Contract = Battle.Contract;
        LastRewards = null;
        LastAction = null;
        OpeningDefeat = null;
        if (Battle.Over)
        {
            OpeningDefeat = Battle;
            return FinishFight();
        }
        return true;
    }

    private bool Act(Command command)
    {
        var before = Battle!;
        var forecast = new Combat(Hero, before, Seed).Commit(command);
        if (forecast == null) return false;

        LastAction = new PlayedTurn(before, command, forecast);
        Battle = forecast.Next;
        Contract = Battle.Contract;
        if (command.Kind != ActionKind.Flask) Turns++;
        Kills += forecast.Events.Count(e => e.Kind == EventKind.Death);
        return !Battle.Over || FinishFight();
    }

    private bool FinishFight()
    {
        Hero.EndFight(Battle!.Life, Battle.Flasks, Battle.KillsToCharge);
        if (Atlas != null)
        {
            LastRewards = Atlas.Finish(Battle, Hero);
            if (Battle.Won) Cleared++;
            if (Atlas.Active == null && Hero.Alive) RefreshRefuge();
            Battle = null;
            return true;
        }
        if (Battle.Won)
        {
            LastRewards = Rewards.Roll(Random.For(StreamId.Loot, Depth, (int)Battle.Room.Route), Battle.Room, Tactical);
            LastRewards = LastRewards.WithEnemyDrops(Random, Battle.Room, Hero.Trophies);
            if (Contract is { Fulfilled: true })
                LastRewards = LastRewards with { Drops = [.. LastRewards.Drops, Contract.Reward] };
            LastRewards.Grant(Hero);
            if (Battle.Room.LeavesSeal) Hero.ResistancePenalty += Dungeon.SealPenalty;
            if (Battle.Room.Route == Route.Boss && !EnteredEcho) Hero.GuardiansDefeated++;
            Cleared++;
            Shop.Refresh(Random.For(StreamId.Shop, Cleared), Depth, Tactical);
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

    private bool WorkEssence(int index, int affix, DamageType? type)
    {
        var bag = Hero.Inventory.Backpack;
        if (index < 0 || index >= bag.Count) return false;
        var plan = EssencePlan.Create(bag[index], affix, type);
        if (plan == null || !plan.CanPay(Hero)) return false;
        bag[index] = plan.Roll(Random.For(StreamId.EssenceForge, step: EssenceCrafts));
        Hero.Shards -= plan.Shards;
        Hero.AddEssence(plan.Material.Type, -plan.Units);
        EssenceCrafts++;
        return true;
    }

    private bool Forge(int index, int? replace)
    {
        var bag = Hero.Inventory.Backpack;
        if (index < 0 || index >= bag.Count) return false;
        var item = bag[index];
        int cost = replace == null ? item.UpgradeCost : ItemGenerator.ReforgeCost;
        if (item.Sealed || Hero.Shards < cost) return false;
        var dice = Random.For(StreamId.Forge, Math.Min(Depth, Dungeon.FinalDepth), _ordinaryCrafts);
        if (replace is int affix)
        {
            if (affix < 0 || affix >= item.Affixes.Length || item.Affixes[affix].Bound) return false;
            bag[index] = ItemGenerator.Reforge(dice, item, affix, Tactical);
        }
        else
        {
            if (!item.CanUpgrade) return false;
            bag[index] = ItemGenerator.Upgrade(dice, item, tactical: Tactical);
        }
        Hero.Shards -= cost;
        _ordinaryCrafts++;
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
        _ordinaryCrafts++;
        return true;
    }
}
