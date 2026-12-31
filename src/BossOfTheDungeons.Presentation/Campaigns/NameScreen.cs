namespace BossOfTheDungeons.Presentation.Campaigns;

internal static class NameScreen
{
    public const string Title = "Имена на воротах";
    public const string BeforeFight = "N Имена на воротах · Ответьте до боя.";

    public static void Open(Session session) => Browse(session.Menu, session.Run.Story, session);

    // An unfinished attempt in the archive may still have unanswered questions.
    // Only the live camp is allowed to present their choices.
    public static void Read(Menu menu, StoryPage[] pages) => Browse(menu, pages, null);

    private static void Browse(Menu menu, StoryPage[] pages, Session? camp)
    {
        int selected = camp == null ? 0 : pages.Length - 1;
        while (!menu.Exiting && pages.Length != 0)
        {
            bool CanAnswer(StoryPage entry) => camp != null && entry.Options.Length > 0;
            var names = pages.Select(entry => new Option(entry.Speaker, Labels.Floor(entry.Floor),
                CanAnswer(entry) ? Tone.Gold : Tone.Teal, Marker: CanAnswer(entry) ? "◆" : null)).ToArray();
            var page = new Page(Title, names, i => Preview(pages[i]))
            {
                Tag = camp == null ? "ХРОНИКА" : "ЛАГЕРЬ",
                Aside = i => Illustrations.Memento(pages[i]),
                Animated = true,
                Horizontal = true,
                Draw = view =>
                {
                    var entry = pages[view.Choice];
                    view.Heading();
                    if (view.Wide) view.ListAndDetails(NameScene.Draw(view, entry), "ИМЕНА", entry.Title.ToUpperInvariant());
                    else
                    {
                        // Four tabs leave the full remarks visible above the fold at 42×16.
                        for (int i = 0; i < names.Length; i++)
                        {
                            int left = i * view.Width / names.Length;
                            int width = (i + 1) * view.Width / names.Length - left;
                            bool here = i == view.Choice;
                            if (here) view.Screen.Fill(left, 1, width, 1, Tone.Rust);
                            view.Screen.Text(left, 1, width, $"{(here ? '▸' : ' ')}{i + 1} {names[i].Marker}{names[i].Label}",
                                here ? Tone.Gold : names[i].Color, true);
                        }
                        view.Caption(2, 2, view.Width - 4, $"{entry.Title} · {Labels.Floor(entry.Floor)}");
                        view.Details(0, 3, view.Width, view.Bottom - 3);
                    }
                    view.Controls = CanAnswer(entry)
                        ? "←→ имена  Enter к ответам  [ ]  Esc"
                        : "←→ имена  Enter читать  [ ]  Esc";
                }
            };
            selected = menu.Choose(page, selected);
            if (selected < 0) return;
            var entry = pages[selected];
            if (camp != null && entry.Options.Length != 0)
            {
                if (Answer(camp, entry)) pages = camp.Run.Story;
            }
            else
            {
                menu.Choose(new Page(entry.Title, [new("К списку имён")], _ => Preview(entry))
                {
                    Tag = Dungeon.Region(entry.Floor),
                    Header = new Panel { { entry.Speaker, Tone.Gold } },
                    Aside = _ => Illustrations.Memento(entry)
                });
            }
        }
    }

    internal static Panel Preview(StoryPage entry)
    {
        var panel = new Panel { { $"Ворота · {entry.Inscription}", Tone.Copper }, entry.Summary };
        if (entry.Ending != null) panel.Add(entry.Ending, Tone.Teal);
        panel.Add(entry.Dialogue, Tone.Gold);
        return panel;
    }

    private static bool Answer(Session session, StoryPage entry)
    {
        var answers = entry.Options.Select(option => new Option(option.Label)).ToArray();
        var page = new Page(entry.Title, answers, i => new Panel
        {
            { entry.Options[i].Consequence, Tone.Teal },
            { "До входа в зал можно отложить ответ.", Tone.Dim }
        })
        {
            Header = new Panel { { entry.Speaker, Tone.Gold } },
            Tag = Dungeon.Region(entry.Floor),
            Aside = _ => Illustrations.Memento(entry),
            Animated = true,
            Draw = view =>
            {
                view.Heading();
                int y = NameScene.Draw(view, entry);
                if (y == 1) y = view.Header(y);
                if (view.Width >= 90) view.ListAndDetails(y, "ОТВЕТ", "ПОСЛЕДСТВИЯ");
                else
                {
                    view.Choices(0, y, view.Width, answers.Length);
                    y += answers.Length + 1;
                    view.Caption(2, y++, view.Width - 4, "ПОСЛЕДСТВИЯ");
                    view.Details(0, y, view.Width, view.Bottom - y);
                }
            },
            Footer = "↑↓ Enter выбрать  [ ]  Esc отложить"
        };
        int selected = 0;
        while ((selected = session.Menu.Choose(page, selected)) >= 0)
        {
            var reply = entry.Options[selected];
            var question = new Panel
            {
                { "Изменить решение будет нельзя.", Tone.Ember },
                reply.Consequence
            };
            if (session.Menu.Confirm(entry.Title, question, reply.Label)) return session.Play(reply.Order);
        }
        return false;
    }
}
