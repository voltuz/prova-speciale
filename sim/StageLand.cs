using System.Numerics;
using System.Runtime.InteropServices;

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
    // The same coarse samples laid out for eight at a time: every point of the land looks at all of them, which is most of the loading time.
    readonly float[] _px, _py, _pz, _dx, _dz, _riseAt, _wildAt, _shoreAt, _cliffAt, _number;
    // And sorted into squares, so that the nearest one is found without looking at the rest.
    const float Square = 48; readonly Dictionary<(int, int), int[]> _squares; readonly int _sx0, _sx1, _sz0, _sz1;
    readonly float[] _shore; readonly float _seaward;
    readonly float[,] _bank = new float[0, 0];   // height of the cut bank on each side, where the road was dug into the hill
    public readonly bool HasSea;
    readonly bool _tame;                         // valley sides stay as smooth far from the stream as near it
    readonly bool _folded;                       // a road so full of twists that cliffs must blend into each other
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
        _wild = Make(p => p.Look switch { "meadow" => 0.25f, "village" => 0.25f, "forest" or "chestnut" => 0.8f, "rock" => 1f, "coast" => 0.42f, "harbour" => 0.38f, "olive" => 0.5f, "inland" => 0.3f, "fir" => 0.85f, "bare" => 0.7f, "mine" => 0.65f, "pine" => 0.6f, _ => 0.55f }, 30);
        HasSea = route.File.SeaSide != "none"; _tame = route.File.Theme is "liguria" or "greece"; _folded = HasSea || _tame;
        if (route.Piece.Any(p => p.Left == "bank" || p.Right == "bank"))
        {
            _bank = new float[2, n];
            for (int s = 0; s < 2; s++)
            {
                var b = Make(p => (s == 0 ? p.Left : p.Right) == "bank" ? 1 : 0, 4);
                for (int i = 0; i < n; i++) _bank[s, i] = b[i] * (0.9f + 1.9f * Noise(i * 0.045f, 5.5f + 20 * s)); // never the same height for long
            }
        }
        _seaward = route.File.SeaSide == "L" ? -1 : 1; Sea = -route.File.SeaBelow;
        _shore = Make(p => p.Shore, 16);
        _coarse = Enumerable.Range(0, n).Where(i => i % 6 == 0).ToArray();
        int lanes = Vector<float>.Count, room = (_coarse.Length + lanes - 1) / lanes * lanes;
        float[] Pack(Func<int, float> f, float rest = 0) => [.. Enumerable.Range(0, room).Select(k => k < _coarse.Length ? f(_coarse[k]) : rest)];
        _px = Pack(j => route.Pos[j].X, 1e7f); _py = Pack(j => route.Pos[j].Y); _pz = Pack(j => route.Pos[j].Z, 1e7f); _dx = Pack(j => route.Dir[j].X); _dz = Pack(j => route.Dir[j].Y);
        _riseAt = Pack(j => _rise[j] * 0.42f); _wildAt = Pack(j => _wild[j]); _shoreAt = Pack(j => _shore[j]); _cliffAt = Pack(j => _cliff[j]); _number = Pack(j => j, -1e6f);
        _squares = _coarse.GroupBy(j => ((int)MathF.Floor(route.Pos[j].X / Square), (int)MathF.Floor(route.Pos[j].Z / Square))).ToDictionary(g => g.Key, g => g.ToArray());
        _sx0 = _squares.Keys.Min(k => k.Item1); _sx1 = _squares.Keys.Max(k => k.Item1); _sz0 = _squares.Keys.Min(k => k.Item2); _sz1 = _squares.Keys.Max(k => k.Item2);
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
        // Rings of squares around the point, until nothing further out can be nearer.
        int cx = (int)MathF.Floor(x / Square), cz = (int)MathF.Floor(z / Square), first = Math.Max(Math.Max(_sx0 - cx, cx - _sx1), Math.Max(Math.Max(_sz0 - cz, cz - _sz1), 0));
        for (int ring = first; ring == first || (ring - 1) * Square * ((ring - 1) * Square) <= d2; ring++)
        {
            void Look(int a, int b)
            {
                if (a < _sx0 || a > _sx1 || b < _sz0 || b > _sz1 || !_squares.TryGetValue((a, b), out var inside)) return;
                foreach (int i in inside) { float dx = pos[i].X - x, dz = pos[i].Z - z, d = dx * dx + dz * dz; if (d < d2 || d == d2 && i < best) { d2 = d; best = i; } }
            }
            if (ring == 0) { Look(cx, cz); continue; }
            for (int a = Math.Max(cx - ring, _sx0); a <= Math.Min(cx + ring, _sx1); a++) { Look(a, cz - ring); Look(a, cz + ring); }
            for (int b = Math.Max(cz - ring + 1, _sz0); b <= Math.Min(cz + ring - 1, _sz1); b++) { Look(cx - ring, b); Look(cx + ring, b); }
        }
        for (int i = Math.Max(0, best - 6), to = Math.Min(Route.Count - 1, best + 6); i <= to; i++) { float dx = pos[i].X - x, dz = pos[i].Z - z, d = dx * dx + dz * dz; if (d < d2) { d2 = d; best = i; } }
        return (best, MathF.Sqrt(d2));
    }

    public float RoadHeight(int i, float side) => Route.Pos[i].Y + Route.Shape(i * StageRoute.Step, side, Route.Width[i] / 2, Route.Bank[i], Route.Rough[i]) + Route.Worn(i, side);

    /// <summary>Height of the cut bank beside the road, 0 where there is none. side: -1 left, 1 right.</summary>
    public float BankAt(int i, int side) => _bank.Length == 0 ? 0 : _bank[side < 0 ? 0 : 1, i];
    /// <summary>Metres from the edge of the road to the foot of a bank and to its top.</summary>
    public const float BankFoot = 1.6f, BankTop = 3.3f;

    /// <summary>Ground height without ditches. Next to the road it meets the road's edge.</summary>
    public float Height(float x, float z)
    {
        var (i, d) = Nearest(x, z);
        return Height(x, z, i, d);
    }

    public float Height(float x, float z, int i, float d)
    {
        // Every bit of road tilts the land around it; together they give smooth hillsides, even between hairpins.
        Vector<float> sums = default, totals = default, wilds = default, shores = default, rocks = default, others = new(1e9f), X = new(x), Z = new(z), I = new(i), far = new(60), limit = new(110), soft = new(120);
        var px = MemoryMarshal.Cast<float, Vector<float>>(_px); var py = MemoryMarshal.Cast<float, Vector<float>>(_py); var pz = MemoryMarshal.Cast<float, Vector<float>>(_pz); var ex = MemoryMarshal.Cast<float, Vector<float>>(_dx); var ez = MemoryMarshal.Cast<float, Vector<float>>(_dz);
        var rise = MemoryMarshal.Cast<float, Vector<float>>(_riseAt); var wl = MemoryMarshal.Cast<float, Vector<float>>(_wildAt); var sh = MemoryMarshal.Cast<float, Vector<float>>(_shoreAt); var cl = MemoryMarshal.Cast<float, Vector<float>>(_cliffAt); var no = MemoryMarshal.Cast<float, Vector<float>>(_number);
        for (int q = 0; q < px.Length; q++)
        {
            var dx = X - px[q]; var dz = Z - pz[q]; var r2 = dx * dx + dz * dz + soft; var w = Vector<float>.One / (r2 * Vector.SquareRoot(r2));
            others = Vector.Min(others, Vector.ConditionalSelect(Vector.GreaterThan(Vector.Abs(no[q] - I), far), r2 - soft, others));
            var side = Vector.Max(-limit, Vector.Min(limit, dz * ex[q] - dx * ez[q]));
            sums += w * (py[q] - rise[q] * side); wilds += w * wl[q]; shores += w * sh[q]; rocks += w * cl[q]; totals += w;
        }
        float sum = Vector.Sum(sums), total = Vector.Sum(totals), wild = Vector.Sum(wilds), shore = Vector.Sum(shores), rocky = Vector.Sum(rocks), other = 1e9f;
        for (int q = 0; q < Vector<float>.Count; q++) other = MathF.Min(other, others[q]);
        float land = sum / total; wild /= total; shore /= total; rocky /= total;
        land += (Noise(x / 38, z / 38) - 0.45f) * 5 * Ease(14, 70, d) * (0.4f + wild);
        float ridge = 1 - MathF.Abs(2 * Noise(x / 260 + 7, z / 260) - 1); ridge = 0.65f * ridge * ridge + 0.35f * Noise(x / 90, z / 90);
        land += Ease(80, 430, d) * wild * (35 + 150 * ridge);

        float half = Route.Width[i] / 2, sideways = Route.Side(i, x, z), off = d - half;
        float edge = RoadHeight(i, MathF.CopySign(half, sideways)) - 0.05f - 0.03f * Math.Clamp(off, 0, 4);
        // Halfway between two stretches of road neither may own the ground, or it would jump where they meet.
        float alone = Ease(0, 18, MathF.Sqrt(other) - d);
        if (_bank.Length > 0 && off > BankFoot) edge += _bank[sideways < 0 ? 0 : 1, i] * alone * Ease(BankFoot, BankTop, off);
        // Right beside the road its own cliff counts; further out a blend of the whole neighbourhood, so bends full of twists don't tear.
        float cliff = (_folded ? _cliff[i] + (rocky - _cliff[i]) * Ease(half + 4, half + 20, d) : _cliff[i]) * Ease(0, 60, MathF.Sqrt(other) - d), start = DitchEnd + 0.4f;
        float t = 1 - alone * (1 - Ease(start, start + 34 - 20 * cliff, off));
        float y = edge + (land - edge) * t;
        if (cliff > 0.02f && off > start)
        {
            // Rock wall on the mountain side, sheer drop on the other.
            bool up = sideways * _rise[i] < 0; float rock = (Noise(x * 0.21f, z * 0.21f) - 0.5f) * 3.2f * Ease(start, start + 4, off);
            float wall = up ? MathF.Min((off - start) * 2.7f, 13 + 9 * Noise(x / 17, z / 17)) : -MathF.Min((off - start) * 2.1f, 24);
            if (_folded) wall *= MathF.Min(1, MathF.Abs(_rise[i])) * Ease(0, 0.7f, MathF.Abs(sideways) / MathF.Max(d, 1)); // fades out where the hillside does and beyond the road's ends, instead of flipping sides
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
            float bed = r.LevelAt(u) - 1.3f + 1.3f * Ease(r.HalfWidth * 0.55f, r.HalfWidth, dr) + r.BankSlope * Bank(MathF.Max(0, dr - r.HalfWidth));
            float Bank(float beyond) { float bumpy = _tame ? MathF.Min(beyond, 25) : beyond; return beyond * (_tame ? 1 : 0.85f) + (_tame ? 0.3f * (Noise(x / 9, z / 9) - 0.5f) : 0.3f * Noise(x / 9, z / 9)) * bumpy; } // valley sides, uneven but not more and more so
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
