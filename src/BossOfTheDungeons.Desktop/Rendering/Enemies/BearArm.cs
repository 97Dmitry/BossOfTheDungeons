using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

// Two independent angles in the plane of the atlas. The forearm folds
// towards the muzzle before the shoulder commits the weight of the swipe.
internal readonly record struct PawPose(float Weight, float Shoulder, float Forearm)
{
    internal static Pose Swipe(Move? move, float t)
    {
        bool heavy = move == Move.Slam;
        bool tear = move == Move.Bleed;
        float load = Pose.Ease(0, .32f, t);
        float drive = Pose.Ease(.315f, .55f, t);
        float sweep = Pose.Ease(.34f, .68f, t);
        float hold = 1 - Pose.Ease(.69f, 1, t);
        float wind = load * (1 - drive);
        float through = drive * hold;
        float shoulder = (heavy ? 1.64f : tear ? 1.08f : 1.35f) * wind + 1.39f * through;
        float raised = heavy ? 2.48f : tear ? 1.85f : 2.13f;
        float forearm = load * hold * MathHelper.Lerp(raised, heavy ? .19f : .38f, sweep);
        float drop = Pose.Pulse(.48f, .69f, 1, t);
        return new(1.37f * through - .48f * wind, 0, .19f * through,
            (heavy ? -1.71f : -.86f) * wind + (heavy ? 1.51f : .84f) * drop,
            Paw: new(load * hold, shoulder, forearm));
    }
}

// Measurements in the 428 x 376 bear cell of Legion. Both the mesh and
// the trails use this transform, including the moving shoulder socket.
internal readonly struct BearArm
{
    private static readonly Vector2 Size = new(428, 376);
    private static readonly Vector2 Shoulder = new(261, 143), Elbow = new(254, 235);
    private readonly Matrix _upper, _lower;
    private readonly float _weight;

    private static Vector2 Local(Vector2 point) => new(1 - point.X / Size.X, point.Y / Size.Y);

    public BearArm(Skeleton rig, Bones bones, PawPose pose)
    {
        _weight = pose.Weight;
        var socket = bones.Project(rig.Bind(Local(Shoulder)));
        var origin = new Vector2((1 - socket.X) * Size.X, socket.Y * Size.Y);
        _upper = Matrix.CreateTranslation(-Shoulder.X, -Shoulder.Y, 0) * Matrix.CreateRotationZ(pose.Shoulder)
            * Matrix.CreateTranslation(origin.X, origin.Y, 0);
        var hinge = Vector2.Transform(Elbow, _upper);
        _lower = Matrix.CreateTranslation(-Elbow.X, -Elbow.Y, 0) * Matrix.CreateRotationZ(pose.Forearm)
            * Matrix.CreateTranslation(hinge.X, hinge.Y, 0);
    }

    public Vector2 Project(Vector2 bind, Vector2 body)
    {
        var p = new Vector2((1 - bind.X) * Size.X, bind.Y * Size.Y);
        float socket = Pose.Ease(106, 170, p.Y);
        float lower = Pose.Ease(185, 225, p.Y);
        var bent = Vector2.Lerp(Vector2.Transform(p, _upper), Vector2.Transform(p, _lower), lower);
        return Vector2.Lerp(body, Local(bent), _weight * socket);
    }

    internal static Vector2 Claw(int index) => Local(index switch
    {
        0 => new(133, 364),
        1 => new(162, 369),
        2 => new(191, 367),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    });
}

// Split the near leg once while loading the atlas. The contour follows the
// harness, fur and cuff. Keep the shadowed belly behind the raised foreleg.
internal sealed class BearLayers : IDisposable
{
    public Texture2D Body { get; }
    public Texture2D Arm { get; }

    public BearLayers(Texture2D atlas, Rectangle cell)
    {
        var body = new Color[cell.Width * cell.Height];
        atlas.GetData(0, cell, body, 0, body.Length);
        var arm = new Color[body.Length];
        ReadOnlySpan<(int Y, int Left, int Right)> contour =
        [
            (100, 235, 274), (115, 224, 298), (138, 220, 309), (152, 205, 310),
            (181, 200, 307), (206, 191, 324), (230, 169, 318), (245, 156, 305),
            (270, 147, 292), (292, 116, 267), (305, 101, 252), (330, 100, 246), (376, 100, 236)
        ];
        for (int i = 1; i < contour.Length; i++)
        {
            var a = contour[i - 1];
            var b = contour[i];
            for (int y = a.Y; y < b.Y; y++)
            {
                float t = (float)(y - a.Y) / (b.Y - a.Y);
                int left = (int)MathHelper.Lerp(a.Left, b.Left, t);
                int right = (int)MathHelper.Lerp(a.Right, b.Right, t);
                for (int x = left; x < Math.Max(right, 304); x++)
                {
                    int at = y * cell.Width + x;
                    float edge = 252 + .06f * (x - 190) + 4 * MathF.Sin(x * .43f);
                    // Fur behind the cuff travels with the forearm. No part
                    // of the silhouette disappears when the two layers split.
                    if (x < right || y >= edge) arm[at] = body[at];
                    if (y >= edge) body[at] = Color.Transparent;
                    else if (y > 167 && x < right)
                    {
                        // Continue the dark coat across the occluded part of
                        // the ribcage without carrying over the gold cuff.
                        int u = 219 + (x - 150) / 2;
                        int v = 124 + (y - 167) * 3 / 4;
                        var fur = arm[v * cell.Width + u];
                        var shade = Color.Lerp(fur, new Color(31, 16, 13), .38f + .46f * Pose.Ease(162, edge, y));
                        shade.A = body[at].A;
                        body[at] = Color.Lerp(body[at], shade, Pose.Ease(167, 204, y));
                    }
                }
            }
        }
        Body = new Texture2D(atlas.GraphicsDevice, cell.Width, cell.Height);
        Arm = new Texture2D(atlas.GraphicsDevice, cell.Width, cell.Height);
        Body.SetData(body);
        Arm.SetData(arm);
    }

    public void Dispose()
    {
        Body.Dispose();
        Arm.Dispose();
    }
}
