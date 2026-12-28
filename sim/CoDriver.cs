namespace RallySim;

/// <summary>
/// Reads the pace notes aloud at the right moment. Decides which recording comes next and when; playing it is the game's
/// part. Recordings are named after what they say: "r3_tightens" is right 3 tightens, "in_l0" into hairpin left,
/// "d100" a hundred metres. tools/speak_notes.py makes them and lists their lengths in game/data/voice.json.
/// </summary>
public sealed class CoDriver
{
    public static readonly string[] Extras = ["", "tightens", "opens", "narrows", "long", "bridge"];
    public static readonly int[] Distances = [50, 60, 70, 80, 100, 120, 150, 200, 250, 300, 400];
    /// <summary>A call as it was made, for the checks: how long it takes, how many bends lay before it, and whether it came too late to be made at all.</summary>
    public readonly record struct Spoken(int Note, float Length, int Ahead, bool Short, bool Missed);

    const float Breath = 0.06f, Brake = 6.5f, Pull = 4.5f;

    readonly StageRoute _route;
    readonly IReadOnlyDictionary<string, float> _length;
    readonly float[] _pace;                       // speed a good driver would have at each sample, m/s
    readonly Queue<string> _rest = [];            // what still belongs to the call being made
    int _next;                                    // the first note not called yet
    float _busy, _own = 0.8f, _last;
    public readonly List<Spoken> Log = [];

    /// <summary>Seconds a call should be over before the driver has to act: before braking for a slow bend, or turning into a fast one.</summary>
    public float Lead = 1.7f;
    /// <summary>True while something is being said.</summary>
    public bool Speaking => _busy > 0;

    public CoDriver(StageRoute route, IReadOnlyDictionary<string, float> length)
    {
        _route = route; _length = length; _pace = new float[route.Count];
        for (int i = 0; i < route.Count; i++) _pace[i] = MathF.Min(38, MathF.Sqrt(8.5f / MathF.Max(MathF.Abs(route.Curve[i]), 1e-4f)));
        for (int i = route.Count - 2; i >= 0; i--) _pace[i] = MathF.Min(_pace[i], MathF.Sqrt(_pace[i + 1] * _pace[i + 1] + 2 * Brake * StageRoute.Step));
    }

    public void Restart() { _next = 0; _busy = 0; _own = 0.8f; _last = 0; _rest.Clear(); Log.Clear(); }

    static string Name(PaceNote n) => (n.Right ? "r" : "l") + n.Severity;
    string Full(int k) => Name(_route.Notes[k]) + (_route.Notes[k].Extra == "" ? "" : "_" + _route.Notes[k].Extra);
    bool Linked(int k) => k > 0 && _route.Notes[k - 1].Into;
    float Long(string clip) => _length.TryGetValue(clip, out float s) ? s : 0.9f;

    /// <summary>Metres of road from the end of this bend to the next, as they are called, or 0 when it isn't worth it.</summary>
    int Gap(int k)
    {
        if (k + 1 >= _route.Notes.Count || _route.Notes[k].Into) return 0;
        float gap = _route.Notes[k + 1].At - _route.Notes[k].At - _route.Notes[k].Length;
        return gap < 48 ? 0 : Distances.MinBy(d => MathF.Abs(d - gap));
    }
    /// <summary>A slow bend at the end of a fast stretch comes with a warning.</summary>
    bool Careful(int k) => _route.Notes[k].Severity <= 1 && !Linked(k) && (k == 0 ? _route.Notes[0].At : _route.Notes[k].At - _route.Notes[k - 1].At - _route.Notes[k - 1].Length) > 90;

    /// <summary>The recordings a call consists of. Short leaves out everything but the bend.</summary>
    public IEnumerable<string> Call(int k, bool brief)
    {
        if (brief) { yield return (Linked(k) ? "in_" : "") + Name(_route.Notes[k]); yield break; }
        if (Careful(k)) yield return "caution";
        yield return (Linked(k) ? "in_" : "") + Full(k);
        if (Gap(k) is > 0 and var d) yield return "d" + d;
    }
    float Time(int k, bool brief) { float t = 0; foreach (string c in Call(k, brief)) t += Long(c) + Breath; return t; }

    /// <summary>
    /// Seconds until the driver has to act for each of the coming bends, if the car goes on the way it has been driven so far.
    /// Also when it gets to the first of them.
    /// </summary>
    float Arrivals(float distance, float speed, Span<float> eta)
    {
        float t = 0, v = MathF.Max(speed, 3), s = distance, top = v, there = 999; int k = 0;
        for (int i = _route.IndexAt(distance); i < _route.Count && k < eta.Length; i++, s += StageRoute.Step)
        {
            while (k < eta.Length && (_next + k >= _route.Notes.Count || _route.Notes[_next + k].At <= s))
            {
                bool any = _next + k < _route.Notes.Count; if (k == 0 && any) there = t;
                eta[k++] = any ? t - (top - v) / Brake : 999; top = v;
            }
            v = MathF.Min(MathF.Sqrt(v * v + 2 * Pull * StageRoute.Step), MathF.Max(_pace[i] * _own, 3));
            top = MathF.Max(top, v); t += StageRoute.Step / v;
        }
        while (k < eta.Length) eta[k++] = 999;
        return there;
    }

    /// <summary>Call this every frame. Returns the recording to start now, or null.</summary>
    /// <param name="distance">Metres from the start line.</param>
    public string? Step(float dt, float distance, float speed)
    {
        // Back on the road somewhere behind: the bends that come again are called again.
        if (distance < _last - 25) { _rest.Clear(); _next = _route.Notes.FindIndex(n => n.At > distance + 5) is >= 0 and var k ? k : _route.Notes.Count; }
        _last = distance;
        if (distance > 60) _own += (Math.Clamp(speed / _pace[_route.IndexAt(distance)], 0.4f, 1.15f) - _own) * MathF.Min(1, dt / 4); // how this driver goes
        _busy -= dt;
        if (_busy > 0) return null;
        _busy = 0;
        if (_rest.TryDequeue(out var more)) return Say(more);
        if (_next >= _route.Notes.Count) return null;

        const int Look = 6; Span<float> eta = stackalloc float[Look], start = stackalloc float[Look];
        float there = Arrivals(distance, speed, eta);
        while (_next < _route.Notes.Count && there < 0.25f)
        {
            // Already in it. Too late to be of use, so on to the next.
            Log.Add(new(_next, 0, 0, false, true)); _next++; there = Arrivals(distance, speed, eta);
        }
        if (_next >= _route.Notes.Count) return null;

        // The latest moment to begin so that this call and all that follow are over in time.
        float Latest(Span<float> at, Span<float> begin, bool brief)
        {
            for (int k = Look - 1; k >= 0; k--)
            {
                bool there = _next + k < _route.Notes.Count && at[k] < 900; float need = there ? Time(_next + k, brief) : 0;
                begin[k] = !there ? 999 : at[k] - Lead - need;
                if (k + 1 < Look && begin[k + 1] < 900) begin[k] = MathF.Min(begin[k], begin[k + 1] - need);
            }
            return begin[0];
        }
        int ahead = _route.Notes.Take(_next).Count(n => n.At > distance);        // called, but not driven yet
        // Nobody can hold more than three bends in the head, nor what comes much later.
        if (ahead >= 3 || eta[0] > Lead + Time(_next, false) + 3.2f) return null;
        if (Latest(eta, start, false) > 0) return null;
        bool brief = start[0] < -0.8f && eta[0] - Time(_next, false) < Lead * 0.75f || Latest(eta, start, true) < -0.6f;
        foreach (string clip in Call(_next, brief)) _rest.Enqueue(clip);
        Log.Add(new(_next, Time(_next, brief) - Breath, ahead, brief, false));
        _next++;
        return Say(_rest.Dequeue());
    }

    string Say(string clip) { _busy = Long(clip) + Breath; return clip; }
}
