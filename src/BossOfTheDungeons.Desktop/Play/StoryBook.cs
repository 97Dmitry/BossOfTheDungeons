using BossOfTheDungeons.Domain.Campaigns;

namespace BossOfTheDungeons.Desktop.Play;

internal static class StoryBook
{
    public const string Title = "Имена на воротах";

    public static Choice Link(StoryPage[] stories)
    {
        var current = stories[^1];
        return new(Title, current.Options.Length == 0 ? current.Summary : current.Dialogue,
            Open: () => current.Options.Length == 0 ? Pages(stories) : Talk(stories))
        { Story = current };
    }

    // Open directly at today's replies. Reading an earlier exchange, closing
    // the book or dismissing a confirmation must never commit a default reply.
    private static Sheet Talk(StoryPage[] stories)
    {
        var page = stories[^1];
        var rows = page.Options.Select(option =>
            new Choice(option.Label, option.Consequence, Order: option.Order,
                Confirmation: $"{option.Label}? {option.Consequence} Отменить выбор нельзя.")
            { Story = page }).ToList();
        if (stories.Length > 1)
            rows.Add(new("Предыдущие встречи", "Перечитайте записи у ворот.", Open: () => Pages(stories[..^1]))
            { Story = page });
        return new(Screen.Story, page.Title, rows);
    }

    // Archives deliberately reuse the same art and prose, never the live orders.
    public static Sheet Pages(StoryPage[] stories) => new(Screen.Story, Title,
        stories.Select(Read).ToArray(), stories[0].Ending != null ? 0 : stories.Length - 1);

    private static Choice Read(StoryPage page)
    {
        var lines = page.Conversation();
        Choice At(int index)
        {
            var line = lines[index];
            return new(line.Title, line.Summary, Adjust: delta => At(Math.Clamp(index + delta, 0, lines.Length - 1)))
            {
                Story = line,
                Conversation = (index, lines.Length)
            };
        }
        return lines.Length > 1 ? At(lines.Length - 1) : new(page.Title, page.Summary) { Story = page };
    }
}
