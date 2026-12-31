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
    /// <summary>What the road is made of. Asphalt: "lines", "edge" or "none". Gravel: "pale" limestone, "red" bauxite earth, "earth" in the woods, "stony" where the bedrock comes through.</summary>
    public string Paint { get; set; } = "lines";
    public string Left { get; set; } = "none";
    public string Right { get; set; } = "none";
    public string Rise { get; set; } = "none";
    public bool Cliff { get; set; }
    public string Poles { get; set; } = "none";
    /// <summary>A gutter across the road that lets the rain run off, in the middle of the piece: its depth in metres. Gravel only.</summary>
    public float Dip { get; set; }
    /// <summary>A stream across the road in a hollow, in the middle of the piece: "water", or "dry" with only its round stones. Gravel only.</summary>
    public string Ford { get; set; } = "none";
    public float Bridge { get; set; }
    public string River { get; set; } = "none";
    /// <summary>"lighthouse" puts one between the road and the sea here, "arch" a stone arch over the road between two houses. In Greece: "chapel", "shrine", "hives", "flock", "fold", "mine", "ruin", "trough", "church", "camp".</summary>
    public string Landmark { get; set; } = "none";
}

public sealed class StageFile
{
    public string Name { get; set; } = "";
    public string Surface { get; set; } = "tarmac";
    public float StartAltitude { get; set; }
    /// <summary>"alps", "coast", "liguria" or "greece": decides ground, plants, houses and what is on the horizon.</summary>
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
    /// <summary>Hours the local clock is ahead of UTC: 2 is Italian summer time, 3 Greek.</summary>
    public float Zone { get; set; } = 2;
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
    /// <summary>Whether the road is gravel at a sample. A gravel stage may have asphalt in its villages.</summary>
    public readonly bool[] Loose;
    /// <summary>How far the swept wheel tracks lie to the right of the middle: everybody cuts to the inside of a bend. And how deep they are worn, metres.</summary>
    public readonly float[] Swept, Rut;
    /// <summary>Where streams cross the road, and whether they carry water. How deep the hollow is and how deep the water in it, metres.</summary>
    public readonly List<(int Index, bool Water)> Fords = [];
    /// <summary>Gutters that somebody dug across the road.</summary>
    public readonly List<int> Gutters = [];
    public const float FordDeep = 0.32f, FordWater = 0.10f;
    readonly float[] _dip, _ripple;      // gutters, and how much of a washboard braking and accelerating has made of the road
    public readonly bool AnyLoose;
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
        Loose = [.. Piece.Select(p => IsLoose(p.Paint))]; AnyLoose = Loose.Any(l => l);
        Swept = new float[Count]; Rut = new float[Count]; _dip = new float[Count]; _ripple = new float[Count];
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
        if (AnyLoose) { WearDown(); LayBoulders(); }
        WriteNotes();
    }

    public static bool IsLoose(string paint) => paint is "pale" or "red" or "earth" or "stony";
    /// <summary>Half the distance between the wheel tracks, and half the width of one.</summary>
    public const float Track = 0.76f, TrackWide = 0.27f;

    /// <summary>What hundreds of cars have done to the gravel: swept tracks, ruts, washboard before and after bends, and the gutters somebody dug.</summary>
    void WearDown()
    {
        for (int i = 0; i < Count; i++)
        {
            if (!Loose[i] || Bridge[i] > 0) continue;
            float s = i * Step, room = MathF.Max(0, Width[i] / 2 - 1.45f), soft = Piece[i].Paint switch { "red" => 1f, "earth" => 0.85f, "stony" => 0.35f, _ => 0.55f };
            Swept[i] = Math.Clamp(Curve[i] * 34, -1, 1) * room + (Noise(s / 60, 33.5f) - 0.5f) * 0.5f * MathF.Min(1, room);
            Rut[i] = 0.055f * soft * (0.25f + 0.75f * Rough[i]) * (0.3f + 1.4f * Noise(s / 48, 41.5f));
            // Cars brake before a bend and spin their wheels after it.
            float ahead = 0, behind = 0; for (int k = 3; k < 20; k++) { ahead = MathF.Max(ahead, MathF.Abs(Curve[Math.Min(i + k, Count - 1)])); behind = MathF.Max(behind, MathF.Abs(Curve[Math.Max(i - k, 0)])); }
            _ripple[i] = Math.Clamp((MathF.Max(ahead, behind) - MathF.Abs(Curve[i])) * 32 - 0.25f, 0, 1) * (0.4f + 0.8f * Rough[i]) * (Noise(s / 37, 52.5f) > 0.38f ? 1 : 0);
        }
        for (int i = 1; i < Count; i++)
            if (Piece[i] != Piece[i - 1] && (Piece[i].Dip > 0 || Piece[i].Ford != "none") && Loose[i])
            {
                int n = 0; while (i + n < Count && Piece[i + n] == Piece[i]) n++;
                int mid = i + n / 2; if (Piece[i].Dip <= 0) { Fords.Add((mid, Piece[i].Ford == "water")); for (int k = -5; k <= 5; k++) if (mid + k > 0 && mid + k < Count) _dip[mid + k] = FordDeep * 0.5f * (1 + MathF.Cos(MathF.PI * k / 5.5f)); continue; }
                Gutters.Add(mid); _dip[mid] = Piece[i].Dip; if (mid + 1 < Count) _dip[mid + 1] = Piece[i].Dip * 0.8f;
            }
        float[] a = Smooth(Swept, 9), b = Smooth(Rut, 5), c = Smooth(_ripple, 5);
        var firm = Smooth([.. Enumerable.Range(0, Count).Select(i => Loose[i] && Bridge[i] == 0 ? 1f : 0)], 4); // ruts run out before asphalt and bridges begin
        for (int i = 0; i < Count; i++)
        {
            float on = Loose[i] ? Math.Clamp(2.4f * firm[i] - 1.4f, 0, 1) : 0, room = MathF.Max(0, Width[i] / 2 - 1.4f);
            Swept[i] = Math.Clamp(a[i], -room, room) * on; Rut[i] = b[i] * on; _ripple[i] = c[i] * on;
        }
    }

    /// <summary>A rock beside the road that stops a car. Side is 1 on the right; Out is metres from the middle of the road; Lined: one of a row.</summary>
    public readonly record struct Boulder(int Index, int Side, float Out, float Size, bool Lined)
    {
        /// <summary>What a car runs into is a ball of this radius.</summary>
        public float Radius => Size * 0.62f;
    }
    /// <summary>All of them. The scenery builds them from this list and the pace notes warn of them, so nobody hits one that the co-driver didn't know.</summary>
    public readonly List<Boulder> Boulders = [];
    void LayBoulders()
    {
        for (int i = 2; i < Count - 2; i++)
        {
            if (!Loose[i] || Bridge[i] > 0 || Bridge[i + 1] > 0) continue;
            foreach (int s in new[] { -1, 1 })
            {
                string edge = s < 0 ? Piece[i].Left : Piece[i].Right; bool lined = edge == "rocks"; float R(int k) => Hash(i * 7 + k, s * 31 + 5003);
                if (lined ? R(0) < 0.22f : edge is not ("bank" or "none")) continue; // here and there one has rolled away
                if (!lined)
                {
                    // Single ones. Where cars run wide out of a bend only a few are left, and none where they cut in.
                    bool wide = false; for (int j = Math.Max(0, i - 12); j <= i; j++) wide |= Curve[j] * s < -1 / 90f;
                    if (Curve[i] * s > 1 / 90f || R(0) > (wide ? 0.007f : 0.028f)) continue;
                }
                float size = lined ? 0.45f + 0.55f * R(1) * R(2) : 0.3f + 0.35f * R(1);
                Boulders.Add(new(i, s, Width[i] / 2 + 0.75f + size * 0.5f + (lined ? 0.25f : 0.5f) * R(3), size, lined));
            }
        }
    }

    /// <summary>How far gravel lies above or below the plain shape of the road, metres: two tracks, the loose ridge between them, gutters.</summary>
    public float Worn(int i, float side)
    {
        if (!AnyLoose || !Loose[i]) return 0;
        float a = MathF.Abs(MathF.Abs(side - Swept[i]) - Track) / 0.34f, half = Width[i] / 2, rim = Math.Clamp((MathF.Abs(side) - half + 0.7f) / 0.7f, 0, 1);
        return (a < 1 ? -Rut[i] * (1 - a * a) * (1 - a * a) : 0) - _dip[i] + 0.35f * Rut[i] * rim * (1 - rim) * 4;
    }

    /// <summary>A stone the grader left in the road, or the tip of a rock: at most one in every square of this size. False if there is none.</summary>
    public const float StoneCell = 1.15f;
    public bool Stone(int cx, int cz, int i, out Vector2 at, out float radius, out float height)
    {
        at = new((cx + 0.2f + 0.6f * Hash(cx, cz + 7001)) * StoneCell, (cz + 0.2f + 0.6f * Hash(cx + 9001, cz)) * StoneCell); radius = height = 0;
        if (!Loose[i] || Bridge[i] > 0) return false;
        float off = MathF.Abs(MathF.Abs(Side(i, at.X, at.Y) - Swept[i]) - Track), often = (Piece[i].Paint == "stony" ? 0.17f : 0.055f) * (0.35f + Rough[i]) * (off < TrackWide + 0.1f ? 0.45f : 1); // most have been kicked out of the tracks
        if (Hash(cx + 311, cz + 977) > often) return false;
        float big = Hash(cx + 57, cz + 113); radius = 0.11f + 0.15f * big; height = 0.026f + 0.042f * big * (Piece[i].Paint == "stony" ? 1.25f : 1);
        return true;
    }

    /// <summary>Everything on gravel that the road mesh is too coarse for, in metres of height, felt by each wheel.</summary>
    public float LooseTexture(int i, float x, float z)
    {
        float rough = Rough[i], side = Side(i, x, z), along = (x - Pos[i].X) * Dir[i].X + (z - Pos[i].Z) * Dir[i].Y, s = i * Step + along;
        float y = (Piece[i].Paint == "stony" ? 3.2f : 2.5f) * Texture(x, z, 0.35f + 0.65f * rough);
        if (_ripple[i] > 0.02f) y += _ripple[i] * 0.016f * MathF.Sin(s * MathF.Tau / 0.82f + 0.8f * MathF.Sin(side * 1.3f)) * (0.5f + Noise(s / 6, side));
        if (Piece[i].Paint == "stony") { float n = Noise(x * 0.9f + 13, z * 0.9f + 71) * 4; y += 0.030f * (MathF.Floor(n) + Math.Clamp((n % 1) * 5, 0, 1)) * rough; } // beds of limestone, one above the other
        int cx = (int)MathF.Floor(x / StoneCell), cz = (int)MathF.Floor(z / StoneCell);
        if (Stone(cx, cz, i, out var at, out float radius, out float height)) { float d = Vector2.DistanceSquared(at, new(x, z)) / (radius * radius); if (d < 1) y += height * (1 - d); }
        return y;
    }

    /// <summary>
    /// Grip of gravel against the figure in the car file. The tracks are swept down to the hard base; beside them the stones roll under
    /// the tyres like marbles, and toward the edge they lie deep. Bare rock with dust on it holds less than it looks.
    /// </summary>
    public float LooseGrip(int i, float side)
    {
        float off = MathF.Abs(MathF.Abs(side - Swept[i]) - Track), half = Width[i] / 2, track = 1 - Math.Clamp((off - TrackWide) / 0.35f, 0, 1);
        float edge = Math.Clamp((MathF.Abs(side) - half * 0.55f) / (half * 0.45f), 0, 1), s = i * Step, deep = 0.5f + Noise(s / 21, 61.5f);
        foreach (var f in Fords) if (Math.Abs(f.Index - i) < 5) deep *= f.Water ? 1.6f : 1.3f;   // washed stones
        float grip = 0.88f + 0.12f * track - (0.05f + 0.10f * edge) * deep * (1 - track);
        return Piece[i].Paint switch { "stony" => grip - 0.03f, "earth" => grip + 0.02f, _ => grip };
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

    /// <summary>How far beside the road the posts of the gates over start, splits and finish stand, metres.</summary>
    public const float GatePost = 1.1f;
    /// <summary>Whether a point that moved from one place to another went through the gate at a sample: forward, and between its posts.</summary>
    public bool Through(int gate, Vector3 from, Vector3 to)
    {
        float Along(Vector3 p) => (p.X - Pos[gate].X) * Dir[gate].X + (p.Z - Pos[gate].Z) * Dir[gate].Y;
        float before = Along(from), after = Along(to); if (before >= 0 || after < 0) return false;
        var at = Vector3.Lerp(from, to, before / (before - after)); return MathF.Abs(Side(gate, at.X, at.Z)) < Width[gate] / 2 + GatePost;
    }

    /// <summary>Sideways offset of a point from the centre line at a sample, + = right.</summary>
    public float Side(int i, float x, float z) => (x - Pos[i].X) * -Dir[i].Y + (z - Pos[i].Z) * Dir[i].X;
}
