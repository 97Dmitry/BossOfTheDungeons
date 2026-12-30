namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class Encyclopedia
{
    private sealed record Section(string Name, int Total, Node[] Entries, string Hint);

    public static void Show(Menu menu, Discoveries known)
    {
        Section[] sections =
        [
            new("Враги", Enum.GetValues<EnemyKind>().Length,
                [.. known.Enemies.Order().Select(DiscoveryGuide.Enemy)], "Противник появится здесь, когда вы встретите его в бою."),
            new("Механики", DiscoveryGuide.Mechanics.Count,
                [.. DiscoveryGuide.Mechanics.Where(known.Events.Contains).Select(DiscoveryGuide.Mechanic)],
                "Правило откроется после первого срабатывания в бою."),
            new("Редкие приёмы", Grimoire.All.Length,
                [.. Grimoire.All.Where(known.Skills.Contains).Select(DiscoveryGuide.Rare)], "Чтобы открыть приём, получите страницу с ним в награду."),
            new("Уникальные вещи", Enum.GetValues<UniqueId>().Length - 1,
                [.. known.Items.Order().Select(DiscoveryGuide.Unique)], "Получите вещь в награду. В Атласе её нужно принести в убежище.")
        ];
        var page = new Page("Энциклопедия", sections.Select(s => new Option(s.Name, $"{s.Entries.Length}/{s.Total}")).ToArray(),
            i => new Panel { sections[i].Hint, { "Разведка и прогноз ничего не открывают.", Tone.Dim } });
        int selected = 0;
        while (!menu.Exiting)
        {
            selected = menu.Choose(page, selected);
            if (selected < 0) return;
            var section = sections[selected];
            if (section.Entries.Length == 0) continue;
            var options = section.Entries.Select(n => new Option(n.Name)).ToArray();
            int entry = 0;
            var list = new Page(section.Name, options, i => new Panel
            {
                { section.Entries[i].Name, Tone.Gold }, section.Entries[i].Effect
            })
            { Tag = $"ОТКРЫТО {options.Length}/{section.Total}" };
            while (!menu.Exiting && (entry = menu.Choose(list, entry)) >= 0)
                menu.Show(section.Entries[entry].Name, new Panel { section.Entries[entry].Effect }, "Назад");
        }
    }
}
