using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Builds a whole stage from its route: land, road, edges, bridges and water. Scenery is in StageScenery.cs.</summary>
public partial class StageWorld(string id) : World
{
    const float Near = 4, Far = 16, Chunk = 64, NearReach = 190, FarReach = 640;
    public readonly string Id = id;
    public StageRoute Route { get; private set; } = null!;
    public StageLand Land { get; private set; } = null!;
    Barriers? _walls; public override Barriers? Walls => _walls;
    int _hint = -1;

    public override string BestSetup => Route.File.Surface;
    public override float FogScale => !Greece ? 2.6f : Land.HasSea ? 1.9f : 2.3f; // the haze of a Greek summer
    public override bool Closed => false;
    public override int Count => Route.Count;
    public override float Spacing => StageRoute.Step;
    public override Vector2 Point(int i) => new(Route.Pos[i].X, Route.Pos[i].Z);
    public override Vector2 Heading(int i) => new(Route.Dir[i].X, Route.Dir[i].Y);
    public override Surface SurfaceAt(int i) => Route.Loose[i] ? Surface.Gravel : Surface.Tarmac;
    public override (int, float) NearestRoad(Vector2 p) => Land.Nearest(p.X, p.Y);
    public override Transform3D StartPose => PoseAt(Route.StartIndex - 2);
    public override Transform3D ResetPose(Vector3 at) => PoseAt(Land.Nearest(at.X, at.Z).index);

    public Transform3D PoseAt(int i)
    {
        i = Math.Clamp(i, 2, Route.Count - 3);
        var d = Route.Dir[i]; float climb = (Route.Pos[i + 1].Y - Route.Pos[i - 1].Y) / (2 * StageRoute.Step);
        return new Transform3D(Basis.LookingAt(new Vector3(d.X, climb, d.Y), Vector3.Up), P(i, 0) + Vector3.Up * 0.6f);
    }

    public override void Refine(ref GroundHit hit)
    {
        _hint = Route.Nearest(hit.Point.X, hit.Point.Z, _hint);
        float rough = Route.Rough[_hint];
        if (hit.Surface == Surface.Tarmac)
        {
            hit.Bump = StageRoute.Texture(hit.Point.X, hit.Point.Z, rough);
            hit.GripLoss = 1 - Route.Grip(_hint, Route.Side(_hint, hit.Point.X, hit.Point.Z));
        }
        else if (hit.Surface == Surface.Gravel && Route.Loose[_hint] && Route.Side(_hint, hit.Point.X, hit.Point.Z) is var side && Mathf.Abs(side) < Half(_hint) + 0.2f)
        {
            hit.Bump = Route.LooseTexture(_hint, hit.Point.X, hit.Point.Z);
            hit.GripLoss = 1 - Route.LooseGrip(_hint, side);
        }
        else hit.Bump = 2.2f * StageRoute.Texture(hit.Point.X, hit.Point.Z, 1);
    }

    static readonly Dictionary<string, (Color, float)> Powder = new() { ["pale"] = (new("ddd2be"), 1), ["red"] = (new("cc9e84"), 1), ["earth"] = (new("b3a48e"), 0.55f), ["stony"] = (new("d8cebb"), 0.8f) };
    int _dustHint = -1;
    public override (Color Colour, float Much) DustAt(Vector3 at, Surface ground)
    {
        int i = _dustHint = Route.Nearest(at.X, at.Z, _dustHint);
        if (!Route.Loose[i]) return (new("b8ab92"), Greece ? 0.4f : ground == Surface.Gravel ? 0.25f : 0.05f);
        foreach (var (mid, water) in Route.Fords) if (Math.Abs(mid - i) < 6 && (water && at.Y < FordLevel(mid) + 0.04f)) return (new("e6ecec"), -1); else if (Math.Abs(mid - i) < 14 && water) return (Colors.White, 0); // wet stones
        var (c, much) = Powder[Route.Piece[i].Paint]; return (c, ground == Surface.Gravel ? much : 0.45f * much);
    }
    float FordLevel(int mid) => Route.Pos[mid].Y - StageRoute.FordDeep + StageRoute.FordWater;

    /// <summary>A point on the road surface, sideways from the centre line.</summary>
    Vector3 P(int i, float side, float up = 0)
    {
        var c = Route.Pos[i]; var d = Route.Dir[i];
        return new Vector3(c.X - d.Y * side, Land.RoadHeight(i, side) + up, c.Z + d.X * side);
    }

    /// <summary>A point beside the road, on the finished ground.</summary>
    Vector3 Beside(int i, float side, float up = 0)
    {
        var c = Route.Pos[i]; var d = Route.Dir[i]; float x = c.X - d.Y * side, z = c.Z + d.X * side;
        return new Vector3(x, Land.Height(x, z) + up, z);
    }

    float Half(int i) => Route.Width[i] / 2;
    Vector3 Out(int i, int side) => new Vector3(-Route.Dir[i].Y, 0, Route.Dir[i].X) * side;
    /// <summary>Faces along the road, X to the right.</summary>
    Basis Along(int i) => Basis.LookingAt(new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y), Vector3.Up);

    public override void _Process(double delta) { LightLamps(delta); ShowCrowd(); ShowFires((float)delta); }

    public override void _Ready()
    {
        Route = StageRoute.Parse(Godot.FileAccess.GetFileAsString($"res://data/stages/{Id}.json"));
        Land = new StageLand(Route); _walls = new Barriers(Route, Land.Edge, Land.RoadHeight);
        PlanDitches();
        BuildLand();
        BuildRoad();
        BuildEdges();
        BuildBridges();
        BuildWater();
        BuildScenery();
        BuildMountains();
        if (Land.HasSea) BuildSea();
    }

    StaticBody3D Solid(Vector3[] faces, Surface surface)
    {
        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = faces } });
        AddChild(body);
        Surfaces[body.GetRid()] = surface;
        return body;
    }

    bool Coast => Route.File.Theme == "coast";
    /// <summary>Hills behind the Ligurian coast in October: olive terraces, chestnut woods, stone villages.</summary>
    bool Liguria => Route.File.Theme == "liguria";
    /// <summary>The mountains of central Greece in summer: grey-white limestone, firs up high, scrub and olives further down, red earth where bauxite was dug.</summary>
    bool Greece => Route.File.Theme == "greece";
    string RockTexture => Greece ? "rock_karst" : Coast || Liguria ? "rock_lime" : "rock";
    string WallTexture => Coast ? "wall_coast" : Greece ? "wall_karst" : Liguria ? "wall_dry" : "wall_stone";
    /// <summary>Rock by the look of a piece or by its ground: the mines are red.</summary>
    string RockFor(string look) => Greece && look is "mine" or "ground_bauxite" ? "rock_bauxite" : RockTexture;
    /// <summary>The face of the bank where the road was dug into the hill.</summary>
    string CutTexture(int i) => Route.Piece[i].Look == "mine" ? "rock_bauxite" : Route.Piece[i].Paint is "red" or "earth" ? "bank_" + Route.Piece[i].Paint : "bank_pale";

    string GroundTexture(string look) => Greece ? look switch { "fir" => "fir_floor", "olive" => "ground_grove", "mine" => "ground_bauxite", "scrub" or "pine" => "ground_scrub", _ => "ground_karst" } : look switch { "chestnut" => "leaf_litter", "pasture" or "rock" or "village" when Liguria => "grass_ridge", "coast" => "ground_macchia", "harbour" or "inland" => "grass_dry", "olive" => "ground_olive", "forest" => "forest_floor", "pasture" or "rock" => "grass_pasture", _ => "grass_meadow" };

    // --- Land ---

    void BuildLand()
    {
        float x0 = Route.Pos.Min(p => p.X) - FarReach, x1 = Route.Pos.Max(p => p.X) + FarReach, z0 = Route.Pos.Min(p => p.Z) - FarReach, z1 = Route.Pos.Max(p => p.Z) + FarReach;
        _origin = new(x0, z0);
        var jobs = new List<(Vector2 at, float cell)>();
        for (float z = z0; z < z1; z += Chunk)
            for (float x = x0; x < x1; x += Chunk)
            {
                float d = Land.Nearest(x + Chunk / 2, z + Chunk / 2).distance;
                if (d < FarReach) jobs.Add((new(x, z), d < NearReach ? Near : Far));
            }
        var made = new (Dictionary<string, MeshBuffer> parts, float[] heights)[jobs.Count];
        Parallel.For(0, jobs.Count, j => made[j] = LandChunk(jobs[j].at, jobs[j].cell));
        for (int j = 0; j < jobs.Count; j++)
        {
            if (Land.HasSea && made[j].heights.Max() < Land.Sea - 2.5f) continue; // sea bed nobody sees
            var mesh = new ArrayMesh();
            foreach (var (name, buffer) in made[j].parts) buffer.Mesh(Textures.Named(name), mesh);
            AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = jobs[j].cell == Near ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off });
            if (jobs[j].cell != Near) continue;
            int n = (int)(Chunk / Near) + 1;
            var body = new StaticBody3D { Position = new(jobs[j].at.X + Chunk / 2, 0, jobs[j].at.Y + Chunk / 2) };
            body.AddChild(new CollisionShape3D { Shape = new HeightMapShape3D { MapWidth = n, MapDepth = n, MapData = made[j].heights }, Scale = new(Near, 1, Near) });
            AddChild(body);
            Surfaces[body.GetRid()] = Surface.Grass;
        }
    }

    (Dictionary<string, MeshBuffer>, float[]) LandChunk(Vector2 at, float cell)
    {
        int n = (int)(Chunk / cell) + 1;
        var h = new float[n * n]; var look = new string[n * n]; var ducks = new bool[n * n];
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                float x = at.X + c * cell, z = at.Y + r * cell;
                h[r * n + c] = Corner(x, z);
                var (near, away) = Land.Nearest(x, z); ducks[r * n + c] = Ducks(near, away); string here = Route.Piece[near].Look;
                // Red earth lies in patches and bands between pale rock, never over a whole mountain.
                if (Greece && here is "mine" or "olive") { float patch = StageLand.Noise(x / 85 + 5, z / 60 + 5); if (here == "mine" ? away > 26 + 60 * patch && patch < 0.70f : away > 60 + 110 * patch) here = Land.HasSea ? "scrub" : "bare"; }
                look[r * n + c] = GroundTexture(here);
            }
        var parts = new Dictionary<string, MeshBuffer>();
        Vector3 V(int c, int r) => new(at.X + c * cell, h[r * n + c], at.Y + r * cell);
        void Face((int c, int r) ca, (int c, int r) cb, (int c, int r) cc, string ground)
        {
            Vector3 a = V(ca.c, ca.r), b = V(cb.c, cb.r), c = V(cc.c, cc.r);
            Vector3 nrm = (c - a).Cross(b - a).Normalized(); if (nrm.Y < 0) nrm = -nrm;
            bool D((int c, int r) q) => ducks[q.r * n + q.c]; bool steep = nrm.Y < 0.72f && D(ca) == D(cb) && D(cb) == D(cc); string name = steep ? Greece ? RockFor(ground) : RockTexture : Land.HasSea && Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y)) < Land.Sea + 1.6f ? "sand" : ground;
            float shade = 0.86f + 0.24f * StageLand.Noise(a.X / 21, a.Z / 21);
            if (!parts.TryGetValue(name, out var m)) parts[name] = m = new MeshBuffer();
            Vector2 U(Vector3 v) => steep ? (Mathf.Abs(nrm.X) > Mathf.Abs(nrm.Z) ? new(v.Z / 7, -v.Y / 7) : new(v.X / 7, -v.Y / 7)) : new(v.X / 6, v.Z / 6);
            m.Tri(a, b, c, U(a), U(b), U(c), new Color(shade, shade, shade), Vector3.Up);
        }
        for (int r = 0; r + 1 < n; r++)
            for (int c = 0; c + 1 < n; c++)
            {
                string g = look[r * n + c];
                if ((r + c) % 2 == 0) { Face((c, r), (c + 1, r), (c, r + 1), g); Face((c + 1, r), (c + 1, r + 1), (c, r + 1), g); }
                else { Face((c, r), (c + 1, r), (c + 1, r + 1), g); Face((c, r), (c + 1, r + 1), (c, r + 1), g); } // where the land ducks under the strip it isn't rock, only out of sight
            }
        // Skirts hide the seams between fine and coarse chunks.
        var skirt = parts.TryGetValue(look[0], out var sm) ? sm : parts[look[0]] = new MeshBuffer();
        Vector3 down = Vector3.Down * 7; Color dark = new(0.8f, 0.8f, 0.8f);
        for (int k = 0; k + 1 < n; k++)
        {
            skirt.Quad(V(k, 0), V(k + 1, 0), V(k, 0) + down, V(k + 1, 0) + down, dark, Vector3.Forward); skirt.Quad(V(k, n - 1), V(k + 1, n - 1), V(k, n - 1) + down, V(k + 1, n - 1) + down, dark, Vector3.Back);
            skirt.Quad(V(0, k), V(0, k + 1), V(0, k) + down, V(0, k + 1) + down, dark, Vector3.Left); skirt.Quad(V(n - 1, k), V(n - 1, k + 1), V(n - 1, k) + down, V(n - 1, k + 1) + down, dark, Vector3.Right);
        }
        return (parts, h);
    }

    // --- Road strip: asphalt, verge, ditch and the first metres of ground ---

    /// <summary>Columns of the strip on each side, metres from the edge of the asphalt.</summary>
    static readonly float[] Beyond = [StageLand.Verge, 1.5f, StageLand.DitchLow, 2.6f, StageLand.DitchEnd, 4.4f, 6.4f, StageLand.Strip];
    float[,] _ditch = new float[0, 0]; // how much of a ditch there is, by side and sample; eases in and out

    void PlanDitches()
    {
        int n = Route.Count; _ditch = new float[2, n];
        for (int s = 0; s < 2; s++)
            for (int i = 0; i < n; i++)
            {
                float sum = 0;
                for (int k = -5; k <= 5; k++) sum += Land.Edge(Math.Clamp(i + k, 0, n - 1), s * 2 - 1) == "ditch" ? 1 : 0;
                _ditch[s, i] = sum / 11;
            }
    }

    /// <summary>A corner of the road strip. s: 0 left, 1 right; k: column in Beyond.</summary>
    Vector3 Edge(int i, int s, int k)
    {
        int e = s * 2 - 1; var ground = Beside(i, e * (Half(i) + Beyond[k])); float lip = P(i, e * Half(i)).Y;
        if (k == Beyond.Length - 1) return ground + Vector3.Down * 0.3f;
        if (k == 0) return ground with { Y = lip - 0.06f };
        float cut = k switch { 1 => lip - 0.24f, 2 => lip - 0.66f, 3 => lip - 0.46f, _ => ground.Y };
        float bank = Mathf.Min(1, Land.BankAt(i, e)); // a cut bank stands up right behind the verge
        float open = Mathf.Lerp(k < 5 ? Mathf.Lerp(lip - 0.08f, ground.Y, Mathf.Lerp(k / 5f, 1, bank)) : ground.Y, cut, k is >= 1 and <= 3 ? _ditch[s, i] : 0);
        return ground with { Y = open + 0.05f };
    }

    /// <summary>Height of the finished ground, ditches included. Everything that stands on the ground must use this.</summary>
    public float GroundHeight(float x, float z)
    {
        var (i, d) = Land.Nearest(x, z); float off = d - Half(i);
        if (off > StageLand.Strip + 6) return Land.Height(x, z, i, d); // the land mesh, close enough at that distance
        float side = Route.Side(i, x, z), ahead = (x - Route.Pos[i].X) * Route.Dir[i].X + (z - Route.Pos[i].Z) * Route.Dir[i].Y;
        int j = Math.Clamp(i + (ahead >= 0 ? 1 : -1), 0, Route.Count - 1); // On the inside of a bend the rows of the strip stand closer together, outside they fan out.
        float t = Mathf.Clamp(Mathf.Abs(ahead) / (StageRoute.Step * Mathf.Max(0.15f, 1 - side * Route.Curve[i])), 0, 1); int s = side < 0 ? 0 : 1;
        float land = LandMesh(x, z);
        if (Route.Bridge[i] > 0 || Route.Bridge[j] > 0) return land;
        float a = Mathf.Abs(side) - Half(i);
        if (a <= 0) return Mathf.Lerp(Land.RoadHeight(i, side), Land.RoadHeight(j, side), t);
        if (a >= StageLand.Strip) return land;
        float At(int q)
        {
            int k = 0; while (k < Beyond.Length - 1 && Beyond[k] < a) k++;
            float from = k == 0 ? 0 : Beyond[k - 1], low = k == 0 ? P(q, (s * 2 - 1) * Half(q)).Y : Edge(q, s, k - 1).Y;
            return Mathf.Lerp(low, Edge(q, s, k).Y, (a - from) / (Beyond[k] - from));
        }
        return Mathf.Max(Mathf.Lerp(At(i), At(j), t), land); // whichever surface is on top
    }

    /// <summary>Height of the land mesh itself: flat triangles between corners 4 m apart, not the smooth formula behind them.</summary>
    float LandMesh(float x, float z)
    {
        float gx = (x - _origin.X) / Near, gz = (z - _origin.Y) / Near; int c = Mathf.FloorToInt(gx), r = Mathf.FloorToInt(gz); float u = gx - c, v = gz - r;
        float H(int cc, int rr) => _corners.GetOrAdd((cc, rr), q => Corner(_origin.X + q.Item1 * Near, _origin.Y + q.Item2 * Near));
        // Same split of each square as in LandChunk; chunks hold an even number of squares.
        return (r + c) % 2 == 0
            ? u + v < 1 ? H(c, r) + u * (H(c + 1, r) - H(c, r)) + v * (H(c, r + 1) - H(c, r)) : H(c + 1, r + 1) + (1 - u) * (H(c, r + 1) - H(c + 1, r + 1)) + (1 - v) * (H(c + 1, r) - H(c + 1, r + 1))
            : u > v ? H(c, r) + u * (H(c + 1, r) - H(c, r)) + v * (H(c + 1, r + 1) - H(c + 1, r)) : H(c, r) + v * (H(c, r + 1) - H(c, r)) + u * (H(c + 1, r + 1) - H(c, r + 1));
    }
    readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), float> _corners = new();
    Vector2 _origin;

    bool Ducks(int i, float d) => Route.Bridge[i] == 0 && d < Half(i) + StageLand.Strip - Near * 1.42f;
    /// <summary>A corner of the land mesh. Under the road strip, which has its own finer surface, the land ducks away.</summary>
    float Corner(float x, float z)
    {
        var (i, d) = Land.Nearest(x, z); float y = Land.Height(x, z, i, d);
        return Ducks(i, d) ? y - 3 : y;
    }

    public Vector3 OnGround(int i, float side) => Foot(i, side);
    /// <summary>Whether a house, a church or another large thing stands here.</summary>
    public bool Occupied(Vector3 p) => _taken.Any(q => q.at.DistanceTo(new(p.X, p.Z)) < q.radius - 0.9f);

    /// <summary>A point beside the road on the finished ground, for things to stand on.</summary>
    Vector3 Foot(int i, float side) { var p = Beside(i, side); return p with { Y = GroundHeight(p.X, p.Z) }; }


    void BuildRoad()
    {
        int n = Route.Count;
        const int Lanes = 6;                                   // columns across the asphalt
        float[] tracks = [-StageRoute.Track - StageRoute.TrackWide, -StageRoute.Track, StageRoute.TrackWide - StageRoute.Track, 0]; // gravel needs its columns where the wheels run
        const float TrackPicture = 3.2f;                       // metres across that the picture of the two tracks shows
        float Column(int i, int k) { float h = Half(i), t = Route.Swept[i]; return k switch { 0 => -h, 1 => Mathf.Max(-h, t - TrackPicture / 2), 9 => Mathf.Min(h, t + TrackPicture / 2), 10 => h, _ => Mathf.Clamp(k <= 5 ? t + tracks[k - 2] : t - tracks[8 - k], -h, h) }; }

        const int Rows = 24;
        var chunks = new List<(int from, Dictionary<(string, Surface), MeshBuffer> parts)>();
        for (int from = 0; from < n - 1; from += Rows) chunks.Add((from, []));
        Parallel.ForEach(chunks, chunk =>
        {
            var (from, parts) = chunk;
            MeshBuffer Part(string tex, Surface s) => parts.TryGetValue((tex, s), out var m) ? m : parts[(tex, s)] = new MeshBuffer();
            for (int i = from; i < Math.Min(from + Rows, n - 1); i++)
            {
                string road = Route.Piece[i].Paint switch { "edge" => "road_new", "lines" => "road_lines", _ => "road_old" };
                if (Route.Loose[i])
                {
                    string stones = "gravel_" + Route.Piece[i].Paint; bool washed = Route.Fords.Any(f => Math.Abs(f.Index - i) < 3); float w0 = i * StageRoute.Step / 6.4f, w1 = (i + 1) * StageRoute.Step / 6.4f;
                    for (int k = 0; k < 10; k++)
                    {
                        float a = Column(i, k), b = Column(i, k + 1), c = Column(i + 1, k), d = Column(i + 1, k + 1), light = 0.92f + 0.16f * StageLand.Noise(i * 0.11f, k * 0.4f); bool swept = k is > 0 and < 9 && !washed; if (washed) stones = "riverbed";
                        Vector3 pa = P(i, a), pb = P(i, b), pc = P(i + 1, c), pd = P(i + 1, d);
                        Vector2 G(Vector3 v) => new(v.X / 4, v.Z / 4); float T(int j, float side) => (side - Route.Swept[j]) / TrackPicture + 0.5f;
                        if (swept) Part(stones + "_t", Surface.Gravel).Quad(pa, pb, pc, pd, new(T(i, a), -w0), new(T(i, b), -w0), new(T(i + 1, c), -w1), new(T(i + 1, d), -w1), new Color(light, light, light), Vector3.Up);
                        else Part(stones, Surface.Gravel).Quad(pa, pb, pc, pd, G(pa), G(pb), G(pc), G(pd), new Color(light, light, light), Vector3.Up);
                    }
                }
                const float Tile = 16; float v0 = i * StageRoute.Step / Tile, v1 = (i + 1) * StageRoute.Step / Tile;
                if (i / 24 % 2 == 1) road += "_b"; // two pictures take turns, so repairs don't repeat within sight
                for (int k = 0; k < Lanes && !Route.Loose[i]; k++)
                {
                    float a = 2f * k / Lanes - 1, b = 2f * (k + 1) / Lanes - 1;
                    float shade = 0.94f + 0.12f * StageLand.Noise(i * 0.13f, k * 0.7f);
                    Part(road, Surface.Tarmac).Quad(P(i, a * Half(i)), P(i, b * Half(i)), P(i + 1, a * Half(i + 1)), P(i + 1, b * Half(i + 1)),
                        new((a + 1) / 2, -v0), new((b + 1) / 2, -v0), new((a + 1) / 2, -v1), new((b + 1) / 2, -v1), new Color(shade, shade, shade), Vector3.Up);
                }
                if (Route.Bridge[i] > 0 || Route.Bridge[i + 1] > 0)
                {
                    // The road goes right up to the parapet, or a car that slides along it drops a wheel into the gap.
                    foreach (int e in new[] { -1, 1 }) Part(Route.Loose[i] ? "gravel_" + Route.Piece[i].Paint : "verge", SurfaceAt(i)).Quad(P(i, e * Half(i)), P(i, e * (Half(i) + 0.45f)), P(i + 1, e * Half(i + 1)), P(i + 1, e * (Half(i + 1) + 0.45f)), new(0, v0 * 4), new(0.12f, v0 * 4), new(0, v1 * 4), new(0.12f, v1 * 4), new Color(0.85f, 0.85f, 0.85f), Vector3.Up);
                    continue;
                }
                for (int s = 0; s < 2; s++)
                {
                    int e = s * 2 - 1;
                    for (int k = -1; k + 1 < Beyond.Length; k++)
                    {
                        Vector3 a = k < 0 ? P(i, e * Half(i)) : Edge(i, s, k), b = Edge(i, s, k + 1), c = k < 0 ? P(i + 1, e * Half(i + 1)) : Edge(i + 1, s, k), d = Edge(i + 1, s, k + 1);
                        Vector3 nrm = (c - a).Cross(b - a).Normalized(); bool cut = Land.BankAt(i, e) > 0.5f && k is >= 0 and < 5, steep = Mathf.Abs(nrm.Y) < 0.72f && (k >= 4 || cut); string look = Route.Piece[i].Look;
                        string tex = steep ? cut ? CutTexture(i) : RockFor(look) : k < 0 ? Route.Loose[i] ? "gravel_" + Route.Piece[i].Paint : "verge" : k < 4 && _ditch[s, i] > 0.5f ? Greece ? k < 1 ? GroundTexture(look) : Route.Piece[i].Paint is "red" or "earth" ? "bank_" + Route.Piece[i].Paint : "bank_pale" : (k < 1 ? "verge" : "dirt") : Route.Piece[i].Look is "village" or "harbour" && k < 3 ? "verge" : GroundTexture(Route.Piece[i].Look);
                        Vector2 U(Vector3 v) => steep ? new((i + (v == c || v == d ? 1 : 0)) * StageRoute.Step / 7, -v.Y / 7) : new(v.X / 6, v.Z / 6);
                        float shade = 0.90f + 0.18f * StageLand.Noise(a.X / 9, a.Z / 9);
                        Part(tex, k < 0 ? Surface.Gravel : Surface.Grass).Quad(a, b, c, d, U(a), U(b), U(c), U(d), new Color(shade, shade, shade), Vector3.Up);
                    }
                }
            }
        });
        foreach (var (_, parts) in chunks)
        {
            var mesh = new ArrayMesh();
            foreach (var ((tex, _), m) in parts) m.Mesh(Textures.Named(tex), mesh);
            AddChild(new MeshInstance3D { Mesh = mesh });
            foreach (var g in parts.GroupBy(p => p.Key.Item2)) Solid(g.SelectMany(p => p.Value.Faces).ToArray(), g.Key);
        }
    }

    // --- Guard rails, stone walls, kerb stones ---

    /// <summary>What is seen of a barrier is what rays hit, triangle for triangle. The car meets Walls instead, which is made from the same description.</summary>
    void SolidForRays(params Vector3[][] faces)
    {
        var all = faces.SelectMany(f => f).ToArray(); if (all.Length == 0) return;
        var body = new StaticBody3D { CollisionLayer = WallLayer, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = all, BackfaceCollision = true } }); AddChild(body);
    }

    void BuildEdges()
    {
        var metal = new MeshBuffer(); var stone = new MeshBuffer(); var posts = new List<Transform3D>(); var blocks = new List<Transform3D>(); var kerbs = new MeshBuffer();
        Color steel = new("c6cbd0"), shadow = new("8f979f"), bright = new(1.12f, 1.12f, 1.1f);
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i + 1 < Route.Count; i++)
            {
                if (_walls!.At(i, s) is not { } it || it.Kind == "bridge" && !it.End) continue; // the parapet belongs to its bridge
                Vector3 o = Out(i, s), ahead = new(Route.Dir[i].X, 0, Route.Dir[i].Y); var (_, thick, high) = Barriers.Size(it.Kind); float w = Half(i) + it.Off, w1 = Half(i + 1) + it.Off1;
                if (it.Kind == "rail")
                {
                    // At its ends the beam comes down and leads into the ground, as the real ones do, so that it follows the ground there and not the road.
                    float Sunk(int j, float ww, float up) { if (!it.End) return 0; var foot = P(j, s * ww); return Mathf.Max(0, foot.Y - GroundHeight(foot.X, foot.Z)) * (1 - up) * 1.2f; }
                    float d0 = Sunk(i, w, it.Up), d1 = Sunk(i + 1, w1, it.Up1);
                    // W-shaped beam: two ridges with a groove.
                    float[] y = [0.42f, 0.50f, 0.57f, 0.64f, 0.74f], x = [0.06f, 0, 0.08f, 0, 0.06f];
                    float H(int k, float up) => y[k] - 0.74f * (1 - up);
                    for (int k = 0; k + 1 < y.Length; k++)
                        foreach (int face in new[] { -1, 1 })
                            metal.Quad(P(i, s * (w + x[k]), H(k, it.Up) - d0), P(i + 1, s * (w1 + x[k]), H(k, it.Up1) - d1), P(i, s * (w + x[k + 1]), H(k + 1, it.Up) - d0), P(i + 1, s * (w1 + x[k + 1]), H(k + 1, it.Up1) - d1), k % 2 == 0 ? steel : shadow, o * face);
                    if (i % 2 == 0) posts.Add(new Transform3D(Along(i), P(i, s * (w + 0.16f), 0.28f - 0.74f * (1 - it.Up) - d0)));
                    // Red and white reflectors show the bend at speed.
                    if (i % 6 == 0 && !it.End) metal.Box(new Transform3D(Along(i), P(i, s * (w + 0.01f), 0.82f)), new(0.03f, 0.10f, 0.08f), s > 0 ? new Color("ff5040") : Colors.White);
                }
                else if (it.Kind is "wall" or "bridge")
                {
                    float Top(int j, float up) => (it.Kind == "bridge" ? 0.92f : 0.85f + 0.12f * StageLand.Noise(j * 0.2f, s)) * up;
                    float h = Top(i, it.Up), h1 = Top(i + 1, it.Up1), u0 = i * 0.9f, u1 = (i + 1) * 0.9f, t = thick, foot = it.End ? -2.2f : -0.9f;
                    Vector3 A(int j, float ww, float up) => P(j, s * ww, up); float V(float from, float to) => (to - from) * 0.9f;
                    stone.Quad(A(i, w, foot), A(i + 1, w1, foot), A(i, w, h), A(i + 1, w1, h1), new(u0, V(foot, h)), new(u1, V(foot, h1)), new(u0, 0), new(u1, 0), Colors.White, -o);
                    stone.Quad(A(i, w + t, foot), A(i + 1, w1 + t, foot), A(i, w + t, h), A(i + 1, w1 + t, h1), new(u0, V(foot, h)), new(u1, V(foot, h1)), new(u0, 0), new(u1, 0), Colors.White, o);
                    stone.Quad(A(i, w, h), A(i + 1, w1, h1), A(i, w + t, h), A(i + 1, w1 + t, h1), new(u0, 0), new(u1, 0), new(u0, 0.2f), new(u1, 0.2f), bright, Vector3.Up);
                    // Single-sided faces need an end, or one looks into a hollow wall. Not where the same wall goes on.
                    bool On(int k) => _walls.At(k, s) is { } q && q.Kind == it.Kind && (q.Kind != "bridge" || q.End);
                    if (!On(i - 1)) stone.Quad(A(i, w, foot), A(i, w + t, foot), A(i, w, h), A(i, w + t, h), Colors.White, -ahead, 0.4f, V(foot, h));
                    if (!On(i + 1)) stone.Quad(A(i + 1, w1, foot), A(i + 1, w1 + t, foot), A(i + 1, w1, h1), A(i + 1, w1 + t, h1), Colors.White, ahead, 0.4f, V(foot, h1));
                }
                else if (i % 2 == 0)
                {
                    var t = new Transform3D(Along(i).Rotated(Vector3.Up, (StageLand.Noise(i, s) - 0.5f) * 0.2f), P(i, s * (w + 0.28f), 0.18f));
                    blocks.Add(t); kerbs.Box(t, new(0.5f, 0.92f, 1.45f), Colors.White);
                }
            }
        SolidForRays(metal.Faces, stone.Faces, kerbs.Faces);
        AddChild(new MeshInstance3D { Mesh = metal.Mesh(Textures.Plain) });
        AddChild(new MeshInstance3D { Mesh = stone.Mesh(Textures.Named(WallTexture)) });
        if (Greece) BuildStones();
        var post = new MeshBuffer(); post.Box(Transform3D.Identity, new(0.10f, 1.1f, 0.12f), shadow); Scatter(post.Mesh(Textures.Plain), posts, 260);
        var block = new MeshBuffer(); block.Box(Transform3D.Identity, new(0.5f, 0.92f, 1.45f), Colors.White, 0.7f); Scatter(block.Mesh(Textures.Named(WallTexture)), blocks, 420);
    }

    /// <summary>Whether the end of a barrier leads through here, where otherwise nothing stands beside the road.</summary>
    bool EndOfWall(Vector3 p)
    {
        int i = Land.Nearest(p.X, p.Z).index; float side = Route.Side(i, p.X, p.Z), off = Mathf.Abs(side) - Half(i);
        for (int k = i - 1; k <= i + 1; k++) if (_walls!.At(k, side < 0 ? -1 : 1) is { End: true } e && off > Mathf.Min(e.Off, e.Off1) - 0.5f && off < Mathf.Max(e.Off, e.Off1) + 1) return true;
        return false;
    }

    // --- Bridges ---

    void BuildBridges()
    {
        foreach (var river in Land.Rivers)
        {
            int a = river.Index; while (Route.Bridge[a - 1] > 0) a--;
            int b = river.Index; while (Route.Bridge[b + 1] > 0) b++;
            a -= 1; b += 1;
            var stone = new MeshBuffer(); var below = new MeshBuffer(); // what a car down in the river runs into
            float length = (b - a) * StageRoute.Step; int arches = river.Gorge ? 3 : 2; float span = length / arches;
            // Underside of the arches: round openings between piers.
            float Under(int i) { float s = (i - a) * StageRoute.Step % span / span; float rise = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(2 * s - 1, 2))); return P(i, 0).Y - 0.9f - (1 - rise) * Mathf.Min(span * 0.5f, P(i, 0).Y - river.Level + 0.8f); }
            const float Top = 0.92f, Thick = 0.4f;
            for (int i = a; i < b; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 o = Out(i, s); float w = Half(i) + 0.25f, w1 = Half(i + 1) + 0.25f, u0 = i * 0.9f, u1 = (i + 1) * 0.9f;
                    Vector3 A(int j, float ww, float up) => P(j, s * ww, up);
                    Vector3 Low(int j, float ww) => P(j, s * ww) with { Y = Under(j) };
                    stone.Quad(A(i, w, -0.1f), A(i + 1, w1, -0.1f), A(i, w, Top), A(i + 1, w1, Top), new(u0, 0.8f), new(u1, 0.8f), new(u0, 0), new(u1, 0), Colors.White, -o);
                    stone.Quad(A(i, w, Top), A(i + 1, w1, Top), A(i, w + Thick, Top), A(i + 1, w1 + Thick, Top), new(u0, 0), new(u1, 0), new(u0, 0.2f), new(u1, 0.2f), new Color(1.12f, 1.12f, 1.1f), Vector3.Up);
                    Vector3 p = Low(i, w + Thick), q = Low(i + 1, w1 + Thick), pt = A(i, w + Thick, Top), qt = A(i + 1, w1 + Thick, Top);
                    stone.Quad(p, q, pt, qt, new(u0, (pt.Y - p.Y) * 0.45f), new(u1, (qt.Y - q.Y) * 0.45f), new(u0, 0), new(u1, 0), Colors.White, o);
                    stone.Quad(Low(i, 0), Low(i + 1, 0), p, q, new(u0, 0), new(u1, 0), new(u0, 1.6f), new(u1, 1.6f), new Color(0.6f, 0.6f, 0.62f), Vector3.Down);
                    stone.Quad(P(i, 0), P(i + 1, 0), P(i, s * w, -0.02f), P(i + 1, s * w1, -0.02f), new Color(0.6f, 0.6f, 0.6f), Vector3.Up);
                    // Its two ends, above the abutments: what joins them there is another wall, with other measures.
                    foreach (var (end, way) in new[] { (a, -1), (b, 1) }) if (i == (way < 0 ? a : b - 1))
                    { float e = Half(end) + 0.25f; stone.Quad(A(end, e, -0.9f), A(end, e + Thick, -0.9f), A(end, e, Top), A(end, e + Thick, Top), Colors.White, new Vector3(Route.Dir[end].X, 0, Route.Dir[end].Y) * way, 0.4f, 1.6f); }
                }
            for (int k = 1; k < arches; k++)
            {
                int i = a + (int)(k * span / StageRoute.Step); float top = P(i, 0).Y - 1, foot = river.Level - 3;
                stone.Box(new Transform3D(Along(i), new Vector3(Route.Pos[i].X, (top + foot) / 2, Route.Pos[i].Z)), new(Route.Width[i] + 1.4f, top - foot, 2.2f), Colors.White, 0.4f); below.Box(new Transform3D(Along(i), new Vector3(Route.Pos[i].X, (top + foot) / 2, Route.Pos[i].Z)), new(Route.Width[i] + 1.4f, top - foot, 2.2f), Colors.White);
            }
            // Abutments close the end of the road bank toward the water.
            foreach (var (i, dir) in new[] { (a, 1), (b, -1) })
            {
                // Its upper edge is that of the road strip, corner for corner, or pieces of it stand out of the grass. Seen from both sides.
                Vector3 face = new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y) * dir; float low = river.Level - 3; var rim = new List<(float X, Vector3 At)> { (0, P(i, 0, -0.05f)) };
                foreach (int s in new[] { -1, 1 })
                {
                    rim.Add((s * Half(i), P(i, s * Half(i), -0.05f)));
                    for (int k = 0; k < Beyond.Length; k++) rim.Add((s * (Half(i) + Beyond[k]), Edge(i, s < 0 ? 0 : 1, k) + Vector3.Down * 0.02f));
                }
                rim.Sort((p, q) => p.X.CompareTo(q.X));
                for (int k = 0; k + 1 < rim.Count; k++)
                {
                    var (x, p) = rim[k]; var (x1, q) = rim[k + 1];
                    foreach (int side in new[] { -1, 1 }) stone.Quad(p with { Y = low }, q with { Y = low }, p, q, new(x * 0.45f, (p.Y - low) * 0.45f), new(x1 * 0.45f, (q.Y - low) * 0.45f), new(x * 0.45f, 0), new(x1 * 0.45f, 0), new Color(0.92f, 0.92f, 0.92f), face * side);
                    below.Quad(p with { Y = low }, q with { Y = low }, p + Vector3.Down * 0.7f, q + Vector3.Down * 0.7f, Colors.White, face); // not up to the road, where it would catch cars on the bridge
                }
            }
            AddChild(new MeshInstance3D { Mesh = stone.Mesh(Textures.Named(WallTexture)) });
            SolidForRays(stone.Faces); Solid(below.Faces, Surface.Tarmac);
        }
    }

    void BuildWater()
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };
        mat.SetShaderParameter("tex", GD.Load<Texture2D>("res://textures/water.png"));
        foreach (var r in Land.Rivers)
        {
            var m = new MeshBuffer(); float reach = r.Gorge ? 220 : 700, w = r.HalfWidth * 1.25f;
            for (float u = -reach; u < reach; u += 8)
            {
                Vector3 At(float uu, float v) { var c = r.Point(uu); var n = new System.Numerics.Vector2(-r.Along.Y, r.Along.X); return new(c.X + n.X * v, r.LevelAt(uu) - 0.35f, c.Y + n.Y * v); }
                m.Quad(At(u, -w), At(u, w), At(u + 8, -w), At(u + 8, w), new(0, u / 9), new(w / 4.5f, u / 9), new(0, (u + 8) / 9), new(w / 4.5f, (u + 8) / 9), Colors.White, Vector3.Up);
            }
            AddChild(new MeshInstance3D { Mesh = m.Mesh(mat), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        // Where a stream runs over the road itself: a pool in the hollow, and a trickle down the slope on either side.
        foreach (var (mid, water) in Route.Fords)
        {
            var wet = new MeshBuffer(); var bed = new MeshBuffer(); float level = FordLevel(mid); var clear = new ShaderMaterial { Shader = mat.Shader }; clear.SetShaderParameter("tex", GD.Load<Texture2D>("res://textures/stream.png")); // shallow and clear: the stones show through
            for (int s = -1; s <= 1; s += 2)
                for (float u = 0; u < 26; u += 1.5f)
                {
                    Vector3 At(float uu, float v, float lift)
                    {
                        float bend = uu < Half(mid) + 2 ? 0 : 1.8f * Mathf.Sin((uu - Half(mid) - 2) * 0.28f + mid); var c = Route.Pos[mid]; var d = Route.Dir[mid]; float side = s * uu, x = c.X - d.Y * side + d.X * (v + bend), z = c.Z + d.X * side + d.Y * (v + bend);
                        return new(x, GroundHeight(x, z) + lift, z);
                    }
                    float Wide(float uu) => uu < Half(mid) + 1.4f ? 4.6f : 1.2f + 1.5f * StageLand.Noise(uu * 0.45f, mid + 7 * s); // never the same width for long
                    bool pool = u < Half(mid) + 1.4f; float w0 = Wide(u), w1 = Wide(u + 1.5f); Vector3 Flat(Vector3 p) => p with { Y = Mathf.Max(level, pool ? level : p.Y) };
                    for (int k = 0; k < 4; k++)
                    {
                        float a0 = w0 * (k / 2f - 1) * 1.6f, a1 = w0 * ((k + 1) / 2f - 1) * 1.6f, b0 = w1 * (k / 2f - 1) * 1.6f, b1 = w1 * ((k + 1) / 2f - 1) * 1.6f;
                        if (u > Half(mid) + 0.5f) bed.Quad(At(u, a0, 0.07f), At(u, a1, 0.07f), At(u + 1.5f, b0, 0.07f), At(u + 1.5f, b1, 0.07f), new(a0 / 4, u / 4), new(a1 / 4, u / 4), new(b0 / 4, (u + 1.5f) / 4), new(b1 / 4, (u + 1.5f) / 4), Colors.White, Vector3.Up);
                        if (!water) continue;
                        float t = pool ? 1 / 1.6f : 0.55f; Vector3 p = At(u, a0 * t, 0.10f), q = At(u, a1 * t, 0.10f), r = At(u + 1.5f, b0 * t, 0.10f), o = At(u + 1.5f, b1 * t, 0.10f); if (pool) { p = Flat(p); q = Flat(q); r = Flat(r); o = Flat(o); }
                        wet.Quad(p, q, r, o, new(a0 / 4.5f, u / 9), new(a1 / 4.5f, u / 9), new(b0 / 4.5f, (u + 1.5f) / 9), new(b1 / 4.5f, (u + 1.5f) / 9), Colors.White, Vector3.Up);
                    }
                }
            AddChild(new MeshInstance3D { Mesh = bed.Mesh(Textures.Named("riverbed")), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            if (water) AddChild(new MeshInstance3D { Mesh = wet.Mesh(clear), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    void BuildSea()
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sea.gdshader") };
        mat.SetShaderParameter("tex", GD.Load<Texture2D>("res://textures/sea.png"));
        var centre = Route.Pos.Aggregate(System.Numerics.Vector3.Zero, (s, p) => s + p) / Route.Count;
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(13000, 13000), SubdivideWidth = 24, SubdivideDepth = 24, Material = mat }, Position = new(centre.X, Land.Sea, centre.Z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    Vector3[][] _ridges = [];
    public override float Horizon(Vector3 from, Vector3 toward)
    {
        var way = new Vector2(toward.X, toward.Z).Normalized(); float slope = -9;
        foreach (float d in new[] { 25f, 45, 75, 120, 180, 260, 380, 540, 760, 1050, 1450 }) slope = Mathf.Max(slope, (Land.Height(from.X + way.X * d, from.Z + way.Y * d) - from.Y) / d);
        foreach (var ridge in _ridges)
        {
            // The two peaks on either side of that direction
            Vector3 best = ridge[0]; float close = -2, second = -2; Vector3 other = best;
            foreach (var p in ridge) { float c = new Vector2(p.X - from.X, p.Z - from.Z).Normalized().Dot(way); if (c > close) { second = close; other = best; close = c; best = p; } else if (c > second) { second = c; other = p; } }
            float S(Vector3 p) => (p.Y - from.Y) / new Vector2(p.X - from.X, p.Z - from.Z).Length(); slope = Mathf.Max(slope, (S(best) + S(other)) / 2);
        }
        return Mathf.RadToDeg(Mathf.Atan(slope));
    }

    void BuildMountains()
    {
        // On the coast there are only hills, and only toward the mainland: the way from the middle of the route to its two ends.
        var ends = (Point(0) + Point(Route.Count - 1)) / 2;
        var landward = Greece && Land.HasSea ? Enumerable.Range(0, Route.Count).Aggregate(Vector2.Zero, (v, i) => v - new Vector2(Out(i, Land.SeaSign).X, Out(i, Land.SeaSign).Z)).Normalized() : Vector2.Zero;
        float Inland(Vector2 toward) => landward != Vector2.Zero ? Mathf.SmoothStep(-0.15f, 0.45f, toward.Normalized().Dot(landward)) : !Coast ? 1 : Mathf.SmoothStep(0.05f, 0.75f, toward.Normalized().Dot((ends - new Vector2(Route.Pos.Average(p => p.X), Route.Pos.Average(p => p.Z))).Normalized()));
        var centre = new Vector2(Route.Pos.Average(p => p.X), Route.Pos.Average(p => p.Z));
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/mountain.gdshader") };
        var m = new MeshBuffer(); const int Around = 110; float[] radius = [2300, 2700, 3150, 3700];
        Vector3 At(int ring, int k)
        {
            float a = Mathf.Tau * (k % Around) / Around, r = radius[ring] * (1 + 0.05f * Mathf.Sin(a * 7 + ring));
            float x = centre.X + Mathf.Cos(a) * r, z = centre.Y + Mathf.Sin(a) * r * 1.15f;
            float peak = 1 - Mathf.Abs(2 * StageLand.Noise(x / 420, z / 420) - 1), h = ring switch { 0 => -60, 1 => 190 + 330 * peak, 2 => 380 + 760 * peak * peak, _ => 420 + 900 * peak };
            if (Greece)
            {
                h = ring switch { 0 => -40, 1 => 150 + 260 * peak, 2 => 330 + 620 * peak * peak, _ => 420 + 700 * peak }; if (!Land.HasSea) return new(x, h, z);
                h *= 0.8f; return new(x, Mathf.Lerp(ring switch { 0 or 1 => Land.Sea - 90, 2 => Land.Sea - 30, _ => Land.Sea + 210 + 360 * peak }, h, Inland(new(x - centre.X, z - centre.Y))), z); // the mountains across the gulf
            }
            if (Liguria) h = ring == 0 ? -40 : h * 0.6f;
            if (Coast) h = Mathf.Lerp(Land.Sea - 90, ring == 0 ? -20 : h * 0.42f, Inland(new(x - centre.X, z - centre.Y)));
            return new(x, h, z);
        }
        _ridges = [.. Enumerable.Range(1, radius.Length - 1).Select(ring => Enumerable.Range(0, Around).Select(k => At(ring, k)).ToArray())];
        for (int ring = 0; ring + 1 < radius.Length; ring++)
            for (int k = 0; k < Around; k++)
            {
                Vector3 a = At(ring, k), b = At(ring, k + 1), c = At(ring + 1, k), d = At(ring + 1, k + 1);
                void T(Vector3 p, Vector3 q, Vector3 r)
                {
                    Vector3 n = (r - p).Cross(q - p).Normalized(); if (n.Y < 0) n = -n;
                    float light = Mathf.Clamp(0.62f + 0.5f * n.Dot(new Vector3(-0.38f, 0.74f, 0.55f).Normalized()), 0.4f, 1.15f), y = (p.Y + q.Y + r.Y) / 3;
                    Color col = Greece ? (y > 640 ? new Color("c4beb0") : y > 400 ? new Color("a09c88") : y > 170 ? Land.HasSea ? new Color("8c8b6c") : new Color("5f6f56") : Land.HasSea ? new Color("85845c") : new Color("435a45")) : Liguria ? (y > 430 ? new Color("8a8468") : y > 200 ? new Color("6f7346") : new Color("56663c")) : Coast ? (y > 210 ? new Color("8f8a72") : new Color("76804e")) : y > 760 ? new Color("eef3f8") : y > 420 ? new Color("8e8f98") : new Color("4e6b4a");
                    m.Tri(p, q, r, Vector2.Zero, Vector2.Zero, Vector2.Zero, new Color(col.R * light, col.G * light, col.B * light).SrgbToLinear(), Vector3.Up);
                }
                T(a, b, c); T(b, d, c);
            }
        AddChild(new MeshInstance3D { Mesh = m.Mesh(mat), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
