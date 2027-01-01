using System.Numerics;

namespace RallySim;

/// <summary>What one cameraman has of a drive, judged beat by beat, for the editor to choose from.</summary>
public sealed class Take
{
    public readonly CameraSpot Spot;
    public readonly int From, To;             // beats, To not included
    readonly bool[] _seen; readonly float[] _sum;

    Take(CameraSpot spot, int from, bool[] seen, float[] sum) { Spot = spot; From = from; To = from + seen.Length; _seen = seen; _sum = sum; }
    public bool Seen(int beat) => beat >= From && beat < To && _seen[beat - From];
    /// <summary>How good everything from one beat to another is.</summary>
    public float Worth(int from, int to) => _sum[to - From] - _sum[from - From];

    /// <param name="drama">How much is going on at each beat, 0 to 1.</param>
    /// <param name="seen">Whether this camera has a clear view of the car at a beat.</param>
    public static Take? Judge(CameraSpot spot, Vector3[] car, Vector3[] velocity, float[] drama, Func<int, bool> seen)
    {
        const float Reach = 145;
        int from = Array.FindIndex(car, p => Vector3.Distance(p, spot.Eye) < Reach); if (from < 0) return null;
        int to = Array.FindLastIndex(car, p => Vector3.Distance(p, spot.Eye) < Reach) + 1, n = to - from;
        var clear = new bool[n]; var sum = new float[n + 1]; bool any = false;
        var rest = Vector3.Normalize(spot.Rest - spot.Eye); float angle = MathF.Cos(spot.Widest * Cameraman.Aspect * 0.42f * MathF.PI / 180);
        for (int k = 0; k < n; k++)
        {
            int i = from + k; var d = car[i] - spot.Eye; float dist = d.Length(); var way = d / dist;
            bool ok = dist < Reach && seen(i) && (spot.Mount != Mount.Ground || dist < 55 && Vector3.Dot(way, rest) > angle);
            float closing = Vector3.Dot(velocity[i], way), across = (velocity[i] - way * closing).Length() / dist, w = spot.Mount == Mount.Ground ? -3 : -2.2f; // a picture without the car is the worst there is, above all from a camera nobody turns
            if (ok)
            {
                float share = Cameraman.CarLength / (2 * dist * MathF.Tan(spot.Longest * MathF.PI / 360) * Cameraman.Aspect);
                w = 0.60f + 0.35f * drama[i] + (dist < 45 ? 0.12f : 0) + 0.09f * Math.Clamp((spot.Eye.Y - car[i].Y - 1.5f) / 4, 0, 1) + (closing < 0 ? 0.12f : 0) - 1.2f * Math.Clamp((0.20f - share) / 0.12f, 0, 1) - (across > 2.4f ? 0.4f : 0);
            }
            if (dist < (spot.Mount == Mount.Ground ? 2.4f : 3.6f)) w = -8; // that would have been the end of the cameraman
            clear[k] = ok; any |= ok; sum[k + 1] = sum[k] + w;
        }
        return any ? new Take(spot, from, clear, sum) : null;
    }
}

public readonly record struct Shot(Take Take, float From, float To);

/// <summary>
/// The editor in the broadcast van. Knows the whole drive and every cameraman's material, and finds the best order of shots:
/// around six seconds each, starting as the car comes and ending when it has gone past, never two alike in a row, and
/// two or at most three in a row from the same side of the road.
/// </summary>
public static class Editor
{
    public const float Beat = 0.25f;
    const int Longest = 48;
    /// <summary>More shots in a row than this from one side of the road only where nobody on the other side has anything.</summary>
    public const int SameSide = 3;
    const int Row = SameSide + 1;
    // What the second, third and any further shot in a row from one side costs. A good shot of six seconds is worth about 20.
    static readonly float[] Tired = [0, 0, 1, 60];

    /// <param name="breaks">Beats at which the car was put somewhere else. No shot runs across one.</param>
    public static List<(Take take, int from, int to)> Cut(IReadOnlyList<Take> takes, Vector3[] car, Vector3[] velocity, IReadOnlySet<int> breaks)
    {
        int beats = car.Length; const float No = -1e9f;
        // Every place in the tables also knows how many shots before it came from the same side of the road, up to Row - 1.
        float[][] best = [.. takes.Select(Filled)], arrive = [.. takes.Select(Filled)];
        (int from, int take, int row)[][] back = [.. takes.Select(t => new (int, int, int)[(t.To - t.From + 1) * Row])]; (int take, int row)[][] before = [.. takes.Select(t => new (int, int)[(t.To - t.From + 1) * Row])];
        static float[] Filled(Take t) { var a = new float[(t.To - t.From + 1) * Row]; Array.Fill(a, No); return a; }
        for (int c = 0; c < takes.Count; c++) if (takes[c].From == 0) { arrive[c][0] = 0; before[c][0] = (-1, 0); }
        var active = Enumerable.Range(0, beats + 1).Select(_ => new List<int>()).ToArray();
        for (int c = 0; c < takes.Count; c++) for (int t = takes[c].From; t <= takes[c].To; t++) active[t].Add(c);

        for (int t = 1; t <= beats; t++)
        {
            foreach (int c in active[t])
            {
                var take = takes[c]; float end = Exit(take, t); int here = (t - take.From) * Row;
                for (int len = 1; len <= Longest && t - len >= take.From; len++)
                {
                    int s = t - len, there = (s - take.From) * Row; if (len > 1 && breaks.Contains(s + 1)) break;
                    var so = arrive[c].AsSpan(there, Row); if (so.IndexOfAnyExcept(No) < 0) continue;
                    bool forced = beats < 12 || breaks.Contains(t) || breaks.Contains(s);
                    float v = take.Worth(s, t) + Entry(take, s, t) + end + Length(len, forced, take.Spot.Mount == Mount.Ground) - 2;
                    for (int r = 0; r < Row; r++) if (so[r] > No / 2 && so[r] + v > best[c][here + r]) { best[c][here + r] = so[r] + v; back[c][here + r] = (s, before[c][there + r].take, before[c][there + r].row); }
                }
            }
            if (t == beats) break;
            foreach (int c in active[t])
            {
                if (takes[c].To == t) continue; int k = (t - takes[c].From) * Row;
                foreach (int p in active[t])
                {
                    var b = best[p].AsSpan((t - takes[p].From) * Row, Row); if (p == c || b.IndexOfAnyExcept(No) < 0) continue;
                    float join = breaks.Contains(t) ? 0 : Join(takes[p].Spot, takes[c].Spot, t); bool same = takes[p].Spot.Side == takes[c].Spot.Side;
                    for (int r = 0; r < Row; r++)
                    {
                        if (b[r] <= No / 2) continue; int now = same ? Math.Min(r + 1, Row - 1) : 0;
                        float v = b[r] + join - Tired[now]; if (v > arrive[c][k + now]) { arrive[c][k + now] = v; before[c][k + now] = (p, r); }
                    }
                }
            }
        }

        var shots = new List<(Take, int, int)>();
        var (last, row) = active[beats].SelectMany(c => Enumerable.Range(0, Row).Select(r => (c, r))).Where(e => Final(e) > No / 2).DefaultIfEmpty((-1, 0)).MaxBy(e => e.Item1 < 0 ? No : Final(e));
        float Final((int c, int r) e) => best[e.c][(beats - takes[e.c].From) * Row + e.r];
        for (int t = beats; last >= 0 && t > 0;) { var (s, p, r) = back[last][(t - takes[last].From) * Row + row]; shots.Add((takes[last], s, t)); last = p; row = r; t = s; }
        shots.Reverse();
        return shots;

        static float Length(int len, bool forced, bool ground)
        {
            float s = len * Beat; if (s < 1.25f) return -70; // nobody can take that in, not even before a jump
            if (ground) return s < 1.75f && !forced ? -6 : s > 3 ? 2 * (3 - s) + 0.1f : 0.1f; // a quick one in between: there it comes, there it goes
            float d = s < 6 ? (6 - s) / 3 : s > 7 ? (s - 7) / 3 : 0;
            return forced && s < 6 ? -0.3f * d : -d * d - (s < 2.25f ? 6 : 0);
        }
        // An empty road with the sound of the engine coming closer is a good way to start, for a second at most.
        float Entry(Take a, int s, int t)
        {
            float v = Closing(a, s) < 0 ? 0.9f : -0.9f;
            for (int k = s; k < Math.Min(s + 4, t) && !a.Seen(k); k++) v += k < s + 2 ? 1.7f : k < s + 3 ? 1.1f : 0;
            return v;
        }
        // And the car should be on its way out before the picture changes.
        float Exit(Take a, int t)
        {
            int k = t - 1; float v = Closing(a, k) > 0 ? Closing(a, k - 4) > 0 || a.Spot.Mount == Mount.Ground ? 0.9f : -0.6f : Vector3.Distance(car[k], a.Spot.Eye) < 35 ? -1.5f : -0.3f;
            for (int q = k; q > Math.Max(k - 2, a.From) && !a.Seen(q); q--) v += 1.6f;
            return v;
        }
        float Closing(Take a, int k) { k = Math.Clamp(k, 0, beats - 1); return Vector3.Dot(velocity[k], car[k] - a.Spot.Eye); }
        float Join(CameraSpot a, CameraSpot b, int t)
        {
            var p = car[t]; Vector2 u = new(a.Eye.X - p.X, a.Eye.Z - p.Z), w = new(b.Eye.X - p.X, b.Eye.Z - p.Z), v = new(velocity[t].X, velocity[t].Z); float du = u.Length(), dw = w.Length(), cost = 0;
            if (Vector3.Distance(a.Eye, b.Eye) < 14) cost -= 2.5f;
            // Two views from nearly the same direction look like a mistake; from across the road the car seems to turn round.
            if (Vector2.Dot(u, w) > 0.84f * du * dw && MathF.Max(du, dw) < 2.2f * MathF.Min(du, dw)) cost -= 1.5f;
            if ((u.X * v.Y - u.Y * v.X) * (w.X * v.Y - w.Y * v.X) < 0) cost -= 0.4f;
            if (a.Mount == b.Mount) cost -= a.Mount == Mount.Ground ? 3 : 0.4f;
            return cost;
        }
    }
}

/// <summary>A finished programme: the shots in order, each filmed by its cameraman. Any time can be shown, forward or back.</summary>
public sealed class Broadcast
{
    const int Frames = (int)(Editor.Beat * ReplayTape.Rate), Ready = 150; // frames per beat, and how long a cameraman follows the car before being on air
    readonly ReplayTape _tape;
    public readonly List<Shot> Shots;
    Cameraman? _man; int _shot = -1, _frame, _lastSeen; CameraPose _before;

    Broadcast(ReplayTape tape, List<Shot> shots) { _tape = tape; Shots = shots; }

    /// <param name="sees">Whether a cameraman has a clear view of a place on the road.</param>
    public static Broadcast Make(ReplayTape tape, IEnumerable<CameraSpot> crew, Func<CameraSpot, Vector3, bool> sees)
    {
        int beats = Math.Max(1, (tape.Count + Frames - 1) / Frames); CarMoment M(int b) => tape[Math.Min(b * Frames, tape.Count - 1)];
        Vector3[] car = [.. Enumerable.Range(0, beats).Select(b => M(b).Position)], velocity = [.. Enumerable.Range(0, beats).Select(b => M(b).Velocity)];
        float[] drama = [.. Enumerable.Range(0, beats).Select(b => { var m = M(b); return Math.Clamp(MathF.Abs(m.Push.X) * 0.7f + MathF.Abs(m.SlipAngle) * 1.5f, 0, 1); })];
        var breaks = new Dictionary<int, int>(); foreach (int f in tape.Breaks) breaks[(f + Frames - 1) / Frames] = f; // beat, and the exact frame
        var takes = crew.Select(s => Take.Judge(s, car, velocity, drama, b => sees(s, car[b]))).OfType<Take>().ToArray();
        float Time(int beat) => beat >= beats ? tape.Length + 1 : (breaks.TryGetValue(beat, out int f) ? f : beat * Frames) / (float)ReplayTape.Rate;
        return new(tape, [.. Editor.Cut(takes, car, velocity, breaks.Keys.ToHashSet()).Select(s => new Shot(s.take, Time(s.from), Time(s.to)))]);
    }

    public int ShotAt(float time) { int i = Shots.FindLastIndex(s => s.From <= time + 1e-4f); return Math.Max(i, 0); }

    bool Sees(Shot s, int frame) => s.Take.Seen(frame / Frames);

    public CameraPose At(float time, out int shot)
    {
        shot = ShotAt(time); var s = Shots[shot]; int want = Math.Clamp((int)(time * ReplayTape.Rate) + 1, 1, _tape.Count - 1);
        if (shot != _shot || want < _frame)
        {
            // From the start, or from when the car was last put somewhere else.
            int from = (int)MathF.Round(s.From * ReplayTape.Rate), start = Math.Max(0, Math.Max(from - Ready, _tape.Breaks.Where(b => b <= from).DefaultIfEmpty(0).Max())), to = Math.Min((int)(s.To * ReplayTape.Rate), _tape.Count);
            int first = Enumerable.Range(start, Math.Max(1, to - start)).FirstOrDefault(f => Sees(s, f), start); _lastSeen = Enumerable.Range(start, Math.Max(1, to - start)).LastOrDefault(f => Sees(s, f), to);
            _man = new Cameraman(s.Take.Spot); _man.Begin(_tape[Math.Min(first, _tape.Count - 1)].Position); _before = _man.Pose; _shot = shot; _frame = start;
        }
        while (_frame < want) { _before = _man!.Pose; _frame++; var m = _tape[_frame]; _man.Step(m.Position, m.Velocity, Sees(s, _frame), _frame > _lastSeen); }
        return CameraPose.Blend(_before, _man!.Pose, Math.Clamp(time * ReplayTape.Rate - (_frame - 1), 0, 1));
    }
}
