namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class Encyclopedia
{
    public static void Show(Menu menu, Discoveries known)
    {
        var sections = DiscoveryGuide.Sections(known);
        var page = new Page("Энциклопедия", sections.Select(s => new Option(s.Name, $"{s.Entries.Length}/{s.Total}")).ToArray(),
            i => new Panel { sections[i].Hint, { "Разведка и прогноз ничего не открывают.", Tone.Dim } });
        int selected = 0;
        while (!menu.Exiting)
        {
            selected = menu.Choose(page, selected);
            if (selected < 0) return;
            var section = sections[selected];
            if (section.Entries.IsEmpty) continue;
            var options = section.Entries.Select(n => new Option(n.Text.Name)).ToArray();
            int entry = 0;
            var list = new Page(section.Name, options, i =>
            {
                var article = section.Entries[i];
                var panel = new Panel { { article.Text.Name, Tone.Gold } };
                if (!article.Links.IsEmpty) panel.Add($"Enter · {article.LinkTitle} ({article.Links.Length})", Tone.Teal);
                panel.Add(article.Text.Effect);
                return panel;
            })
            { Tag = $"ОТКРЫТО {options.Length}/{section.Total}" };
            while (!menu.Exiting && (entry = menu.Choose(list, entry)) >= 0)
                Read(menu, section.Entries[entry]);
        }
    }

    private static void Read(Menu menu, GuideArticle article)
    {
        if (article.Links.IsEmpty)
        {
            menu.Show(article.Text.Name, new Panel { article.Text.Effect }, "Назад");
            return;
        }

        menu.Choose(new Page($"{article.LinkTitle} · {article.Text.Name}",
            article.Links.Select(node => new Option(node.Name)).ToArray(), i => new Panel
            {
                { article.Links[i].Name, Tone.Gold }, article.Links[i].Effect
            }));
    }
}
