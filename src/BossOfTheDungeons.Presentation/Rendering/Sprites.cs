namespace BossOfTheDungeons.Presentation.Rendering;

// Rows are half a terminal cell high. Dots are transparent; + and * are the two accent colours.
internal sealed class Sprite
{
    private readonly string[] _rows;
    public int Width { get; }
    public int Height => (_rows.Length + 1) / 2;

    public Sprite(string art)
    {
        _rows = art.ReplaceLineEndings("\n").Split('\n');
        Width = _rows.Max(row => row.Length);
    }

    public void Paint(Canvas screen, int center, int baseline, Tone accent, Tone light, int scale = 1)
    {
        int x = center - Width * scale / 2;
        int y = baseline - Height * scale + 1;
        Tone? At(int col, int row)
        {
            if (row >= _rows.Length || col >= _rows[row].Length) return null;
            return _rows[row][col] switch
            {
                '+' => accent,
                '*' => light,
                '#' => Tone.Steel,
                ':' => Tone.Mist,
                'o' => Tone.Paper,
                'x' => Tone.Coal,
                _ => null
            };
        }
        for (int i = 0; i < Height * scale; i++)
            for (int j = 0; j < Width * scale; j++)
                Pair(screen, x + j, y + i, At(j / scale, i * 2 / scale), At(j / scale, (i * 2 + 1) / scale));
    }

    public static void Pair(Canvas screen, int x, int y, Tone? upper, Tone? lower)
    {
        if (upper == null && lower == null) return;
        if (upper == null) screen.Put(x, y, '▄', lower!.Value);
        else if (lower == null) screen.Put(x, y, '▀', upper.Value);
        else if (!screen.HalfColors) screen.Put(x, y, Shade(upper.Value, lower.Value), upper.Value);
        else if (lower != upper) screen.Put(x, y, '▀', upper.Value, lower);
        else screen.Put(x, y, '█', upper.Value);
    }

    // Without colour there is no lower background pixel. Use density for the combined shade.
    private static char Shade(Tone upper, Tone lower)
    {
        static int Density(Tone tone) => tone switch
        {
            Tone.Coal => 0,
            Tone.Mist or Tone.Wine => 1,
            Tone.Steel or Tone.Copper => 2,
            _ => 3
        };
        return "░▒▓█"[(Density(upper) + Density(lower) + 1) / 2];
    }
}

internal static class Sprites
{
    public static readonly Sprite Warrior = new("""
        ..+++++.....o
        .++..###...o#
        .+..#oo##..o#
        ...:##xxx..o#
        ...:##:*:..o#
        ..++:###...o#
        .+##++**#.**+*
        .+######:#.+
        ++#*++*#::#+
        ++#+**+#**..
        +.:#++#:#:..
        ..::##:.##..
        ..:#:...:#..
        ..###...###.
        """);
    public static readonly Sprite Shadow = new("""
        .....+++.....
        ....+**++....
        ...++xxx:+...
        ...+xx*x*+...
        ...:+xxx:....
        ...###++**++.
        ..#+:##++...o
        ..:#:+++#:.o#
        .::x#ooo#*#..
        .::###..+:...
        .:#:+:.:##...
        .##:...:##...
        """);
    public static readonly Sprite Mage = new("""
        .....+.....*.
        ....++....*o*
        ...+**+....*.
        ..++:*:+..#+#
        .+**++**+..#.
        ...:x*x*...#.
        ..+:+xxx+..#.
        .+:*#+++*###.
        .++:#*+*+..#.
        ..:::+*++..#.
        ..::+##:+..#.
        .::++##:++.#.
        .::+#:#::+.#.
        .++***+***.#.
        """);
    private static readonly Sprite ShadowMage = new("""
        ....+...+......
        ...++:*:++..+..
        ...:+oo#+:.+*+.
        ...:+xxx+..*o*.
        ...:x*x*x:..+..
        ..+:xxxxx:+....
        .++##+*+##+.#..
        .:++x:+:x++##..
        ..:#x+++x#:....
        .+.:+x*x+:.+...
        ..:++x+x++:....
        .:+:xx+xx:+:...
        .+.:+:::+:.+...
        ...+..+..+.....
        """);
    private static readonly Sprite Rogue = new("""
        ..........###o.
        ...++++..o#..#.
        ..++**++..o..:.
        ..#xxx*x....#..
        .:#*::##....#..
        ..#+++:###..#..
        .#oo####:###*..
        +##***:::+..#..
        .#**++**#:..#..
        .:##::###...#..
        ..#o#*#:#:..#..
        .##o..#::...#..
        .:#...:##...#..
        .###..####..#..
        """);
    private static readonly Sprite Thief = new("""
        .....++++++..
        ....++*++..+.
        ....+xxxx+...
        ...:+x*x*+...
        ...:#++##:..o
        .::#*+++:##o.
        ..##:##+#.*..
        .#+:***#:#...
        .#*##+::++...
        .::+#..:#....
        ...#....##...
        ..##....###..
        """);
    private static readonly Sprite Paladin = new("""
        .....***......o
        ....*...*....o#
        ....*#oo*....o#
        ....##*##....o#
        ....#x*x#....o#
        ..#oo#*###o..o#
        .*#oo###oo#.*o*
        .####*###:##.*.
        #ooooo#*##...*.
        #oo+oo####.....
        #o+++o#++#:....
        .#o+o#..+#:....
        ..#o#...+#:....
        ...###..###....
        """);
    private static readonly Sprite Ranger = new("""
        ....++.....*...
        .++++++....:#..
        ...+xx*:...:.#.
        .##:+#x:...:.#.
        .:#+++##..:..*.
        ..#:**##.::::*o
        ...#:+####:..*.
        ..:+###++..:.#.
        .:++*::++..:.#.
        .+:+###:#..:#..
        ...##..:#..*...
        ..:#....##.....
        ..:#....:#.....
        ..###...###....
        """);
    private static readonly Sprite Guard = new("""
        .#...###....
        .#..:##+#...
        .#..+####...
        .#..*x*x:...
        .#..#:###...
        +##+##::###.
        .+:::#++#:#.
        .#+#++##++#.
        .#.:::##::..
        .#.:#...:#..
        .#.##...:#..
        ..##:..###..
        """);
    private static readonly Sprite Hound = new("""
        ...#...#.......
        ..:#..:#......#
        ..:##:##.....:#
        .:*######:..:##
        ##:##:+######:.
        #+*++:#:##:#:..
        .o.o..#:##::...
        ......##..:#...
        .....##....#...
        ....##....##...
        """);
    private static readonly Sprite Viper = new("""
        ..++++++:....
        .+****+++....
        :+*x*:+##+...
        ++++++:.##:..
        .o..o...+#+..
        +.+....+#+..+
        .+....+#+..+:
        ....:+**+++..
        ...+*++++:**+
        ..::+++++++:.
        """);
    private static readonly Sprite Chimera = new("""
        ...........+++.
        .+...+..+++..+.
        .++.+#.+**++.+.
        ..#++##+#.+*+..
        .:*##++###.++..
        +####:#*#++.+..
        .ooo.:##:##:.+.
        .*...#+::###.+*
        +...##:..###++.
        ....#....:#....
        ...:#....:#....
        ..oo:...oo:....
        """);
    private static readonly Sprite Oracle = new("""
        ......*......
        ..+...+...+..
        ...#.....#...
        ....##+##....
        .:##oo+oo##:.
        ++oo+*x*+oo++
        .:##oo+oo##:.
        ....##+##....
        ...#..+..#...
        ..+...+...+..
        ......*......
        .............
        """);
    private static readonly Sprite Leech = new("""
        ....::###:...
        ...:+****+#..
        ..:+ooxoo++#.
        ..:o#xxx#o+:.
        .::oxx*xxo#:.
        .::+ooxoo++..
        .:.::++++:..#
        #.::###::##:.
        ..:#:..#:..:.
        .:#...:#...:#
        .:...:#..##..
        .....:##.....
        """);
    private static readonly Sprite Bear = new("""
        ..:#..:#.......
        .:######:###:..
        .:*#*########:.
        ###x###:::####:
        :#++#:::##:###:
        .o.o:###:####:.
        ....:###::###:.
        ....:##...:##..
        ....##:...##:..
        ...oo#...oo#...
        """);
    private static readonly Sprite Keeper = new("""
        ..##..+...+...
        .#..#.#+++#...
        ..##..#+++#...
        ...+..#*x*#...
        ...++###:###:.
        ..#++#:+++:+##
        ..:+.:#+*+#.#+
        .+++.:#####.+#
        .+++.++*+++.#+
        .+...##::##..+
        .+++##....##.+.
        ....##...###.+.
        """);
    private static readonly Sprite Widow = new("""
        ......::.......
        ....:#++##:....
        .+..#*++*+#..+.
        .#+.:#+++#:.+#.
        ..##:#####:##..
        .++##+*+*+##++.
        #..:#+***+#:..#
        .##..:###:..##.
        +..##.o.o.##..+
        ...#.......#...
        ..#.........#..
        .+...........+.
        """);
    private static readonly Sprite Kiln = new("""
        ...#...+...#...
        ...#..+*+..#...
        ..###+#*#+###..
        .+##+++++++##+.
        .###+##### +##.
        .#.:#xx+xx#:.#.
        .#.:#x+*+x#:.#.
        .#.:#+*o*+#:.#.
        +##+##+++##+##+
        .#.:#######:.#.
        ...:##...##:...
        ..####...####..
        """);
    private static readonly Sprite Ringer = new("""
        .......*.......
        ..+...+*+...+..
        ..#+.#+*+#.+#..
        ...:+#####+:...
        ....#*x*x*#....
        ..+#:+xxx+:#.+.
        .+:#:+++++:#:+.
        .+.:###*###:.+.
        .+.:##+++##:.+.
        #*#:#++*++#:#*#
        .#.:#+***+#:.#.
        ...:::+++:::...
        ...:#::*::#:...
        ..:+#:.+.:#+:..
        """);
    private static readonly Sprite[] Flames =
    [
        new("""
            .......+.....
            .....+.......
            .....++...+..
            ...+.+++.....
            ..++++*++.+..
            ..+*+**++++..
            ..+***o**+...
            ...+*ooo*+...
            ..::++*++::..
            .##+#####++#.
            """),
        new("""
            ...+.........
            .......+..+..
            ...+..++.....
            .....+++.+...
            ...+++*+++...
            ..++**+**++..
            ..+**oo**++..
            ...+*oo**+...
            ..::++*++::..
            .##++#####+#.
            """)
    ];

    public static Sprite Hero(CharacterClassEnum kind) => kind switch
    {
        CharacterClassEnum.Warrior => Warrior,
        CharacterClassEnum.Shadow => Shadow,
        CharacterClassEnum.Mage => Mage,
        CharacterClassEnum.ShadowMage => ShadowMage,
        CharacterClassEnum.Rogue => Rogue,
        CharacterClassEnum.Thief => Thief,
        CharacterClassEnum.Paladin => Paladin,
        CharacterClassEnum.Ranger => Ranger,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static Tone Accent(CharacterClassEnum kind) => kind switch
    {
        CharacterClassEnum.Warrior => Tone.Wine,
        CharacterClassEnum.Shadow => Tone.Teal,
        CharacterClassEnum.Mage => Tone.Blue,
        CharacterClassEnum.ShadowMage => Tone.Violet,
        CharacterClassEnum.Rogue => Tone.Red,
        CharacterClassEnum.Thief => Tone.Copper,
        CharacterClassEnum.Paladin => Tone.Blue,
        CharacterClassEnum.Ranger => Tone.Green,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static Sprite Monster(EnemyKind kind) => kind switch
    {
        EnemyKind.Hound => Hound,
        EnemyKind.Viper => Viper,
        EnemyKind.Chimera => Chimera,
        EnemyKind.Oracle => Oracle,
        EnemyKind.Leech => Leech,
        EnemyKind.Bear => Bear,
        EnemyKind.Keeper => Keeper,
        EnemyKind.Widow => Widow,
        EnemyKind.Kiln => Kiln,
        EnemyKind.Ringer => Ringer,
        EnemyKind.Cinderling => Cinderling,
        EnemyKind.Briar => Briar,
        EnemyKind.Wisp => Wisp,
        EnemyKind.Smelter => Smelter,
        EnemyKind.Gardener => Gardener,
        EnemyKind.Astronomer => Astronomer,
        EnemyKind.Namesake => Namesake,
        EnemyKind.Bran => Bran,
        EnemyKind.Iva => Iva,
        EnemyKind.Roy => Roy,
        _ => Guard
    };

    public static Tone Accent(EnemyKind kind) => kind switch
    {
        EnemyKind.Oracle or EnemyKind.Ringer or EnemyKind.Namesake => Tone.Violet,
        EnemyKind.Viper or EnemyKind.Leech or EnemyKind.Briar or EnemyKind.Gardener => Tone.Green,
        EnemyKind.Chimera or EnemyKind.Kiln or EnemyKind.Smelter or EnemyKind.Cinderling => Tone.Ember,
        EnemyKind.Wisp or EnemyKind.Astronomer or EnemyKind.Iva => Tone.Blue,
        EnemyKind.Revenant or EnemyKind.Keeper or EnemyKind.Bran => Tone.Copper,
        EnemyKind.Roy => Tone.Teal,
        _ => Tone.Wine
    };

    private static readonly Sprite Bran = new("""
        .......+.......
        ..+..:+*+:..+..
        .#+#.#####.#+#.
        .###.#x*x#.###.
        ..#.:#####:.#..
        ..###++#++###..
        ..#+#::*::#+#..
        .##:#+***+#:##.
        .##:#++*++#:##.
        ..#:#+++++#:#..
        ..#.:#+++#:.#..
        ....###+###....
        ....##...##....
        ...###...###...
        """);
    private static readonly Sprite Iva = new("""
        ...o...*...o...
        ....o.ooo.o....
        .....o:+:o.....
        ....o:+*+:o....
        ..*.o:xxx:o.*..
        .+*+.o:::o.+*+.
        ..+.oo+++oo.+..
        ..oo:++*++:oo..
        ....oo+++oo....
        ....:o:+:o:....
        ...:oo:+:oo:...
        ...o:o+*+o:o...
        ..o:oo+++oo:o..
        .oo:o::.::o:oo.
        """);
    private static readonly Sprite Roy = new("""
        ...+.......o...
        ..+..+##+...o..
        .+:.:#++#:..+o.
        .+..#+xx+#...+o
        .+...:##:...+.o
        .*##++++++##++*
        .+..##**##..+.o
        .+:..++++....+o
        ..+.#+##+#..+o.
        ...+#o#:#o#.o..
        ..+#:++:++:#...
        .+..:##.##:....
        ....##...##....
        ...:+#...#+:...
        """);
    private static readonly Sprite Cinderling = new("""
        .......+....
        ....+..*....
        ....+**+..+.
        ..+.+*o*+++.
        ...++##+#*..
        ...:##xx##..
        .###x*xx*x##
        #:+##xxxx#:#
        #+*x#**+#.*#
        .#.x#++#x.:.
        +..##..##..+
        ..:#x..x#:..
        """);

    private static readonly Sprite Briar = new("""
        ..+.......+..
        ...++.#.++...
        .+..+###*..+.
        #.++x*o*x++.#
        :..#xxxxx#..:
        .#+.##*##.+#.
        .:#*++#++*#:.
        ...+#*#*#+...
        ..++#x#x#++..
        .+#..+x+..#+.
        :#+.+#.#+.+#:
        #..:#...#:..#
        """);

    private static readonly Sprite Wisp = new("""
        .......*.....
        ..+...*+...+.
        ...:.#*#.:...
        .+..#+o+#....
        ...#*ooo*#...
        :#**oo*oo**#:
        ...#*ooo*#...
        ....#+o+#..+.
        ...:.#*#.:...
        .+...*+....+.
        .....+.......
        ....:........
        """);

    private static readonly Sprite Smelter = new("""
        ........+..*...
        .oo###..+*++...
        o###+#.:*oo*:..
        .####x.#####x..
        ...o..+#xx**#..
        ...#.:+##xx#++.
        ..:###++#*+#++#
        ..#**x#*###*#x#
        ...#..#x+*+x#+#
        ...#..#+*o*+#*#
        ...+..#x+++x##.
        ...:..##xxx##..
        ......:#...#:..
        .....##x...x##.
        """);

    private static readonly Sprite Gardener = new("""
        +....+...+....+
        ++..*..o..*..++
        .:+..*+o+*..+:.
        +.#++:###:++#.+
        .+..:#*x*#:..+.
        ..+#x#xxx#x#+..
        ..:+##+*+##+:..
        .+#..+#o#+..#+.
        +*..+x#*#x+..*+
        :..+##+++##+..:
        ..:+#*#x#*#+:..
        ..+#*#x+x#*#+..
        .##++#+x+#++##.
        :+..:#...#:..+:
        """);

    private static readonly Sprite Astronomer = new("""
        .....####+.....
        ...##....+#....
        ..#....*...:...
        ..:...+o+..#...
        ..+..+#x#+.+..*
        .*.##+*x*##..*o
        *o*..#xxx#...*#
        .*.#++#*#++###.
        ..#x#++o++##.:.
        .:.:+##*##+..:.
        ...+#x#+#x#+.:.
        ..+#+xx#xx+#+:.
        .:+#*++x++*#+#.
        .:##xxxxxxx##:.
        """);

    private static readonly Sprite Namesake = new("""
        ..#....o....#..
        ..+*..*o*..*+..
        .:+#*#####*#+:.
        .#..x##*##x..#.
        :...x*oxo*x...:
        #..:+#xxx#+:..#
        +++##+#*#+##+++
        :#*x#+*o*+#x*#:
        .#x.#**o**#.x#.
        .#+.+x#*#x+.+#.
        .:+.#x+o+x#.+:.
        ..:#++#x#++#:..
        .:#+*#xxx#*+#:.
        :#+.#..x..#.+#:
        """);

    public static void Fire(Canvas canvas, int x, int baseline, int phase)
    {
        Flames[phase % 2].Paint(canvas, x, baseline, Tone.Ember, Tone.Gold);
        canvas.Put(x + (phase % 5) - 2, baseline - 5, '·', Tone.Ember);
    }

    public static Sprite Campfire => Flames[0];
}
