using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class StoryPainter(Canvas c)
{
    public static Rectangle First => new(700, 9, 224, 48);
    public static Rectangle Previous => new(700, 727, 66, 48);
    public static Rectangle Next => new(778, 727, 66, 48);
    public static Rectangle Latest => new(856, 727, 304, 48);

    public static void Plaque(Canvas c, StoryPage page, bool map)
    {
        var box = map ? CampLayout.MapNames : CampLayout.Names;
        bool open = page.Options.Length != 0;
        var accent = open ? Gold : Teal;
        c.Fill(box.X, box.Y, box.Width, box.Height, open ? new(52, 33, 25) : Ink);
        c.Frame(box, Brass, 2);
        c.Gem(box.Left, box.Center.Y, 5, Gold);
        c.Gem(box.Right, box.Center.Y, 5, Gold);
        string label = c.Hints("N   ") + StoryBook.Title;
        if (map)
            c.Label($"{label}   ·   {page.Inscription}", box.Center.X, box.Y + 10, 25, accent, box.Width - 26, true);
        else
        {
            c.Label(label, box.Center.X, box.Y + 7, 26, accent, box.Width - 32, true, true);
            c.Label(page.Inscription, box.Center.X, box.Y + 40, 23, Paper, box.Width - 32, true);
        }
    }

    // One column per speaker, one row per expression. Keep a two-pixel
    // inset so linear sampling cannot pick up a neighbouring portrait.
    internal static Rectangle Cell(StoryChapter chapter, StoryMood mood) =>
        new((int)chapter * 362 + 2, (int)mood * 362 + 2, 358, 358);

    public void Draw(StoryPage page, Choice chosen, string accept)
    {
        var extra = chosen.Detail == page.Summary ? null : chosen.Detail;
        var place = $"{Dungeon.Region(page.Floor)} · Этаж {page.Floor}";
        Paint(page.Chapter, page.Mood, place, page.Speaker, page.Inscription,
            page.Summary, page.Dialogue, page.Ending ?? extra, accept, page.Ending == null ? null : extra);
        if (chosen.Conversation is { } line)
        {
            c.Fill(936, 9, 468, 48, Ink * .95f);
            c.Label($"{page.Caption}   ·   {line.Index + 1} / {line.Count}", 1170, 17, 26, Gold, 445, true, true);
            c.Button(First, "Home   К началу", false);
            c.Button(Previous, "←", false);
            c.Button(Next, "→", false);
            c.Button(Latest, "End   К последней реплике", false);
        }
    }

    public void Draw(RoomStory page, Choice chosen, string accept)
    {
        string? action = page.Voting || chosen.ProposesAnswer ? chosen.Detail : null;
        Paint(page.Chapter, page.Mood, page.Title, page.Speaker, page.Inscription,
            page.Summary, page.Dialogue, page.Ending ?? action, accept, null);
    }

    private void Paint(StoryChapter chapter, StoryMood mood, string title, string speaker,
        string inscription, string summary, string dialogue, string? outcome, string accept, string? footer)
    {
        var accent = mood switch
        {
            StoryMood.Relief => Gold,
            StoryMood.Grief => Muted,
            _ => Teal
        };
        var panel = new Rectangle(698, 65, 708, 642);
        c.Fill(panel.X, panel.Y, panel.Width, panel.Height, Ink * .95f);
        c.Frame(panel, Brass);
        var portrait = new Rectangle(722, 89, 262, 262);
        c.Light(856, 206, 242, accent * .29f);
        c.Portrait(portrait, Cell(chapter, mood));
        c.Frame(portrait, Gold);
        portrait.Inflate(5, 5);
        c.Frame(portrait, Brass);
        c.Label(title, 1012, 91, 24, accent, 365);
        c.Label(speaker, 1011, 124, 37, Gold, 365, title: true);
        c.Paragraph(summary, 1012, 181, 369, 23, Paper, 121);
        c.Fill(1008, 308, 375, 41, new Color(46, 34, 26));
        c.Frame(new(1008, 308, 375, 41), Brass);
        c.Label(inscription, 1196, 315, 22, Gold, 357, true, true);
        c.Paragraph(dialogue, 728, 379, 646, 27, Paper, 116);
        c.Fill(728, 501, 646, 1, Brass);
        c.Gem(1051, 501, 5, Gold);
        if (outcome != null) c.Paragraph(outcome, 728, 516, 646, 24, accent, 104);
        c.Button(Stage.Accept, accept, true);
        if (footer != null)
        {
            c.Fill(698, 720, 467, 78, Ink * .95f);
            c.Paragraph(footer, 710, 725, 444, 20, Paper, 66);
        }
    }
}
