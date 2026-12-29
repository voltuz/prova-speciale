using System.Numerics;
using System.Text.Json;

namespace RallySim;

public sealed class StagePiece
{
    public float Len { get; set; }
    public float Turn { get; set; }
    /// <summary>How the bend changes: 0.5 starts wide and ends tight, -0.5 the other way round, 0 is one even arc.</summary>
    public float Tighten { get; set; }
    /// <summary>Distance from the road to the shore on the sea side, metres. Only used on coastal stages.</summary>
    public float Shore { get; set; } = 60;
    public float Grade { get; set; }
    public float Width { get; set; } = 6;
    public float Rough { get; set; } = 0.3f;
    public string Look { get; set; } = "meadow";
    public string Paint { get; set; } = "lines";
    public string Left { get; set; } = "none";
    public string Right { get; set; } = "none";
    public string Rise { get; set; } = "none";
    public bool Cliff { get; set; }
    public string Poles { get; set; } = "none";
    public float Bridge { get; set; }
    public string River { get; set; } = "none";
    /// <summary>"lighthouse" puts one between the road and the sea here, "arch" a stone arch over the road between two houses.</summary>
    public string Landmark { get; set; } = "none";
}

public sealed class StageFile
{
    public string Name { get; set; } = "";
    public string Surface { get; set; } = "tarmac";
    public float StartAltitude { get; set; }
    /// <summary>"alps", "coast" or "liguria": decides ground, plants, houses and what is on the horizon.</summary>
    public string Theme { get; set; } = "alps";
    /// <summary>Which side the sea is on, R or L, and its height below the start line in metres.</summary>
    public string SeaSide { get; set; } = "none";
    public float SeaBelow { get; set; }
    /// <summary>Irregularity of old roads: 0 is drawn with a ruler, 1 never holds a line. Rolling adds dips and crests.</summary>
    public float Wander { get; set; }
    public float Rolling { get; set; }
    /// <summary>Metres a road takes to ease into a bend. Small values allow small, quick bends.</summary>
    public float Ease { get; set; } = 8;
    public string TownSign { get; set; } = "sign_town";
    public string TopSign { get; set; } = "";
    /// <summary>Where and when the stage lies, for sun, moon and stars. The date fits the plants. North is where it lies in the game, degrees clockwise from -Z.</summary>
    public string Date { get; set; } = "2027-07-10";
    public float Latitude { get; set; } = 45.9f;
    public float Longitude { get; set; } = 7.4f;
    public float North { get; set; }
    public float[] Splits { get; set; } = [];
    public StagePiece[] Pieces { get; set; } = [];
}

public readonly record struct PaceNote(float At, float Length, int Severity, bool Right, string Extra)
{
    /// <summary>The next bend follows without a real straight: the co-driver says "into".</summary>
    public bool Into { get; init; }
    /// <summary>0 is a hairpin, 1 the tightest bend, 6 nearly flat out.</summary>
    public string Text => Severity == 0 ? "HAIRPIN" : Severity.ToString();
}

/// <summary>
/// The road of a stage as evenly spaced samples: position, direction, width, banking and roughness. No engine code, so the
/// layout can be tested on its own.
/// </summary>
public sealed class StageRoute
{
    public const float Step = 2;
    /// <summary>Road before the start line and after the finish, so there is somewhere to stand and stop.</summary>
    public const float RunIn = 40, RunOut = 130;

    public readonly StageFile File;
    public readonly int Count;
    public readonly Vector3[] Pos;       // centre line, y = altitude above the start
    public readonly Vector2[] Dir;       // heading in x, z
    public readonly float[] Curve;       // 1/m, + = right
    public readonly float[] Width, Bank, Rough, Bridge; // Bridge: 0 none, 1 fully on a bridge
    public readonly StagePiece[] Piece;
    /// <summary>Every bend of the road by its shape. Scenery and spectators go by these; what the driver is told is in Calls.</summary>
    public readonly List<PaceNote> Notes = [];
    List<PaceCall>? _calls;
    /// <summary>The pace notes as the co-driver reads them.</summary>
    public List<PaceCall> Calls => _calls ??= PaceNotes.Write(this);
    public float Length => (Count - 1) * Step - RunIn - RunOut;
    public int StartIndex => (int)(RunIn / Step);
    public int FinishIndex => Count - 1 - (int)(RunOut / Step);
    /// <summary>Distance driven since the start line at a sample.</summary>
    public float At(int i) => (i - StartIndex) * Step;
    public int IndexAt(float distance) => Math.Clamp(StartIndex + (int)(distance / Step), 0, Count - 1);

    public static StageRoute Parse(string json) => new(JsonSerializer.Deserialize<StageFile>(json, new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    }) ?? throw new InvalidDataException("Empty stage file"));

    StageRoute(StageFile file)
    {
        File = file;
        var pieces = new List<StagePiece>(); var curve = new List<float>(); var grade = new List<float>(); var width = new List<float>(); var rough = new List<float>(); var bridge = new List<float>();
        void Lay(StagePiece p, float len)
        {
            int n = Math.Max(1, (int)MathF.Round(len / Step));
            for (int i = 0; i < n; i++)
            {
                pieces.Add(p); curve.Add(p.Turn * MathF.PI / 180 / (n * Step) * (1 + p.Tighten * (n > 1 ? 2f * i / (n - 1) - 1 : 0))); grade.Add(p.Grade / 100); width.Add(p.Width); rough.Add(p.Rough);
                float fromMiddle = MathF.Abs((i + 0.5f) * Step - n * Step / 2);
                bridge.Add(p.Bridge > 0 && fromMiddle < p.Bridge / 2 ? 1 : 0);
            }
        }
        StagePiece Straight(StagePiece like) => new() { Grade = 0, Width = like.Width, Rough = 0.2f, Look = like.Look, Paint = like.Paint, Rise = like.Rise, Shore = like.Shore };
        Lay(Straight(file.Pieces[0]), RunIn);
        foreach (var p in file.Pieces) Lay(p, p.Len);
        Lay(Straight(file.Pieces[^1]), RunOut);
        pieces.Add(pieces[^1]); curve.Add(0); grade.Add(0); width.Add(width[^1]); rough.Add(0.2f); bridge.Add(0);

        Count = pieces.Count;
        Piece = [.. pieces];
        // Real roads ease into bends, gradients and width changes.
        Curve = Smooth([.. curve], file.Ease);
        var g = Smooth([.. grade], 22);
        if (file.Wander > 0 || file.Rolling > 0)
        {
            // Nothing on an old road is quite straight or level. Slow waves of different length, calm near start, finish and bridges.
            var calm = new float[Count];
            for (int i = 0; i < Count; i++) calm[i] = bridge[i] > 0 ? 0 : Math.Clamp(MathF.Min(i * Step - RunIn, (Count - 1 - i) * Step - RunOut) / 60, 0, 1);
            calm = Smooth(calm, 12);
            for (int i = 0; i < Count; i++)
            {
                float s = i * Step;
                float bend = (Noise(s / 31, 1.5f) - 0.5f) / 75 + (Noise(s / 74, 7.5f) - 0.5f) / 110;
                Curve[i] += file.Wander * calm[i] * bend / (1 + 40 * MathF.Abs(Curve[i]));     // hardly any inside real bends
                g[i] += file.Rolling * calm[i] * ((Noise(s / 44, 13.5f) - 0.5f) * 0.075f + (Noise(s / 17, 21.5f) - 0.5f) * 0.022f);
            }
        }
        Width = Smooth([.. width], 9);
        Rough = Smooth([.. rough], 8);
        Bridge = [.. bridge];
        Bank = Smooth([.. Curve.Select(c => Math.Clamp(c * 1.5f, -0.065f, 0.065f))], 8);
        for (int i = 0; i < Count; i++) if (Bridge[i] > 0) Bank[i] *= 0.3f;

        Pos = new Vector3[Count];
        Dir = new Vector2[Count];
        float heading = 0; var at = Vector3.Zero;
        for (int i = 0; i < Count; i++)
        {
            Dir[i] = new(MathF.Sin(heading), -MathF.Cos(heading));
            Pos[i] = at;
            heading += Curve[i] * Step;
            var mid = new Vector2(MathF.Sin(heading - Curve[i] * Step / 2), -MathF.Cos(heading - Curve[i] * Step / 2));
            at += new Vector3(mid.X, g[i], mid.Y) * Step;
        }
        WriteNotes();
    }

    /// <summary>Gaussian smoothing, sigma in metres.</summary>
    static float[] Smooth(float[] v, float sigma)
    {
        int r = (int)(sigma * 3 / Step); var w = new float[r + 1]; float total = 0;
        for (int k = 0; k <= r; k++) { w[k] = MathF.Exp(-0.5f * k * Step * k * Step / (sigma * sigma)); total += k == 0 ? w[k] : 2 * w[k]; }
        var o = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            float sum = 0;
            for (int k = -r; k <= r; k++) sum += v[Math.Clamp(i + k, 0, v.Length - 1)] * w[Math.Abs(k)];
            o[i] = sum / total;
        }
        return o;
    }

    void WriteNotes()
    {
        var file = File;
        for (int i = StartIndex; i < FinishIndex;)
        {
            if (MathF.Abs(Curve[i]) < 1 / 330f) { i++; continue; }
            int from = i; float sign = MathF.Sign(Curve[i]), sharpest = 0, angle = 0;
            while (i < FinishIndex && Curve[i] * sign > 1 / 330f) { sharpest = MathF.Max(sharpest, MathF.Abs(Curve[i])); angle += MathF.Abs(Curve[i]) * Step; i++; }
            if (angle < (file.Wander > 0 ? 0.20f : 0.14f)) continue; // too slight to call
            float radius = 1 / sharpest;
            int severity = angle > 2.3f && radius < 24 ? 0 : radius < 26 ? 1 : radius < 42 ? 2 : radius < 65 ? 3 : radius < 100 ? 4 : radius < 160 ? 5 : 6;
            int mid = (from + i) / 2; string extra = "";
            float w0 = Width[from], w1 = Width[Math.Min(i, Count - 1)];
            if (Enumerable.Range(from, i - from).Any(k => Bridge[k] > 0)) extra = "bridge";
            else if (w1 < w0 - 0.5f) extra = "narrows";
            else if (severity > 0 && MathF.Abs(Curve[from + (i - from) * 3 / 4]) > 1.3f * MathF.Abs(Curve[from + (i - from) / 4])) extra = "tightens";
            else if (file.Wander > 0 && severity > 0 && MathF.Abs(Curve[from + (i - from) / 4]) > 1.4f * MathF.Abs(Curve[from + (i - from) * 3 / 4])) extra = "opens";
            else if ((i - from) * Step > 110) extra = "long";
            Notes.Add(new(At(from), (i - from) * Step, severity, sign > 0, extra));
        }
        for (int k = 0; k + 1 < Notes.Count; k++)
            if (Notes[k + 1].At - Notes[k].At - Notes[k].Length < 22) Notes[k] = Notes[k] with { Into = true };
    }

    // --- Shape of the surface ---

    /// <summary>Height of the finished road above the centre line sample, at a sideways offset (+ right).</summary>
    public float Shape(float s, float side, float half, float bank, float rough)
    {
        float a = MathF.Abs(side);
        float y = -bank * side - 0.018f * a;                                                // banking and crown
        // Long waves from settling, stronger on old roads and different on each side of the car.
        y += rough * (0.030f * MathF.Sin(s * 0.41f + 1.3f * MathF.Sin(s * 0.037f)) + 0.022f * MathF.Sin(s * 0.67f + side * 0.9f) + 0.018f * MathF.Sin(s * 0.23f - side * 0.6f));
        y -= rough * 0.07f * MathF.Max(0, a - half * 0.72f) / (half * 0.28f);               // edges sink
        return y;
    }

    static float Hash(int x, int z) { uint h = (uint)(x * 374761393 + z * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
    static float Noise(float x, float z)
    {
        int ix = (int)MathF.Floor(x), iz = (int)MathF.Floor(z); float fx = x - ix, fz = z - iz; fx *= fx * (3 - 2 * fx); fz *= fz * (3 - 2 * fz);
        float a = Hash(ix, iz) + (Hash(ix + 1, iz) - Hash(ix, iz)) * fx, b = Hash(ix, iz + 1) + (Hash(ix + 1, iz + 1) - Hash(ix, iz + 1)) * fx;
        return a + (b - a) * fz;
    }

    /// <summary>
    /// The small stuff a mesh is too coarse for: patches, cracks and potholes, in metres of height, felt by each wheel.
    /// </summary>
    public static float Texture(float x, float z, float rough)
    {
        float y = (Noise(x * 1.7f, z * 1.7f) - 0.5f) * 0.012f * rough + (Noise(x * 5, z * 5) - 0.5f) * 0.004f * (0.3f + rough);
        float patch = Noise(x * 0.35f + 40, z * 0.35f);                                      // raised repairs with a hard edge
        if (patch > 0.68f) y += 0.009f * rough;
        float hole = Noise(x * 0.8f + 91, z * 0.8f + 17);                                    // potholes on bad roads
        if (rough > 0.4f && hole > 0.86f) y -= (hole - 0.86f) * 0.30f * (rough - 0.4f);
        return y;
    }

    /// <summary>Grip relative to clean, dry road: dirt dragged out on the inside of bends, dust near the edges, damp in the woods.</summary>
    public float Grip(int i, float side)
    {
        float half = Width[i] / 2, edge = Math.Clamp((MathF.Abs(side) - half * 0.62f) / (half * 0.38f), 0, 1);
        float grip = 1 - 0.07f * edge;
        bool inside = side * Curve[i] > 0;
        if (inside && MathF.Abs(Curve[i]) > 1 / 70f) grip -= 0.20f * edge;
        if (Piece[i].Look is "forest" or "chestnut") grip -= 0.07f * Noise(i * 0.09f, 3.3f);
        return grip;
    }

    /// <summary>Nearest sample to a point. With a hint it only looks nearby, which is cheap enough for every wheel, every tick.</summary>
    public int Nearest(float x, float z, int hint = -1)
    {
        int from = hint < 0 ? 0 : Math.Max(0, hint - 25), to = hint < 0 ? Count - 1 : Math.Min(Count - 1, hint + 25), best = from; float d2 = float.MaxValue;
        for (int i = from; i <= to; i++)
        {
            float dx = Pos[i].X - x, dz = Pos[i].Z - z, d = dx * dx + dz * dz;
            if (d < d2) { d2 = d; best = i; }
        }
        return hint >= 0 && d2 > 900 ? Nearest(x, z) : best;
    }

    /// <summary>Sideways offset of a point from the centre line at a sample, + = right.</summary>
    public float Side(int i, float x, float z) => (x - Pos[i].X) * -Dir[i].Y + (z - Pos[i].Z) * Dir[i].X;
}
