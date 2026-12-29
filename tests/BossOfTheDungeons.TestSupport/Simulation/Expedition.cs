namespace BossOfTheDungeons.Tests.Simulation;

internal enum Strategy { Basic, Equipped, Tactical }
internal enum Training { Standard, Path, Trophies }

// A reproducible playtest using only player-visible information and legal decisions.
// Basic: no camp decisions. Equipped: same build as Tactical, but just swings the weapon.
internal sealed class Expedition(CharacterClassEnum heroClass, int seed, Strategy strategy, Build? build = null,
    bool tactical = false, RunRules? rules = null)
{
    private readonly Campaign _run = rules is { } mode
        ? Campaign.Start("Дозор", heroClass, seed, mode)
        : Campaign.Start("Дозор", heroClass, seed, tactical);
    private Character Hero => _run.Hero;
    private Inventory Inventory => Hero.Inventory;
    private readonly List<int> _rounds = [];
    public IReadOnlyList<int> Rounds => _rounds;
    private readonly List<SkillId> _triggered = [];
    public IReadOnlyList<SkillId> Triggered => _triggered;
    public int Reactions => _triggered.Count;
    public int RewardsEarned { get; private set; }
    public int RewardsEquipped { get; private set; }
    public int RewardsForged { get; private set; }
    public int LastGearFloor { get; init; } = Dungeon.FinalDepth;
    public bool IgnoreUniques { get; init; }
    public bool SkipSpeedBoots { get; init; }
    public ForgeStrategy? Forge { get; init; }
    // A drop experiment can keep one earned jewel for the rest of the run.
    public UniqueId KeptJewel { get; init; }

    public Campaign Play(EchoPlan? echo = null, Training training = Training.Standard)
    {
        var target = build ?? (heroClass >= CharacterClassEnum.ShadowMage
            ? ClassBuilds.For(heroClass, Talents.Paths(heroClass)[0]) : null);
        while (_run.State is CampaignState.Camp or CampaignState.Crowned)
        {
            if (_run.State == CampaignState.Crowned)
            {
                Choose(new Decision.EnterEcho());
                if (echo?.Links != null && target != null)
                {
                    foreach (var support in Hero.Links.Keys.ToArray()) Choose(new Decision.Unlink(support));
                    target = target with { Links = echo.Links };
                }
                if (echo != null && echo.Infusion != Hero.Infusion) Choose(new Decision.Infuse(echo.Infusion));
            }
            if (_run.OffersContracts && echo?.Contract is { } kind && Hero.Shards >= EchoContract.Price)
            {
                var order = EchoContract.Options(kind)
                    .MaxBy(o => Value(Inventory.Preview(_run.Offer(o)!.Reward, o.Slot)));
                Choose(order!);
            }
            var current = target;
            if (_run.EnteredEcho && target != null && echo?.HallLinks is { } halls)
            {
                bool guardian = _run.Depth % Dungeon.BossInterval == 0;
                if (Hero.ActiveSet.Number != (guardian ? 1 : 2))
                {
                    bool firstSwitch = Hero.ReserveSet == null;
                    Choose(new Decision.SwitchSkills());
                    if (firstSwitch)
                        foreach (var support in Hero.Links.Keys.ToArray()) Choose(new Decision.Unlink(support));
                }
                if (!guardian) current = target with { Links = halls };
            }
            if (strategy != Strategy.Basic) Prepare(current, _run.EnteredEcho && echo is { Craft: true });
            if (training != Training.Standard) Train(training, target);
            Choose(new Decision.Enter(Passage(_run.EnteredEcho && echo is { Scout: true })));
            while (_run.Battle is { } battle)
            {
                Choose(new Decision.Act(Move(Hero, battle, _run.Seed, strategy,
                    interrupt: training != Training.Standard || _run.EnteredEcho && echo is { Interrupt: true },
                    empower: training != Training.Standard)));
                foreach (var effect in _run.LastTurn!.Events)
                    if (effect.Kind == EventKind.Reaction) _triggered.Add(effect.Skill);
                if (_run.Battle == null) _rounds.Add(battle.Round);
            }
        }
        return _run;
    }

    private void Train(Training training, Build? plan)
    {
        if (Hero.Path == Ascendancy.None) return;
        while (Hero.PathPoints > 0)
        {
            int next = Hero.Disciplines.Count;
            Choose(new Decision.Train(plan?.PathOrder?[next] ?? PathTalents.For(Hero.Path)[next]));
        }
        if (training == Training.Trophies && Hero.SkillSlots == 4 && Hero.Trophies.Count > 0)
        {
            if (_run.LastRewards is { Trophies.Length: > 0 } reward) Choose(new Decision.SetSkill(3, reward.Trophies[0]));
            else if (Hero.Skills.Count == 3) Choose(new Decision.SetSkill(3, Hero.Trophies.Min()));
        }
    }

    private Route Passage(bool scout)
    {
        var routes = Dungeon.Routes(_run.Depth);
        if (_run.Contract is { Kind: ContractKind.Pilgrimage } oath)
            routes = routes.Where(r => !oath.BreaksOn(r)).ToArray();
        if (routes.Length == 1 || strategy == Strategy.Basic) return routes[0];
        if (!scout || _run.Tactical)
        {
            var usual = _run.Depth < 14 ? Route.Treasury : routes[0];
            return Forge?.Passage(_run, routes, usual) ?? usual;
        }

        // Only information visible in camp: opening intentions, enemy life, hazards and loot.
        var stats = Hero.Stats();
        return routes.MinBy(route =>
        {
            var room = _run.Scout(route);
            var wounds = Battle.Begin(Hero, room).Wounds;
            int incoming = room.Enemies.Sum(e => Intent.Read(e, wounds).Damage(stats.Defense, wounds));
            int cost = room.Hazards.Contains(Hazard.Drought) ? 80 : 0;
            if (room.Hazards.Contains(Hazard.Silence)) cost += 35;
            int loot = route switch { Route.Altar => 45, Route.Treasury => 35, _ => 0 };
            return incoming + cost + room.Enemies.Sum(e => e.Health) / 10 - loot;
        });
    }

    private void Choose(Decision decision)
    {
        if (!_run.Play(decision))
            throw new InvalidOperationException($"{heroClass} / {seed} / {_run.Depth}: {decision}");
    }

    public Campaign Replay(IReadOnlyList<Decision> history)
    {
        Assert.Empty(_run.History);
        foreach (var decision in history) Choose(decision);
        return _run;
    }

    public void Refit()
    {
        Assert.Equal(CampaignState.Camp, _run.State);
        if (_run.Atlas!.Unlocked.Contains(Keepsake.Lens) && Hero.Keepsake != Keepsake.Lens)
            Choose(new Decision.Carry(Keepsake.Lens));
        while (Upgrade(0)) { }
        var stats = Hero.Stats();
        Sigil[] runes =
        [
            stats.Aura == Aura.None ? Sigil.Cistern : Sigil.Flame,
            stats.TwoHanded ? Sigil.Anvil : stats.DualWield ? Sigil.Twins : stats.HasShield ? Sigil.Bastion : Sigil.None,
            Inventory.Equipped.Values.Count(i => i.Type == ItemTypeEnum.Ring) == 2 ? Sigil.Chorus : Sigil.None
        ];
        var slots = Inventory.Equipped.Where(p => Sigils.Accepts(p.Value) && p.Value.Sigil == Sigil.None)
            .Select(p => p.Key).ToArray();
        foreach (var (rune, slot) in runes.Where(r => r != Sigil.None && !stats.Has(r)).Zip(slots))
        {
            if (Hero.Shards < Sigils.Cost) break;
            Choose(new Decision.Unequip(slot));
            int index = Inventory.Bag.Count - 1;
            Choose(new Decision.Inscribe(index, rune));
            Choose(new Decision.Equip(index, slot));
            Assert.True(Hero.Stats().Has(rune));
        }
        Forge?.Improve(_run, Value);
        TradeSpareGear(saveForRunes: true);
    }

    private void Prepare(Build? target, bool craft)
    {
        if (target == null) DefaultBuild();
        else Apply(target);
        int reserve = Domain.Trading.Shop.SkillPrice * (target?.Skills.Count(id => !Hero.Knows(id))
            ?? (Hero.Skills.Count == 2 ? 1 : 0));
        if (Hero.Health * 4 < Hero.Stats().Life * 3 && Hero.Gold >= _run.RestPrice + reserve) Choose(new Decision.Rest());
        var reward = _run.LastTurn?.Next.Contract is { Fulfilled: true } contract ? contract.Reward : null;
        if (craft && Craft() is { } fitted && ReferenceEquals(fitted.Original, reward))
        {
            reward = fitted.Forged;
            RewardsForged++;
        }
        if (_run.Depth <= LastGearFloor)
        {
            while (Upgrade(reserve)) { }
            Forge?.Improve(_run, Value);
        }
        if (reward != null)
        {
            RewardsEarned++;
            if (Inventory.Equipped.Values.Any(item => ReferenceEquals(item, reward))) RewardsEquipped++;
        }
        TradeSpareGear(saveForRunes: false);
    }

    private void TradeSpareGear(bool saveForRunes)
    {
        if (IgnoreUniques)
            Assert.All(Inventory.Equipped.Values, item => Assert.True(item.Unique == UniqueId.None || item.Unique == KeptJewel));
        for (int i = Inventory.Bag.Count - 1; i >= 0; i--)
        {
            if (IgnoreUniques && Inventory.Bag[i].Unique != UniqueId.None) continue;
            Choose(new Decision.Trade(i, saveForRunes && Hero.Shards < Sigils.Cost));
        }
    }

    // Invest at most once per camp, in the best new drop within reach of the current gear.
    // The roll is unknown until after the forge decision.
    private (Item Original, Item Forged)? Craft()
    {
        int index = -1;
        double best = Value(Inventory.Equipped.Values) - 10;
        for (int i = 0; i < Inventory.Bag.Count; i++)
        {
            var item = Inventory.Bag[i];
            if (!item.CanUpgrade || Hero.Shards < item.UpgradeCost) continue;
            double score = Inventory.Slots(item).Max(s => Value(Inventory.Preview(item, s)));
            if (score <= best) continue;
            best = score;
            index = i;
        }
        if (index < 0) return null;
        var original = Inventory.Bag[index];
        Choose(new Decision.Forge(index));
        return (original, Inventory.Bag[index]);
    }

    private void Apply(Build target)
    {
        foreach (var id in target.Priorities)
            if (Hero.Points > 0 && Talents.CanReach(id, Hero.Learned)) Choose(new Decision.Learn(id));
        if (_run.Cleared < Dungeon.BossInterval) return;
        if (_run.Cleared == Dungeon.BossInterval)
        {
            if (target.Path != Ascendancy.None) Choose(new Decision.Specialize(target.Path));
            if (target.Aura != Aura.None) Choose(new Decision.Attune(target.Aura));
            Choose(new Decision.Unlink(Support.Thrift));
            foreach (var id in target.Skills.Where(id => !Hero.Knows(id))) Choose(new Decision.BuySkill(id));
            for (int i = 0; i < target.Skills.Length; i++)
                if (i >= Hero.Skills.Count || Hero.Skills[i] != target.Skills[i])
                    Choose(new Decision.SetSkill(i, target.Skills[i]));
        }
        foreach (var (support, skill) in target.Links)
        {
            if (_run.Rules.SelfReliant && Skill.IsReaction(support)) continue;
            if (!Hero.Links.ContainsKey(support) && Hero.Level >= Skill.Unlock(support))
                Choose(new Decision.Link(support, skill));
        }
    }

    private void DefaultBuild()
    {
        var (first, second, third, path) = heroClass switch
        {
            CharacterClassEnum.Warrior => (Talent.Might, Talent.Edge, SkillId.Drain, Ascendancy.Guardian),
            CharacterClassEnum.Shadow => (Talent.Agility, Talent.Precision, SkillId.Plague, Ascendancy.Trickster),
            _ => (Talent.Insight, Talent.Reservoir, SkillId.Lance, Ascendancy.Elementalist)
        };
        Talent[] priorities =
        [
            Talent.Vigor, first, second, Talent.Plates, Talent.Shelter, Talent.Blight, Talent.Venom,
            Talent.Blood, Talent.Alchemy, Talent.Harvest, Talent.Precision, Talent.Ambush,
            Talent.Reservoir, Talent.Storm, Talent.Edge, Talent.Might, Talent.Insight, Talent.Agility,
            Talent.Duration, Talent.Needle, Talent.Crusher
        ];
        foreach (var id in priorities)
            if (Hero.Points > 0 && Talents.CanReach(id, Hero.Learned)) Choose(new Decision.Learn(id));
        if (_run.Cleared >= Dungeon.BossInterval && Hero.Path == Ascendancy.None)
            Choose(new Decision.Specialize(path));
        if (Hero.Skills.Count == 2 && Hero.SkillSlots >= 3)
        {
            Choose(new Decision.BuySkill(third));
            Choose(new Decision.SetSkill(2, third));
        }
        if (Hero.LinkSlots > 1 && Hero.Links.Count == 1)
        {
            Choose(new Decision.Link(heroClass == CharacterClassEnum.Mage ? Support.Echo : Support.Fan, Hero.Skills[0]));
            Choose(new Decision.Link(Support.Leech, Hero.Skills[1]));
        }
        if (Hero.Skills.Count == 3 && !Hero.Links.ContainsKey(Support.Cull))
            Choose(new Decision.Link(Support.Cull, third));
    }

    private bool Upgrade(int reserve)
    {
        double best = Value(Inventory.Equipped.Values);
        (int Index, Slot Slot, bool Buy)? candidate = null;
        (int Index, bool Buy)? offHand = null;
        // Neither blade alone may beat a two-handed weapon. Price the pair together.
        List<(int Index, bool Buy, Item Item)>? blades = Hero.Has(Talent.PairedFangs) ? [] : null;
        foreach (bool buy in new[] { false, true })
        {
            var items = buy ? _run.Shop.Products : Inventory.Bag;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (IgnoreUniques && item.Unique != UniqueId.None) continue;
                if (SkipSpeedBoots && item.Affixes.Any(m => m.Stat == ItemPropertyType.Initiative)) continue;
                if (buy && item.Price > Hero.Gold - reserve) continue;
                foreach (var slot in Inventory.Slots(item))
                {
                    if (KeptJewel != UniqueId.None && Inventory.Equipped.GetValueOrDefault(slot)?.Unique == KeptJewel) continue;
                    double score = Value(Inventory.Preview(item, slot));
                    if (score <= best + .01) continue;
                    candidate = (i, slot, buy);
                    offHand = null;
                    best = score;
                }
                if (blades == null || item.Weapon != WeaponItemTypeEnum.OneHanded) continue;
                foreach (var blade in blades)
                {
                    int price = (buy ? item.Price : 0) + (blade.Buy ? blade.Item.Price : 0);
                    if (price > Hero.Gold - reserve) continue;
                    var armor = Inventory.Equipped.Values.Where(it => it.Weapon == null);
                    double score = Value(armor.Append(item).Append(blade.Item));
                    if (score <= best + .01) continue;
                    // The later index goes first so the other index stays valid in either list.
                    candidate = (i, Slot.Weapon1, buy);
                    offHand = (blade.Index, blade.Buy);
                    best = score;
                }
                blades.Add((i, buy, item));
            }
        }
        if (candidate is not { } pick) return false;
        Equip(pick.Index, pick.Buy, pick.Slot);
        if (offHand is { } second) Equip(second.Index, second.Buy, Slot.Weapon2);
        return true;

        void Equip(int index, bool buy, Slot slot)
        {
            if (buy) Choose(new Decision.Buy(index));
            Choose(new Decision.Equip(buy ? Inventory.Bag.Count - 1 : index, slot));
        }
    }

    // Compare the active bar on one unarmored target. Count one tick of guaranteed
    // wounds: repeated hits stack poison, but refresh bleed and burn.
    internal double Value(IEnumerable<Item> equipment)
    {
        var items = equipment.ToArray();
        var stats = HeroStats.Calculate(Hero, items);
        double damage = 0;
        foreach (var id in Hero.Skills.Append(SkillId.Basic))
        {
            var plan = SkillPlan.Build(Hero, stats, id);
            int crit = Math.Min(100, stats.CriticalChance + plan.ExtraCriticalChance);
            damage += plan.Hit * plan.Hits * (1 + crit * (stats.CriticalMultiplier - 100) / 10000.0);
            foreach (var wound in plan.Inflicts(Hero, equipment: items))
                damage += plan.Power(wound) * (wound == Status.Poison ? plan.Hits : 1);
        }
        return stats.Life + stats.Barrier + stats.Defense.Armor * .4 + stats.Defense.Chaos + stats.Defense.Magic +
            stats.Mana * 2 + 2 * damage / (Hero.Skills.Count + 1);
    }

    internal static Command Move(Character hero, Battle battle, int seed, Strategy strategy, int? priority = null,
        bool interrupt = false, bool empower = false, int flaskPercent = 50)
    {
        var combat = new Combat(hero, battle, seed);
        bool abstaining = battle.Contract is { Active: true, Kind: ContractKind.Abstinence };
        if (battle.Tactical && strategy == Strategy.Tactical && flaskPercent == 50) flaskPercent = 62;
        if (!abstaining && strategy != Strategy.Basic && battle.Life * 100 <= combat.Stats.Life * flaskPercent &&
            combat.Blocked(Command.Flask) == null)
            return Command.Flask;
        if (strategy != Strategy.Tactical)
            return Command.Attack(SkillId.Basic, battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive));
        var targets = Enumerable.Range(0, battle.Enemies.Count)
            .Where(i => battle.Enemies[i].Alive && (priority == null || priority == i || !battle.Enemies[priority.Value].Alive));
        var attacks = hero.Skills.Append(SkillId.Basic).SelectMany(id => targets.Select(i => Command.Attack(id, i)));
        var commands = attacks.Append(Command.Guard);
        if (interrupt && !battle.Tactical && !battle.InterruptSpent && battle.Room.Route == Route.Boss)
            commands = commands.Concat(attacks.Where(a => battle.CanInterrupt(a.Target))
                .Select(a => Command.Interrupt(a.Skill, a.Target)));
        if (empower && battle.CanEmpower(hero))
            commands = commands.Concat(attacks.Select(a => Command.Empower(a.Skill, a.Target)));
        var choice = commands.MaxBy(command => combat.Preview(command) is { } turn
            ? Score(turn.Next, combat.Stats) : double.NegativeInfinity);
        if (battle.Tactical && !battle.Guarded && choice.TargetsEnemy())
        {
            int beforeNext = Initiative.Wait(battle.HeroReadiness - Initiative.Threshold, Initiative.Rate(battle.HeroInitiative));
            bool waveDue = battle.NextWave is int turn && turn * Initiative.Tick - battle.Time < beforeNext;
            bool exposed = battle.Life * 2 < combat.Stats.Life || battle.Wounds.Has(Status.Shock);
            bool defender = hero.Path == Ascendancy.Guardian && battle.Enemies.Any(e => e.Alive && !e.Blocking);
            if (waveDue || defender || exposed)
            {
                var after = combat.Preview(choice)!.Next;
                if (!after.Won && (waveDue || defender || after.Enemies.Count(e => e.Alive) > 1
                    && after.Enemies.Count(e => e.Alive) == battle.Enemies.Count(e => e.Alive))) return Command.Guard;
            }
        }
        if (battle.Tactical && interrupt && choice.Kind == ActionKind.Attack && battle.CanInterrupt(choice.Target)
            && battle.Enemies[choice.Target].Energy >= 2)
        {
            bool wave = battle.NextWave is int tick && tick * Initiative.Tick - battle.Time <= Initiative.Tick;
            if (wave || battle.Wounds.Active.Count > 0 || battle.Life * 4 <= combat.Stats.Life * 3)
            {
                var mark = Command.Interrupt(choice.Skill, choice.Target);
                if (combat.Preview(mark)?.Next is { } marked && marked.Enemies[choice.Target].Alive &&
                    (wave || marked.Mana >= 2)) return mark;
            }
        }
        if (abstaining && combat.Preview(choice)!.Next.Life == 0 && combat.Blocked(Command.Flask) == null)
            return Command.Flask;
        return choice;
    }

    // One-ply: weigh incoming damage against the remaining threat and the cost of the next attack.
    private static double Score(Battle next, HeroStats stats)
    {
        if (next.Life == 0) return -1_000_000;
        if (next.Won) return 1_000_000 + next.Life;
        var remaining = next.Enemies.Where(e => e.Alive)
            .Sum(e => e.Health - e.Effects.Damage(e.Defense, remaining: true) * .45 + e.Strength);
        return next.Life + next.Barrier - next.Wounds.Damage(stats.Defense) +
            next.Mana * stats.Power * .08 - remaining * .65;
    }
}
