using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

// Bounds are in source pixels. Each sheet has its own gutters and baselines.
internal sealed class Illustrations : IDisposable
{
    private static readonly Rectangle[] Heroes =
    [
        new(0, 27, 450, 397), new(461, 62, 397, 355), new(890, 4, 420, 422), new(1330, 0, 430, 424),
        new(0, 459, 442, 407), new(448, 492, 366, 366), new(840, 458, 443, 409), new(1327, 450, 435, 422)
    ];

    private static Rectangle Bounds(EnemyKind kind, bool enraged) => kind switch
    {
        EnemyKind.Guard => new(5, 58, 376, 348),
        EnemyKind.Hound => new(448, 77, 430, 320),
        EnemyKind.Viper => new(902, 40, 396, 363),
        EnemyKind.Chimera => new(1323, 10, 451, 395),
        EnemyKind.Revenant => new(0, 455, 474, 386),
        EnemyKind.Oracle => new(477, 435, 378, 430),
        EnemyKind.Keeper when enraged => new(1324, 421, 450, 425),
        EnemyKind.Keeper => new(864, 438, 451, 405),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static int Icon(Command command) => command.Kind switch
    {
        ActionKind.Guard => 3,
        ActionKind.Flask => 4,
        _ => command.Skill switch
        {
            SkillId.Basic => 0,
            SkillId.FireBall => 1,
            SkillId.Storm => 2,
            SkillId.SteelStrike => 5,
            SkillId.Sunder => 6,
            SkillId.DoubleStrike => 7,
            SkillId.Harvest => 8,
            SkillId.Hex => 9,
            SkillId.Nightfall => 10,
            SkillId.Hook => 11,
            SkillId.Sweep => 12,
            SkillId.Smoke => 13,
            SkillId.Filch => 14,
            SkillId.Smite => 15,
            SkillId.Sanctuary => 16,
            SkillId.Pin => 17,
            SkillId.Volley => 18,
            >= SkillId.Drain and <= SkillId.Requiem => 20 + (command.Skill - SkillId.Drain),
            >= SkillId.EmberWard and <= SkillId.HeavyAir => 35 + (command.Skill - SkillId.EmberWard),
            SkillId.Bandage => 39,
            SkillId.Cover => 23,
            _ => 19
        }
    };

    public Texture2D Gate { get; }
    public Texture2D Regions { get; }
    public Texture2D Beyond { get; }
    public Texture2D Echo { get; }
    public Texture2D Equipment { get; }
    public Texture2D Wardrobe { get; }
    public Texture2D Courtyard { get; }
    public Texture2D Flooded { get; }
    private readonly Texture2D _tollkeeper;
    public Texture2D Residents { get; }
    private readonly Texture2D _travellers;
    public Texture2D Paths { get; }
    public Texture2D Pixel { get; }
    public Texture2D Glow { get; }
    public Texture2D Brushes { get; }
    public Texture2D Flames { get; }
    public BearLayers Bear { get; }
    private readonly Texture2D _heroes, _enemies, _skills, _techniques, _legion, _keepers;
    public FontSystem Text { get; } = new();
    public FontSystem Title { get; } = new();

    public Illustrations(GraphicsDevice device)
    {
        static Stream Open(string name) => typeof(Illustrations).Assembly
            .GetManifestResourceStream("BossOfTheDungeons.Desktop.Assets." + name)
            ?? throw new InvalidDataException($"Ресурс не найден. {name}");
        Texture2D Read(string name)
        {
            using var stream = Open(name + ".png");
            return Texture2D.FromStream(device, stream, DefaultColorProcessors.PremultiplyAlpha);
        }
        Gate = Read("Gate");
        Paths = Read("Paths");
        Equipment = Read("Equipment");
        Wardrobe = Read("Wardrobe");
        Courtyard = Read("Courtyard");
        Flooded = Read("Flooded");
        _tollkeeper = Read("Tollkeeper");
        Residents = Read("Residents");
        _travellers = Read("Travellers");
        Regions = Read("Regions");
        Beyond = Read("Beyond");
        Echo = Read("Echo");
        _techniques = Read("Techniques");
        _legion = Read("Legion");
        Bear = new(_legion, Additional[1]);
        _keepers = Read("Keepers");
        _heroes = Read("Heroes");
        _enemies = Read("Enemies");
        _skills = Read("Skills");
        using var regular = Open("DejaVuSansCondensed.ttf");
        using var bold = Open("DejaVuSerif-Bold.ttf");
        Text.AddFont(regular);
        Title.AddFont(bold);
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData(new[] { Color.White });
        Glow = new Texture2D(device, 128, 128);
        var light = new Color[128 * 128];
        for (int i = 0; i < light.Length; i++)
        {
            var direction = new Vector2(i % 128 - 63.5f, i / 128 - 63.5f);
            float strength = Math.Max(0, 1 - direction.Length() / 64f);
            light[i] = Color.White * (strength * strength);
        }
        Glow.SetData(light);
        Brushes = BrushAtlas.Create(device);
        Flames = FlameAtlas.Create(device);
    }

    public void Skill(SpriteBatch batch, Command action, Rectangle area, bool enabled)
    {
        int i = Icon(action);
        var sheet = i < 20 ? _skills : _techniques;
        var rect = new Rectangle(i % 5 * sheet.Width / 5 + 2, i % 20 / 5 * sheet.Height / 4 + 2,
            sheet.Width / 5 - 4, sheet.Height / 4 - 4);
        batch.Draw(sheet, area, rect, Color.White * (enabled ? 1f : .45f));
    }

    public (Texture2D Texture, Rectangle Source) HeroFrame(CharacterClassEnum hero) =>
        (_heroes, Heroes[(int)hero]);

    public (Texture2D Texture, Rectangle Source) Traveller(bool bell) =>
        (_travellers, new(bell ? 0 : 887, 0, 887, 887));

    public (Texture2D Texture, Rectangle Source) Standing(CharacterClassEnum hero) =>
        (Wardrobe, new((int)hero % 4 * 443, (int)hero / 4 * 443, 443, 443));

    public (Texture2D Texture, Rectangle Source) EnemyFrame(EnemyKind kind, bool enraged)
    {
        if (kind == EnemyKind.Tollkeeper)
            return (_tollkeeper, new(enraged ? 887 : 0, 0, 887, 877));
        int index = kind switch
        {
            EnemyKind.Leech => 0,
            EnemyKind.Bear => 1,
            EnemyKind.Widow => enraged ? 15 : 2,
            EnemyKind.Kiln => 3,
            EnemyKind.Ringer => 4,
            >= EnemyKind.Cinderling and <= EnemyKind.Roy => kind - EnemyKind.Cinderling + 5,
            _ => -1
        };
        if (index < 0) return (_enemies, Bounds(kind, enraged));
        var texture = index < 8 ? _legion : _keepers;
        return (texture, Additional[index]);
    }

    // The tips of the huntress's bow and the priestess's staff cross the nominal cell boundaries.
    private static readonly Rectangle[] Additional = [
        new(1, 0, 436, 420), new(449, 44, 428, 376), new(898, 58, 430, 358), new(1334, 8, 430, 402),
        new(0, 442, 450, 422), new(464, 483, 411, 372), new(895, 446, 430, 416), new(1330, 447, 444, 424),
        new(0, 8, 440, 413), new(465, 6, 401, 422), new(898, 0, 420, 438), new(1350, 35, 424, 405),
        new(0, 450, 443, 423), new(445, 433, 421, 446), new(869, 465, 445, 412), new(1327, 450, 447, 426)
    ];

    public void Dispose()
    {
        Bear.Dispose();
        foreach (var t in new[] { Gate, Regions, Beyond, Echo, Paths, Equipment, Wardrobe, Courtyard, Residents,
                     Flooded, _tollkeeper, _travellers, Pixel, Glow, Brushes, Flames, _heroes, _enemies, _skills, _techniques, _legion, _keepers }) t.Dispose();
        Text.Dispose();
        Title.Dispose();
    }
}
