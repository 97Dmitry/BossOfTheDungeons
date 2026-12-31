using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using static Microsoft.Xna.Framework.MathHelper;

namespace BossOfTheDungeons.Desktop.Rendering;

// Keep the reveal independent of turn time, room sequence numbers and window size.
// Only the two public formations survive here. No reference to a mutable battle.
internal sealed class BossEntrance
{
    internal const float Duration = 3f;
    private readonly int _height;
    private readonly (CharacterClassEnum Class, Spot Home)[] _heroes;
    private readonly (EnemyKind Kind, Spot Home)[] _guardians;
    public string Location { get; }
    public string Hint { get; }
    public float Time { get; private set; }
    public float PullBack => Pose.Ease(2.33f, Duration, Time);
    public float Title => Pose.Ease(.32f, .8f, Time) * Pose.Ease(2.7f, 2.32f, Time);
    public int BackdropHeight => (int)Lerp(800, _height, PullBack);
    public int Heroes => _heroes.Length;
    public int Guardians => _guardians.Length;

    public float Age(int index) => Time - index * .15f;

    // Effects and the hand-drawn gesture share a contact time. The key
    // snaps its chains, the spider lands, and the bell strikes its note.
    public float Contact(int index) => Age(index) - (_guardians[index].Kind switch
    {
        EnemyKind.Keeper => .78f,
        EnemyKind.Widow => .9f,
        EnemyKind.Kiln => 1.03f,
        EnemyKind.Ringer => 1.19f,
        EnemyKind.Smelter => .96f,
        EnemyKind.Gardener => 1.21f,
        EnemyKind.Astronomer => 1.31f,
        EnemyKind.Namesake => 1.13f,
        EnemyKind.Tollkeeper => 1.26f,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    });

    public int Frame(int index) => Contact(index) switch
    {
        < -.42f => 0,
        < 0 => 1,
        < .27f => 2,
        < .46f => 0,
        _ => Frames.Wait
    };

    private BossEntrance(string location, int height, (CharacterClassEnum, Spot)[] heroes,
        (EnemyKind, Spot)[] guardians, bool inheritance)
    {
        Location = location.ToUpperInvariant();
        _height = height;
        _heroes = heroes;
        _guardians = guardians;
        Hint = Guardians == 1 ? Advice(_guardians[0].Kind) : inheritance
            ? "Выживший хранитель\nунаследует силу павшего."
            : "Срыв доступен только\nодин раз за бой.";
    }

    public static BossEntrance? From(Battle battle, CharacterClassEnum hero) =>
        !battle.Enemies.Any(e => e.Boss) ? null :
        new(battle.Room.Location, BattlePainter.Height, [(hero, BattlePainter.HeroSpot)],
            [.. battle.Enemies.Select((e, i) => (e.Kind, BattlePainter.EnemySpot(e, i, battle.Enemies.Count)))
                .Where(e => Bestiary.Get(e.Kind).Boss)], battle.Room.TwinGate);

    public static BossEntrance? From(RoomBattle battle, PartyFilm opening, string? hallTitle = null)
    {
        if (!battle.Enemies.Any(e => Bestiary.Get(e.Kind).Boss)) return null;
        // A workshop hall can use the same depth and guardians as a pair of Echo gates.
        bool twinGate = hallTitle == null && !battle.Atlas && battle.Depth > Dungeon.CampaignDepth &&
            battle.Depth % Dungeon.BossInterval == 0;
        return new(hallTitle ?? RoomPainter.Location(battle), RoomPainter.Height,
            // A blow in the opening revision may have killed a hero. Their
            // seat stays occupied until the blow actually lands on screen.
            [.. battle.Heroes.Select(h => opening.Actor(~h.Seat)).Where(h => !h.Hidden).Select(h => (h.Class, h.Home))],
            [.. battle.Enemies.Where(e => Bestiary.Get(e.Kind).Boss)
                .Select(e => (e.Kind, opening.Actor(e.Index).Home))], twinGate);
    }

    public bool Advance(float seconds)
    {
        Time = Math.Clamp(Time + seconds, Time, Duration);
        return Time >= Duration;
    }

    // The camera is initially trained on the right half of the hall. As it
    // recedes, the left flank enters from off screen without moving its feet.
    public (CharacterClassEnum Class, Spot Position) Hero(int index)
    {
        var (kind, home) = _heroes[index];
        float camera = 1 - PullBack;
        int x = home.X - (int)((1080 - home.X) * 2.1f * camera);
        int size = home.Size + (int)(home.Size * .85f * camera);
        return (kind, new(x, (int)Lerp(home.Floor, 703, camera), size));
    }

    public (EnemyKind Kind, Spot Position) Guardian(int index)
    {
        var (kind, home) = _guardians[index];
        float t = Age(index);
        float fall = Pose.Ease(.9f, .04f, t);
        float drift = Pose.Ease(0, 2.54f, t);
        float width = Guardians == 1 ? 600 : 700f / Guardians;
        float x = 1062 + (index - (Guardians - 1) * .5f) * width + (1 - drift) * 57;
        float y = 686;
        if (kind == EnemyKind.Widow) y -= width * .92f * fall;
        if (kind is EnemyKind.Astronomer or EnemyKind.Ringer) y -= width * .26f * fall;
        if (kind is EnemyKind.Tollkeeper or EnemyKind.Gardener) y += width * .52f * fall;
        return (kind, new((int)Lerp(x, home.X, PullBack), (int)Lerp(y, home.Floor, PullBack),
            (int)Lerp(width * (.88f + .12f * drift), home.Size, PullBack)));
    }

    private static string Advice(EnemyKind kind) => kind switch
    {
        EnemyKind.Keeper => "Защититесь от «Тисков».\nКлючник получит излом.",
        EnemyKind.Widow => "Яд усиливает «Укус».\nСнимите яд флягой.",
        EnemyKind.Kiln => "Пока вы горите, «Вспышка»\nбьёт вдвое сильнее.",
        EnemyKind.Ringer => "Чередуйте типы урона.\nЗащита сбрасывает резонанс.",
        EnemyKind.Smelter => "Защититесь от «Отливки».\nЛитейщик загорится.",
        EnemyKind.Gardener => "Каждая доза яда\nусиливает «Цветение».",
        EnemyKind.Astronomer => "Защита от «Затмения»\nпоможет сохранить ману.",
        EnemyKind.Namesake => "Сорвите «Забвение»,\nчтобы сберечь заряд.",
        EnemyKind.Tollkeeper => "При кровотечении\n«Взыскание» бьёт сильнее.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
