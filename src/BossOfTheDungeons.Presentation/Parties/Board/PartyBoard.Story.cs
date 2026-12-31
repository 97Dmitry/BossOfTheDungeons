namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static readonly MenuChoice NamesMenu = new($"section-{RoomStory.Section}", NameScreen.Title);

    // A fallen member can still read the story, but does not vote.
    private static bool CanReadNames(PartyCampaign run, int seat) =>
        (uint)seat < run.Heroes.Count && run.CurrentHall == null && run.State == CampaignState.Camp && run.Pending == null;

    private static void DescribeNames(Panel lines, PartyCampaign run, int seat)
    {
        var pages = run.Story;
        if (run.State == CampaignState.Camp) Array.Reverse(pages);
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
