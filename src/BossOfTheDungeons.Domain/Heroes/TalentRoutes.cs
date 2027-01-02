using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Domain.Heroes;

public static partial class Talents
{
    // Menu order groups similar effects. Map order connects builds that share a weapon or condition.
    private static Dictionary<Talent, ImmutableArray<TalentBranch>> BuildLinks()
    {
        Talent[] ring =
        [
            Vigor, IronFrame, Resolve, Decree, Static, Arc, Insight, Spark,
            Tinder, WeaponSparks, VenomSac, Blight, DarkInk, CrossCut, Barb, Temper,
            Might, Haft, Fault, Gust, Alloy, DeepWell, Pockets, Nimble,
            Fleet, Archer, Bodkin, Agility, Flurry, Balance, Reflex, Blood
        ];
        var branches = Branches.ToDictionary(b => b.Root);
        var links = new Dictionary<Talent, ImmutableArray<TalentBranch>>();
        for (int i = 0; i < ring.Length; i++)
        {
            var previous = branches[ring[(i + ring.Length - 1) % ring.Length]];
            var next = branches[ring[(i + 1) % ring.Length]];
            links.Add(ring[i], [previous, next]);
        }
        return links;
    }

    public static ImmutableArray<TalentBranch> Neighbours(TalentBranch branch) => Links[branch.Root];

    public static TalentBranch Start(CharacterClassEnum kind)
    {
        var root = kind switch
        {
            CharacterClassEnum.Warrior => Might,
            CharacterClassEnum.Shadow => VenomSac,
            CharacterClassEnum.Mage => Spark,
            CharacterClassEnum.ShadowMage => DarkInk,
            CharacterClassEnum.Rogue => Fault,
            CharacterClassEnum.Thief => Pockets,
            CharacterClassEnum.Paladin => Decree,
            CharacterClassEnum.Ranger => Archer,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return Branches.First(b => b.Root == root);
    }

    public static ImmutableArray<Talent> ShortestPath(Talent goal, IReadOnlySet<Talent> learned) =>
        Routes(goal, learned) is [var first, ..] ? first : [];

    // Search backwards one point at a time. Two routes may share a junction, so
    // discarding a node on its first visit would hide the second fork.
    public static ImmutableArray<ImmutableArray<Talent>> Routes(Talent goal, IReadOnlySet<Talent> learned)
    {
        var found = ImmutableArray.CreateBuilder<ImmutableArray<Talent>>();
        var queue = new Queue<ImmutableArray<Talent>>();
        queue.Enqueue([goal]);
        while (queue.TryDequeue(out var path))
        {
            if (found.Count > 0 && path.Length > found[0].Length) break;
            var node = path[0];
            if (!Rules.TryGetValue(node, out var rule) || learned.Contains(node) ||
                rule.Excludes is { } excluded && learned.Contains(excluded)) continue;
            if (CanReach(node, learned))
                found.Add(path);
            else if (found.Count == 0)
                foreach (var parent in rule.Parents)
                    if (!path.Contains(parent)) queue.Enqueue(path.Insert(0, parent));
        }
        return found.ToImmutable();
    }
}
