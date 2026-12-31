using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class ActorRig
{
    public void DrawHero(CharacterClassEnum hero, Spot spot, int frame, float time, bool still, Pose pose, bool mirror = false)
    {
        if (pose.Death >= 1) return;
        var strip = FrameAtlas.Hero(hero);
        var cell = strip.Frames[frame];
        int lift = frame switch
        {
            Frames.Ready when !still => (int)(1.5f + 1.5f * MathF.Sin(3 * time + (int)hero)),
            6 => (int)(spot.Size * .083f),
            8 => (int)(spot.Size * .027f),
            _ => 0
        };
        var body = Body(spot, pose, lift, -1);
        var bounds = cell.Place(body, HeroScale(strip, spot.Size), mirror);
        var texture = art.Frames.Get(strip.Sheet);
        var tint = Tint(pose);
        // Cut along the gutters to separate blades, capes and the previous
        // position of the staff without clipping the tip of an extended weapon.
        var (split, upperLeft, upperRight, lowerLeft, lowerRight) = (hero, frame) switch
        {
            (CharacterClassEnum.Warrior, 13) => (641, 0, 0, 0, 20),
            (CharacterClassEnum.Warrior, 14) => (641, 20, 0, 0, 0),
            (CharacterClassEnum.Shadow, 13) => (650, 0, 0, 0, 20),
            (CharacterClassEnum.Shadow, 14) => (650, 20, 0, 0, 0),
            (CharacterClassEnum.Rogue, 12) => (638, 0, 0, 0, 23),
            (CharacterClassEnum.Rogue, 13) => (638, 23, 0, 0, 27),
            (CharacterClassEnum.Rogue, 14) => (638, 27, 0, 0, 0),
            (CharacterClassEnum.Thief, 13) => (680, 0, 0, 0, 6),
            (CharacterClassEnum.Thief, 14) => (680, 6, 0, 0, 0),
            (CharacterClassEnum.ShadowMage, 13) => (594, 74, 0, 0, 0),
            _ => default
        };
        if (split == 0)
        {
            PaintCell(texture, cell.Source, bounds, mirror, tint);
            return;
        }
        Slice(cell.Y, split, upperLeft, upperRight);
        Slice(split, cell.Source.Bottom, lowerLeft, lowerRight);
        void Slice(int top, int bottom, int left, int right)
        {
            int Y(int row) => bounds.Top + (row - cell.Y) * bounds.Height / cell.Height;
            int x = (mirror ? right : left) * bounds.Width / cell.Width;
            var source = new Rectangle(cell.X + left, top, cell.Width - left - right, bottom - top);
            var target = new Rectangle(bounds.Left + x, Y(top), source.Width * bounds.Width / cell.Width, Y(bottom) - Y(top));
            PaintCell(texture, source, target, mirror, tint);
        }
    }

    internal static float HeroScale(Strip strip, int size) => .87f * size / (strip.Frames[Frames.Ready].Height - 6);

    public void DrawEnemy(EnemyKind kind, bool enraged, Spot spot, int frame, float seconds, bool still, Pose pose)
    {
        if (pose.Death >= 1) return;
        var original = art.EnemyFrame(kind, enraged);
        float time = seconds + (int)kind * .31f;
        // The bear's independently articulated forepaw has three tracked
        // contact points. Its body and paw are still drawn as two layers.
        if (pose.Paw.Weight > 0 && pose.Death == 0)
        {
            Draw(original, Skeleton.For(kind), true, spot.X, spot.Floor, spot.Size, time, still, pose);
            return;
        }
        int lift = frame switch
        {
            Frames.Wait when !still => (int)((kind is EnemyKind.Oracle or EnemyKind.Wisp ? 6 : 1.5f)
                * (1 + MathF.Sin(3 * time))),
            Frames.Chase + 2 or Frames.Chase + 5 when kind is not (EnemyKind.Viper or EnemyKind.Leech) =>
                (int)(spot.Size * (kind is EnemyKind.Hound or EnemyKind.Chimera ? .085f : .042f)),
            _ => 0
        };
        var body = Body(spot, pose, lift, 1);
        if (frame == Frames.Wait)
        {
            var source = original.Source;
            float scale = (float)spot.Size / Math.Max(source.Width, source.Height);
            int w = (int)(source.Width * scale), h = (int)(source.Height * scale);
            PaintCell(original.Texture, source, new(body.X - w / 2, body.Floor - h, w, h), false, Tint(pose));
            return;
        }
        var strip = frame >= Frames.Chase ? FrameAtlas.Pursuit(kind, enraged) : FrameAtlas.Enemy(kind, enraged);
        var cell = strip.Frames[frame % Frames.Chase];
        var stride = strip.Frames[0];
        float ratio = .94f * spot.Size / Math.Max(stride.Width, stride.Height);
        PaintCell(art.Frames.Get(strip.Sheet), cell.Source, cell.Place(body, ratio), false, Tint(pose));
    }

    private Color Tint(Pose pose)
    {
        var tint = Color.Lerp(Color.White, new Color(255, 115, 92), ReduceFlashes ? 0 : pose.Recoil);
        tint = Color.Lerp(tint, new Color(129, 142, 175), pose.Aside);
        return tint * (1 - Pose.Ease(.74f, 1, pose.Death));
    }

    private Spot Body(Spot spot, Pose pose, int lift, int direction)
    {
        int x = spot.X + CameraOffset + (int)(spot.Size * .075f * pose.Recoil) * direction;
        int width = (int)(spot.Size * .81f);
        batch.Draw(art.Glow, new Rectangle(x - width, spot.Floor - 32, width * 2, 70),
            Color.Black * (1 - pose.Death) * (1 - .46f * pose.Aside));
        return spot with { X = x, Floor = spot.Floor - lift };
    }

    private void PaintCell(Texture2D texture, Rectangle source, Rectangle bounds, bool mirror, Color tint)
    {
        batch.Draw(texture, bounds, source, tint, 0, Vector2.Zero,
            mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        Lights.Relight(batch, _material, texture, source, bounds, mirror, tint);
    }
}
