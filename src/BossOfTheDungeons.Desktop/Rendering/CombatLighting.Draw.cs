using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class CombatLighting
{
    // AlphaBlend uses premultiplied inputs. Zero alpha adds energy to the
    // existing surface without fogging its detail or occluding another light.
    private static Color Add(Vector3 energy) => new Color(Vector3.Clamp(energy, Vector3.Zero, Vector3.One)) { A = 0 };

    private void StageLight(SpriteBatch batch, Illustrations art, CombatFilm film)
    {
        float total = 0;
        foreach (var light in _lights) total += light.Power;
        _exposure = Math.Min(1, 1.86f / total);
        int floor = film.Actor(-1).Home.Floor;
        foreach (var light in _lights)
        {
            int x = (int)light.Position.X, y = (int)light.Position.Y, r = (int)light.Radius;
            var color = light.Hue.ToVector3() * _exposure;
            batch.Draw(art.Glow, new Rectangle(x - r, y - r, r * 2, r * 2), Add(color * (.36f * light.Power)));

            float reflected = light.At(new Vector2(x, floor));
            if (reflected < .02f) continue;
            // A raised source casts a broader, fainter pool on the paving.
            int width = (int)(r * .48f) + Math.Abs(y - floor) / 3;
            batch.Draw(art.Glow, new Rectangle(x - width, floor - 37, width * 2, 94), Add(color * (.70f * reflected)));
            for (int i = 0; i < 11; i++)
            {
                int offset = i * 31 % 63 - 31;
                int half = 17 + i * 43 % 87;
                int row = floor - 12 + i * 6;
                batch.Draw(art.Glow, new Rectangle(x + offset - half, row, half * 2, 3 + i % 4),
                    Add(color * (reflected * (.26f - .016f * i))));
            }
        }

        // A single, soft cast shadow per actor. Multiple sources on opposite
        // sides cancel the displacement, even for simultaneous spell hits.
        for (int slot = film.First; slot < film.EnemyCount; slot++)
        {
            if (!film.Visible(slot)) continue;
            var actor = film.Position(slot);
            float side = 0;
            foreach (var light in _lights)
                side += light.At(actor.Centre) * Math.Clamp((actor.X - light.Position.X) / actor.Size, -1, 1);
            side = Math.Clamp(side * _exposure, -1, 1);
            if (Math.Abs(side) < .02f) continue;
            int x = actor.X + (int)(side * actor.Size * .8f);
            batch.Draw(art.Glow, new Rectangle(x - actor.Size, actor.Floor - 18, actor.Size * 2, 59),
                Color.Black * (.78f * Math.Abs(side) * (1 - film.Sample(slot).Death)));
        }
    }

    // SpriteBatch cannot interpolate incident light across one Draw. Sample
    // the same atlas cell on a regular grid, without changing its silhouette.
    private const int Rows = 9;
    private static readonly short[] Faces = SpriteGrid.Triangles(Rows);
    private readonly VertexPositionColorTexture[] _cell = new VertexPositionColorTexture[Rows * Rows];
    private VertexPositionColorTexture[] _highlight = [];

    public void Relight(SpriteBatch batch, BasicEffect material, Texture2D texture, Rectangle source,
        Rectangle bounds, bool mirror, Color tint)
    {
        if (_lights.Count == 0) return;
        for (int i = 0; i < _cell.Length; i++)
        {
            float u = (i % Rows) / (Rows - 1f), v = (i / Rows) / (Rows - 1f);
            _cell[i] = new(new(bounds.X + u * bounds.Width, bounds.Y + v * bounds.Height, 0), tint,
                new((source.X + (mirror ? 1 - u : u) * source.Width) / texture.Width,
                    (source.Y + v * source.Height) / texture.Height));
        }
        if (!Illuminate(_cell)) return;
        batch.End();
        material.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
        material.Texture = texture;
        Paint(material, _cell.Length, Faces);
        batch.Begin(samplerState: SamplerState.LinearClamp);
    }

    public void Relight(BasicEffect material, VertexPositionColorTexture[] vertices, short[] indices)
    {
        if (_lights.Count > 0 && Illuminate(vertices)) Paint(material, vertices.Length, indices);
    }

    private void Paint(BasicEffect material, int count, short[] indices)
    {
        material.CurrentTechnique.Passes[0].Apply();
        material.GraphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
            _highlight, 0, count, indices, 0, indices.Length / 3);
    }

    private bool Illuminate(VertexPositionColorTexture[] vertices)
    {
        if (_highlight.Length < vertices.Length) _highlight = new VertexPositionColorTexture[vertices.Length];
        bool visible = false;
        for (int i = 0; i < vertices.Length; i++)
        {
            var vertex = vertices[i];
            var point = new Vector2(vertex.Position.X, vertex.Position.Y);
            vertex.Color = Highlight(point, vertex.Color);
            if (vertex.Color.PackedValue != 0) visible = true;
            _highlight[i] = vertex;
        }
        return visible;
    }

    internal Color Highlight(Vector2 point, Color tint)
    {
        var energy = Vector3.Zero;
        foreach (var light in _lights) energy += light.Hue.ToVector3() * light.At(point);
        return Add(energy * tint.ToVector3() * (.88f * _exposure));
    }
}
