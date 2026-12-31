namespace BossOfTheDungeons.Presentation.Rendering;

internal sealed record Portrait(Sprite Image, Tone Accent, Tone Light, Panel? Caption = null)
{
    public Func<int, Sprite>? Motion { get; init; }
}

internal static class Illustrations
{
    public static Portrait Chronicle(Campaign run)
    {
        int last = run.EnteredEcho ? Dungeon.FinalDepth : Dungeon.CampaignDepth;
        var panel = new Panel();
        panel.Center(Labels.Progress(run), Tone.Dim);
        panel.Center(string.Join("  ", Enumerable.Range(1, last / Dungeon.BossInterval)
            .Select(i => run.Cleared >= i * Dungeon.BossInterval ? "◆" : "◇")), Tone.Teal);
        return Hero(run.Hero.Class) with { Caption = panel };
    }

    public static Portrait Camp(Character hero)
    {
        var panel = new Panel();
        if (hero.Level == Character.LevelCap) panel.Center("Достигнут предел уровня", Tone.Teal);
        else
        {
            panel.Center($"Опыт  {hero.Experience} / {hero.NextLevel}", Tone.Dim);
            panel.Center(Labels.Meter(hero.Experience, hero.NextLevel, 18), Tone.Teal);
        }
        return new(Sprites.Campfire, Tone.Ember, Tone.Gold, panel);
    }

    public static Portrait Hero(CharacterClassEnum heroClass) =>
        new(Sprites.Hero(heroClass), Sprites.Accent(heroClass), Tone.Gold);

    public static Portrait Traveller(CampTrade trade) => trade.Gold < 0 ? Bell : Lantern;

    public static Portrait Memento(StoryPage entry) => Memento(entry.Chapter, entry.Mood);

    public static Portrait Memento(StoryChapter chapter, StoryMood mood)
    {
        var image = chapter switch
        {
            StoryChapter.Gates => Nameplate,
            StoryChapter.Bridges => Oar,
            StoryChapter.Mines => Lantern,
            StoryChapter.Cathedral => Keyring,
            _ => throw new ArgumentOutOfRangeException(nameof(chapter))
        };
        return mood switch
        {
            StoryMood.Relief => image with { Light = Tone.Paper },
            StoryMood.Grief => image with { Light = Tone.Steel, Accent = Tone.Mist },
            _ => image
        };
    }

    private static readonly Portrait Nameplate = new(new Sprite("""
        ..**********+..
        .*++++++++++*+.
        *+xx+xx++++++*r
        *+xx+xx++++++*r
        *+++++++++++++r
        *+rrrrrrrrrrr+r
        *+++++++++++++r
        *+rrr+rr+rrrr+r
        *+++++++++++++r
        *+rrrrrrrrr+++r
        .*+++++++++++r.
        ..rrrrrrrrrrr..
        """), Tone.Copper, Tone.Gold);

    private static readonly Portrait Oar = new(new Sprite("""
        .............rr
        ............r*r
        ...........r+r.
        ..........r+r..
        .........r+r...
        ........r+r....
        .......r+r.....
        ......r*r......
        ...rrr*++r.....
        ..r++*++r......
        .r+r*++r.......
        r+r*++r........
        r+*++r.........
        .r++r..........
        ..rr...........
        """), Tone.Copper, Tone.Gold);

    private static readonly Portrait Keyring = new(new Sprite("""
        .........+***+.
        ........+*+++*+
        .......+*+...*+
        .......+*....*+
        .......+*+..+*+
        ........+*++*+.
        .......r++**+..
        ......+*r......
        .....+*r.......
        ....+*r........
        ...+*r.........
        ..+*r++........
        .+*r.r+........
        .r*+...........
        ...*+..........
        """), Tone.Copper, Tone.Gold);

    private static readonly Portrait Bell = new(new Sprite("""
        ......#*#......
        .....++x++.....
        ......r+r......
        ....++***++....
        ...+**++++rr...
        ...+*++++rxr...
        ..r+*+++rx+r...
        ..r+++++rxrrr..
        .rr++++rx++rrr.
        .+**++++x+++++.
        +***********++r
        .rrrxxxxxxxrrr.
        ......+*r......
        .......r.......
        """), Tone.Copper, Tone.Gold);

    private static readonly Portrait Lantern = new(new Sprite("""
        ......:#:......
        .....#.x.#.....
        .....#...#.....
        ....##+#+##....
        ..:+#+++++#::..
        ...#xxrrrxx#...
        ...#xrrfrxx#...
        ...#xrf*frx#...
        ...#xf**ofx#...
        ...#xfo**fx#...
        ...#xrf*frx#...
        ...#xxxxxxx#...
        ..:#++##+++#:..
        ...:::::::::...
        """), Tone.Teal, Tone.Gold);

    public static readonly Portrait Well = new(new Sprite("""
        ......rrr......
        ....rr+++rr....
        ..rr+++++++rr..
        rr+++++++++++rr
        .rxxxxxxxxxxxr.
        .r:.##***##.:r.
        .r:...r*r...:r.
        .r:....*....:r.
        .r:...*o+...:r.
        .##:..+++..:##.
        #::###:::###::#
        :##:xx###xx:##:
        .:::##:::##:::.
        ..xx::xxx::xx..
        """), Tone.Copper, Tone.Gold);

    public static Portrait Target(Enemy enemy, int time = 0)
    {
        var panel = new Panel();
        panel.Center(enemy.Name, Tone.Gold);
        if (enemy.Trait != Trait.None) panel.Center(Bestiary.TraitInfo(enemy.Trait).Name, Tone.Violet);
        panel.Center($"Броня {enemy.Defense.Armor} · М {enemy.Defense.Magic}% · Х {enemy.Defense.Chaos}%", Tone.Dim);
        if (enemy.Effects.Active.Count > 0) panel.Center(Labels.Effects(enemy.Effects, time), Tone.Violet);
        return new(Sprites.Monster(enemy.Kind), Sprites.Accent(enemy.Kind), enemy.Boss ? Tone.Gold : Tone.Red, panel)
        {
            Motion = phase => BattlePoses.Counter(enemy.Kind, (phase % 10) switch { 2 or 4 => 1, 3 => 4, _ => 7 })
        };
    }

    public static Portrait Gear(Item item)
    {
        var image = item.Type switch
        {
            ItemTypeEnum.Helmet => Helm,
            ItemTypeEnum.Gloves => Glove,
            ItemTypeEnum.Boots => Boot,
            ItemTypeEnum.Armor => Plate,
            ItemTypeEnum.Belt => Belt,
            ItemTypeEnum.Ring => Ring,
            ItemTypeEnum.Amulet => Pendant,
            ItemTypeEnum.Weapon when item.Weapon == WeaponItemTypeEnum.Shield => Shield,
            ItemTypeEnum.Weapon when item.Unique == UniqueId.Longbow => Bow,
            ItemTypeEnum.Weapon when item.Weapon == WeaponItemTypeEnum.TwoHanded => Axe,
            ItemTypeEnum.Weapon => Blade,
            _ => throw new ArgumentOutOfRangeException(nameof(item))
        };
        var panel = new Panel();
        panel.Center(item.Name, GearInfo.Color(item));
        return new(image, GearInfo.Color(item), item.HasImprint ? Tone.Teal : Tone.Copper, panel);
    }

    private static readonly Sprite Helm = new("""
        .....++.....
        ...++oo++...
        ..+*####*+..
        .+#:####:#+.
        .+##++++##+.
        .+:xx#*xx:+.
        .+##x#*x##+.
        .:#+#**#+#:.
        ..:#++++#:..
        ...:####:...
        """);
    private static readonly Sprite Glove = new("""
        .....++...
        ...++o#++.
        .++o#+#o#+
        .o#+#*#+##
        .#*#*#*##:
        .+######:.
        .:+o++x#+#
        ..:+##++#:
        ...:#**#..
        ..+**oo*+.
        ..+###::+.
        ....+##+..
        """);
    private static readonly Sprite Boot = new("""
        ..++++++++.
        ..o######+.
        ..#+****##.
        ...+#xx##..
        ...#***+#..
        ...:#xx##..
        ...#+**+#..
        ...o###x#..
        ...+####++.
        ...##:#o##++
        ...**x#####+
        ...::.:****:
        """);
    private static readonly Sprite Plate = new("""
        .+++....+++.
        +oo:####:oo+
        +##+xxxx+##+
        :#o++**++o#:
        ..+#*oo*#+..
        ..##+**+##..
        ..:##++##:..
        ..+******+..
        ..#+####+#..
        .+###++###+.
        .:#++##++#:.
        ...::++::...
        """);
    private static readonly Sprite Belt = new("""
        ....+++++....
        .###o###+###.
        +***+xxx+***+
        #x#x+x*oo#x##
        +***+xxx+***+
        .###+++++###.
        ....:::::....
        """);
    private static readonly Sprite Ring = new("""
        ....+++....
        ...+oo++...
        ..+*++**+..
        .o++**++*+.
        .+#....:#+.
        .+#....:#*.
        .+#....:#*.
        .:+#..:#*:.
        ..:+###*:..
        ...:+++....
        """);
    private static readonly Sprite Pendant = new("""
        .*.........*.
        .#*.......*#.
        ..#*.....*#..
        ...#*...*#...
        ....#*.*#....
        .....+*+.....
        ....*+++*....
        ...*+oo++*...
        ..*+oo+++#*..
        ...*+++##*...
        ....*+##*....
        .....*#*.....
        ......+......
        """);
    private static readonly Sprite Shield = new("""
        .....**.....
        ...**oo**...
        .**+####+**.
        .o+##++##+*.
        .*#::++::#*.
        .*#++++++#*.
        .*#::++::#*.
        .:*#:++:#*:.
        ..:*#++#*:..
        ...:*##*:...
        ....:**:....
        .....::.....
        """);
    private static readonly Sprite Bow = new("""
        ..*..........
        ..o++........
        ..:..+#......
        ..:...+#.....
        ..:....o+..+.
        .+o++++**++#*
        ..:....o+..+.
        ..:...+#.....
        ..:..+#......
        ..o++........
        ..*..........
        """);
    private static readonly Sprite Axe = new("""
        ...+....#....
        ..o#+..#*..+.
        .o###++*+#+o.
        .+##**oo*##o.
        .o#*#*++###+.
        .+#:*##::#+..
        .+.#*.....+..
        ...*#........
        ..#*.........
        ..*#.........
        .#+..........
        .*#..........
        """);
    private static readonly Sprite Blade = new("""
        ...........o+
        ..........o+#
        .........o+#.
        ........o+#..
        .......o+#...
        ......o+#....
        ..*..o+#.....
        ..**o+#......
        ...*o*.......
        ...#+**......
        ..#*..*......
        .*#..........
        ++...........
        """);
}
