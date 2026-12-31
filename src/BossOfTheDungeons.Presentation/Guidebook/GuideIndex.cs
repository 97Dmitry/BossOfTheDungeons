using System.Collections.Immutable;

namespace BossOfTheDungeons.Presentation.Guidebook;

public sealed record GuideArticle(Node Text, string LinkTitle, ImmutableArray<Node> Links);
public sealed record GuideSection(string Name, int Total, ImmutableArray<GuideArticle> Entries, string Hint);

public static partial class DiscoveryGuide
{
    // Both directions use the same filtered edges. Scouting a room never adds
    // an enemy to the index and a lost trophy cannot appear in its loot list.
    public static ImmutableArray<GuideSection> Sections(Discoveries known)
    {
        var enemies = known.Enemies.Order().ToArray();
        var portraits = enemies.ToDictionary(kind => kind, Enemy);
        var drops = enemies.ToDictionary(kind => kind, _ => new List<Node>());

        GuideArticle Reward(Node prize, EnemyKind[] sources)
        {
            foreach (var kind in sources) drops[kind].Add(prize);
            return new(prize, "Где найти", [.. sources.Select(kind => portraits[kind])]);
        }

        var pages = Grimoire.All.Where(known.Skills.Contains).Select(id =>
        {
            var sources = Grimoire.Sources(id).Where(known.Enemies.Contains).ToArray();
            return Reward(Rare(id, sources), sources);
        }).ToImmutableArray();
        var items = known.Items.Order().Select(id =>
        {
            var sources = SourcesFor(id).Where(known.Enemies.Contains).ToArray();
            return Reward(Unique(id, sources), sources);
        }).ToImmutableArray();
        return
        [
            new("Враги", Enum.GetValues<EnemyKind>().Length,
                [.. enemies.Select(kind => new GuideArticle(portraits[kind], "Добыча", [.. drops[kind]]))],
                "Противник появится здесь, когда вы встретите его в бою."),
            new("Механики", Mechanics.Count,
                [.. Mechanics.Where(known.Events.Contains).Select(id => new GuideArticle(Mechanic(id), "", []))],
                "Правило откроется после первого срабатывания в бою."),
            new("Редкие приёмы", Grimoire.All.Length, pages, "Чтобы открыть приём, получите страницу с ним в награду."),
            new("Уникальные вещи", Enum.GetValues<UniqueId>().Length - 1, items,
                "Получите вещь в награду. В Атласе её нужно принести в убежище.")
        ];
    }
}
