namespace BossOfTheDungeons.Tests.Simulation;

// See the same offers as the player. The material experiment restricts the type;
// the 48-build experiment keeps the original route and can use any material.
internal sealed class ForgeStrategy(DamageType? target = null, bool seek = false)
{
    internal sealed record Work(Slot Slot, EssencePlan Plan, int Tier, int Battles, int DecisionIndex);
    public List<Work> Orders { get; } = [];
    public bool SawBase { get; private set; }
    public int Detours { get; private set; }
    public bool StopAtFirstTemper { get; init; }
    public bool DeclineTemper { get; init; }
    private bool _finished;

    public Route Passage(Campaign run, Route[] routes, Route usual)
    {
        if (!seek || target == null || run.Depth < Essence.FirstFloor || Orders.Count != 0 ||
            run.Hero.EssenceCount(target.Value) != 0) return usual;

        int Sources(Route route)
        {
            var room = run.Scout(route);
            return room.Enemies.Count(enemy => Essence.From(room, enemy)?.Type == target);
        }

        var best = routes.MaxBy(Sources);
        if (Sources(best) <= Sources(usual)) return usual;
        Detours++;
        return best;
    }

    public void Improve(Campaign run, Func<IEnumerable<Item>, double> value)
    {
        var hero = run.Hero;
        var inventory = hero.Inventory;
        if (_finished || run.Depth < EssencePlan.MinimumLevel) return;
        if (inventory.Equipped.Values.Any(EssencePlan.Accepts)) SawBase = true;
        if (!SawBase || hero.Shards < 4) return;
        var stocked = Essence.All.Where(e => (target == null || target == e.Type) && hero.EssenceCount(e.Type) > 0).ToArray();
        if (stocked.Length == 0) return;

        double best = value(inventory.Equipped.Values) + .01;
        (Slot Slot, EssencePlan Plan)? choice = null;
        foreach (var (slot, item) in inventory.Equipped)
        {
            if (!EssencePlan.Accepts(item)) continue;
            for (int i = 0; i < item.Affixes.Length; i++)
            {
                foreach (var material in stocked) Consider(EssencePlan.Create(item, i, material.Type));
                Consider(EssencePlan.Create(item, i, null));
            }

            void Consider(EssencePlan? plan)
            {
                if (plan == null || !plan.CanPay(hero) || target != null && plan.Material.Type != target) return;
                double expected = 0;
                for (int i = 0; i < plan.Bands.Length; i++)
                {
                    var band = plan.Bands[i];
                    double low = value(inventory.Preview(plan.Preview(i, false), slot));
                    double high = band.Minimum == band.Maximum ? low : value(inventory.Preview(plan.Preview(i, true), slot));
                    expected += band.Chance * (low + high) / 200;
                }
                if (expected <= best) return;
                best = expected;
                choice = (slot, plan);
            }
        }
        if (choice is not { } pick) return;
        if (pick.Plan.Temper && StopAtFirstTemper)
        {
            _finished = true;
            if (DeclineTemper) return;
        }
        int battles = run.Atlas == null ? run.Cleared : run.Depth;
        int decisionIndex = run.History.Count;
        int shards = hero.Shards, units = hero.EssenceCount(pick.Plan.Material.Type);
        Assert.True(run.Play(new Decision.Unequip(pick.Slot)));
        int index = inventory.Bag.Count - 1;
        Assert.True(run.Play(pick.Plan.Order(index)));
        Assert.True(run.Play(new Decision.Equip(index, pick.Slot)));
        Assert.Equal(shards - pick.Plan.Shards, hero.Shards);
        Assert.Equal(units - pick.Plan.Units, hero.EssenceCount(pick.Plan.Material.Type));
        var result = inventory.Equipped[pick.Slot].Affixes[pick.Plan.Affix];
        Orders.Add(new(pick.Slot, pick.Plan, result.Tier, battles, decisionIndex));
    }
}
