using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Presentation.Guidebook;

namespace BossOfTheDungeons.Desktop.Play;

internal static class FieldGuide
{
    public static Choice Link(Func<Discoveries> read) =>
        new("Энциклопедия", "Откройте статью о враге, чтобы увидеть его добычу. У находок указаны знакомые враги, которые их оставляют.",
            Open: () => Open(read()));

    public static Sheet Open(Discoveries known) => new(Screen.Archive, "Энциклопедия",
        DiscoveryGuide.Sections(known).Select(section => new Choice(section.Name,
            $"Открыто {section.Entries.Length}/{section.Total}. {section.Hint} Разведка и прогноз ничего не открывают.",
            section.Entries.IsEmpty ? "Нет открытых статей." : null,
            Open: () => new(Screen.Archive, section.Name, section.Entries.Select(Article).ToArray()))).ToArray());

    private static Choice Article(GuideArticle entry)
    {
        if (entry.Links.IsEmpty) return new(entry.Text.Name, entry.Text.Effect);
        string title = $"{entry.LinkTitle} · {entry.Text.Name}";
        return new(entry.Text.Name, $"{entry.Text.Effect} {entry.LinkTitle} ({entry.Links.Length}) →",
            Open: () => new(Screen.Archive, title, entry.Links.Select(node => new Choice(node.Name, node.Effect)).ToArray()));
    }
}
