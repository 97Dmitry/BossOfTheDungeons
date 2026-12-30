using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

// Bounds are in source pixels. The two sheets have different gutters and baselines.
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
            _ => 19
        }
    };

    public Texture2D Gate { get; }
    public Texture2D Pixel { get; }
    public Texture2D Glow { get; }
    private readonly Texture2D _heroes, _enemies, _skills;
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
    }

    public void Skill(SpriteBatch batch, Command action, Rectangle area, bool enabled)
    {
        int i = Icon(action);
        var rect = new Rectangle(i % 5 * _skills.Width / 5 + 2, i / 5 * _skills.Height / 4 + 2,
            _skills.Width / 5 - 4, _skills.Height / 4 - 4);
        batch.Draw(_skills, area, rect, Color.White * (enabled ? 1f : .45f));
    }

    public void Hero(SpriteBatch batch, CharacterClassEnum hero, int x, int baseline, int size) =>
        Actor(batch, _heroes, Heroes[(int)hero], x, baseline, size);

    public void Enemy(SpriteBatch batch, Enemy foe, int x, int baseline, int size) =>
        Actor(batch, _enemies, Bounds(foe.Kind, foe.Enraged), x, baseline, size);

    private void Actor(SpriteBatch batch, Texture2D texture, Rectangle source, int x, int baseline, int size)
    {
        float scale = (float)size / Math.Max(source.Width, source.Height);
        int w = (int)(source.Width * scale), h = (int)(source.Height * scale);
        batch.Draw(Glow, new Rectangle(x - w, baseline - 32, w * 2, 70), Color.Black);
        batch.Draw(texture, new Rectangle(x - w / 2, baseline - h, w, h), source, Color.White);
    }

    public void Dispose()
    {
        foreach (var t in new[] { Gate, Pixel, Glow, _heroes, _enemies, _skills }) t.Dispose();
        Text.Dispose();
        Title.Dispose();
    }
}
