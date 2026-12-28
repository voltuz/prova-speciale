using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Handling test area: a mixed-surface loop with jumps and bumps, and a tarmac skidpad in the middle.</summary>
public partial class TestArea : World
{
    const float Size = 500, Cell = 2, HalfWidth = 3.6f, Shoulder = 1.6f, PadRadius = 48;
    static readonly Vector2 PadCentre = new(5, -5);

    public RoadPath Road { get; private set; } = null!;
    float[] _roadY = [];
    float _padY;

    static float Hills(float x, float z) =>
        3.0f * Mathf.Sin(x / 70) + 2.5f * Mathf.Sin(z / 55 + 1) + 1.5f * Mathf.Sin((x + z) / 40);

    static float Smooth(float a, float b, float t) => Mathf.SmoothStep(a, b, t);

    public override string BestSetup => "gravel";
    public override Transform3D StartPose => PoseAt(4);
    public override Transform3D ResetPose(Vector3 at) => PoseAt(Road.Nearest(new(at.X, at.Z)).index);
    public override bool Closed => true;
    public override int Count => Road.Points.Length;
    public override float Spacing => Road.Spacing;
    public override Vector2 Point(int i) => Road.Points[i];
    public override Vector2 Heading(int i) => Road.Dirs[i];
    public override (int, float) NearestRoad(Vector2 p) => Road.Nearest(p);

    public override Surface SurfaceAt(int i)
    {
        float t = (float)i / Road.Points.Length;
        return t is < 0.30f or > 0.80f ? Surface.Tarmac : Surface.Gravel;
    }

    public int SectionStart(Surface s)
    {
        for (int i = 0; i < Road.Points.Length; i++) if (SurfaceAt(i) == s) return i + 4;
        return 0;
    }

    float RoadHeight(int i)
    {
        Vector2 p = Road.Points[i];
        float s = i * Road.Spacing, y = Hills(p.X, p.Y), t = s / Road.Length;
        // Two jumps: a long take-off and a shorter landing ramp.
        foreach (var (at, h) in new[] { (0.41f, 0.9f), (0.50f, 1.3f) })
        {
            float d = s - at * Road.Length;
            y += h * (d < 0 ? Smooth(-16, 0, d) : 1 - Smooth(0, 9, d));
        }
        if (t is > 0.62f and < 0.66f) y += 0.07f * Mathf.Sin(s * Mathf.Tau / 6.5f);
        return y;
    }

    /// <summary>The loop seen from above. The menu draws its map from it.</summary>
    public static RoadPath NewRoad() => new([
            new(-170, -160), new(-70, -190), new(40, -155), new(110, -195), new(195, -150), new(165, -55), new(205, 45),
            new(170, 165), new(70, 140), new(0, 200), new(-105, 175), new(-190, 195), new(-205, 95), new(-130, 20), new(-205, -60)], 1.5f);

    public override void _Ready()
    {
        Road = NewRoad();
        _roadY = new float[Road.Points.Length];
        for (int i = 0; i < _roadY.Length; i++) _roadY[i] = RoadHeight(i);
        _padY = Hills(PadCentre.X, PadCentre.Y);

        BuildTerrain();
        BuildRoad();
        BuildPad();
        BuildProps();
    }

    public Transform3D PoseAt(int i)
    {
        i = (i % Road.Points.Length + Road.Points.Length) % Road.Points.Length;
        Vector2 p = Road.Points[i], d = Road.Dirs[i];
        var pos = new Vector3(p.X, _roadY[i] + 0.6f, p.Y);
        return new Transform3D(Basis.LookingAt(new Vector3(d.X, 0, d.Y), Vector3.Up), pos);
    }

    public Vector3 PadPoint => new(PadCentre.X, _padY, PadCentre.Y);

    float TerrainHeight(float x, float z)
    {
        var p = new Vector2(x, z);
        float y = Hills(x, z);
        float pad = p.DistanceTo(PadCentre);
        y = Mathf.Lerp(_padY - 0.3f, y, Smooth(PadRadius + 3, PadRadius + 25, pad));
        var (i, d) = Road.Nearest(p);
        return Mathf.Lerp(_roadY[i] - 0.35f, y, Smooth(HalfWidth + Shoulder + 1.5f, HalfWidth + 16, d));
    }

    void BuildTerrain()
    {
        int n = (int)(Size / Cell) + 1;
        var h = new float[n * n];
        Parallel.For(0, n, r => { for (int c = 0; c < n; c++) h[r * n + c] = TerrainHeight(c * Cell - Size / 2, r * Cell - Size / 2); });
        Vector3 P(int c, int r) => new(c * Cell - Size / 2, h[r * n + c], r * Cell - Size / 2);

        var mat = Textures.Material(Colors.White, Textures.Speckle(new Color("5f8f3a"), new Color("86b04a"), 0.12f, 1));
        const int Chunk = 25;
        for (int cr = 0; cr < n - 1; cr += Chunk)
            for (int cc = 0; cc < n - 1; cc += Chunk)
            {
                var st = new SurfaceTool();
                st.Begin(Mesh.PrimitiveType.Triangles);
                for (int r = cr; r < Math.Min(cr + Chunk, n - 1); r++)
                    for (int c = cc; c < Math.Min(cc + Chunk, n - 1); c++)
                    {
                        Tri(st, P(c, r), P(c + 1, r), P(c, r + 1), 0.25f);
                        Tri(st, P(c + 1, r), P(c + 1, r + 1), P(c, r + 1), 0.25f);
                    }
                AddMesh(st, mat, Surface.Grass, false);
            }

        // One height field for all terrain collision.
        var body = new StaticBody3D { Scale = Vector3.One };
        var shape = new HeightMapShape3D { MapWidth = n, MapDepth = n, MapData = h };
        body.AddChild(new CollisionShape3D { Shape = shape, Scale = new Vector3(Cell, 1, Cell) });
        AddChild(body);
        Surfaces[body.GetRid()] = Surface.Grass;
    }

    static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, float uv)
    {
        Vector3 nrm = (c - a).Cross(b - a).Normalized();
        // Slight shade variation per face gives the flat, hand-painted look.
        float shade = 0.92f + 0.08f * Mathf.PosMod(a.X * 0.37f + a.Z * 0.61f, 1);
        foreach (var v in new[] { a, b, c })
        {
            st.SetNormal(nrm);
            st.SetColor(new Color(shade, shade, shade));
            st.SetUV(new Vector2(v.X, v.Z) * uv);
            st.AddVertex(v);
        }
    }

    void AddMesh(SurfaceTool st, Material mat, Surface surface, bool collide)
    {
        var mesh = st.Commit();
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat });
        if (!collide) return;
        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = mesh.CreateTrimeshShape() });
        AddChild(body);
        Surfaces[body.GetRid()] = surface;
    }

    void BuildRoad()
    {
        // Two wheel tracks darken gravel, so the road reads at speed.
        static Color Tracks(int x, int y, Color c) => x is > 12 and < 24 or > 40 and < 52 ? c.Darkened(0.14f) : c;
        static Color Lines(int x, int y, Color c) => x is 3 or 60 || (x is 31 or 32 && y < 32) ? new Color("e8e4d4") : c;
        var mats = new Dictionary<Surface, Material>
        {
            [Surface.Tarmac] = Textures.Material(Colors.White, Textures.Speckle(new Color("54545c"), new Color("6a6a70"), 0.1f, 2, Lines)),
            [Surface.Gravel] = Textures.Material(Colors.White, Textures.Speckle(new Color("a9875a"), new Color("c9a873"), 0.15f, 3, Tracks)),
        };
        int n = Road.Points.Length;
        const int Chunk = 40;
        float[] across = [-(HalfWidth + Shoulder), -HalfWidth, 0, HalfWidth, HalfWidth + Shoulder];
        Vector3 V(int i, int k)
        {
            i %= n;
            Vector2 d = Road.Dirs[i], p = Road.Points[i] + new Vector2(-d.Y, d.X) * across[k];
            return new Vector3(p.X, _roadY[i] + (k is 0 or 4 ? -0.55f : k == 2 ? 0.04f : 0), p.Y);
        }
        for (int start = 0; start < n;)
        {
            var surf = SurfaceAt(start);
            int end = start;
            while (end < n && end - start < Chunk && SurfaceAt(end) == surf) end++;
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            for (int i = start; i < end; i++)
                for (int k = 0; k < 4; k++)
                {
                    // Shoulders reuse the outermost texture column, clear of the painted lines.
                    float u0 = Mathf.Clamp((across[k] + HalfWidth) / (2 * HalfWidth), 0.01f, 0.99f), u1 = Mathf.Clamp((across[k + 1] + HalfWidth) / (2 * HalfWidth), 0.01f, 0.99f);
                    float v0 = i * Road.Spacing / 6, v1 = (i + 1) * Road.Spacing / 6;
                    Quad(st, V(i, k), V(i, k + 1), V(i + 1, k), V(i + 1, k + 1), new(u0, v0), new(u1, v0), new(u0, v1), new(u1, v1),
                         k is 0 or 3 ? new Color(0.8f, 0.8f, 0.78f) : Colors.White);
                }
            AddMesh(st, mats[surf], surf, true);
            start = end;
        }
    }

    // a,b = near left/right, c,d = far left/right
    static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color col)
    {
        void T(Vector3 p, Vector3 q, Vector3 r, Vector2 up, Vector2 uq, Vector2 ur)
        {
            Vector3 nrm = (r - p).Cross(q - p).Normalized();
            foreach (var (v, u) in new[] { (p, up), (q, uq), (r, ur) }) { st.SetNormal(nrm); st.SetColor(col); st.SetUV(u); st.AddVertex(v); }
        }
        T(a, c, b, ua, uc, ub);
        T(b, c, d, ub, uc, ud);
    }

    void BuildPad()
    {
        static Color Rings(int x, int y, Color c) => c;
        var mat = Textures.Material(Colors.White, Textures.Speckle(new Color("4d4d56"), new Color("5f5f68"), 0.1f, 5, Rings));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float[] radii = [0.01f, 12, 24, 25, 39, 40, PadRadius, PadRadius + 1.6f];
        const int Seg = 48;
        for (int r = 0; r + 1 < radii.Length; r++)
            for (int s = 0; s < Seg; s++)
            {
                Vector3 P(int ri, int si)
                {
                    float a = Mathf.Tau * si / Seg;
                    return new Vector3(PadCentre.X + Mathf.Cos(a) * radii[ri], _padY - (ri == radii.Length - 1 ? 0.5f : 0), PadCentre.Y + Mathf.Sin(a) * radii[ri]);
                }
                Vector3 a = P(r, s), b = P(r, s + 1), c = P(r + 1, s), d = P(r + 1, s + 1);
                Vector2 U(Vector3 v) => new(v.X / 6, v.Z / 6);
                // White circles at 25 m and 40 m radius to drive around.
                Color col = r is 2 or 4 ? new Color(2.2f, 2.2f, 2.1f) : Colors.White;
                Quad(st, a, b, c, d, U(a), U(b), U(c), U(d), col);
            }
        AddMesh(st, mat, Surface.Tarmac, true);
    }

    void BuildProps()
    {
        var rng = new Random(7);
        var trunk = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.2f, Height = 2, RadialSegments = 5, Rings = 1, Material = Textures.Material(new Color("6b4a2f")) };
        var leaves = new CylinderMesh { TopRadius = 0, BottomRadius = 1.7f, Height = 5, RadialSegments = 6, Rings = 1, Material = Textures.Material(new Color("2f6b3a"), Textures.Speckle(new Color("c0c0c0"), Colors.White, 0.2f, 8)) };
        var spots = new List<Transform3D>();
        while (spots.Count < 420)
        {
            var p = new Vector2(rng.NextSingle() - 0.5f, rng.NextSingle() - 0.5f) * (Size - 16);
            if (Road.Nearest(p).distance < 11 || p.DistanceTo(PadCentre) < PadRadius + 14) continue;
            float s = 0.8f + rng.NextSingle() * 0.8f;
            spots.Add(new Transform3D(Basis.FromEuler(new Vector3(0, rng.NextSingle() * 6, 0)).Scaled(Vector3.One * s), new Vector3(p.X, TerrainHeight(p.X, p.Y), p.Y)));
        }
        Scatter(trunk, spots, 1);
        Scatter(leaves, spots, 4.2f);
        var trees = new StaticBody3D();
        foreach (var t in spots)
            trees.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.25f * t.Basis.Scale.X, Height = 5 }, Position = t.Origin + Vector3.Up * 2 });
        AddChild(trees);

        // Marker posts every 24 m, red on the outside of sharp bends.
        var posts = new List<Transform3D>(); var bends = new List<Transform3D>();
        int n = Road.Points.Length;
        for (int i = 0; i < n; i += 16)
        {
            float turn = Road.Dirs[(i - 5 + n) % n].AngleTo(Road.Dirs[(i + 5) % n]);
            foreach (int side in new[] { -1, 1 })
            {
                Vector2 d = Road.Dirs[i], p = Road.Points[i] + new Vector2(-d.Y, d.X) * side * (HalfWidth + Shoulder + 0.9f);
                bool outside = Mathf.Abs(turn) > 0.35f && Mathf.Sign(turn) != side;
                (outside ? bends : posts).Add(new Transform3D(Basis.Identity, new Vector3(p.X, _roadY[i] - 0.3f, p.Y)));
            }
        }
        Scatter(new BoxMesh { Size = new Vector3(0.14f, 1.1f, 0.14f), Material = Textures.Material(new Color("f2f2ec")) }, posts, 0.5f);
        Scatter(new BoxMesh { Size = new Vector3(0.7f, 1.2f, 0.12f), Material = Textures.Material(new Color("d8342a")) }, bends, 0.6f);
    }

    void Scatter(Mesh mesh, List<Transform3D> at, float up)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = at.Count };
        for (int i = 0; i < at.Count; i++) mm.SetInstanceTransform(i, at[i].TranslatedLocal(Vector3.Up * up));
        AddChild(new MultiMeshInstance3D { Multimesh = mm });
    }
}
