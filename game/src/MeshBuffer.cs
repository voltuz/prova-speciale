using Godot;

namespace RallyGame;

/// <summary>Collects triangles and turns them into a mesh. Much faster than SurfaceTool for whole landscapes.</summary>
public sealed class MeshBuffer
{
    readonly List<Vector3> _v = [], _n = [];
    readonly List<Vector2> _uv = [];
    readonly List<Color> _c = [];
    public int Count => _v.Count;
    public Vector3[] Faces => [.. _v];

    /// <summary>Adds a triangle whose front faces the given direction.</summary>
    public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Color col, Vector3 facing)
    {
        Vector3 n = (c - a).Cross(b - a);
        if (n.LengthSquared() < 1e-10f) return;
        if (n.Dot(facing) < 0) { (b, c) = (c, b); (ub, uc) = (uc, ub); n = -n; }
        n = n.Normalized();
        _v.Add(a); _v.Add(b); _v.Add(c); _uv.Add(ua); _uv.Add(ub); _uv.Add(uc);
        for (int i = 0; i < 3; i++) { _n.Add(n); _c.Add(col); }
    }

    /// <summary>a-b is one edge and c-d the opposite one, in the same direction.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color col, Vector3 facing)
    {
        Tri(a, b, c, ua, ub, uc, col, facing);
        Tri(b, d, c, ub, ud, uc, col, facing);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 facing, float uScale = 1, float vScale = 1) =>
        Quad(a, b, c, d, new(0, vScale), new(uScale, vScale), new(0, 0), new(uScale, 0), col, facing);

    public void Box(Transform3D t, Vector3 size, Color col, float uv = 1)
    {
        Vector3 h = size / 2;
        for (int axis = 0; axis < 3; axis++)
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 n = Vector3.Zero, u = Vector3.Zero, w = Vector3.Zero;
                n[axis] = h[axis] * s; int a = axis == 0 ? 2 : 0, b = axis == 1 ? 2 : 1; u[a] = h[a]; w[b] = h[b];
                Quad(t * (n - u - w), t * (n + u - w), t * (n - u + w), t * (n + u + w), col, t.Basis * n, size[a] * uv, size[b] * uv);
            }
    }

    /// <summary>Round shape between two heights, for trunks, cones and poles.</summary>
    public void Cone(Transform3D t, float y0, float y1, float r0, float r1, int sides, Color low, Color high)
    {
        for (int i = 0; i < sides; i++)
        {
            float a = Mathf.Tau * i / sides, b = Mathf.Tau * (i + 1) / sides;
            Vector3 P(float an, float r, float y) => t * new Vector3(Mathf.Cos(an) * r, y, Mathf.Sin(an) * r);
            Vector3 outward = t.Basis * new Vector3(Mathf.Cos((a + b) / 2), 0.3f, Mathf.Sin((a + b) / 2));
            Color c = low.Lerp(high, 0.5f + 0.5f * Mathf.Sin(a * 3));
            if (r1 < 0.01f) Tri(P(a, r0, y0), P(b, r0, y0), P(a, 0, y1), new(0, 1), new(1, 1), new(0.5f, 0), c, outward);
            else Quad(P(a, r0, y0), P(b, r0, y0), P(a, r1, y1), P(b, r1, y1), c, outward);
        }
    }

    /// <summary>A lumpy ball, for tree crowns, bushes and boulders.</summary>
    public void Blob(Transform3D t, Vector3 size, int sides, int rings, float lump, int seed, Color low, Color high)
    {
        var rng = new Random(seed);
        var p = new Vector3[rings + 1, sides];
        for (int r = 0; r <= rings; r++)
            for (int s = 0; s < sides; s++)
            {
                float v = Mathf.Pi * r / rings, u = Mathf.Tau * (s + 0.5f * (r % 2)) / sides, k = r == 0 || r == rings ? 1 : 1 + ((float)rng.NextDouble() - 0.5f) * lump;
                p[r, s] = new Vector3(Mathf.Sin(v) * Mathf.Cos(u) * size.X, Mathf.Cos(v) * size.Y, Mathf.Sin(v) * Mathf.Sin(u) * size.Z) * k;
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int q = (s + 1) % sides; Vector3 a = p[r, s], b = p[r, q], c = p[r + 1, s], d = p[r + 1, q];
                Color col = low.Lerp(high, Mathf.Clamp(1 - (r + 0.5f) / rings + ((float)rng.NextDouble() - 0.5f) * 0.35f, 0, 1));
                Quad(t * a, t * b, t * c, t * d, col, t.Basis * (a + b + c + d));
            }
    }

    public ArrayMesh Mesh(Material? mat = null, ArrayMesh? into = null)
    {
        into ??= new ArrayMesh();
        if (_v.Count == 0) return into;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = _v.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = _n.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = _uv.ToArray();
        // On plain meshes the colour is the paint itself and needs converting; on textured ones it only shades.
        arrays[(int)Godot.Mesh.ArrayType.Color] = mat == Textures.Plain || mat == Textures.StreetLamp || mat == People.Cloth ? _c.Select(c => c.SrgbToLinear()).ToArray() : _c.ToArray();
        into.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        GC.KeepAlive(arrays); // or .NET may clear it away while the engine is still reading, and the mesh stays empty
        if (mat != null) into.SurfaceSetMaterial(into.GetSurfaceCount() - 1, mat);
        return into;
    }
}
