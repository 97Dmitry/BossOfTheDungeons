namespace BossOfTheDungeons.Desktop.Rendering;

// Two triangles per square, with row-major vertex indices. The same winding
// is used for both mesh animation and the light pass on a flat sprite.
internal static class SpriteGrid
{
    public static short[] Triangles(int side)
    {
        var indices = new short[(side - 1) * (side - 1) * 6];
        int i = 0;
        for (int y = 0; y < side - 1; y++)
            for (int x = 0; x < side - 1; x++)
            {
                short a = (short)(y * side + x), b = (short)(a + side);
                indices[i++] = a;
                indices[i++] = b;
                indices[i++] = (short)(a + 1);
                indices[i++] = b;
                indices[i++] = (short)(b + 1);
                indices[i++] = (short)(a + 1);
            }
        return indices;
    }
}
