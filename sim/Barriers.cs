using System.Numerics;

namespace RallySim;

/// <summary>
/// Guard rails, walls, kerb stones and parapets as the car's body meets them: one smooth face along the road, however many pieces it is drawn
/// from. A chain of boxes would do, but a car catches on the end of every one and is thrown back. Here a hit takes away only the speed into
/// the wall and a little by rubbing, so that the car turns along it and slides on.
/// </summary>
public sealed class Barriers
{
    const float Turn = 45;              // rad/s², how hard it helps the nose round
    const int Look = 5;                 // samples ahead and behind in which a point looks for the wall beside it
    readonly StageRoute _route;
    // For each side and sample: the face toward the road, whether there is one from here to the next sample, its top, and how rough it is.
    readonly Vector2[,] _face; readonly bool[,] _here; readonly float[,] _top, _rub, _thick; readonly bool _any;
    int _hint = -1;
    /// <summary>Which side of a wall each point of the body is on: 1 the road, -1 behind it, 0 not beside one.</summary>
    int[,] _on = new int[2, 0];
    /// <summary>Speed into the wall that the last call took away, m/s. 0 without a hit.</summary>
    public float Struck { get; private set; }

    public Barriers(StageRoute route, Func<int, int, string> edge, Func<int, float, float> height)
    {
        _route = route; int n = route.Count; _face = new Vector2[2, n]; _here = new bool[2, n]; _top = new float[2, n]; _rub = new float[2, n]; _thick = new float[2, n];
        for (int s = 0; s < 2; s++)
        {
            var off = new float[n]; var kind = new string[n];
            for (int i = 0; i < n; i++)
            {
                kind[i] = edge(i, s * 2 - 1); (off[i], float up, _thick[s, i], _rub[s, i]) = kind[i] switch { "rail" => (0.58f, 0.80f, 0.35f, 0.18f), "wall" => (0.70f, 0.92f, 0.42f, 0.26f), "blocks" => (0.47f, 0.64f, 0.55f, 0.26f), "bridge" => (0.25f, 0.92f, 0.40f, 0.26f), _ => (0, 0, 0, 0) };
                _top[s, i] = height(i, (s * 2 - 1) * route.Width[i] / 2) + up;
            }
            for (int i = 0; i + 1 < n; i++) { _here[s, i] = off[i] > 0 && off[i + 1] > 0; _any |= _here[s, i]; }
            // Where a parapet stands further in than the wall before it, the face leads the car past its end instead of into it.
            for (int round = 0; round < 6; round++) { var was = (float[])off.Clone(); for (int i = 1; i + 1 < n; i++) if (was[i] > 0) foreach (int k in new[] { i - 1, i + 1 }) if (was[k] > 0) off[i] = MathF.Min(off[i], was[k] + 0.06f); }
            for (int i = 0; i < n; i++) { var d = route.Dir[i]; float side = (s * 2 - 1) * (route.Width[i] / 2 + off[i]); _face[s, i] = new(route.Pos[i].X - d.Y * side, route.Pos[i].Z + d.X * side); }
        }
    }

    /// <summary>The nearest face on one side of a point: how far the point is behind it, + is inside the wall, and the direction back to the road.</summary>
    bool Face(int s, Vector2 p, int near, out float deep, out Vector2 normal, out int at)
    {
        deep = 0; normal = default; at = -1; float best = 9;     // squared: only walls within 3 m
        for (int i = Math.Max(0, near - Look), to = Math.Min(_route.Count - 2, near + Look); i <= to; i++)
        {
            if (!_here[s, i]) continue;
            Vector2 a = _face[s, i], way = _face[s, i + 1] - a; float long2 = way.LengthSquared(); if (long2 < 1e-4f) continue;
            float t = Vector2.Dot(p - a, way) / long2;
            // Only beside the wall, not beyond its ends.
            if (t < 0 && (i == 0 || !_here[s, i - 1]) || t > 1 && !_here[s, i + 1]) continue;
            t = Math.Clamp(t, 0, 1); var foot = a + way * t; float d2 = (p - foot).LengthSquared(); if (d2 >= best) continue;
            // The normal turns evenly from one sample to the next, as on a wall without corners.
            Vector2 In(int k) { var d = _route.Dir[k]; return new Vector2(d.Y, -d.X) * (s * 2 - 1); }
            best = d2; at = i; normal = Vector2.Normalize(Vector2.Lerp(In(i), In(i + 1), t)); deep = -Vector2.Dot(p - foot, normal);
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
        if (_on.GetLength(1) != points.Length) _on = new int[2, points.Length];
        Span<Contact> hits = stackalloc Contact[2 * points.Length]; int n = 0; Vector2 push = default; float most = 0;
        for (int k = 0; k < points.Length; k++)
        {
            var r = Vector3.Transform(points[k], body.Rotation); var p = body.Position + r;
            for (int s = 0; s < 2; s++)
            {
                if (!Face(s, new(p.X, p.Z), near, out float deep, out var normal, out int at) || p.Y > _top[s, at]) { _on[s, k] = 0; continue; }
                float thick = _thick[s, at]; if (_on[s, k] == 0) _on[s, k] = deep < thick * 0.6f ? 1 : -1;
                if (_on[s, k] < 0) { deep = thick - deep; normal = -normal; }    // it got over the wall and now stands behind it
                if (deep < -1.2f) continue;
                hits[n++] = new() { X = r.X, Z = r.Z, Normal = normal, Gap = MathF.Max(0, -deep) / dt, Rub = _rub[s, at] };
                if (deep > most) { most = deep; push = normal; }
            }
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
        push *= MathF.Min(most * 0.4f, 0.06f); return new(push.X, 0, push.Y);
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
