using System.Numerics;

namespace RallySim;

/// <summary>A stream that the road crosses on a bridge.</summary>
public sealed record River(int Index, Vector2 Centre, Vector2 Along, float Level, float HalfWidth, float BankSlope, float Fall, bool Gorge)
{
    public Vector2 Point(float u) { var n = new Vector2(-Along.Y, Along.X); return Centre + Along * u + n * Meander(u); }
    public float Meander(float u) => Gorge ? 0 : 14 * MathF.Sin(u / 75) * MathF.Min(1, MathF.Abs(u) / 60);
    public float LevelAt(float u) => Level - u * Fall;
    /// <summary>Distance to the middle of the stream, and how far along it.</summary>
    public (float distance, float u) To(float x, float z)
    {
        var p = new Vector2(x, z) - Centre; float u = Vector2.Dot(p, Along), v = Vector2.Dot(p, new(-Along.Y, Along.X));
        return (MathF.Abs(v - Meander(u)), u);
    }
}

/// <summary>The ground around a stage: hillsides that follow the road, cuttings, cliffs, river valleys and mountains.</summary>
public sealed class StageLand
{
    public readonly StageRoute Route;
    public readonly List<River> Rivers = [];
    readonly float[] _rise, _cliff, _wild;       // hillside direction (+ = mountain on the left), cliff strength, how mountainous
    readonly int[] _coarse;
    readonly float[] _shore; readonly float _seaward;
    public readonly bool HasSea;
    /// <summary>Height of the water.</summary>
    public readonly float Sea;

    /// <summary>Sideways distances from the road edge: verge, ditch bottom, ditch far side, and where the road strip ends.</summary>
    public const float Verge = 0.9f, DitchLow = 2.1f, DitchEnd = 3.1f, Strip = 9f;

    public StageLand(StageRoute route)
    {
        Route = route; int n = route.Count;
        float[] Make(Func<StagePiece, float> f, int r)
        {
            var v = route.Piece.Select(f).ToArray(); var o = new float[n];
            for (int i = 0; i < n; i++) { float s = 0; for (int k = -r; k <= r; k++) s += v[Math.Clamp(i + k, 0, n - 1)]; o[i] = s / (2 * r + 1); }
            return o;
        }
        _rise = Make(p => p.Rise == "L" ? 1 : p.Rise == "R" ? -1 : 0, 14);
        _cliff = Make(p => p.Cliff ? 1 : 0, 8);
        _wild = Make(p => p.Look switch { "meadow" => 0.25f, "village" => 0.25f, "forest" => 0.8f, "rock" => 1f, "coast" => 0.42f, "harbour" => 0.38f, "olive" => 0.5f, "inland" => 0.3f, _ => 0.55f }, 30);
        HasSea = route.File.SeaSide != "none"; _seaward = route.File.SeaSide == "L" ? -1 : 1; Sea = -route.File.SeaBelow;
        _shore = Make(p => p.Shore, 16);
        _coarse = Enumerable.Range(0, n).Where(i => i % 6 == 0).ToArray();
        for (int i = 1; i < n; i++)
        {
            if (route.Bridge[i] == 0 || route.Bridge[i - 1] > 0) continue;
            int end = i; while (route.Bridge[end] > 0) end++;
            int mid = (i + end) / 2; bool gorge = route.Piece[mid].River == "gorge";
            var d = route.Dir[mid]; var p = route.Pos[mid];
            // The stream runs across the road, falling toward the right.
            Rivers.Add(new(mid, new(p.X, p.Z), new(-d.Y, d.X), p.Y - (gorge ? 21 : 4.4f), gorge ? 3 : 6.5f, gorge ? 1.25f : 0.48f, gorge ? 0.10f : 0.004f, gorge));
        }
    }

    public static float Noise(float x, float z)
    {
        static float H(int x, int z) { uint h = (uint)(x * 374761393 + z * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
        int ix = (int)MathF.Floor(x), iz = (int)MathF.Floor(z); float fx = x - ix, fz = z - iz; fx *= fx * (3 - 2 * fx); fz *= fz * (3 - 2 * fz);
        float a = H(ix, iz) + (H(ix + 1, iz) - H(ix, iz)) * fx, b = H(ix, iz + 1) + (H(ix + 1, iz + 1) - H(ix, iz + 1)) * fx;
        return a + (b - a) * fz;
    }
    public static float Ease(float a, float b, float t) { t = Math.Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>Nearest road sample and distance to it, for any point on the map.</summary>
    public (int index, float distance) Nearest(float x, float z)
    {
        int best = 0; float d2 = float.MaxValue; var pos = Route.Pos;
        foreach (int i in _coarse) { float dx = pos[i].X - x, dz = pos[i].Z - z, d = dx * dx + dz * dz; if (d < d2) { d2 = d; best = i; } }
        for (int i = Math.Max(0, best - 6), to = Math.Min(Route.Count - 1, best + 6); i <= to; i++) { float dx = pos[i].X - x, dz = pos[i].Z - z, d = dx * dx + dz * dz; if (d < d2) { d2 = d; best = i; } }
        return (best, MathF.Sqrt(d2));
    }

    public float RoadHeight(int i, float side) => Route.Pos[i].Y + Route.Shape(i * StageRoute.Step, side, Route.Width[i] / 2, Route.Bank[i], Route.Rough[i]);

    /// <summary>Ground height without ditches. Next to the road it meets the road's edge.</summary>
    public float Height(float x, float z)
    {
        var (i, d) = Nearest(x, z);
        return Height(x, z, i, d);
    }

    public float Height(float x, float z, int i, float d)
    {
        // Every bit of road tilts the land around it; together they give smooth hillsides, even between hairpins.
        float sum = 0, total = 0, wild = 0, shore = 0, rocky = 0, other = 1e9f;
        foreach (int j in _coarse)
        {
            var p = Route.Pos[j]; float dx = x - p.X, dz = z - p.Z, r2 = dx * dx + dz * dz + 120, w = 1 / (r2 * MathF.Sqrt(r2));
            if (Math.Abs(j - i) > 60) other = MathF.Min(other, r2 - 120);
            float side = Math.Clamp(-dx * Route.Dir[j].Y + dz * Route.Dir[j].X, -110, 110);
            sum += w * (p.Y - _rise[j] * 0.42f * side); wild += w * _wild[j]; shore += w * _shore[j]; rocky += w * _cliff[j]; total += w;
        }
        float land = sum / total; wild /= total; shore /= total; rocky /= total;
        land += (Noise(x / 38, z / 38) - 0.45f) * 5 * Ease(14, 70, d) * (0.4f + wild);
        float ridge = 1 - MathF.Abs(2 * Noise(x / 260 + 7, z / 260) - 1); ridge = 0.65f * ridge * ridge + 0.35f * Noise(x / 90, z / 90);
        land += Ease(80, 430, d) * wild * (35 + 150 * ridge);

        float half = Route.Width[i] / 2, sideways = Route.Side(i, x, z), off = d - half;
        float edge = RoadHeight(i, MathF.CopySign(half, sideways)) - 0.05f - 0.03f * Math.Clamp(off, 0, 4);
        // Halfway between two stretches of road neither may own the ground, or it would jump where they meet.
        float alone = Ease(0, 18, MathF.Sqrt(other) - d);
        // Right beside the road its own cliff counts; further out a blend of the whole neighbourhood, so bends full of twists don't tear.
        float cliff = (HasSea ? _cliff[i] + (rocky - _cliff[i]) * Ease(half + 4, half + 20, d) : _cliff[i]) * Ease(0, 60, MathF.Sqrt(other) - d), start = DitchEnd + 0.4f;
        float t = 1 - alone * (1 - Ease(start, start + 34 - 20 * cliff, off));
        float y = edge + (land - edge) * t;
        if (cliff > 0.02f && off > start)
        {
            // Rock wall on the mountain side, sheer drop on the other.
            bool up = sideways * _rise[i] < 0; float rock = (Noise(x * 0.21f, z * 0.21f) - 0.5f) * 3.2f * Ease(start, start + 4, off);
            float wall = up ? MathF.Min((off - start) * 2.7f, 13 + 9 * Noise(x / 17, z / 17)) : -MathF.Min((off - start) * 2.1f, 24);
            if (HasSea) wall *= MathF.Min(1, MathF.Abs(_rise[i])) * Ease(0, 0.7f, MathF.Abs(sideways) / MathF.Max(d, 1)); // fades out where the hillside does and beyond the road's ends, instead of flipping sides
            y += cliff * (wall + rock) * (1 - Ease(45, 130, off));
        }
        if (HasSea && sideways * _seaward > 0)
        {
            // From the shore outward the land drops to the sea bed: steeply where the road runs high, gently where it is low.
            float e = sideways * _seaward; e += (Noise(x / 48, z / 48) - 0.5f) * 26 * Ease(18, 60, e); float fall = MathF.Max(9, (y - Sea) * 0.75f);
            y += (Sea - 9 - y) * Ease(shore, shore + fall, e); // shore from all of the road, so it never jumps
        }
        foreach (var r in Rivers)
        {
            var (dr, u) = r.To(x, z);
            if (r.Gorge && MathF.Abs(u) > 230) continue;
            float bed = r.LevelAt(u) - 1.3f + 1.3f * Ease(r.HalfWidth * 0.55f, r.HalfWidth, dr) + MathF.Max(0, dr - r.HalfWidth) * r.BankSlope * (0.85f + 0.3f * Noise(x / 9, z / 9));
            if (r.Gorge) bed += MathF.Max(0, MathF.Abs(u) - 110) * 0.35f;
            // The road stays whole except where its bridge carries it over.
            float keep = Route.Bridge[i] > 0 ? 0 : 1 - Ease(half + 3, half + 11, d);
            if (bed < y) y = bed + (y - bed) * keep;
        }
        return y;
    }

    /// <summary>Distance from the road at which the water starts, roughly.</summary>
    public float Shore(int i) => _shore[i];
    public int SeaSign => (int)_seaward;

    /// <summary>What kind of edge a side of the road has at a sample. side: -1 left, 1 right.</summary>
    public string Edge(int i, int side) => Route.Bridge[i] > 0 ? "bridge" : side < 0 ? Route.Piece[i].Left : Route.Piece[i].Right;
}
