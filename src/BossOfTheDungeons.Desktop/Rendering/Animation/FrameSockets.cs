using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Positions measured on the painted drawings, from the ground pivot in
// multiples of the fighter's size. The same sockets work at every party scale.
internal static class FrameSockets
{
    private static Vector2 Point(Spot spot, (float X, float Y) local) =>
        new(spot.X + spot.Size * local.X, spot.Floor - spot.Size * local.Y);

    public static Vector2 Weapon(CharacterClassEnum hero, int frame, Spot spot)
    {
        (float, float) Pick((float, float) ready, (float, float) lift, (float, float) draw, (float, float) strike) =>
            frame switch { 11 => lift, 12 => draw, 13 => strike, _ => ready };
        return Point(spot, hero switch
        {
            CharacterClassEnum.Mage when frame == 14 => (.32f, .52f),
            CharacterClassEnum.Mage => Pick((.30f, .56f), (.27f, .75f), (.26f, .79f), (.41f, .50f)),
            CharacterClassEnum.ShadowMage when frame == 14 => (.28f, .50f),
            CharacterClassEnum.ShadowMage => Pick((.29f, .56f), (.28f, .70f), (.40f, .65f), (.53f, .53f)),
            CharacterClassEnum.Ranger => Pick((.34f, .67f), (.38f, .61f), (.47f, .67f), (.46f, .62f)),
            CharacterClassEnum.Thief => Pick((.28f, .43f), (.29f, .43f), (.27f, .48f), (.62f, .49f)),
            CharacterClassEnum.Paladin => Pick((-.36f, .50f), (-.13f, .85f), (-.30f, .24f), (.56f, .48f)),
            CharacterClassEnum.Shadow => Pick((.24f, .48f), (.39f, .33f), (.43f, .26f), (.69f, .45f)),
            CharacterClassEnum.Rogue => Pick((.40f, .59f), (.29f, .82f), (.51f, .59f), (.69f, .49f)),
            _ => Pick((.45f, .56f), (-.22f, .94f), (.52f, .14f), (.72f, .44f))
        });
    }

    public static (Vector2 Top, Vector2 Nock, Vector2 Bottom) Bow(int frame, Spot spot) =>
        frame == 12
            ? (Point(spot, (.24f, .96f)), Point(spot, (0, .67f)), Point(spot, (.25f, .33f)))
            : (Point(spot, (.35f, .96f)), Point(spot, (-.07f, .64f)), Point(spot, (.37f, .31f)));

    public static Vector2 Invocation(EnemyKind kind, bool enraged, int frame, Spot spot)
    {
        (float, float) Pick((float, float) ready, (float, float) lift, (float, float) release) =>
            frame switch { 1 => lift, 2 => release, _ => ready };
        return Point(spot, kind switch
        {
            EnemyKind.Chimera => Pick((-.37f, .42f), (-.23f, .65f), (-.51f, .42f)),
            EnemyKind.Oracle => Pick((-.30f, .46f), (-.25f, .64f), (-.52f, .56f)),
            EnemyKind.Roy => Pick((-.50f, .42f), (-.43f, .85f), (-.65f, .59f)),
            EnemyKind.Widow when enraged => Pick((-.43f, .57f), (-.31f, .78f), (-.61f, .59f)),
            EnemyKind.Widow => Pick((-.17f, .23f), (-.15f, .42f), (-.35f, .27f)),
            EnemyKind.Leech => Pick((-.34f, .74f), (-.15f, .81f), (-.59f, .44f)),
            EnemyKind.Kiln => Pick((-.11f, .43f), (-.11f, .48f), (-.09f, .34f)),
            EnemyKind.Cinderling => Pick((-.19f, .54f), (-.06f, .66f), (-.26f, .46f)),
            EnemyKind.Briar => Pick((-.22f, .58f), (-.08f, .64f), (-.18f, .44f)),
            EnemyKind.Wisp => Pick((-.23f, .47f), (-.16f, .50f), (-.46f, .32f)),
            EnemyKind.Smelter => Pick((.29f, .30f), (.27f, .26f), (.28f, .29f)),
            EnemyKind.Gardener => Pick((-.34f, .45f), (-.25f, .58f), (-.56f, .49f)),
            EnemyKind.Astronomer => Pick((-.28f, .64f), (-.21f, .81f), (-.47f, .63f)),
            EnemyKind.Namesake => Pick((-.28f, .67f), (-.19f, .86f), (-.58f, .68f)),
            EnemyKind.Ringer => Pick((-.35f, .43f), (-.04f, .73f), (-.56f, .43f)),
            EnemyKind.Iva => Pick((-.31f, .66f), (-.08f, .87f), (-.53f, .61f)),
            EnemyKind.Tollkeeper => Pick((-.30f, .33f), (-.25f, .55f), (-.52f, .31f)),
            _ => (-.34f, .50f)
        });
    }
}
