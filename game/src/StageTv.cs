using Godot;
using RallySim;
using N = System.Numerics;

namespace RallyGame;

/// <summary>Where the cameramen stand for the TV replay. They look for firm ground, a clear view and a good bend, like real ones.</summary>
public partial class StageWorld
{
    /// <summary>Something without a collision shape that hides the view: a tree crown, a bush, a sign, a person. An upright cylinder.</summary>
    readonly record struct Screen(Vector3 Foot, float Radius, float Low, float High, bool Moves = false);
    readonly List<Screen> _screens = [];
    readonly List<Vector3> _grass = [];
    void Hides(IEnumerable<Transform3D> all, float radius, float low, float high) { foreach (var t in all) { float s = t.Basis.X.Length(); _screens.Add(new(t.Origin, radius * s, low * s, high * s)); } }

    const float ScreenCell = 6, CrewReach = 135;
    const int Look = 4; // samples between the places on the road a cameraman checks
    Dictionary<(int, int), List<Screen>> _screenAt = [];
    readonly Dictionary<CameraSpot, System.Collections.BitArray> _views = [];
    List<CameraSpot>? _crew; int _crewFor = -1; IEnumerator<bool>? _search;
    PhysicsRayQueryParameters3D _view = null!;

    static Vector3 V(N.Vector3 v) => new(v.X, v.Y, v.Z);
    static N.Vector3 V(Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>Everyone with a camera along the stage. Worked out once, and again when the spectators change.</summary>
    /// <param name="car">Doesn't block the view of itself.</param>
    public IReadOnlyList<CameraSpot> Crew(Rid car) { FindCrew(car, 1e9); return _crew!; }

    /// <summary>Works on it for some milliseconds, so it can be ready before anyone asks for a replay.</summary>
    public void FindCrew(Rid car, double milliseconds)
    {
        int now = Crowd * 10 + OnRoad; if (_crewFor != now) { _crewFor = now; _search = Search(car).GetEnumerator(); }
        for (var watch = System.Diagnostics.Stopwatch.StartNew(); _search != null && watch.Elapsed.TotalMilliseconds < milliseconds;) if (!_search.MoveNext()) _search = null;
    }

    IEnumerable<bool> Search(Rid car)
    {
        _crew = []; _views.Clear(); _screenAt = [];
        _view = new PhysicsRayQueryParameters3D { Exclude = [car] };
        // Those who stand in the road count twice: where they wait, and where they run to.
        var people = Standing.Select(p => new Screen(p, 0.30f, 0, 1.75f)).Concat((Daring?.Runners.Where(r => !r.Bystander).SelectMany(r => r.Waits.DistanceTo(r.Rest) > 0.6f ? new[] { r.Rest, r.Waits } : [r.Rest]) ?? []).Select(p => new Screen(p, 0.30f, 0, 1.75f, true)));
        foreach (var s in _screens.Concat(people))
            for (int x = Mathf.FloorToInt((s.Foot.X - s.Radius) / ScreenCell); x <= Mathf.FloorToInt((s.Foot.X + s.Radius) / ScreenCell); x++)
                for (int z = Mathf.FloorToInt((s.Foot.Z - s.Radius) / ScreenCell); z <= Mathf.FloorToInt((s.Foot.Z + s.Radius) / ScreenCell); z++)
                {
                    if (!_screenAt.TryGetValue((x, z), out var list)) _screenAt[(x, z)] = list = [];
                    list.Add(s);
                }

        var rng = new Random(57); float R() => (float)rng.NextDouble(); var tried = new List<(CameraSpot spot, System.Collections.BitArray view, float score, int kind)>();
        yield return true;
        for (int i = 4; i < Route.Count - 4; i += 5)
        {
            foreach (int s in new[] { -1, 1 })
                for (int kind = 0; kind < 6; kind++)
                {
                    float off = kind switch { 0 => 1.5f + 0.7f * R(), 1 => 2.7f + 0.9f * R(), 2 => 4.6f + 2 * R(), 3 => 8 + 4 * R(), 4 => 14 + 7 * R(), _ => 25 + 13 * R() };
                    if (Stand(Math.Clamp(i + rng.Next(-2, 3), 3, Route.Count - 4), s, off, kind, R, rng.Next()) is { } spot && Judge(spot, kind, out var view, out float score)) tried.Add((spot, view, score + 0.35f * R(), kind));
                }
            yield return true;
        }
        // The best few of every stretch, all different.
        foreach (var stretch in tried.GroupBy(t => t.spot.Index / 12))
        {
            var chosen = new List<(CameraSpot spot, System.Collections.BitArray view, float score, int kind)>();
            foreach (var t in stretch.OrderByDescending(t => t.score))
                if (chosen.Count < 5 && !chosen.Any(c => c.kind == t.kind && c.spot.Side == t.spot.Side)) chosen.Add(t);
            foreach (var c in chosen) { _crew.Add(c.spot); _views[c.spot] = c.view; }
        }
        foreach (bool step in Raised()) yield return step;
    }

    /// <summary>
    /// Between houses or behind rows of people there is sometimes no place on the ground from which the car could be seen. Television then rents a balcony
    /// or brings a crane, and so does this: every piece of road that no turning camera sees from one of its sides gets a high one there. Without both sides the editor could not change between them.
    /// </summary>
    IEnumerable<bool> Raised()
    {
        int marks = Route.Count / Look + 1; int[][] both = [new int[marks], new int[marks]]; const float Useful = 75;
        void Count(CameraSpot spot) { var eye = V(spot.Eye); var view = _views[spot]; var seen = both[spot.Side > 0 ? 1 : 0]; for (int k = 0; k < marks; k++) if (view[k] && eye.DistanceSquaredTo(Mark(k)) < Useful * Useful) seen[k]++; }
        foreach (var spot in _crew!) if (spot.Mount != Mount.Ground) Count(spot);
        for (int k = 1; k < marks - 1; k++)
            foreach (int s in new[] { -1, 1 })
            {
                var seen = both[s > 0 ? 1 : 0]; if (seen[k] > 0) continue;
                CameraSpot? best = null; System.Collections.BitArray? bestView = null; float most = 0;
                for (int i = Math.Max(3, k * Look - 24); i <= Math.Min(Route.Count - 4, k * Look + 24); i += 6)
                    foreach (float off in new[] { 0.9f, 3, 7 })
                        foreach (float up in new[] { 4.5f, 7.5f, 11 })
                        {
                            var road = Route.Pos[i]; var at = P(i, s * (Half(i) + off), 0); var eye = new Vector3(at.X, Mathf.Max(GroundHeight(at.X, at.Z), road.Y - 2) + up, at.Z);
                            var (n, d) = Land.Nearest(eye.X, eye.Z); if (d < Half(n) + 0.7f || eye.Y > road.Y + 16 || !Clear(eye, Mark(k)) || Covered(eye)) continue;
                            var view = new System.Collections.BitArray(marks); float score = -0.12f * up;
                            for (int q = Math.Max(0, k - 9); q <= Math.Min(marks - 1, k + 9); q++) if (Clear(eye, Mark(q))) { view[q] = true; if (eye.DistanceTo(Mark(q)) < Useful) score += seen[q] == 0 ? 1.4f : 0.3f; }
                            if (score > most) { most = score; bestView = view; best = new(V(eye), Mount.Tripod, n, s, 0.26f, 46, 6, k * 31 + s) { Rest = V(Mark(k)) }; }
                        }
                if (best == null) continue;
                _crew!.Add(best); _views[best] = bestView!; Count(best); yield return true;
            }
    }

    /// <summary>Whether something is above a place: then it is inside a house or under a bridge, where a ray would not notice the walls around it.</summary>
    bool Covered(Vector3 eye) { _view.From = eye + Vector3.Up * 30; _view.To = eye; return GetWorld3D().DirectSpaceState.IntersectRay(_view).Count > 0; }

    /// <summary>A cameraman beside the road, or null where nobody could or would stand.</summary>
    CameraSpot? Stand(int i, int s, float off, int kind, Func<float> R, int seed)
    {
        string edge = Land.Edge(i, s); if (edge == "bridge") return null;
        if (kind == 0 && (edge is not ("none" or "ditch") || Route.Rough[i] > 0.8f)) return null;
        if (kind == 0 && edge == "ditch") off = 0.75f; else if (edge == "ditch" && kind == 1) off = 3.6f;
        var foot = Foot(i, s * (Half(i) + off)); var (n, d) = Land.Nearest(foot.X, foot.Z);
        if (kind > 0 && d < Half(n) + 2.4f || d < Half(n) + 0.7f || Steep(foot, kind == 0 ? 0.35f : 0.55f)) return null;
        float above = foot.Y - Route.Pos[n].Y; if (above is < -3.5f or > 20 || Land.HasSea && foot.Y < Land.Sea + 1) return null;
        if (_taken.Any(q => q.at.DistanceTo(new(foot.X, foot.Z)) < q.radius) || Land.Rivers.Any(r => r.To(foot.X, foot.Z).distance < r.HalfWidth + 1)) return null;

        var mount = kind switch { 0 => Mount.Ground, 1 => R() < 0.8f ? Mount.Shoulder : Mount.Tripod, 2 or 3 => R() < 0.45f ? Mount.Shoulder : Mount.Tripod, _ => Mount.Tripod };
        float height = mount switch { Mount.Ground => 0.55f + 0.2f * R(), Mount.Shoulder => 1.58f + 0.2f * R(), _ => R() < 0.25f ? 2.3f + 0.5f * R() : 1.5f + 0.3f * R() }; // some stand on a box
        if (Crowd >= 3 && mount != Mount.Ground && height < 2.3f) height += 1.1f; // and everyone does where the people stand in rows
        var eye = foot + Vector3.Up * height;
        // Not with a bush or a person right in front of the lens.
        if (Around(eye).Any(q => new Vector2(q.Foot.X - eye.X, q.Foot.Z - eye.Z).Length() < q.Radius + 0.7f && eye.Y > q.Foot.Y + q.Low - 0.3f && eye.Y < q.Foot.Y + q.High + 0.4f)) return null;

        int back = Math.Max(0, i - 8); var rest = P(back, 0, 0.5f);
        // On the ground there must be no grass between the lens and the road.
        if (mount == Mount.Ground)
        {
            Vector2 at = new(eye.X, eye.Z), way = (new Vector2(rest.X, rest.Z) - at).Normalized();
            if (_grass.Any(g => { var to = new Vector2(g.X, g.Z) - at; float ahead = to.Dot(way); return ahead is > -0.2f and < 2.6f && Mathf.Abs(to.Cross(way)) < 0.3f + ahead * 0.25f; })) return null;
        }

        bool scenic = above > 3.5f || R() < 0.2f; // with a view, they leave room for it
        float fill = scenic ? 0.17f + 0.09f * R() : 0.28f + 0.17f * R();
        return new(V(eye), mount, n, s, fill, mount == Mount.Ground ? 42 : mount == Mount.Shoulder ? 44 + 8 * R() : 38 + 8 * R(), mount == Mount.Shoulder ? 11 + 4 * R() : 4.2f + 1.5f * R(), seed) { Rest = V(rest) };
    }

    /// <summary>What can be seen from here, and how good a place it is. False if it isn't worth sending anyone.</summary>
    bool Judge(CameraSpot spot, int kind, out System.Collections.BitArray view, out float score)
    {
        view = new(Route.Count / Look + 1); score = 0; var eye = V(spot.Eye); int here = spot.Index / Look;
        // Ordinary places need a clear view of the road right in front of them. Most fail here, which saves time.
        if (!Clear(eye, Mark(here))) return false;
        for (int k = 0; k < view.Count; k++) if (eye.DistanceSquaredTo(Mark(k)) < CrewReach * CrewReach) view[k] = k == here || Clear(eye, Mark(k));
        int a = here, b = here; while (a > 0 && view[a - 1]) a--; while (b + 1 < view.Count && view[b + 1]) b++;
        float before = (here - a) * Look * StageRoute.Step, after = (b - here) * Look * StageRoute.Step, bends = 0;
        for (int i = a * Look; i < Math.Min(b * Look, Route.Count); i++) if (Math.Abs(i - spot.Index) < 40) bends += Mathf.Abs(Route.Curve[i]) * StageRoute.Step;
        float above = spot.Eye.Y - Route.Pos[spot.Index].Y;
        score = Mathf.Min(before, 80) / 80 * 1.3f + Mathf.Min(after, 50) / 50 * 0.6f + Mathf.Min(bends, 1.8f) * 0.8f + Mathf.Clamp((above - 1.5f) / 5, 0, 1) * 0.7f;
        // Where cars leave the road, only behind something solid or well above it.
        float push = 0; for (int i = Math.Max(0, spot.Index - 12); i <= spot.Index; i++) push = Mathf.Max(push, -Route.Curve[i] * spot.Side);
        if (push > 1 / 90f && kind < 3 && above < 3 && Land.Edge(spot.Index, spot.Side) is "none" or "ditch") score -= 1.2f;
        return before + after > (spot.Mount == Mount.Ground ? 24 : 32);
    }

    /// <summary>The car on the road, as a cameraman looks for it.</summary>
    Vector3 Mark(int k) { var p = Route.Pos[Math.Min(k * Look, Route.Count - 1)]; return new(p.X, p.Y + 0.75f, p.Z); }

    IEnumerable<Screen> Around(Vector3 p) => _screenAt.TryGetValue((Mathf.FloorToInt(p.X / ScreenCell), Mathf.FloorToInt(p.Z / ScreenCell)), out var list) ? list : [];

    /// <summary>Whether nothing solid and no leaves or people stand between two points.</summary>
    /// <param name="movers">Also the places of those who run from the road. Whoever knows where they are right now leaves them out.</param>
    public bool Clear(Vector3 from, Vector3 to, bool movers = true)
    {
        Vector2 a = new(from.X, from.Z), way = new Vector2(to.X, to.Z) - a; float length = way.Length(); (int, int) last = (int.MinValue, 0);
        for (float at = 0; at <= length; at += 2)
        {
            var p = a + way * (at / Mathf.Max(length, 0.01f)); var cell = (Mathf.FloorToInt(p.X / ScreenCell), Mathf.FloorToInt(p.Y / ScreenCell));
            if (cell == last || !_screenAt.TryGetValue(last = cell, out var list)) continue;
            foreach (var s in list)
            {
                if (s.Moves && !movers) continue; var to0 = new Vector2(s.Foot.X, s.Foot.Z) - a; float t = Mathf.Clamp(to0.Dot(way) / Mathf.Max(way.LengthSquared(), 0.01f), 0, 1);
                if ((to0 - way * t).LengthSquared() > s.Radius * s.Radius) continue;
                float y = Mathf.Lerp(from.Y, to.Y, t) - s.Foot.Y; if (y > s.Low && y < s.High) return false;
            }
        }
        _view.From = from; _view.To = to;
        return GetWorld3D().DirectSpaceState.IntersectRay(_view).Count == 0;
    }

    readonly Dictionary<N.Vector3, int> _where = [];
    /// <summary>Whether a cameraman sees the car at this place.</summary>
    public bool Sees(CameraSpot spot, N.Vector3 car)
    {
        if (!_where.TryGetValue(car, out int i)) { if (_where.Count > 5000) _where.Clear(); _where[car] = i = Route.Nearest(car.X, car.Z); }
        // At the start the car stands still for seconds, so nothing may cover any part of it, such as the post of the banner.
        if (Math.Abs(i - Route.StartIndex) < 5) { var along = new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y); return new[] { -2f, -1, 0, 1, 2 }.All(k => Clear(V(spot.Eye), V(car) + along * k)); }
        // On the road what they found out before still holds; off it they have to look again.
        if (Mathf.Abs(Route.Side(i, car.X, car.Z)) > Half(i) + 0.5f) return Clear(V(spot.Eye), V(car) + Vector3.Up * 0.3f);
        var view = _views[spot]; int k = i / Look; return view[k] && (i % Look == 0 || k + 1 >= view.Count || view[k + 1]);
    }

    /// <summary>What the microphone at a place picks up apart from the car. The rest of the sound changes from moment to moment.</summary>
    public Surroundings Sounds(CameraSpot spot)
    {
        int i = spot.Index; var eye = V(spot.Eye); string look = Route.Piece[i].Look; bool home = look is "village" or "harbour";
        float cliff = Enumerable.Range(-10, 21).Average(k => Route.Piece[Math.Clamp(i + k, 0, Route.Count - 1)].Cliff ? 1f : 0);
        float river = Land.Rivers.Select(r => { var (d, _) = r.To(eye.X, eye.Z); return Mathf.Clamp(1 - d / 70, 0, 1) * (r.Gorge ? 0.6f : 1); }).DefaultIfEmpty(0).Max();
        float shore = Land.HasSea ? Mathf.Max(0, Land.Shore(i) - Route.Side(i, eye.X, eye.Z) * Land.SeaSign) + Mathf.Max(0, eye.Y - Land.Sea) : 999;
        int near = Standing.Count(p => p.DistanceTo(eye) < 28) + (Daring?.Runners.Count(r => r.Rest.DistanceTo(eye) < 28) ?? 0);
        return new()
        {
            Height = Mathf.Clamp(eye.Y - Route.Pos[i].Y, 0.4f, 6), River = river, Sea = Mathf.Clamp(1.1f - shore / 90, 0, 1), Crowd = Mathf.Clamp(Mathf.Sqrt(near / 26f), 0, 1),
            Echo = Mathf.Clamp((Coast ? 0.18f : 0.32f) + 0.6f * cliff + (Route.Piece[i].Bridge > 0 ? 0.25f : 0) - (look is "forest" or "chestnut" or "fir" ? 0.12f : 0), 0, 1), Walls = home ? 0.85f : look is "forest" or "chestnut" or "fir" ? 0.45f : cliff * 0.3f,
            Crickets = Dark * (home ? 0.3f : look is "rock" ? 0.35f : 1), Owl = look is "forest" or "chestnut" or "fir" or "pine" ? Dark : 0,
            Birds = (1 - Dark) * (home ? 0.35f : look switch { "forest" or "chestnut" or "fir" => 1, "bare" or "scrub" => 0.5f, "meadow" => 0.8f, "rock" => 0.15f, "pasture" => 0.4f, _ => 0.25f }), Cicadas = (1 - Dark) * (!Coast && !(Greece && Land.HasSea) ? 0 : look is "olive" or "pine" ? 1 : home ? 0.3f : 0.65f), Bells = look is "pasture" or "bare" ? 1 : 0,
        };
    }
}
