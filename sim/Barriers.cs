using System.Numerics;

namespace RallySim;

/// <summary>
/// Guard rails, walls, kerb stones and parapets: where they stand, for drawing them as well as for the body of the car, so that whatever is seen is solid.
/// The car meets them as one smooth face along the road, however many pieces they are drawn from. A chain of boxes would do, but a car catches on the end of
/// every one and is thrown back. Here a hit takes away only the speed into the wall and a little by rubbing, so that the car turns along it and slides on.
/// No wall simply stops: its end curves away from the road, or cars run into it head on, or with one half on either side.
/// </summary>
public sealed class Barriers
{
    /// <summary>A barrier from one sample of the road to the next. Off: metres from the edge of the road to its face, at either end. Up: share of its height there. End: not in the stage file, but the part that leads away from the road, or on to the next barrier.</summary>
    public readonly record struct Piece(string Kind, float Off, float Off1, float Up, float Up1, bool End);
    /// <summary>Metres from the edge of the road, thickness and height of each kind.</summary>
    public static (float Off, float Thick, float High) Size(string kind) => kind switch { "rail" => (0.58f, 0.16f, 0.76f), "wall" => (0.70f, 0.42f, 0.92f), "blocks" => (0.47f, 0.55f, 0.64f), "bridge" => (0.25f, 0.40f, 0.92f), _ => default };
    static float Rub(string kind) => kind == "rail" ? 0.18f : 0.26f;
    static readonly float[] Away = [0.25f, 0.85f, 1.65f, 2.6f], Down = [0.95f, 0.70f, 0.30f, -0.1f], DownStone = [0.9f, 0.60f, 0.25f, -0.1f]; // an end, two metres at a time: it leads away from the road and into the ground

    const float Turn = 45;              // rad/s², how hard it helps the nose round
    const int Look = 5;                 // samples ahead and behind in which a point looks for the wall beside it
    const float Over = 1.0f;            // a car that hops or leans against a wall does not get over it: for what comes from the road it is this much higher
    const float Under = 2.6f;           // and this far below its top it ends, or a parapet would catch cars down in the river
    const float Aside = 3, AsideFast = 0.2f; // m/s at which a body that came to lie in a wall is moved out of it, and more by its own speed
    readonly StageRoute _route;
    // For each side and sample: what stands from here to the next sample, its face toward the road, the way out of it, and the height of the road's edge.
    readonly string[,] _kind; readonly bool[,] _end; readonly float[,] _off, _up, _edge; readonly Vector2[,] _face, _out; readonly bool _any;
    int _hint = -1;
    /// <summary>Which side of each wall the car is on, the left one and the right one: 1 the road, -1 behind it, 0 not beside one. The whole car: if every point of it
    /// decided for itself, a car could hang over a rail and ride on it.</summary>
    readonly int[] _on = new int[2];
    /// <summary>Speed into the wall that the last call took away, m/s. 0 without a hit.</summary>
    public float Struck { get; private set; }

    /// <summary>What stands beside the road from sample i to the next. side: -1 left, 1 right.</summary>
    public Piece? At(int i, int side) { int s = side < 0 ? 0 : 1; return i < 0 || i >= _route.Count - 1 || _kind[s, i] == "" ? null : new(_kind[s, i], _off[s, i], _off[s, i + 1], _up[s, i], _up[s, i + 1], _end[s, i]); }

    public Barriers(StageRoute route, Func<int, int, string> edge, Func<int, float, float> height)
    {
        _route = route; int n = route.Count; _kind = new string[2, n]; _end = new bool[2, n]; _off = new float[2, n]; _up = new float[2, n]; _edge = new float[2, n]; _face = new Vector2[2, n]; _out = new Vector2[2, n];
        for (int s = 0; s < 2; s++)
        {
            int side = s * 2 - 1; var kind = new string[n]; var off = new float[n]; bool Solid(string k) => Size(k).High > 0;
            // A bridge has its parapet from the last sample before it to the first one after it. Two kinds that follow each other meet.
            for (int i = 0; i < n; i++) { string here = edge(i, side), next = i + 1 < n ? edge(i + 1, side) : ""; kind[i] = i + 1 == n ? "" : here == "bridge" || next == "bridge" ? "bridge" : Solid(here) && Solid(next) ? here : ""; _up[s, i] = 1; _edge[s, i] = height(i, side * route.Width[i] / 2); }
            // Between two that nearly meet there is no room for their ends, so the first one goes on to the next.
            for (int i = 1; i < n - 1; i++)
            {
                if (kind[i] != "" || kind[i - 1] == "") continue;
                int to = i; while (to < n - 1 && kind[to] == "") to++; if (to == n - 1 || to - i > 2 * Away.Length) { i = to - 1; continue; }
                string own = kind[i - 1] == "bridge" ? kind[to] == "bridge" ? "wall" : kind[to] : kind[i - 1]; for (; i < to; i++) { kind[i] = own; _end[s, i] = true; }
            }
            for (int i = 0; i < n; i++) foreach (int k in new[] { i - 1, i }) if (k >= 0 && kind[k] != "") off[i] = off[i] == 0 ? Size(kind[k]).Off : MathF.Min(off[i], Size(kind[k]).Off);
            // Where a parapet stands further in than the wall before it, the wall leads the car past its end instead of into it.
            for (int round = 0; round < 6; round++) { var was = (float[])off.Clone(); for (int i = 1; i + 1 < n; i++) if (was[i] > 0) { if (kind[i - 1] != "") off[i] = MathF.Min(off[i], was[i - 1] + 0.08f); if (kind[i] != "") off[i] = MathF.Min(off[i], was[i + 1] + 0.08f); } }
            // The ends.
            var solid = kind.Select(k => k != "").ToArray();
            for (int i = 1; i + 1 < n; i++)
                foreach (int way in new[] { -1, 1 })
                {
                    // i is the last sample of a barrier that goes on in the other direction.
                    if (!(way > 0 ? solid[i - 1] && !solid[i] : solid[i] && !solid[i - 1])) continue;
                    string own = way > 0 ? kind[i - 1] : kind[i]; var down = own == "rail" ? Down : DownStone;
                    for (int k = 0; k < Away.Length; k++) { int seg = way > 0 ? i + k : i - 1 - k, tip = i + way * (k + 1); if (seg < 0 || seg >= n - 1) break; kind[seg] = own; _end[s, seg] = true; off[tip] = off[i] + Away[k]; _up[s, tip] = down[k]; }
                }
            for (int i = 0; i < n; i++) { _kind[s, i] = kind[i]; _off[s, i] = off[i]; _any |= kind[i] != ""; var d = route.Dir[i]; float at = side * (route.Width[i] / 2 + off[i]); _face[s, i] = new(route.Pos[i].X - d.Y * at, route.Pos[i].Z + d.X * at); }
            for (int i = 0; i < n; i++)
            {
                Vector2 along = default; if (i > 0 && kind[i - 1] != "") along += Vector2.Normalize(_face[s, i] - _face[s, i - 1]); if (i + 1 < n && kind[i] != "") along += Vector2.Normalize(_face[s, i + 1] - _face[s, i]);
                _out[s, i] = along.LengthSquared() < 0.01f ? default : Vector2.Normalize(new Vector2(along.Y, -along.X)) * side;
            }
        }
    }

    /// <summary>The nearest face on one side of a point: how far the point is behind it, + is inside the wall, and the direction back to the road.</summary>
    bool Face(int s, Vector2 p, int near, out float deep, out Vector2 normal, out int at)
    {
        deep = 0; normal = default; at = -1; float best = 9;     // squared: only walls within 3 m
        for (int i = Math.Max(0, near - Look), to = Math.Min(_route.Count - 2, near + Look); i <= to; i++)
        {
            if (_kind[s, i] == "") continue;
            Vector2 a = _face[s, i], way = _face[s, i + 1] - a; float long2 = way.LengthSquared(); if (long2 < 1e-4f) continue;
            float t = Vector2.Dot(p - a, way) / long2;
            // Only beside the wall, not beyond its ends.
            if (t < 0 && (i == 0 || _kind[s, i - 1] == "") || t > 1 && _kind[s, i + 1] == "") continue;
            t = Math.Clamp(t, 0, 1); var foot = a + way * t; float d2 = (p - foot).LengthSquared(); if (d2 >= best) continue;
            // The normal turns evenly from one sample to the next, as on a wall without corners.
            best = d2; at = i; normal = Vector2.Normalize(Vector2.Lerp(_out[s, i], _out[s, i + 1], t)); deep = -Vector2.Dot(p - foot, normal);
        }
        return at >= 0;
    }

    /// <summary>
    /// Keeps the body on its side of every wall during the next step. Call it with the speeds the car would move on with.
    /// </summary>
    /// <param name="points">Outline of the body around its centre of gravity: X right, Y the lower edge, Z back.</param>
    /// <returns>How far to move the car, for what little it still got into the wall.</returns>
    public Vector3 Resolve(ref BodyState body, ReadOnlySpan<Vector3> points, float mass, float inertiaYaw, float dt)
    {
        Struck = 0; if (!_any) return default;
        int near = _hint = _route.Nearest(body.Position.X, body.Position.Z, _hint);
        Span<Contact> hits = stackalloc Contact[2 * points.Length]; int n = 0; Vector2 push = default; float most = 0;
        for (int s = 0; s < 2; s++)
        {
            bool beside = false;
            for (int k = 0; k < points.Length; k++)
            {
                var r = Vector3.Transform(points[k], body.Rotation); var p = body.Position + r;
                if (!Face(s, new(p.X, p.Z), near, out float deep, out var normal, out int at)) continue;
                var (_, thick, high) = Size(_kind[s, at]); float top = MathF.Max(_edge[s, at], _edge[s, at + 1]) + high; if (p.Y < top - Under || p.Y > top + (_on[s] < 0 ? 0.3f : Over)) continue;
                if (deep < -1.2f && _on[s] >= 0) continue;
                if (_on[s] == 0)
                {
                    // Where the middle of the car is decides for all of it.
                    Vector2 a = _face[s, at], way = Vector2.Normalize(_face[s, at + 1] - a), out_ = new Vector2(way.Y, -way.X) * (s * 2 - 1), middle = new(body.Position.X, body.Position.Z);
                    _on[s] = Vector2.Dot(middle - a, out_) > -thick / 2 ? 1 : -1;
                }
                if (_on[s] < 0) { deep = thick - deep; normal = -normal; }    // it got round the wall and now stands behind it
                if (deep < -1.2f) continue;
                beside = true; hits[n++] = new() { X = r.X, Z = r.Z, Normal = normal, Gap = MathF.Max(0, -deep) / dt, Rub = Rub(_kind[s, at]) };
                if (deep > most) { most = deep; push = normal; }
            }
            if (!beside) _on[s] = 0;
        }
        if (n == 0) return default;
        float vx = body.Velocity.X, vz = body.Velocity.Z, spin = body.AngularVelocity.Y, m = 1 / mass, j = 1 / inertiaYaw;
        for (int round = 0; round < 10; round++)
            for (int k = 0; k < n; k++)
            {
                ref var c = ref hits[k]; var nrm = c.Normal; var tan = new Vector2(-nrm.Y, nrm.X);
                Vector2 v = new(vx + spin * c.Z, vz - spin * c.X); float arm = c.Z * nrm.X - c.X * nrm.Y, sum = c.Push;
                // Only as fast toward the wall as there is room left, and never pulled to it.
                c.Push = MathF.Max(0, c.Push - (Vector2.Dot(v, nrm) + c.Gap) / (m + arm * arm * j)); Apply(nrm * (c.Push - sum), c);
                v = new(vx + spin * c.Z, vz - spin * c.X); arm = c.Z * tan.X - c.X * tan.Y; sum = c.Drag; float limit = c.Rub * c.Push;
                c.Drag = Math.Clamp(c.Drag - Vector2.Dot(v, tan) / (m + arm * arm * j), -limit, limit); Apply(tan * (c.Drag - sum), c);
                void Apply(Vector2 impulse, in Contact at) { vx += impulse.X * m; vz += impulse.Y * m; spin += (at.Z * impulse.X - at.X * impulse.Y) * j; }
            }
        for (int k = 0; k < n; k++) Struck += hits[k].Push * m;
        // With its nose against the wall the tyres would hold the car there. A driver steers along the wall by instinct, so it helps to turn that way.
        if (Struck > 0)
        {
            var main = hits[0]; for (int k = 1; k < n; k++) if (hits[k].Push > main.Push) main = hits[k];
            var fwd = Vector3.Transform(-Vector3.UnitZ, body.Rotation); var ahead = new Vector2(fwd.X, fwd.Z); var along = new Vector2(-main.Normal.Y, main.Normal.X); float pace = vx * along.X + vz * along.Y; if (Vector2.Dot(ahead, along) < 0) along = -along;
            float off = MathF.Atan2(along.X * ahead.Y - along.Y * ahead.X, Vector2.Dot(ahead, along)), help = Math.Clamp((MathF.Abs(pace) - 2) / 6, 0, 1); // + turns left, seen from above
            if (Vector2.Dot(ahead, main.Normal) < 0 && help > 0) { float want = Math.Clamp(off * 5, -2.6f, 2.6f); if (MathF.Abs(want) > MathF.Abs(spin) || want * spin < 0) spin += Math.Clamp(want - spin, -Turn * dt, Turn * dt) * help; }
        }
        body.Velocity = body.Velocity with { X = vx, Z = vz }; body.AngularVelocity = body.AngularVelocity with { Y = spin };
        push *= MathF.Min(most * 0.4f, (Aside + AsideFast * MathF.Sqrt(vx * vx + vz * vz)) * dt); return new(push.X, 0, push.Y);
    }

    /// <summary>After a jump to another place nothing is known about the walls there.</summary>
    public void Forget() { _hint = -1; Array.Clear(_on); }

    struct Contact { public float X, Z, Gap, Rub, Push, Drag; public Vector2 Normal; }

    /// <summary>The outline of a body for Resolve: a box seen from above, with its corners cut off as on every car.</summary>
    public static Vector3[] Outline(float width, float length, float back, float low)
    {
        float x = width / 2, z = length / 2; const float Cut = 0.22f; var p = new List<Vector3>();
        foreach (int s in new[] { -1, 1 })
        {
            foreach (int e in new[] { -1, 1 }) { p.Add(new(s * (x - Cut * 0.7f), low, back + e * z)); p.Add(new(s * x, low, back + e * (z - Cut * 1.4f))); }
            foreach (float at in new[] { -0.45f, 0, 0.45f }) p.Add(new(s * x, low, back + at * z));
        }
        return [.. p];
    }
}
