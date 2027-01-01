namespace RallySim;

/// <summary>
/// Reads the pace notes aloud at the right moment. Decides which recording comes next and when; playing it is the game's
/// part. Recordings are named after what they say, see PaceCall.Clip;
/// "d100" is a hundred metres. tools/speak_notes.py makes them and lists their lengths in game/data/voice.json.
/// </summary>
public sealed class CoDriver
{
    /// <summary>A call as it was made, for the checks: how long it takes, how many bends lay before it, and whether it came too late to be made at all.</summary>
    public readonly record struct Spoken(int Note, float Length, int Ahead, bool Short, bool Missed);

    /// <summary>
    /// One picture of the row on screen, in the order he reads: a call as it was said, without what was left out, or the metres to the next one.
    /// Note is the number of the call, Done how much of it the car has behind it, from 0 to 1: of the bend, or of the way to the next one.
    /// </summary>
    public readonly record struct Picture(int Note, PaceCall? Call, int Metres, float Done);
    sealed class Heard(int note, PaceCall call) { public readonly int Note = note; public readonly PaceCall Call = call; public int Metres; }
    readonly List<Heard> _heard = [];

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
        _route = route; _length = length; _pace = [.. PaceNotes.Pace(route, PaceNotes.Line(route)).Limit.Select(v => MathF.Min(38, v))];
        for (int i = route.Count - 2; i >= 0; i--) _pace[i] = MathF.Min(_pace[i], MathF.Sqrt(_pace[i + 1] * _pace[i + 1] + 2 * Brake * StageRoute.Step));
    }

    public void Restart() { _next = 0; _busy = 0; _own = 0.8f; _last = 0; _rest.Clear(); Log.Clear(); _heard.Clear(); }

    float Long(string clip) => _length.TryGetValue(clip, out float s) ? s : 0.9f;

    /// <summary>
    /// The recordings a call consists of. The less time there is, the more is left out: at 1 the distance to the next, at 2 everything but the warning and
    /// the bend, at 3 (Bare) the warning too.
    /// </summary>
    public IEnumerable<string> Call(int k, int less)
    {
        var c = _route.Calls[k];
        if (less < Bare && c.Warn != "") yield return c.Warn;
        yield return less < 2 ? c.Clip : c.Brief;
        if (less < 1 && c.Gap > 0) yield return "d" + c.Gap;
    }
    const int Bare = 3;
    float Time(int k, int less) { float t = 0; foreach (string c in Call(k, less)) t += Long(c) + Breath; return t; }

    /// <summary>
    /// Seconds until the driver has to act for each of the coming bends, if the car goes on the way it has been driven so far.
    /// Also when it gets to the first of them.
    /// </summary>
    float Arrivals(float distance, float speed, Span<float> eta)
    {
        float t = 0, v = MathF.Max(speed, 3), s = distance, top = v, there = 999; int k = 0;
        for (int i = _route.IndexAt(distance); i < _route.Count && k < eta.Length; i++, s += StageRoute.Step)
        {
            while (k < eta.Length && (_next + k >= _route.Calls.Count || _route.Calls[_next + k].At <= s))
            {
                bool any = _next + k < _route.Calls.Count; if (k == 0 && any) there = t;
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
        if (distance < _last - 25) { _rest.Clear(); _next = _route.Calls.FindIndex(n => n.At > distance + 5) is >= 0 and var k ? k : _route.Calls.Count; _heard.Clear(); }
        _last = distance;
        if (distance > 60) _own += (Math.Clamp(speed / _pace[_route.IndexAt(distance)], 0.4f, 1.15f) - _own) * MathF.Min(1, dt / 4); // how this driver goes
        _busy -= dt;
        if (_busy > 0) return null;
        _busy = 0;
        if (_rest.TryDequeue(out var more)) return Say(more);
        if (_next >= _route.Calls.Count) return null;

        const int Look = 6; Span<float> eta = stackalloc float[Look], start = stackalloc float[Look];
        float there = Arrivals(distance, speed, eta);
        while (_next < _route.Calls.Count && there < 0.25f)
        {
            // Already in it. Too late to be of use, so on to the next.
            Log.Add(new(_next, 0, 0, false, true)); _next++; there = Arrivals(distance, speed, eta);
        }
        if (_next >= _route.Calls.Count) return null;

        // The latest moment to begin so that this call and all that follow are over in time.
        float Latest(Span<float> at, Span<float> begin, int less)
        {
            for (int k = Look - 1; k >= 0; k--)
            {
                bool there = _next + k < _route.Calls.Count && at[k] < 900; float need = there ? Time(_next + k, less) : 0;
                begin[k] = !there ? 999 : at[k] - Lead - need;
                if (k + 1 < Look && begin[k + 1] < 900) begin[k] = MathF.Min(begin[k], begin[k + 1] - need);
            }
            return begin[0];
        }
        int ahead = _route.Calls.Take(_next).Count(n => n.At > distance);        // called, but not driven yet
        // Nobody can hold more than three bends in the head, nor what comes much later.
        if (ahead >= 3 || eta[0] > Lead + Time(_next, 0) + 3.2f) return null;
        if (Latest(eta, start, 0) > 0) return null;
        int less = 0; if (start[0] < -0.8f) while (less < Bare && eta[0] - Time(_next, less) < Lead * 0.75f) less++;
        if (Latest(eta, start, Bare) < -0.6f) less = _route.Calls[_next].Warn == "brake" ? 2 : Bare; // no time for anything, but that one word he always finds
        foreach (string clip in Call(_next, less)) _rest.Enqueue(clip);
        Log.Add(new(_next, Time(_next, less) - Breath, ahead, less >= 2, false));
        var call = _route.Calls[_next]; _heard.RemoveAll(h => h.Note >= _next || call.At - _route.Calls[h.Note].At > 600); _heard.Add(new(_next, call with { Warn = less < Bare ? call.Warn : "", Words = less < 2 || !call.Bend ? call.Words : [] }));
        _next++;
        return Say(_rest.Dequeue());
    }

    string Say(string clip)
    {
        if (_heard.Count > 0 && _heard[^1].Call.Gap > 0 && clip == "d" + _heard[^1].Call.Gap) _heard[^1].Metres = _heard[^1].Call.Gap;
        _busy = Long(clip) + Breath; return clip;
    }

    public const float Least = 20; // metres: a crest or a bridge is over in a few, too quick to be seen

    /// <summary>
    /// What the screen shows: exactly what he has read and the driver still needs, from the moment he says it. The first picture is where the car is now:
    /// a bend until the car is out of it, then the metres until the next one begins. The others are what comes after, the last what he read last.
    /// </summary>
    public void Row(float distance, List<Picture> row)
    {
        row.Clear();
        foreach (var h in _heard)
        {
            float end = h.Call.At + MathF.Max(h.Call.Length, Least); if (h.Note + 1 < _route.Calls.Count) end = MathF.Min(end, _route.Calls[h.Note + 1].At); bool driven = end <= distance; if (!driven) row.Add(new(h.Note, h.Call, 0, Part(h.Call.At, end)));
            if (h.Metres == 0) continue; float next = _route.Calls[h.Note + 1].At;
            if (distance < next) row.Add(new(h.Note, null, h.Metres, Part(end, next)));
        }
        float Part(float from, float to) => Math.Clamp((distance - from) / MathF.Max(to - from, 1), 0, 1);
    }
}
