using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Domain.Heroes;

public sealed record TalentArea(CharacterClassEnum Class, string Name, ImmutableArray<TalentBranch> Branches);

public static partial class Talents
{
    public static TalentArea AreaOf(TalentBranch branch) => AreaByRoot[branch.Root];

    // The catalogue is ordered by effect. The map follows the eight starting areas.
    private static ImmutableArray<TalentArea> BuildAreas()
    {
        var branches = Branches.ToDictionary(b => b.Root);
        TalentArea Area(CharacterClassEnum kind, string name, params Talent[] roots) =>
            new(kind, name, [.. roots.Select(root => branches[root])]);

        return
        [
            Area(CharacterClassEnum.Warrior, "Арсенал", Barb, Temper, Might, Haft,
                Spearhead, RamHead, Lint, Drill, Headsman),
            Area(CharacterClassEnum.Shadow, "Аптекарский двор", VenomSac, Blight, CrossCut, Flurry,
                MilkFang, Lancet, Alembic, SoftSoles, Mortar),
            Area(CharacterClassEnum.Mage, "Литейная", Arc, Insight, Spark, Tinder,
                CopperRod, Firebox, SandGlass, CopperPlate, PageMark),
            Area(CharacterClassEnum.ShadowMage, "Скрипторий", WeaponSparks, DarkInk, Alloy, DeepWell,
                CurseSeal, Parchment, LampWick, CipherInk, Wax),
            Area(CharacterClassEnum.Rogue, "Каменоломня", Balance, Fault, Gust, Nimble,
                PickHead, SmithArm, FlankStep, Cleaver, Wrestler),
            Area(CharacterClassEnum.Thief, "Рынок", Pockets, Reflex, Agility, Static,
                BootKnife, Wire, Knucklebones, BrassKnuckles, Lining),
            Area(CharacterClassEnum.Paladin, "Лазарет", Blood, Vigor, IronFrame, Decree,
                Bandage, Mail, ChoirBoy, Watchman, Witness),
            Area(CharacterClassEnum.Ranger, "Сторожевая башня", Fleet, Archer, Bodkin, Resolve,
                BowStave, Quiver, Snare, Scout, HuntingBlind)
        ];
    }

    private static Dictionary<Talent, ImmutableArray<TalentBranch>> BuildLinks()
    {
        var ring = Areas.SelectMany(area => area.Branches).ToArray();
        var branches = ring.ToDictionary(b => b.Root);
        var links = new Dictionary<Talent, ImmutableArray<TalentBranch>>();
        for (int i = 0; i < ring.Length; i++)
            links.Add(ring[i].Root, [ring[(i + ring.Length - 1) % ring.Length], ring[(i + 1) % ring.Length]]);

        // A junction is the same purchase from either direction. Keep the two ring
        // edges first so a complete circuit never depends on which crossings are open.
        (Talent From, Talent To)[] crossings =
        [
            (Barb, VenomSac), (VenomSac, Blood), (Blood, Barb),
            (Temper, BowStave), (Might, PickHead), (Haft, SmithArm), (Spearhead, Bodkin),
            (RamHead, Fault), (Lint, Bandage), (Drill, Watchman), (Headsman, Scout),
            (Blight, CurseSeal), (CrossCut, LampWick), (Flurry, BrassKnuckles),
            (MilkFang, Snare), (Lancet, Parchment), (Alembic, Firebox),
            (SoftSoles, BootKnife), (Mortar, Wax), (Arc, Static),
            (Insight, DeepWell), (Spark, LampWick), (Tinder, WeaponSparks), (CopperRod, ChoirBoy),
            (SandGlass, Resolve), (CopperPlate, Wire), (PageMark, CipherInk),
            (DarkInk, Witness), (Alloy, Quiver), (Balance, Agility), (Gust, Archer),
            (Nimble, Fleet), (FlankStep, Reflex), (Cleaver, Knucklebones),
            (Wrestler, Vigor), (Pockets, Mail), (IronFrame, Lining), (Decree, HuntingBlind)
        ];
        foreach (var (from, to) in crossings)
        {
            links[from] = links[from].Add(branches[to]);
            links[to] = links[to].Add(branches[from]);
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
