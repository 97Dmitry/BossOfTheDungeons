namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static readonly MenuChoice NamesMenu = new($"section-{RoomStory.Section}", NameScreen.Title);

    private static IEnumerable<MenuChoice> StoryLinks(StoryPage[] pages, string section)
    {
        if (RoomStory.Select(pages, section) is not { } current) yield break;
        var latest = pages[^1];
        if (section != RoomStory.Section)
        {
            string label = latest.Options.Length > 0 ? "К вопросу" : "К последней записи";
            yield return new(NamesMenu.Id, $"{label} · {latest.Speaker}");
        }
        foreach (var page in pages)
        {
            StoryPage[] entries = page.Chapter == current.Chapter ? page.Conversation() : [page];
            foreach (var entry in entries)
                if (entry != current && entry != latest)
                    yield return new($"section-{RoomStory.PageKey(entry)}", $"{entry.Speaker} · {entry.Caption}");
        }
    }

    private static void DescribeNames(Panel lines, PartyCampaign run, int seat, StoryPage[] pages)
    {
        foreach (var page in pages)
        {
            lines.Title($"{page.Title} · {page.Inscription}");
            lines.Add(page.Summary);
            if (page.Ending != null) lines.Add(page.Ending);
            lines.Add($"{page.Speaker} · {page.Dialogue}", Tone.Teal);
            if (page.Options.Length == 0) continue;
            if (!run.CanProposeTestimony(page.Options[0].Order))
                lines.Hint("В журнале осталось место только на бой.");
            else if (seat == run.Leader)
                lines.Hint("Предложите ответ. Решают все живые герои.");
            else
                lines.Hint($"Ответ предложит лидер · {run.Heroes[run.Leader].Name}.");
        }
    }
}
