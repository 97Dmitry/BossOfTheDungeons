namespace BossOfTheDungeons.Presentation.Expeditions;

internal static class AtlasMap
{
    private static readonly District[] Gates = [District.Foundry, District.Gardens, District.Observatory];

    public static void Draw(Layout view, Atlas city, District? selected)
    {
        view.Heading();
        int next = 1;
        if (view.Width >= 63 && view.Bottom >= 18)
            next = Districts(view, city, selected);
        string subtitle = selected is { } id ? $"Правитель · {Bestiary.Get(Atlas.Ruler(id)).Name}" : "ПОДРОБНОСТИ";
        view.ListAndDetails(next, "КАРТА", subtitle);
    }

    private static int Districts(Layout view, Atlas city, District? selected)
    {
        var screen = view.Screen;
        bool portraits = view.Bottom >= (view.Wide ? 22 : 26);
        int baseline = portraits ? 8 : 1;
        int paths = baseline + 2;
        int middle = view.Width / 2;
        int width = view.Width / 3;
        for (int i = 0; i < Gates.Length; i++)
        {
            District id = Gates[i];
            var ruler = Atlas.Ruler(id);
            int center = middle + (i - 1) * width;
            bool lit = city.Seals.Contains(id);
            bool current = id == selected;
            if (portraits)
            {
                var color = Sprites.Accent(ruler);
                int left = center - width / 2;
                if (current) screen.Fill(left + 1, 1, width - 2, baseline, Tone.Slate);
                screen.Rule(left + 2, baseline, width - 4, current ? color : Tone.Edge, '━');
                for (int j = 0; j < 6; j++)
                {
                    int x = j % 2 == 0 ? left + 3 : left + width - 4;
                    screen.Put(x + j % 3 - 1, 2 + j, (view.Phase + j + i) % 6 == 0 ? '✦' : '·',
                        current || lit ? color : Tone.Edge);
                }
                Sprites.Monster(ruler).Paint(screen, center, baseline, color, current ? Tone.Gold : Tone.Mist);
            }
            string title = $"{(lit ? '◆' : '◇')} {Atlas.Describe(id).Name}";
            screen.Text(center - width / 2, baseline + 1, width, current ? $"▸ {title} ◂" : title,
                current ? Tone.Gold : lit ? Tone.Teal : Tone.Paper, true);
            var ink = lit ? Tone.Teal : Tone.Edge;
            if (i != 1)
            {
                screen.Rule(Math.Min(center, middle) + 1, paths, width - 1, ink);
                if (lit) screen.Put(center + (1 - i) * (1 + view.Phase % (width - 1)), paths, '◆', Tone.Gold);
            }
            screen.Put(center, paths, i == 0 ? '╰' : i == 2 ? '╯' : '╬', ink);
        }
        string heart = city.HeartOpen ? "◆ Сердце города · открыто" : $"◇ Сердце города · {city.Seals.Count}/3";
        screen.Text(0, paths + 1, view.Width, selected == District.Heart ? $"▸ {heart} ◂" : heart,
            selected == District.Heart ? Tone.Gold : city.HeartOpen ? Tone.Violet : Tone.Dim, true);
        return paths + 3;
    }
}
