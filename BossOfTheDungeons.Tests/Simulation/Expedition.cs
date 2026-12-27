namespace BossOfTheDungeons.Tests.Simulation;

internal enum Strategy { Basic, Equipped, Tactical }

// A reproducible playtest using only player-visible information and legal decisions.
// Basic: no camp decisions. Equipped: same build as Tactical, but just swings the weapon.
internal sealed class Expedition(CharacterClassEnum heroClass, int seed, Strategy strategy, Build? build = null)
{
    private readonly Campaign _run = Campaign.Start("Дозор", heroClass, seed);
    private Character Hero => _run.Hero;
    private Inventory Inventory => Hero.Inventory;
    private readonly List<int> _rounds = [];
    public IReadOnlyList<int> Rounds => _rounds;
    public int Reactions { get; private set; }

    public Campaign Play()
    {
        while (_run.State is CampaignState.Camp or CampaignState.Crowned)
        {
            if (_run.State == CampaignState.Crowned) Choose(new Decision.EnterEcho());
            if (strategy != Strategy.Basic) Prepare();
            var route = Dungeon.Routes(_run.Depth)[0];
            if (strategy != Strategy.Basic && route != Route.Boss && _run.Depth < 14)
                route = Route.Treasury;
            Choose(new Decision.Enter(route));
            while (_run.Battle is { } battle)
            {
                Choose(new Decision.Act(Move(battle)));
                if (_run.LastTurn!.Events.Any(e => e.Kind == EventKind.Reaction)) Reactions++;
                if (_run.Battle == null) _rounds.Add(battle.Round);
            }
        }
        return _run;
    }

    private void Choose(Decision decision)
    {
        if (!_run.Play(decision))
            throw new InvalidOperationException($"{heroClass} / {seed} / {_run.Depth}: {decision}");
    }

    private void Prepare()
    {
        if (build == null) DefaultBuild();
        else Apply(build);
        if (Hero.Health * 4 < Hero.Stats().Life * 3 && Hero.Gold >= _run.RestPrice) Choose(new Decision.Rest());
        while (Upgrade()) { }
        for (int i = Inventory.Bag.Count - 1; i >= 0; i--) Choose(new Decision.Trade(i, false));
    }

    private void Apply(Build target)
    {
        foreach (var id in target.Priorities)
            if (Hero.Points > 0 && Talents.CanReach(id, Hero.Learned)) Choose(new Decision.Learn(id));
        if (_run.Cleared < Dungeon.BossInterval) return;
        if (Hero.Path == Ascendancy.None)
        {
            Choose(new Decision.Specialize(target.Path));
            Choose(new Decision.Unlink(Support.Thrift));
            for (int i = 0; i < target.Skills.Length; i++)
                if (i >= Hero.Skills.Count || Hero.Skills[i] != target.Skills[i])
                    Choose(new Decision.SetSkill(i, target.Skills[i]));
        }
        foreach (var (support, skill) in target.Links)
            if (!Hero.Links.ContainsKey(support) && Hero.Level >= Skill.Unlock(support))
                Choose(new Decision.Link(support, skill));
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
        if (Hero.Skills.Count < Hero.SkillSlots) Choose(new Decision.SetSkill(2, third));
        if (Hero.LinkSlots > 1 && Hero.Links.Count == 1)
        {
            Choose(new Decision.Link(heroClass == CharacterClassEnum.Mage ? Support.Echo : Support.Fan, Hero.Skills[0]));
            Choose(new Decision.Link(Support.Leech, Hero.Skills[1]));
        }
        if (Hero.Skills.Count == 3 && !Hero.Links.ContainsKey(Support.Cull))
            Choose(new Decision.Link(Support.Cull, third));
    }

    private bool Upgrade()
    {
        double best = Value(Hero.Stats());
        (int Index, Slot Slot, bool Buy)? candidate = null;
        foreach (bool buy in new[] { false, true })
        {
            var items = buy ? _run.Shop.Products : Inventory.Bag;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (buy && item.Price > Hero.Gold) continue;
                foreach (var slot in Inventory.Slots(item))
                {
                    double score = Value(HeroStats.Calculate(Hero, Inventory.Preview(item, slot)));
                    if (score <= best + .01) continue;
                    candidate = (i, slot, buy);
                    best = score;
                }
            }
        }
        if (candidate is not { } pick) return false;
        if (pick.Buy) Choose(new Decision.Buy(pick.Index));
        Choose(new Decision.Equip(pick.Buy ? Inventory.Bag.Count - 1 : pick.Index, pick.Slot));
        return true;
    }

    private static double Value(HeroStats stats) =>
        stats.Life + stats.Barrier + stats.Defense.Armor * .4 + stats.Defense.Chaos + stats.Defense.Magic +
        stats.Power * 6 + stats.HitBonus * 1.3 + stats.DotBonus * .45 + stats.CriticalChance * 1.5 + stats.Focus * 2;

    private Command Move(Battle battle)
    {
        var combat = new Combat(Hero, battle, _run.Seed);
        if (strategy != Strategy.Basic && battle.Life * 2 <= combat.Stats.Life && combat.Blocked(Command.Flask) == null)
            return Command.Flask;
        if (strategy != Strategy.Tactical)
            return Command.Attack(SkillId.Basic, Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive));
        var commands = Hero.Skills.Append(SkillId.Basic)
            .SelectMany(id => Enumerable.Range(0, battle.Enemies.Count).Select(i => Command.Attack(id, i)))
            .Append(Command.Guard);
        return commands.MaxBy(command => combat.Preview(command) is { } turn
            ? Score(turn.Next, combat.Stats) : double.NegativeInfinity);
    }

    // One-ply: weigh incoming damage against the remaining threat and the cost of the next attack.
    private static double Score(Battle next, HeroStats stats)
    {
        if (next.Life == 0) return -1_000_000;
        if (next.Won) return 1_000_000 + next.Life;
        var remaining = next.Enemies.Where(e => e.Alive)
            .Sum(e => e.Health - e.Effects.Damage(e.Defense, remaining: true) * .45 + e.Strength);
        return next.Life + next.Barrier - next.Wounds.Damage(stats.Defense) +
            next.Focus * stats.Power * .08 - remaining * .65;
    }
}
