using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class BattlePainter
{
    // Equipment atlas bounds exclude the transparent gutters.
    private static Rectangle Sprite(Item item) => item.Type switch
    {
        ItemTypeEnum.Helmet => new(45, 10, 300, 321),
        ItemTypeEnum.Armor => new(458, 17, 246, 313),
        ItemTypeEnum.Gloves => new(872, 11, 177, 311),
        ItemTypeEnum.Boots => new(1221, 12, 263, 310),
        ItemTypeEnum.Belt => new(36, 419, 316, 200),
        ItemTypeEnum.Amulet => new(446, 361, 264, 288),
        ItemTypeEnum.Ring when item.Sigil == Sigil.None => new(839, 375, 245, 251),
        ItemTypeEnum.Ring => new(1204, 374, 279, 254),
        _ when item.Weapon == WeaponItemTypeEnum.Shield => new(461, 675, 231, 332),
        _ when item.Unique == UniqueId.Longbow => new(1298, 670, 118, 335),
        _ when item.Weapon == WeaponItemTypeEnum.TwoHanded => new(817, 673, 308, 332),
        _ => new(41, 678, 313, 329)
    };

    public void Equipment(Item item, Point center, int size, float opacity = 1f)
    {
        var crop = Sprite(item);
        batch.Draw(art.Equipment, center.ToVector2(), crop, Color.White * opacity, 0,
            new Vector2(crop.Width, crop.Height) / 2, (float)size / Math.Max(crop.Width, crop.Height),
            SpriteEffects.None, 0);
    }

    // Pixel coordinates within one 443 px wardrobe cell. The right hand of
    // the front-facing actor is on the left of the screen, as in FittingLayout.
    private readonly record struct PoseAnchors(Vector2 Head, Vector2 Chest, Vector2 Main, Vector2 Off,
        Vector2 RightBoot, Vector2 LeftBoot);

    private static PoseAnchors Anchors(CharacterClassEnum hero) => hero switch
    {
        CharacterClassEnum.Warrior => new(new(246, 60), new(251, 134), new(143, 202), new(356, 203), new(184, 389), new(319, 389)),
        CharacterClassEnum.Shadow => new(new(239, 61), new(234, 138), new(123, 204), new(334, 205), new(163, 389), new(291, 389)),
        CharacterClassEnum.Mage => new(new(242, 64), new(243, 137), new(125, 204), new(345, 205), new(169, 389), new(301, 389)),
        CharacterClassEnum.ShadowMage => new(new(237, 61), new(240, 138), new(119, 204), new(350, 205), new(173, 389), new(301, 389)),
        CharacterClassEnum.Rogue => new(new(241, 53), new(247, 129), new(132, 189), new(341, 190), new(170, 395), new(301, 395)),
        CharacterClassEnum.Thief => new(new(230, 52), new(238, 129), new(122, 189), new(337, 190), new(159, 395), new(290, 395)),
        CharacterClassEnum.Paladin => new(new(226, 48), new(239, 121), new(117, 189), new(339, 190), new(165, 395), new(301, 395)),
        CharacterClassEnum.Ranger => new(new(229, 56), new(244, 129), new(135, 192), new(340, 191), new(174, 395), new(299, 395)),
        _ => throw new ArgumentOutOfRangeException(nameof(hero))
    };

    public void TryOn(CharacterClassEnum hero, Fitting fit, float time, bool still)
    {
        const int center = 1052, baseline = 345, size = 262, cell = 443;
        var source = new Rectangle((int)hero % 4 * cell, (int)hero / 4 * cell, cell, cell);
        var pose = Anchors(hero);
        var rig = new Skeleton(RigType.Blade, pose.Chest.X / cell, .23f, pose.Off.X / cell, Skeleton.For(hero).Rate);
        _actors.Draw((art.Wardrobe, source), rig, false, center, baseline, size, time, still, default);
        var bones = still ? default : rig.Animate(time, default);

        // Only the equipment being tried on and the resulting loadout in
        // both hands are shown. The class costume stays visible underneath.
        Weapon(Slot.Weapon1, pose.Main);
        Weapon(Slot.Weapon2, pose.Off);
        switch (fit.Slot)
        {
            case Slot.Helmet: Draw(fit.Item, pose.Head, 69); break;
            case Slot.Armor: Draw(fit.Item, pose.Chest, 82); break;
            case Slot.Belt: Draw(fit.Item, pose.Chest + new Vector2(0, 46), 62); break;
            case Slot.Amulet: Draw(fit.Item, pose.Chest - new Vector2(0, 11), 44); break;
            case Slot.Ring1: Draw(fit.Item, pose.Main, 25); break;
            case Slot.Ring2: Draw(fit.Item, pose.Off, 25); break;
            case Slot.Gloves:
                Draw(fit.Item, pose.Main, 36, angle: .95f);
                Draw(fit.Item, pose.Off, 36, angle: -.95f, mirror: true);
                break;
            case Slot.Boots:
                Draw(fit.Item, pose.RightBoot, 49, mirror: true);
                Draw(fit.Item, pose.LeftBoot, 49);
                break;
        }

        void Weapon(Slot slot, Vector2 hand)
        {
            if (fit.Preview(slot) is not { } item) return;
            bool highlight = slot == fit.Slot;
            if (item.Weapon == WeaponItemTypeEnum.Shield)
                Draw(item, hand, 105, highlight);
            else if (item.Unique == UniqueId.Longbow)
                Draw(item, hand, 174, highlight, mirror: true);
            else if (item.Weapon == WeaponItemTypeEnum.TwoHanded)
                Draw(item, hand, 132, highlight, -.91f, pivot: new(.21f, .8f));
            else
                Draw(item, hand, 108, highlight, slot == Slot.Weapon1 ? -1.09f : -.4f, pivot: new(.21f, .8f));
        }

        void Draw(Item item, Vector2 anchor, int extent, bool highlight = true, float angle = 0,
            bool mirror = false, Vector2? pivot = null)
        {
            var bind = anchor / cell;
            var point = still ? bind : bones.Project(rig.Bind(bind));
            var position = new Vector2(center - size / 2, baseline - size) + point * size;
            var crop = Sprite(item);
            if (highlight) c.Light((int)position.X, (int)position.Y, Math.Max(41, extent / 2), Canvas.Teal * .6f);
            batch.Draw(art.Equipment, position, crop, Color.White, angle,
                (pivot ?? new Vector2(.5f)) * new Vector2(crop.Width, crop.Height),
                (float)extent / Math.Max(crop.Width, crop.Height), mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }
    }
}
