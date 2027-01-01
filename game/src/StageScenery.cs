using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Everything that stands along a stage: trees, bushes, grass, rocks, village, poles, signs and people.</summary>
public partial class StageWorld
{
    /// <summary>Draws many copies of a mesh, split into tiles so that what is far away or behind you costs nothing.</summary>
    void Scatter(Mesh mesh, List<Transform3D> at, float seen, List<Color>? colours = null, bool shadow = true)
    {
        float tile = Mathf.Max(48, seen / 3);
        foreach (var g in Enumerable.Range(0, at.Count).GroupBy(k => (Mathf.FloorToInt(at[k].Origin.X / tile), Mathf.FloorToInt(at[k].Origin.Z / tile))))
        {
            var ids = g.ToArray(); Vector3 centre = ids.Aggregate(Vector3.Zero, (s, k) => s + at[k].Origin) / ids.Length;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colours != null, Mesh = mesh, InstanceCount = ids.Length };
            for (int n = 0; n < ids.Length; n++)
            {
                mm.SetInstanceTransform(n, at[ids[n]].Translated(-centre));
                if (colours != null) mm.SetInstanceColor(n, colours[ids[n]]);
            }
            AddChild(new MultiMeshInstance3D { Multimesh = mm, Position = centre, VisibilityRangeEnd = seen + tile * 0.7f, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    static Transform3D Stand(Vector3 at, float turn, float size) => new(Basis.FromEuler(new Vector3(0, turn, 0)).Scaled(Vector3.One * size), at);

    readonly List<(Vector2 at, float radius)> _taken = []; // houses and other large things nothing may grow into
    StaticBody3D _solid = null!;

    /// <summary>Solid for rays only: what stands in line with a wall that the car slides along.</summary>
    readonly StaticBody3D _flush = new() { CollisionLayer = WallLayer, CollisionMask = 0 };
    void Block(Transform3D t, Shape3D shape) => _solid.AddChild(new CollisionShape3D { Shape = shape, Transform = t });

    void BuildScenery()
    {
        _solid = new StaticBody3D();
        BuildVillage(); if (Greece) BuildLandmarks();
        if (Liguria) BuildTerraces();
        BuildSigns();
        BuildPoles(); BuildLampLight();
        BuildPlants(); BuildMarkers();
        AddChild(_flush); AddChild(_solid); // only now, or the physics engine works out the whole shape again after every one of thousands of blocks
        if (Land.HasSea) BuildShoreLife();
        BuildCrowd(Crowd);
    }

    // --- Olive terraces ---

    /// <summary>Terrace walls beside the road: the height of the level ground behind the wall and how deep it is, by side, row and sample.</summary>
    readonly Dictionary<(int, int, int), (float top, float depth)> _terraces = [];
    static readonly float[] TerraceRows = [14, 20.5f, 27, 33.5f, 40]; // metres from the middle of the road

    /// <summary>Steps in the hillside above the road, each held by a dry stone wall and level enough for a row of olives.</summary>
    void BuildTerraces()
    {
        var wall = new MeshBuffer(); var soil = new MeshBuffer();
        for (int s = -1; s <= 1; s += 2)
            for (int k = 0; k < TerraceRows.Length; k++)
            {
                float reach = TerraceRows[k]; Vector3 oldFoot = default, oldTop = default, oldBack = default; bool open = false;
                for (int i = Route.StartIndex + 30; i < Route.FinishIndex - 30; i++)
                {
                    bool here = Route.Piece[i].Look == "olive" && StageLand.Noise(i * 0.017f + 9 * s, k * 3.7f) > 0.24f && !Route.File.Splits.Any(m => Mathf.Abs(Route.At(i) - m) < 40);
                    Vector3 foot = default, top = default, back = default;
                    if (here)
                    {
                        var c = Route.Pos[i]; var o = Out(i, s); Vector3 G(float d) { float x = c.X + o.X * d, z = c.Z + o.Z * d; return new(x, d < reach + 0.1f && k == 0 ? GroundHeight(x, z) : LandMesh(x, z), z); }
                        foot = G(reach); float depth = 1.2f; float high = foot.Y + 1.15f + 0.25f * StageLand.Noise(i * 0.05f, k + 20 * s);
                        while (depth < 5.2f && G(reach + depth).Y < high) depth += 0.4f;
                        // Only on ground that rises away from the road, belongs to this piece of road and has nothing on it.
                        here = depth < 5.2f && Land.Nearest(foot.X, foot.Z).distance > reach - 0.6f && Land.Nearest(foot.X + o.X * depth, foot.Z + o.Z * depth).distance > reach + depth - 1.2f
                            && !Land.Rivers.Any(r => r.To(foot.X, foot.Z).distance < 30) && !_taken.Any(t => t.at.DistanceTo(new(foot.X, foot.Z)) < t.radius + 3);
                        top = foot with { Y = high }; back = G(reach + depth) with { Y = high - 0.05f }; if (here) _terraces[(s, k, i)] = (high, depth);
                    }
                    if (here && open && oldFoot.DistanceTo(foot) < 5)
                    {
                        float u0 = i * 0.9f, u1 = (i + 1) * 0.9f; var toRoad = -Out(i, s); Vector3 low = Vector3.Down * 0.5f; float shade = 0.9f + 0.2f * StageLand.Noise(i * 0.3f, k);
                        wall.Quad(oldFoot + low, foot + low, oldTop, top, new(u0, 0.95f), new(u1, 0.95f), new(u0, 0), new(u1, 0), new Color(shade, shade, shade), toRoad);
                        soil.Quad(oldTop, top, oldBack, back, new(oldTop.X / 6, oldTop.Z / 6), new(top.X / 6, top.Z / 6), new(oldBack.X / 6, oldBack.Z / 6), new(back.X / 6, back.Z / 6), Colors.White, Vector3.Up);
                    }
                    else if (here != open)
                    {
                        var (f, t, b) = here ? (foot, top, back) : (oldFoot, oldTop, oldBack); // the end of a wall shows its side
                        wall.Tri(f + Vector3.Down * 0.5f, t, b, new(0, 0.95f), new(0, 0), new(1.4f, 0), Colors.White, new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y) * (here ? -1 : 1));
                    }
                    (oldFoot, oldTop, oldBack, open) = (foot, top, back, here);
                }
            }
        if (wall.Count == 0) return;
        AddChild(new MeshInstance3D { Mesh = wall.Mesh(Textures.Named(WallTexture)) }); AddChild(new MeshInstance3D { Mesh = soil.Mesh(Textures.Named("ground_olive")) });
        Solid([.. wall.Faces, .. soil.Faces], Surface.Grass);
    }

    /// <summary>Things that stand behind a terrace wall stand on its level ground.</summary>
    float OnTerrace(float x, float z, int i, float distance, float y)
    {
        if (_terraces.Count == 0) return y;
        int s = Route.Side(i, x, z) < 0 ? -1 : 1;
        for (int k = 0; k < TerraceRows.Length; k++) if (distance > TerraceRows[k] - 0.2f && _terraces.TryGetValue((s, k, i), out var t) && distance < TerraceRows[k] + t.depth) return Mathf.Max(y, t.top);
        return y;
    }

    /// <summary>Boats in the harbour and a lighthouse on the cape.</summary>
    void BuildShoreLife()
    {
        var m = new MeshBuffer(); var rng = new Random(9); float R() => (float)rng.NextDouble(); int sea = Land.SeaSign;
        Color[] paint = [new("d8483c"), new("3f78b8"), new("f0ead8"), new("3f9a7a"), new("e8b43a")];
        void Boat(Transform3D t, float size, Color hull)
        {
            t = t.ScaledLocal(Vector3.One * size); Vector3 bow = new(0, 0.75f, -2.6f), keel = new(0, -0.3f, -1.7f); Color deck = new("b9925e"), white = new("f4f1e6");
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 a = new(s * 0.95f, 0.55f, -0.6f), b = new(s * 0.9f, 0.6f, 2.1f), c = new(s * 0.45f, -0.3f, 0), d = new(s * 0.45f, -0.3f, 2.0f), o = t.Basis * new Vector3(s, 0.1f, 0);
                m.Tri(t * bow, t * a, t * keel, default, default, default, hull, o); m.Tri(t * a, t * c, t * keel, default, default, default, hull, o); m.Quad(t * a, t * b, t * c, t * d, hull, o);
                m.Tri(t * bow, t * a, t * new Vector3(0, 0.5f, -0.6f), default, default, default, deck, Vector3.Up); m.Quad(t * a, t * b, t * new Vector3(0, 0.45f, -0.6f), t * new Vector3(0, 0.45f, 2.1f), deck, Vector3.Up);
            }
            m.Quad(t * new Vector3(-0.9f, 0.6f, 2.1f), t * new Vector3(0.9f, 0.6f, 2.1f), t * new Vector3(-0.45f, -0.3f, 2), t * new Vector3(0.45f, -0.3f, 2), hull, t.Basis * Vector3.Back);
            m.Box(t.TranslatedLocal(new(0, 0.95f, 0.9f)), new(1.0f, 0.9f, 1.1f), white); m.Box(t.TranslatedLocal(new(0, 1.45f, 0.9f)), new(1.2f, 0.1f, 1.4f), hull); m.Box(t.TranslatedLocal(new(0, 1.5f, -0.4f)), new(0.07f, 2.2f, 0.07f), deck);
        }
        for (int i = 6; i < Route.Count - 6; i++)
        {
            if (Route.Piece[i].Look == "harbour" && i % 3 == 0 && Land.Shore(i) < 45)
                for (int k = 0; k < 2; k++)
                {
                    var at = Beside(i, sea * (Half(i) + Land.Shore(i) + 20 + 26 * R())); if (Land.Height(at.X, at.Z) > Land.Sea - 1.5f || Land.Nearest(at.X, at.Z).distance < 20) continue;
                    Boat(new Transform3D(Basis.FromEuler(new(0, R() * 6, 0)), at with { Y = Land.Sea + 0.1f }), 1.1f + R(), paint[rng.Next(paint.Length)]);
                }
            else if (i % 90 == 45 && Land.Shore(i) < 60) // a few further out
            {
                var at = Beside(i, sea * (170 + 260 * R())); if (Land.Height(at.X, at.Z) < Land.Sea - 4) Boat(new Transform3D(Basis.FromEuler(new(0, R() * 6, 0)), at with { Y = Land.Sea + 0.1f }), 2 + 2 * R(), paint[rng.Next(paint.Length)]);
            }
        }
        int light = Enumerable.Range(0, Route.Count).FirstOrDefault(i => Route.Piece[i].Landmark == "lighthouse" && Route.Piece[Math.Max(0, i - 6)].Landmark == "lighthouse");
        if (light > 0)
        {
            // The outermost spot that is still on firm ground.
            float off = Half(light) + 8; for (float o = off; o < 60; o += 2) { var q = Beside(light, sea * o); if (q.Y > Land.Sea + 9 && Mathf.Abs(q.Y - Foot(light, sea * (o - 3)).Y) < 4) off = o; }
            var foot = Foot(light, sea * off); var t = new Transform3D(Along(light), foot); _taken.Add((new(foot.X, foot.Z), 7)); Color white = new("f2efe4"), red = new("c43a30");
            for (int k = 0; k < 5; k++) m.Cone(t, -3 + (k == 0 ? 0 : 3) + k * 3.2f, 3.2f * (k + 1), 2.3f - k * 0.26f, 2.04f - k * 0.26f, 10, k % 2 == 0 ? white : red, k % 2 == 0 ? white : red);
            m.Cone(t, 16, 16.4f, 1.7f, 1.7f, 10, new("3a3d44"), new("50545c")); m.Cone(t, 16.4f, 18.4f, 0.85f, 0.85f, 8, new("ffe9a0"), new("fff6cf")); m.Cone(t, 18.4f, 19.7f, 1.2f, 0, 8, red, red); m.Box(t.TranslatedLocal(new(3.4f, 1.5f, 1)), new(4, 4.5f, 5), white); m.Box(t.TranslatedLocal(new(3.4f, 3.9f, 1)), new(4.5f, 0.35f, 5.5f), red);
            Block(t.TranslatedLocal(new(0, 6, 0)), new CylinderShape3D { Radius = 2.2f, Height = 14 });
        }
        if (m.Count > 0) AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Plain) });
    }

    /// <summary>Foot points of everything growing or standing near the road. For the automatic check.</summary>
    public readonly List<Vector3> Planted = [];

    /// <summary>Nothing grows on rock faces and sheer banks.</summary>
    /// <summary>In the sea or at its very edge.</summary>
    public bool Wet(float y) => Land.HasSea && y < Land.Sea + 1.8f;
    bool Steep(Vector3 at, float limit = 0.62f)
    {
        float y = GroundHeight(at.X, at.Z);
        foreach (var (dx, dz) in new[] { (0.7f, 0f), (-0.7f, 0f), (0f, 0.7f), (0f, -0.7f) }) if (Mathf.Abs(GroundHeight(at.X + dx, at.Z + dz) - y) > limit) return true;
        return false;
    }

    // Plants that grow in more than one country
    static ArrayMesh Lump(int seed, Vector3 size, Color lo, Color hi, Material mat) { var m = new MeshBuffer(); m.Blob(Transform3D.Identity.Translated(new(0, size.Y * 0.55f, 0)), size, 7, 4, 0.55f, seed, lo, hi); return m.Mesh(mat); }

    static ArrayMesh Cross(string tex, float w, float h)
    {
        var m = new MeshBuffer();
        for (int k = 0; k < 2; k++) { Vector3 a = new Vector3(k == 0 ? w : 0, 0, k == 0 ? 0 : w) / 2, u = Vector3.Up * h; m.Quad(-a, a, -a + u, a + u, Colors.White, Vector3.Up + a.Cross(Vector3.Up)); }
        return m.Mesh(Textures.Cutout(tex));
    }

    static ArrayMesh Olive(int seed)
    {
        var m = new MeshBuffer(); var t = Transform3D.Identity; Color bark = new("6b5a48"), lit = new("8d7a64"), lo = new("5c6b48"), hi = new("9aa67c");
        m.Cone(t, -0.5f, 1.3f, 0.34f, 0.24f, 6, bark, lit);
        foreach (float a in new[] { 0.4f + seed, 2.6f + seed, 4.5f + seed }) m.Cone(t.Translated(new(Mathf.Cos(a) * 0.12f, 1.1f, Mathf.Sin(a) * 0.12f)) * new Transform3D(Basis.FromEuler(new(Mathf.Sin(a) * 0.6f, 0, -Mathf.Cos(a) * 0.6f)), Vector3.Zero), 0, 1.5f, 0.17f, 0.07f, 5, bark, lit);
        for (int k = 0; k < 4; k++) { float a = k * 1.6f + seed; m.Blob(t.Translated(new(Mathf.Cos(a) * 0.95f, 2.7f + 0.35f * (k % 2), Mathf.Sin(a) * 0.95f)), new(1.25f, 0.85f, 1.25f), 6, 4, 0.5f, seed * 5 + k, lo, hi); }
        return m.Mesh(Textures.Plain);
    }

    static ArrayMesh Cypress(int seed)
    {
        var m = new MeshBuffer(); var t = Transform3D.Identity; m.Cone(t, -0.5f, 0.9f, 0.14f, 0.12f, 5, new("5a4632"), new("6d5640"));
        m.Blob(t.Translated(new(0, 4.4f, 0)), new(0.85f, 3.9f, 0.85f), 7, 7, 0.22f, seed, new("1f3f28"), new("3a6338")); return m.Mesh(Textures.Plain);
    }

    void BuildPlants()
    {
        if (Greece) { BuildGreekPlants(); return; }
        var white = Textures.Plain;
        ArrayMesh Pine(int seed)
        {
            var m = new MeshBuffer(); var t = Transform3D.Identity; float w = 1 + 0.12f * (seed - 1);
            m.Cone(t, -0.6f, 2.4f, 0.24f, 0.17f, 5, new("4f3a28"), new("6a4d34"));
            Color lo = new("1f4a2a"), hi = new("35683a");
            for (int k = 0; k < 4; k++) m.Cone(t.Rotated(Vector3.Up, k * 0.5f + seed), 1.5f + k * 1.9f, 4.5f + k * 2.05f, (2.35f - k * 0.5f) * w, 0, 7, lo, hi);
            return m.Mesh(white);
        }
        ArrayMesh Leafy(int seed)
        {
            var m = new MeshBuffer(); var t = Transform3D.Identity;
            m.Cone(t, -0.6f, 3.0f, 0.26f, 0.18f, 5, new("5d4a36"), new("7a634a"));
            Color lo = new("3c6a2c"), hi = new("7ea545");
            m.Blob(t.Translated(new(0, 4.6f, 0)), new(2.3f, 2.2f, 2.3f), 7, 5, 0.45f, seed, lo, hi); m.Blob(t.Translated(new(1.1f, 3.7f, 0.5f)), new(1.5f, 1.3f, 1.5f), 6, 4, 0.4f, seed + 9, lo, hi);
            return m.Mesh(white);
        }

        ArrayMesh Umbrella(int seed)
        {
            var m = new MeshBuffer(); var t = Transform3D.Identity; Color bark = new("6e4a36"), lit = new("96684c"), lo = new("2f5130"), hi = new("5f8a42");
            m.Cone(t, -0.6f, 6.4f, 0.30f, 0.17f, 6, bark, lit);
            foreach (float a in new[] { 0.5f, 2.4f, 4.4f }) m.Cone(t.Translated(new(0, 5.4f, 0)) * new Transform3D(Basis.FromEuler(new(Mathf.Sin(a + seed) * 0.9f, 0, -Mathf.Cos(a + seed) * 0.9f)), Vector3.Zero), 0, 2.4f, 0.11f, 0.05f, 4, bark, lit);
            m.Blob(t.Translated(new(0, 7.5f, 0)), new(3.3f, 0.95f, 3.1f), 9, 4, 0.28f, seed, lo, hi); m.Blob(t.Translated(new(0.9f, 8.0f, -0.5f)), new(1.9f, 0.7f, 1.9f), 7, 4, 0.3f, seed + 3, lo, hi);
            return m.Mesh(white);
        }

        ArrayMesh Chestnut(int seed, Color lo, Color hi)
        {
            // Old trees: a short thick trunk that forks, and a broad crown.
            var m = new MeshBuffer(); var t = Transform3D.Identity; Color bark = new("4a3d32"), lit = new("75634f");
            m.Cone(t, -0.6f, 3.0f, 0.46f, 0.30f, 6, bark, lit);
            foreach (float a in new[] { 0.7f, 2.9f, 5.0f }) m.Cone(t.Translated(new(0, 2.7f, 0)) * new Transform3D(Basis.FromEuler(new(Mathf.Sin(a + seed) * 0.6f, 0, -Mathf.Cos(a + seed) * 0.6f)), Vector3.Zero), 0, 2.6f, 0.20f, 0.09f, 5, bark, lit);
            m.Blob(t.Translated(new(0, 6.6f, 0)), new(2.7f, 2.3f, 2.7f), 7, 5, 0.42f, seed, lo, hi);
            for (int k = 0; k < 3; k++) { float a = k * 2.1f + seed; m.Blob(t.Translated(new(Mathf.Cos(a) * 1.9f, 5.0f + 0.5f * (k % 2), Mathf.Sin(a) * 1.9f)), new(1.8f, 1.5f, 1.8f), 6, 4, 0.45f, seed * 3 + k, lo, hi); }
            return m.Mesh(white);
        }

        var chestnuts = new[] { new List<Transform3D>(), [], [] };
        var olives = new[] { new List<Transform3D>(), [] }; var umbrellas = new[] { new List<Transform3D>(), [] }; var cypresses = new List<Transform3D>(); var agaves = new List<Transform3D>(); var oleanders = new List<Transform3D>();

        var pines = new[] { new List<Transform3D>(), [], [] }; var leafy = new[] { new List<Transform3D>(), [] }; var bushes = new List<Transform3D>(); var rocks = new List<Transform3D>();
        var tufts = new List<Transform3D>(); var flowers = new List<Transform3D>(); var ferns = new List<Transform3D>(); var distant = new List<Transform3D>();
        var rng = new Random(21); float R() => (float)rng.NextDouble();
        var shade = new Dictionary<List<Transform3D>, List<Color>>();

        // Trees, bushes and rocks: one try on every cell of a loose grid around the road.
        float x0 = Route.Pos.Min(p => p.X) - 480, x1 = Route.Pos.Max(p => p.X) + 480, z0 = Route.Pos.Min(p => p.Z) - 480, z1 = Route.Pos.Max(p => p.Z) + 480;
        for (float gz = z0; gz < z1; gz += 7)
            for (float gx = x0; gx < x1; gx += 7)
            {
                float x = gx + R() * 7, z = gz + R() * 7, dice = R(), turn = R() * 6, size = 0.75f + 0.6f * R(), kind = R();
                var (i, d) = Land.Nearest(x, z);
                if (d > 480) continue;
                float off = d - Half(i); string look = Route.Piece[i].Look;
                if (off < 5.2f || _taken.Any(t => t.at.DistanceSquaredTo(new(x, z)) < t.radius * t.radius)) continue;
                float wood = StageLand.Noise(x / 60 + 3, z / 60);  // woods and clearings
                float trees = look switch { "chestnut" => 0.74f, "rock" when Liguria => 0.20f, "olive" when Liguria => 0.50f, "forest" => 0.80f, "rock" => 0.34f, "meadow" => wood > 0.62f ? 0.5f : 0.035f, "olive" => 0.42f, "coast" => wood > 0.58f ? 0.20f : 0.03f, "inland" => wood > 0.66f ? 0.30f : 0.03f, "harbour" => 0.05f, "pasture" => wood > 0.72f ? 0.35f : 0.015f, _ => 0.12f };
                if (off > 70 && look is not ("forest" or "chestnut")) trees = Liguria ? (wood > 0.45f ? 0.55f : 0.14f) : Coast ? (wood > 0.55f ? 0.26f : 0.05f) : Mathf.Lerp(trees, wood > 0.42f ? 0.6f : 0.1f, 0.7f);
                if (off > 170) trees *= 0.55f;
                float scrub = Coast ? look switch { "coast" => 0.44f, "olive" => 0.10f, "inland" => 0.12f, _ => 0.16f } : Liguria ? look switch { "rock" => 0.30f, "pasture" => 0.16f, _ => 0.07f } : 0.09f;
                if (dice > trees + scrub) continue;
                float y = Land.Height(x, z, i, d), slope = Mathf.Abs(Land.Height(x + 2, z) - y) + Mathf.Abs(Land.Height(x, z + 2) - y);
                if (Wet(y) || Land.Rivers.Any(r => { var (dr, u) = r.To(x, z); return dr < r.HalfWidth + 3; })) continue;
                var at = new Vector3(x, OnTerrace(x, z, i, d, off < 16 ? GroundHeight(x, z) : y), z);
                if (dice < trees)
                {
                    if (slope > 3.4f) continue;
                    if (off > 170) { distant.Add(Stand(at, turn, size * 1.15f)); continue; }
                    if (Coast)
                    {
                        if (look == "olive" && kind < 0.86f && off < 110) olives[rng.Next(2)].Add(Stand(at, turn, size));
                        else if (kind > 0.80f) cypresses.Add(Stand(at, turn, size * (0.9f + 0.4f * R())));
                        else umbrellas[rng.Next(2)].Add(Stand(at, turn, size));
                        if (off < 40) Block(new Transform3D(Basis.Identity, at + Vector3.Up * 2), new CylinderShape3D { Radius = 0.26f * size, Height = 5 });
                        continue;
                    }
                    if (Liguria)
                    {
                        if (look is "rock" or "pasture" && kind < 0.62f) umbrellas[rng.Next(2)].Add(Stand(at, turn, size * 0.9f)); // maritime pines
                        else if (look == "olive" && kind < 0.9f && off < 70) olives[rng.Next(2)].Add(Stand(at, turn, size));
                        else if (look is "olive" or "village" && kind > 0.93f) cypresses.Add(Stand(at, turn, size * (0.9f + 0.4f * R())));
                        else chestnuts[StageLand.Noise(x / 34, z / 34) is var gold && gold > 0.58f ? 2 : gold > 0.40f ? 1 : 0].Add(Stand(at, turn, size * 1.05f)); // the colour turns tree by tree, but in patches
                        if (off < 40) Block(new Transform3D(Basis.Identity, at + Vector3.Up * 2), new CylinderShape3D { Radius = (look == "chestnut" ? 0.38f : 0.27f) * size, Height = 5 });
                        continue;
                    }
                    bool conifer = look is "forest" or "rock" or "pasture" ? kind < 0.86f : kind < 0.25f;
                    if (conifer) pines[rng.Next(3)].Add(Stand(at, turn, size)); else leafy[rng.Next(2)].Add(Stand(at, turn, size));
                    if (off < 40) Block(new Transform3D(Basis.Identity, at + Vector3.Up * 2), new CylinderShape3D { Radius = 0.24f * size, Height = 5 });
                }
                else if (off < 120)
                {
                    if (Liguria && slope > 3.4f) continue;
                    if (look is "rock" or "pasture" && kind < 0.6f || look == "coast" && kind < 0.16f)
                    {
                        rocks.Add(Stand(at - Vector3.Up * 0.2f, turn, size * (0.5f + R())));
                        if (off < 30) Block(new Transform3D(Basis.Identity, at + Vector3.Up * 0.3f), new SphereShape3D { Radius = 0.8f * size });
                    }
                    else bushes.Add(Stand(at, turn, size));
                }
            }

        // Close to the road: hedges of bushes, grass, ferns and flowers along the verge.
        for (int i = 2; i < Route.Count - 2; i++)
        {
            if (Route.Bridge[i] > 0 || Route.Bridge[i + 1] > 0) continue;
            string look = Route.Piece[i].Look;
            foreach (int s in new[] { -1, 1 })
            {
                int n = look switch { "village" or "harbour" => 1, "rock" => 3, _ => 7 };
                for (int k = 0; k < n; k++)
                {
                    float off = 1.0f + 8.5f * R() * R() + 0.3f, side = s * (Half(i) + off);
                    if (Land.Edge(i, s) == "ditch" && off is > 1.3f and < 2.7f && R() < 0.7f) continue;
                    if (Land.Edge(i, s) == "wall" && off < 1.8f) continue;
                    var at = Foot(i, side); var c = Route.Pos[i]; at.X += (R() - 0.5f) * 1.6f; at.Z += (R() - 0.5f) * 1.6f;
                    if (Steep(at) || Wet(GroundHeight(at.X, at.Z))) continue;
                    var t = Stand(at with { Y = GroundHeight(at.X, at.Z) - 0.03f }, R() * 6, 0.6f + 0.7f * R()); float kind = R(); if (EndOfWall(at)) continue;
                    if (Coast) { if (kind < 0.05f && off > 2.2f) agaves.Add(t); else if (kind < (look is "inland" or "harbour" ? 0.10f : 0.07f) && off > 2) oleanders.Add(t); else tufts.Add(t); continue; }
                    if (look is "forest" or "chestnut" ? kind < 0.55f : kind < 0.08f) ferns.Add(t); else if (look is "meadow" or "pasture" && kind > 0.84f) flowers.Add(t); else tufts.Add(t);
                }
                if (R() < (look switch { "meadow" => 0.10f, "forest" => 0.16f, "village" or "harbour" => 0.05f, "coast" => 0.34f, "olive" => 0.14f, "chestnut" => 0.12f, "rock" or "pasture" when Liguria => 0.16f, _ => 0.04f }))
                {
                    var at = Foot(i, s * (Half(i) + 4.4f + 3 * R()));
                    if (!Steep(at) && !_taken.Any(t => t.at.DistanceSquaredTo(new(at.X, at.Z)) < t.radius * t.radius)) bushes.Add(Stand(at, R() * 6, 0.6f + 0.6f * R()));
                }
            }
        }

        // What cameramen can't see through, metres at normal size: how wide, from what height, up to what height.
        foreach (var l in pines) { Hides(l, 2.6f, 1.2f, 3.4f); Hides(l, 1.9f, 3.4f, 5.6f); Hides(l, 1.1f, 5.6f, 10); }
        foreach (var l in leafy) Hides(l, 2.7f, 2.2f, 6.9f); foreach (var l in chestnuts) Hides(l, 3.4f, 3.4f, 9.2f); foreach (var l in olives) Hides(l, 2.0f, 1.8f, 3.8f); foreach (var l in umbrellas) Hides(l, 3.2f, 6.5f, 8.8f);
        _grass.AddRange(tufts.Concat(flowers).Concat(ferns).Select(t => t.Origin));
        Hides(cypresses, 0.8f, 0.4f, 8.2f); Hides(bushes, 1.0f, -0.2f, 1.2f); Hides(agaves, 0.6f, 0, 1.0f); Hides(oleanders, 0.7f, 0, 1.4f);

        List<Color> Tones(List<Transform3D> l, float spread) => [.. l.Select(t => { float k = 1 - spread / 2 + spread * StageLand.Noise(t.Origin.X * 0.7f, t.Origin.Z * 0.7f); return new Color(k * (0.95f + 0.1f * StageLand.Noise(t.Origin.X, 5)), k, k * 0.95f); })];
        foreach (var l in new[] { tufts, flowers, ferns, bushes }) Planted.AddRange(l.Select(t => t.Origin));
        for (int k = 0; k < 3; k++) Scatter(Pine(k), pines[k], 460, Tones(pines[k], 0.45f));
        for (int k = 0; k < 2; k++) Scatter(Leafy(k * 7 + 1), leafy[k], 420, Tones(leafy[k], 0.4f));
        Scatter(Lump(3, new(1.0f, 0.75f, 1.0f), Coast ? new("4b5a30") : Liguria ? new("4a4c28") : new("31542a"), Coast ? new("8a9450") : Liguria ? new("9a8c48") : new("6f9440"), white), bushes, 210, Tones(bushes, 0.45f));
        Scatter(Lump(5, new(1.1f, 0.8f, 0.9f), new("7d7a78"), new("bdb8b0"), Textures.Named(RockTexture)), rocks, 300, Tones(rocks, 0.3f));
        for (int k = 0; k < 3; k++) Scatter(Chestnut(k * 3 + 2, new[] { new Color("4c5e28"), new("76662a"), new("8a5a22") }[k], new[] { new Color("94a044"), new("c8a640"), new("d8903a") }[k]), chestnuts[k], 430, Tones(chestnuts[k], 0.35f));
        for (int k = 0; k < 2; k++) { Scatter(Olive(k + 1), olives[k], 380, Tones(olives[k], 0.35f)); Scatter(Umbrella(k * 4 + 2), umbrellas[k], 520, Tones(umbrellas[k], 0.35f)); }
        Scatter(Cypress(4), cypresses, 520, Tones(cypresses, 0.3f)); Scatter(Cross("agave", 1.5f, 1.15f), agaves, 110, null, false); Scatter(Cross("oleander", 1.7f, 1.5f), oleanders, 150, null, false);
        var far = new MeshBuffer();
        if (Coast) { far.Cone(Transform3D.Identity, -0.4f, 5.6f, 0.3f, 0.2f, 4, new("6e4a36"), new("7e5640")); far.Blob(Transform3D.Identity.Translated(new(0, 6.6f, 0)), new(3.0f, 1.3f, 3.0f), 6, 3, 0.3f, 3, new("35552f"), new("5f8242")); }
        else if (Liguria) { far.Cone(Transform3D.Identity, -0.4f, 3.5f, 0.4f, 0.3f, 4, new("4a3d32"), new("5d4e40")); far.Blob(Transform3D.Identity.Translated(new(0, 5.4f, 0)), new(3.4f, 2.7f, 3.4f), 6, 4, 0.35f, 3, new("5a5c28"), new("a8943e")); }
        else far.Cone(Transform3D.Identity, 0.4f, 9.6f, 2.5f, 0, 5, new("28522f"), new("3a6a3c")); Scatter(far.Mesh(white), distant, 1500, Tones(distant, 0.4f), false);
        Scatter(Cross(Coast || Liguria ? "tuft_dry" : "tuft", 0.75f, 0.55f), tufts, 75, Tones(tufts, 0.35f), false);
        Scatter(Cross("flowers", 0.7f, 0.6f), flowers, 75, null, false);
        Scatter(Cross("fern", 1.0f, 0.75f), ferns, 80, Tones(ferns, 0.35f), false);
    }

    void BuildVillage()
    {
        int styles = Coast || Liguria || Greece ? 4 : 3; string house = Coast ? "coast_house" : Greece ? "greek_house" : Liguria ? "hill_house" : "house"; bool Homes(int i) => Route.Piece[i].Look is "village" or "harbour";
        var walls = Enumerable.Range(0, styles).Select(_ => new MeshBuffer()).ToArray(); var roofs = new MeshBuffer(); var trim = new MeshBuffer(); var masonry = new MeshBuffer(); var rng = new Random(5); float R() => (float)rng.NextDouble();
        void House(int i, int s, float w, float depth, float h, int style, float gap, bool above = false)
        {
            var centre = Foot(i, s * (Half(i) + gap + depth / 2)); float reach = Mathf.Max(w, depth) / 2 + 0.6f;
            // Never over the road, a river or another house.
            if (Land.Nearest(centre.X, centre.Z) is var (n, d) && d < Half(n) + gap - 0.4f + depth / 2) return;
            if (_taken.Any(t => t.at.DistanceTo(new(centre.X, centre.Z)) < t.radius + reach - 1.2f) || Land.Rivers.Any(r => r.To(centre.X, centre.Z).distance < r.HalfWidth + reach + 5)) return;
            _taken.Add((new(centre.X, centre.Z), reach + 1.5f));
            // Local axes: X along the road, Z away from it.
            Vector3 along = new(Route.Dir[i].X, 0, Route.Dir[i].Y), outward = Out(i, s); var b = new Basis(along, Vector3.Up, outward);
            if (Land.HasSea && Land.Height(centre.X, centre.Z) < Land.Sea + 2.5f) return;
            Color own = new(1, 1, 1, (Math.Abs(i * 31 + s * 7 + (above ? 101 : 0)) % 251 + 1) / 255f); float ground = above ? centre.Y - 0.4f : P(i, s * Half(i)).Y - 0.1f; var t = new Transform3D(b, centre with { Y = ground }); var m = walls[style];
            void Wall(Vector3 a, Vector3 c, float tiles, Vector3 face) { Vector3 u = Vector3.Up * h, low = Vector3.Down * 2.5f; m.Quad(t * a, t * c, t * (a + u), t * (c + u), new(0, h / 6), new(tiles, h / 6), new(0, 0), new(tiles, 0), own, b * face); m.Quad(t * (a + low), t * (c + low), t * a, t * c, new(0, 0.99f), new(0.1f, 0.99f), new(0, 0.9f), new(0.1f, 0.9f), new Color(0.75f, 0.75f, 0.75f), b * face); }
            float x = w / 2, z = depth / 2, tw = Mathf.Max(1, Mathf.Round(w / 6)), td = Mathf.Max(1, Mathf.Round(depth / 6)), ridge = depth * (Coast ? 0.16f : Greece ? 0.19f : Liguria ? 0.24f : 0.32f);
            Wall(new(-x, 0, -z), new(x, 0, -z), tw, Vector3.Forward); Wall(new(-x, 0, z), new(x, 0, z), tw, Vector3.Back); Wall(new(-x, 0, -z), new(-x, 0, z), td, Vector3.Left); Wall(new(x, 0, -z), new(x, 0, z), td, Vector3.Right);
            foreach (int e in new[] { -1, 1 })
            {
                m.Tri(t * new Vector3(e * x, h, -z), t * new Vector3(e * x, h, z), t * new Vector3(e * x, h + ridge, 0), new(0, 0.98f), new(0.2f, 0.98f), new(0.1f, 0.9f), Colors.White, b * Vector3.Right * e);
                const float over = 0.55f; float drop = ridge * over / z;
                Vector3 r0 = new(-x - 0.4f, h + ridge + 0.05f, 0), r1 = new(x + 0.4f, h + ridge + 0.05f, 0), e0 = new(-x - 0.4f, h - drop, e * (z + over)), e1 = new(x + 0.4f, h - drop, e * (z + over));
                roofs.Quad(t * e0, t * e1, t * r0, t * r1, new(0, depth / 5), new(w / 4, depth / 5), new(0, 0), new(w / 4, 0), Colors.White, b * new Vector3(0, 1, e * 0.6f));
                roofs.Quad(t * e0, t * e1, t * r0, t * r1, new(0, 1), new(1, 1), new(0, 0), new(1, 0), new Color(0.4f, 0.36f, 0.34f), b * new Vector3(0, -1, 0));
            }
            // Door and chimney
            trim.Box(t * new Transform3D(Basis.Identity, new(R() * w * 0.5f - w * 0.25f is var door && Liguria ? 0 : door, 1.05f, -z - 0.03f)), new(1.1f, 2.1f, 0.1f), new Color("5a3d28")); trim.Box(t * new Transform3D(Basis.Identity, new(x * 0.5f, h + ridge * 0.8f, z * 0.3f)), new(0.6f, 1.5f, 0.6f), new Color("a08c78"));
            Block(t.TranslatedLocal(Vector3.Up * h / 2), new BoxShape3D { Size = new(w, h + 2, depth) });
        }
        for (int i = 4; i < Route.Count - 4; i++)
        {
            if (!Homes(i)) continue; // the harbour front stays open toward the water
            if (Liguria)
            {
                // Built wall to wall along the street, and a second row that looks over the roofs of the first.
                foreach (int s in new[] { -1, 1 })
                {
                    if ((i + (s > 0 ? 3 : 0)) % 5 == 0 && R() < 0.95f) House(i, s, 7 + 3.5f * R(), 7 + 2.5f * R(), R() < 0.55f ? 9 : 6, rng.Next(styles), 1.5f + 0.9f * R());
                    if ((i + (s > 0 ? 3 : 0)) % 6 == 2 && R() < 0.8f) House(i, s, 7 + 4 * R(), 7 + 3 * R(), R() < 0.4f ? 12 : 9, rng.Next(styles), 13 + 4 * R(), true);
                }
                continue;
            }
            foreach (int s in new[] { -1, 1 }) if ((i + (s > 0 ? 4 : 0)) % 7 == 0 && R() < 0.92f && !(Land.HasSea && s == Land.SeaSign && Land.Shore(i) < 48)) House(i, s, 8 + 5 * R(), 7.5f + 3 * R(), 5.6f + (R() < 0.45f ? 2.8f : 0), rng.Next(styles), 1.9f + 2.2f * R() * R());
        }
        // Church with a tower, set back behind the first houses.
        int c = Greece ? 0 : Enumerable.Range(0, Route.Count).FirstOrDefault(i => Homes(i) && MathF.Abs(Route.Curve[i]) > 0.03f);
        if (c > 0)
        {
            var at = Foot(c, -(Half(c) + 21)); var b = Along(c);
            if (Land.Nearest(at.X, at.Z).distance > 16)
            {
                _taken.Add((new(at.X, at.Z), 11)); var t = new Transform3D(b, at with { Y = at.Y - 0.5f });
                walls[2].Box(t.TranslatedLocal(new(0, 9, 0)), new(4.4f, 18, 4.4f), Colors.White, 0.02f); roofs.Cone(t, 18, 25, 3.4f, 0, 4, Colors.White, Colors.White); trim.Box(t.TranslatedLocal(new(0, 15.5f, 0)), new(4.5f, 2.2f, 1.4f), new Color("2c2f36")); trim.Box(t.TranslatedLocal(new(0, 15.5f, 0)), new(1.4f, 2.2f, 4.5f), new Color("2c2f36"));
                walls[2].Box(t.TranslatedLocal(new(0, 4, 8)), new(7.5f, 8, 12), Colors.White, 0.02f); Block(t.TranslatedLocal(new(0, 5, 5)), new BoxShape3D { Size = new(7.5f, 12, 17) });
                foreach (int e in new[] { -1, 1 }) roofs.Quad(t * new Vector3(e * 4.2f, 7.6f, 1.6f), t * new Vector3(e * 4.2f, 7.6f, 14.4f), t * new Vector3(0, 11, 1.6f), t * new Vector3(0, 11, 14.4f), Colors.White, b * new Vector3(e, 1, 0), 3, 1);
            }
        }
        // An arch between two houses, as over the lanes of old Ligurian villages.
        for (int i = 1; i < Route.Count; i++)
        {
            if (Route.Piece[i].Landmark != "arch" || Route.Piece[i - 1].Landmark == "arch") continue;
            int mid = i + (int)(Route.Piece[i].Len / StageRoute.Step) / 2; var t = new Transform3D(Along(mid), P(mid, 0)); float w = Half(mid) + 0.65f; const int Steps = 8; const float Spring = 3.6f, Deep = 1.8f; var m = masonry;
            foreach (int e in new[] { -1, 1 }) { m.Box(t.TranslatedLocal(new(e * (w + 0.45f), Spring / 2 - 0.4f, 0)), new(0.9f, Spring + 0.8f, Deep), Colors.White, 0.45f); var pier = t.TranslatedLocal(new(e * (w + 0.45f), 3, 0)); var post = new BoxShape3D { Size = new(0.9f, 7, Deep) }; if (Land.Edge(mid, e) == "wall") _flush.AddChild(new CollisionShape3D { Shape = post, Transform = pier }); else Block(pier, post); } // in line with the walls, which lead the car past
            for (int k = 0; k < Steps; k++)
            {
                Vector3 A(int q) { float a = Mathf.Pi * q / Steps; return new(-Mathf.Cos(a) * w, Spring + Mathf.Sin(a) * 1.5f, 0); }
                Vector3 a0 = A(k), a1 = A(k + 1), up0 = a0 with { Y = 6.4f }, up1 = a1 with { Y = 6.4f }, z = new(0, 0, Deep / 2);
                foreach (int e in new[] { -1, 1 }) m.Quad(t * (a0 + z * e), t * (a1 + z * e), t * (up0 + z * e), t * (up1 + z * e), new(a0.X * 0.45f, -a0.Y * 0.45f), new(a1.X * 0.45f, -a1.Y * 0.45f), new(up0.X * 0.45f, -2.88f), new(up1.X * 0.45f, -2.88f), Colors.White, t.Basis * new Vector3(0, 0, e));
                m.Quad(t * (a0 - z), t * (a1 - z), t * (a0 + z), t * (a1 + z), new(k * 0.4f, 0), new(k * 0.4f + 0.4f, 0), new(k * 0.4f, 0.8f), new(k * 0.4f + 0.4f, 0.8f), new Color(0.6f, 0.6f, 0.6f), t.Basis * -(a0 with { Y = a0.Y - Spring + 0.3f }));
            }
            foreach (int e in new[] { -1, 1 }) m.Box(t.TranslatedLocal(new(e * (w + 0.45f), 5.0f, 0)), new(0.9f, 2.8f, Deep), Colors.White, 0.45f);
            roofs.Quad(t * new Vector3(-w - 1.1f, 6.42f, -1.2f), t * new Vector3(w + 1.1f, 6.42f, -1.2f), t * new Vector3(-w - 1.1f, 6.42f, 1.2f), t * new Vector3(w + 1.1f, 6.42f, 1.2f), Colors.White, Vector3.Up, 2, 0.5f);
            Block(t.TranslatedLocal(new(0, 5.9f, 0)), new BoxShape3D { Size = new(w * 2, 1.0f, Deep) });
        }
        for (int k = 0; k < styles; k++) if (walls[k].Count > 0) AddChild(new MeshInstance3D { Mesh = walls[k].Mesh(Textures.House($"{house}{k}")) });
        if (masonry.Count > 0) AddChild(new MeshInstance3D { Mesh = masonry.Mesh(Textures.Named(WallTexture)) });
        if (roofs.Count > 0) AddChild(new MeshInstance3D { Mesh = roofs.Mesh(Textures.Named("roof")) });
        if (trim.Count > 0) AddChild(new MeshInstance3D { Mesh = trim.Mesh(Textures.Plain) });
    }

    void BuildPoles()
    {
        var wood = new MeshBuffer(); var steel = new MeshBuffer(); var wires = new MeshBuffer(); var lamps = new MeshBuffer();
        Vector3? last = null; int lastAt = 0;
        for (int i = 6; i < Route.Count - 6; i++)
        {
            string kind = Route.Piece[i].Poles;
            if (kind == "phone" && i % 18 == 0)
            {
                var foot = Foot(i, -(Half(i) + 5.6f)); if (_taken.Any(t => t.at.DistanceTo(new(foot.X, foot.Z)) < t.radius)) continue;
                var t = new Transform3D(Along(i), foot);
                wood.Cone(t, -0.5f, 7.6f, 0.15f, 0.11f, 6, new("5b4634"), new("6d5642")); wood.Box(t.TranslatedLocal(new(0, 7.1f, 0)), new(1.7f, 0.12f, 0.12f), new("5b4634"));
                foreach (float x in new[] { -0.75f, 0.75f }) wood.Box(t.TranslatedLocal(new(x, 7.25f, 0)), new(0.09f, 0.18f, 0.09f), Colors.White);
                Block(t.TranslatedLocal(new(0, 3.5f, 0)), new CylinderShape3D { Radius = 0.16f, Height = 8 });
                if (last is { } from && i - lastAt <= 36)
                    foreach (float x in new[] { -0.75f, 0.75f })
                    {
                        Vector3 a = from + Along(lastAt) * new Vector3(x, 7.35f, 0), b = foot + Along(i) * new Vector3(x, 7.35f, 0);
                        for (int k = 0; k < 6; k++)
                        {
                            Vector3 W(int q) { float u = q / 6f; return a.Lerp(b, u) + Vector3.Down * 3.2f * u * (1 - u); }
                            foreach (var o in new[] { Vector3.Up * 0.03f, Out(i, 1) * 0.03f }) { wires.Quad(W(k) - o, W(k + 1) - o, W(k) + o, W(k + 1) + o, new Color("22242a"), o.Cross(b - a)); wires.Quad(W(k) - o, W(k + 1) - o, W(k) + o, W(k + 1) + o, new Color("22242a"), -o.Cross(b - a)); }
                        }
                    }
                last = foot; lastAt = i;
            }
            else if (kind == "light" && i % 13 == 0)
            {
                int s = i % 26 == 0 ? 1 : -1; var foot = Foot(i, s * (Half(i) + 1.35f)); var t = new Transform3D(new Basis(new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y), Vector3.Up, Out(i, s)), foot);
                steel.Cone(t, -0.3f, 5.8f, 0.09f, 0.06f, 6, new("4c545c"), new("5e6770")); steel.Box(t.TranslatedLocal(new(0, 5.8f, -0.75f)), new(0.07f, 0.07f, 1.6f), new("4c545c")); steel.Box(t.TranslatedLocal(new(0, 5.72f, -1.5f)), new(0.26f, 0.14f, 0.6f), new("3b4148")); lamps.Box(t.TranslatedLocal(new(0, 5.63f, -1.5f)), new(0.2f, 0.05f, 0.5f), new("fff3cf")); StreetLamps.Add(t * new Vector3(0, 5.55f, -1.5f));
                Block(t.TranslatedLocal(new(0, 3, 0)), new CylinderShape3D { Radius = 0.1f, Height = 6 });
            }
        }
        foreach (var m in new[] { wood, steel, lamps, wires }) if (m.Count > 0) AddChild(new MeshInstance3D { Mesh = m.Mesh(m == lamps ? Textures.StreetLamp : Textures.Plain), CastShadow = m == wires ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On });
    }

    /// <summary>The bulbs of the street lamps.</summary>
    public readonly List<Vector3> StreetLamps = [];
    readonly SpotLight3D[] _pools = new SpotLight3D[6]; double _poolWait;

    void BuildLampLight()
    {
        if (StreetLamps.Count == 0) return;
        var glare = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/halo.gdshader") }; glare.SetShaderParameter("colour", new Color("ffd08a")); glare.SetShaderParameter("street", 1f); glare.SetShaderParameter("strength", 0.7f);
        Scatter(new QuadMesh { Size = Vector2.One * 1.1f, Material = glare }, [.. StreetLamps.Select(l => new Transform3D(Basis.Identity, l))], 420, null, false);
        for (int i = 0; i < _pools.Length; i++) AddChild(_pools[i] = new SpotLight3D { RotationDegrees = new(-90, 0, 0), SpotAngle = 66, SpotRange = 15, SpotAttenuation = 0.8f, SpotAngleAttenuation = 0.8f, LightColor = new Color("ffcf8e"), Visible = false, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off });
    }

    /// <summary>There are more lamps than lights the picture can afford: the real ones stand under the lamps nearest to the eye and fade with distance.</summary>
    void LightLamps(double delta)
    {
        if (_pools[0] == null || (_poolWait -= delta) > 0) return;
        _poolWait = 0.05; if (Dark < 0.02f) { foreach (var p in _pools) p.Visible = false; return; }
        var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero; var near = StreetLamps.OrderBy(l => l.DistanceSquaredTo(eye)).Take(_pools.Length + 1).ToArray();
        float edge = near.Length > _pools.Length ? near[^1].DistanceTo(eye) : 90; // whoever is next in line starts from nothing
        for (int i = 0; i < _pools.Length; i++)
        {
            float d = i < near.Length ? near[i].DistanceTo(eye) : 999, share = Mathf.Clamp((Mathf.Min(edge, 90) - d) / 14, 0, 1); _pools[i].Visible = share > 0.01f;
            if (_pools[i].Visible) { _pools[i].Position = near[i]; _pools[i].LightEnergy = 9 * share * Dark; }
        }
    }

    void BuildSigns()
    {
        var legs = new MeshBuffer(); var pictures = new Dictionary<string, MeshBuffer>();
        // A board on two legs, its face turned toward a given direction. Mirrored flips the picture.
        void Board(string tex, Vector3 foot, Vector3 face, float w, float h, float up, bool mirror = false)
        {
            face = (face with { Y = 0 }).Normalized(); Vector3 right = Vector3.Up.Cross(face); if (!pictures.TryGetValue(tex, out var m)) pictures[tex] = m = new MeshBuffer();
            _screens.Add(new(foot, w / 2, up, up + h));
            Vector3 a = foot + right * -w / 2 + Vector3.Up * up, b = foot + right * w / 2 + Vector3.Up * up, u = Vector3.Up * h; float l = mirror ? 1 : 0, r = 1 - l; Vector3 o = face * 0.04f;
            m.Quad(a + o, b + o, a + u + o, b + u + o, new(l, 1), new(r, 1), new(l, 0), new(r, 0), Colors.White, face);
            legs.Quad(a, b, a + u, b + u, new Color("8a9098"), -face);
            foreach (float x in w > 0.9f ? new[] { -w * 0.35f, w * 0.35f } : [0f])
            {
                legs.Box(new Transform3D(Basis.Identity, foot + right * x + Vector3.Up * (up / 2 - 0.15f) - face * 0.03f), new(0.06f, up + 0.5f, 0.06f), new Color("8a9098"));
                _screens.Add(new(foot + right * x, 0.06f, -0.2f, up));
            }
        }
        float Clear(int i, int s, float off) => Land.Edge(i, s) == "ditch" ? Mathf.Max(off, 3.6f) : off; // beyond the ditch, not in it
        Vector3 Toward(int i) => -new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y); // facing the oncoming driver

        if (Greece) BuildTape();
        foreach (var note in Route.Notes)
        {
            if (Route.Loose[Route.IndexAt(note.At)]) continue; // nobody puts road signs on a forest track
            int from = Route.IndexAt(note.At), to = Route.IndexAt(note.At + note.Length), s = note.Right ? -1 : 1; // boards stand on the outside
            if (note.Severity <= 3 && Route.Piece[(from + to) / 2].Look is not ("village" or "harbour"))
                for (int i = from + (to - from) / 4; i < to - 2; i += note.Severity == 0 ? 5 : 7)
                {
                    float off = Half(i) + (Land.Edge(i, s) == "ditch" ? 3.6f : 1.5f); var foot = Foot(i, s * off); foot.Y = Mathf.Max(foot.Y, P(i, s * Half(i)).Y - 0.4f);
                    Board("chevron", foot, (Toward(i) - Out(i, s) * 0.9f), 1.5f, 0.56f, 0.95f, !note.Right);
                }
            int warn = Math.Max(4, from - 32);
            if (note.Severity <= 2 && Route.Bridge[warn] == 0) Board("sign_bend", Foot(warn, Half(warn) + Clear(warn, 1, 1.6f)), Toward(warn), 0.8f, 0.8f, 1.5f, !note.Right);
        }
        int village = Enumerable.Range(0, Route.Count).FirstOrDefault(i => Route.Piece[i].Look is "village" or "harbour");
        if (village > 20) Board(Route.File.TownSign, Foot(village - 10, Half(village - 10) + Clear(village - 10, 1, 1.7f)), Toward(village - 10), Greece ? 1.6f : 1.9f, Greece ? 0.84f : 0.6f, Greece ? 1.4f : 1.6f);
        int top = Enumerable.Range(0, Route.FinishIndex).MaxBy(i => Route.Pos[i].Y); if (top > 20 && Route.File.TopSign != "") Board(Route.File.TopSign, Foot(top, Half(top) + Clear(top, 1, 2.4f)), Toward(top), 2.6f, 1.1f, 1.4f);

        void Gantry(int i, string tex, Color col)
        {
            if (Greece) tex += "_gr";
            float w = Half(i) + StageRoute.GatePost; Vector3 a = Foot(i, -w), b = Foot(i, w); float y = P(i, 0).Y + 4.6f;
            foreach (var p in new[] { a, b }) { legs.Box(new Transform3D(Along(i), p with { Y = (p.Y + y) / 2 }), new(0.22f, y - p.Y + 1, 0.22f), col); Block(new Transform3D(Along(i), p + Vector3.Up * 2), new BoxShape3D { Size = new(0.25f, 5, 0.25f) }); }
            if (!pictures.TryGetValue(tex, out var m)) pictures[tex] = m = new MeshBuffer();
            Vector3 l = a with { Y = y - 0.5f }, r = b with { Y = y - 0.5f }, u = Vector3.Up * 1.0f; for (int k = 0; k <= 12; k++) _screens.Add(new(l.Lerp(r, k / 12f), 0.4f, -0.1f, 1.1f)); m.Quad(l, r, l + u, r + u, Colors.White, Toward(i)); m.Quad(r, l, r + u, l + u, Colors.White, -Toward(i));
        }
        Gantry(Route.StartIndex, "banner_start", new("1c6e3c")); Gantry(Route.FinishIndex, "banner_finish", new("be2222"));
        foreach (float split in Route.File.Splits) Gantry(Route.IndexAt(split), "banner_split", new("224e96"));

        AddChild(new MeshInstance3D { Mesh = legs.Mesh(Textures.Plain) });
        foreach (var (tex, m) in pictures) AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Sign(tex, tex == "sign_bend")) });
    }
}
