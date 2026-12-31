using BossOfTheDungeons.Desktop.Rendering.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

// Source UVs and bone weights are bound once. The existing atlas remains on the GPU.
// Share one dynamic vertex array between actors, rather than baking textures per frame.
internal sealed class ActorRig(SpriteBatch batch, Illustrations art) : IDisposable
{
    private const int Segments = 24;
    public int CameraOffset { get; set; }
    public bool ReduceFlashes { get; set; }
    private const int Row = Segments + 1;
    private static readonly short[] Faces = Stitch();
    private readonly Dictionary<Skeleton, Skeleton.Joint[]> _weights = [];
    private readonly VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[Row * Row];
    private readonly BasicEffect _material = new(batch.GraphicsDevice)
    {
        VertexColorEnabled = true,
        TextureEnabled = true,
        Projection = Matrix.CreateOrthographicOffCenter(0, Stage.Width, Stage.Height, 0, -1, 1)
    };

    private static short[] Stitch()
    {
        var indices = new short[Segments * Segments * 6];
        int i = 0;
        for (int y = 0; y < Segments; y++)
            for (int x = 0; x < Segments; x++)
            {
                short a = (short)(y * Row + x), b = (short)(a + Row);
                indices[i++] = a;
                indices[i++] = b;
                indices[i++] = (short)(a + 1);
                indices[i++] = b;
                indices[i++] = (short)(b + 1);
                indices[i++] = (short)(a + 1);
            }
        return indices;
    }

    private Skeleton.Joint[] Weights(Skeleton skeleton)
    {
        if (_weights.TryGetValue(skeleton, out var joints)) return joints;
        joints = new Skeleton.Joint[_vertices.Length];
        for (int i = 0; i < joints.Length; i++)
            joints[i] = skeleton.Bind(new((i % Row) / (float)Segments, (i / Row) / (float)Segments));
        _weights.Add(skeleton, joints);
        return joints;
    }

    public void Draw((Texture2D Texture, Rectangle Source) frame, Skeleton rig, bool enemy, int x, int baseline,
        int size, float seconds, bool still, Pose pose, bool mirror = false, float? step = null)
    {
        if (pose.Death >= 1) return;
        x += CameraOffset;
        var (texture, source) = frame;
        float scale = (float)size / Math.Max(source.Width, source.Height);
        int width = (int)(source.Width * scale), height = (int)(source.Height * scale);
        var bounds = new Rectangle(x - width / 2, baseline - height, width, height);
        batch.Draw(art.Glow, new Rectangle(x - width, baseline - 32, width * 2, 70),
            Color.Black * (1 - pose.Death) * (1 - .46f * pose.Aside));
        if (still)
        {
            batch.Draw(texture, bounds, source, Color.White, 0, Vector2.Zero,
                mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
            return;
        }

        var bones = rig.Animate(seconds, pose);
        bool swipe = pose.Paw.Weight > 0;
        if (swipe)
        {
            texture = art.Bear.Body;
            source = texture.Bounds;
        }
        float swing = MathF.Sin(step ?? 0);
        float lift = step == null ? 0 : MathF.Cos(step.Value);
        var joints = Weights(rig);
        Color tint = Color.Lerp(Color.White, new Color(255, 115, 92), ReduceFlashes ? 0 : pose.Recoil);
        tint = Color.Lerp(tint, new Color(129, 142, 175), pose.Aside);
        for (int i = 0; i < joints.Length; i++)
        {
            var joint = joints[i];
            var bind = joint.Point;
            var point = bones.Project(joint);
            if (step != null)
            {
                // Distance drives alternating foot plants. A foot on the ground
                // stays at the baseline while the other knee lifts for the step.
                float side = Math.Clamp((bind.X - .5f) * 9, -1, 1);
                float leg = Pose.Ease(.48f, .9f, bind.Y);
                float arm = Pose.Ease(.12f, .26f, Math.Abs(bind.X - .5f)) * Pose.Ease(.18f, .46f, bind.Y);
                point.X += side * swing * (.056f * leg - .033f * arm * (1 - leg));
                point.Y -= Math.Max(0, side * lift) * .068f * leg + .015f * Math.Abs(lift) * (1 - leg);
            }
            if (mirror) point.X = 1 - point.X;
            if (enemy)
            {
                bind.X = 1 - bind.X;
                point.X = 1 - point.X;
            }
            Color color = tint;
            // The ranger atlas includes the nocked tip beyond the bow.
            // Hide that part of the mesh while the released shaft is in flight.
            if (!enemy && rig.Form == RigType.Bow && pose.Loosed > 0)
                color *= 1 - pose.Loosed * Pose.Ease(.823f, .879f, joint.Point.X) *
                    Pose.Ease(.09f, .045f, Math.Abs(joint.Point.Y - .32f));
            if (pose.Death > 0)
            {
                float edge = pose.Death * 1.65f - (1 - bind.Y) - i % 13 * .0125f;
                color = Color.Lerp(tint, Canvas.Gold, Pose.Ease(.08f, .22f, edge))
                    * (1 - Pose.Ease(.16f, .37f, edge));
            }
            _vertices[i] = new(
                new Vector3(bounds.Left + point.X * width, bounds.Top + point.Y * height, 0),
                color,
                new Vector2((source.Left + source.Width * bind.X) / texture.Width,
                    (source.Top + source.Height * bind.Y) / texture.Height));
        }

        batch.End();
        var device = batch.GraphicsDevice;
        device.RasterizerState = RasterizerState.CullNone;
        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.SamplerStates[0] = SamplerState.LinearClamp;
        void DrawMesh(Texture2D layer)
        {
            _material.Texture = layer;
            _material.CurrentTechnique.Passes[0].Apply();
            device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _vertices, 0, _vertices.Length, Faces, 0, Faces.Length / 3);
        }
        DrawMesh(texture);
        if (swipe)
        {
            var arm = new BearArm(rig, bones, pose.Paw);
            for (int i = 0; i < joints.Length; i++)
            {
                var point = arm.Project(joints[i].Point, bones.Project(joints[i]));
                _vertices[i].Position = new(bounds.Left + (1 - point.X) * width, bounds.Top + point.Y * height, 0);
            }
            DrawMesh(art.Bear.Arm);
        }
        batch.Begin(samplerState: SamplerState.LinearClamp);
    }

    public void Dispose() => _material.Dispose();
}
