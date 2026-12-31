namespace BossOfTheDungeons.Presentation.Camp;

// This is another view of the same menu. A number always belongs to the same
// camp service, regardless of terminal size or the order of the icons.
internal static class CampPlan
{
    private static readonly Sprite Forge = new("""
        ..........###..
        ...f......#x#..
        ..ff*.....#+#..
        ..+**+....#+#..
        .#+ff+#...#x#..
        .#xxxx#...#x#..
        .#xffx#..oooooo
        .#xf*x#.######.
        .#xffx#...##...
        .#####r..####..
        """);
    private static readonly Sprite Market = new("""
        ......***......
        ....++ooo++....
        ...++o++o+++...
        ..++oo++oo+++..
        .++ooo++ooo+++.
        .:++oo++ooo++:.
        ..#...*...*.#..
        ..#.*.*..***#..
        .rrrrrrrrrrrrr.
        ..#:::xxx:::#..
        """);
    private static readonly Sprite Archive = new("""
        .......*.......
        ......***......
        ..ooo..+..ooo..
        .o###oo+oo###o.
        .o+###+*+###+o.
        .o##+##+##+##o.
        .o+####+####+o.
        .ooooo#+#ooooo.
        .:::::ooo:::::.
        .......+.......
        """);

    public static Page Build(Campaign run, Dungeon? room, Option[] options, Func<int, Panel> details,
        IReadOnlyList<Key> shortcuts)
    {
        bool refuge = room == null;
        int depth = run.DisplayDepth;
        var halls = room == null ? [] : run.Routes
            .Select(route => route == room.Route ? room : run.Scout(route)).ToArray();
        string destination = refuge ? Labels.Progress(run) : Dungeon.Gate(run.Seed, depth);
        string rest = refuge ? "7 Оберег" : $"7 Отдых · {run.RestPrice} з.";
        string? side = CacheScreen.Status(run) ?? TradeScreen.Status(run);
        var hero = run.Hero;
        string wallet = $"{Labels.Wallet(hero)}   ЖЗ {hero.Health}/{hero.Stats().Life}";
        return new Page(refuge ? "План убежища" : $"План лагеря · {Labels.Floor(depth)}", options, details)
        {
            Tag = refuge ? "АТЛАС ИЗНАНКИ" : Dungeon.Region(depth),
            Shortcuts = shortcuts,
            Animated = true,
            Draw = view =>
            {
                view.Heading();
                view.Screen.Text(0, 1, view.Width, wallet, Tone.Gold, true);
                int y = Approach(view, depth, destination, halls, room?.Route);
                y = Services(view, y, rest);
                if (side != null) view.Screen.Text(0, y++, view.Width, side, Tone.Gold, true);
                if (view.Bottom >= 19) y++;
                string label = view.Choice == 7 ? "ХРАНИТЕЛЬ ХРОНИКИ" : options[view.Choice].Label.ToUpperInvariant();
                view.Caption(2, y++, view.Width - 4, label);
                view.Details(0, y, view.Width, view.Bottom - y);
                string adjust = halls.Length > 1 && view.Choice == 0 ? "←→ зал  " : "";
                view.Controls = $"1–9  {adjust}[ ] текст  Esc назад";
            }
        };
    }

    private static int Approach(Layout view, int depth, string destination, Dungeon[] halls, Route? selected)
    {
        int y = 2;
        if (selected == null)
        {
            view.Screen.Text(0, y++, view.Width, destination, Tone.Teal, true);
            Place(view, 0, 1, y++, "1 Карта Изнанки", Tone.Gold, full: true);
            return y;
        }

        int first = depth - (depth - 1) % Dungeon.BossInterval;
        string path = Trail(first, first + Dungeon.BossInterval - 1, depth);
        string trail = selected == Route.Boss ? $"{path}  Обязательный бой" : $"{path}  {destination}";
        bool wrap = trail.Length > view.Width;
        view.Screen.Text(0, y++, view.Width, wrap ? path : trail, Tone.Teal, true);
        if (wrap) view.Screen.Text(0, y++, view.Width, destination, Tone.Teal, true);
        Place(view, 0, 1, y++, "1 Разведка", Tone.Gold, full: true);
        if (selected == Route.Boss)
        {
            var prize = Rewards.Guaranteed(halls[0]);
            view.Screen.Text(0, y++, view.Width, $"◆ {destination}", Tone.Ember, true);
            view.Screen.Text(0, y++, view.Width, $"+{prize.Gold} з. · +{prize.Shards} оск. · Лечение {prize.HealPercent}%", Tone.Green, true);
            return y;
        }

        bool extra = view.Bottom >= 19;
        foreach (var (column, hall) in halls.Index())
        {
            if (hall.Route == Route.Secret) continue;
            int width = view.Width / 3;
            int x = Center(view, column) - width / 2;
            bool active = hall.Route == selected;
            if (active) view.Screen.Fill(x, y, width, extra ? 3 : 2, Tone.Slate);
            string name = (active ? "▸" : "") + Dungeon.Describe(hall.Route, hall.Depth).Name;
            view.Screen.Text(x, y, width, name, active ? Tone.Gold : Tone.Paper, true);
            var reward = Rewards.Guaranteed(hall);
            if (extra)
            {
                view.Screen.Text(x, y + 1, width, $"+{reward.Gold} з.", Tone.Gold, true);
                view.Screen.Text(x, y + 2, width, $"Лечение {reward.HealPercent}%", Tone.Green, true);
            }
            else
            {
                string prize = $"+{reward.Gold} з. ЖЗ+{reward.HealPercent}%";
                view.Screen.Text(x, y + 1, width, prize, Tone.Green, true);
            }
        }
        y += extra ? 3 : 2;
        if (halls[^1] is { Route: Route.Secret } crypt)
        {
            var prize = Rewards.Guaranteed(crypt);
            bool active = selected == Route.Secret;
            if (active) view.Screen.Fill(0, y, view.Width, 1, Tone.Rust);
            string title = Dungeon.Describe(crypt.Route, depth).Name;
            string risk = view.Wide ? $" · {crypt.Enemies[0].Name} · Реликвия" : "";
            string terms = $"+{prize.Gold} з. ЖЗ+{prize.HealPercent}%";
            view.Screen.Text(0, y++, view.Width, $"{(active ? '▸' : '◇')} {title}{risk} · {terms}",
                active ? Tone.Gold : Tone.Violet, true);
        }
        return y;
    }

    private static int Services(Layout view, int y, string rest)
    {
        bool artwork = view.Bottom - y >= 18 && view.Width >= 60;
        int left = Center(view, 0), middle = Center(view, 1), right = Center(view, 2);
        if (artwork)
        {
            y += 6;
            Forge.Paint(view.Screen, left, y - 1, Tone.Ember, Tone.Gold);
            Market.Paint(view.Screen, middle, y - 1, Tone.Teal, Tone.Gold);
            Archive.Paint(view.Screen, right, y - 1, Tone.Violet, Tone.Gold);
            view.Screen.Put(left - 4, y - 6, view.Phase % 3 == 0 ? '✦' : '·', Tone.Ember);
        }
        Place(view, 3, 0, y, "4 Кузнец", Tone.Ember);
        Place(view, 5, 1, y, "6 Торговец", Tone.Teal);
        Place(view, 7, 2, y++, view.Wide ? "8 Хранитель хроники" : "8 Хроника", Tone.Violet);
        view.Screen.Rule(left + 1, y, right - left - 1, Tone.Copper);
        view.Screen.Put(left, y, '╰', Tone.Copper);
        view.Screen.Put(right, y, '╯', Tone.Copper);
        view.Screen.Put(middle, y++, '╬', Tone.Copper);
        Place(view, 6, 1, y++, rest, Tone.Green, full: true);
        Place(view, 1, 0, y, "2 Умения", Tone.Paper);
        Place(view, 2, 1, y, "3 Таланты", Tone.Paper);
        Place(view, 4, 2, y++, view.Wide ? "5 Снаряжение" : "5 Вещи", Tone.Paper);
        Place(view, 8, 0, y, "9 Дары", Tone.Violet);
        Place(view, 9, 1, y, view.Wide ? "R Энциклопедия" : "R Книга", Tone.Copper);
        if (view.Page.Shortcuts.Contains(Key.N))
            Place(view, 10, 2, y, view.Wide ? $"N {NameScreen.Title}" : "N Имена", Tone.Teal);
        return y + 1;
    }

    private static int Center(Layout view, int column) => (column * 2 + 1) * view.Width / 6;

    private static void Place(Layout view, int index, int column, int y, string name, Tone ink, bool full = false)
    {
        bool active = view.Choice == index;
        bool locked = view.Page.Options[index].Blocked != null;
        int width = full ? view.Width : view.Width / 3;
        int left = Center(view, column) - width / 2;
        if (active) view.Screen.Fill(left, y, width, 1, Tone.Rust);
        view.Screen.Text(left, y, width, (active ? "▸" : locked ? "×" : " ") + name, active ? Tone.Gold : locked ? Tone.Dim : ink, true);
    }

    internal static string Trail(int first, int last, int current) =>
        string.Join("─", Enumerable.Range(first, last - first + 1)
            .Select(floor => $"{(floor < current ? "✓" : floor == current ? "◈" : "")}{floor}")) + "◆";
}
