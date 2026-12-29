using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Units;

public sealed partial class Character
{
    private readonly Dictionary<Rescue, int> _rescues = [];
    public int Resurrections { get; private set; }
    public int Count(Rescue item) => _rescues.GetValueOrDefault(item);
    internal void AddRescue(Rescue item, int amount) => _rescues[item] = Count(item) + amount;

    internal Revival PreviewSeal()
    {
        var next = HeroStats.Calculate(this, Inventory.Equipped.Values, ActiveSet.Aura, Resurrections + 1);
        return new(Math.Max(1, next.Life / 2), Stats(), next, Resurrections + 1);
    }

    internal void Resurrect()
    {
        var revival = PreviewSeal();
        Resurrections = revival.Resurrections;
        LifeFraction = (decimal)revival.Life / revival.After.Life;
    }
}
