using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-walls --track name". Throws the car at guard rails, walls, kerb stones and parapets of a stage at many angles
/// and speeds. A car that comes in at a flat angle must slide along with its speed, not be stopped, thrown back or turned round.
/// </summary>
public partial class WallCheck(StageWorld world, PlayerCar car, Controls controls) : Node
{
    record struct Hit(string Kind, float At, int Side, float Speed, float Angle, float Kept, float Back, float Turned, float Tilt, bool Through, float Shock);

    public override async void _Ready()
    {
        var r = world.Route; var land = world.Land; bool trace = OS.GetCmdlineUserArgs().Contains("--trace"); var hits = new List<Hit>();
        car.ContactMonitor = true; car.MaxContactsReported = 8;
        controls.AutoDriver = _ => new CarInput { Throttle = 0.25f };
        for (int i = 0; i < 30; i++) await Physics();
        // Places with enough of the same barrier ahead: a few of each kind, in bends as well as on straights.
        var places = new List<(string kind, int i, int side)>();
        foreach (int s in new[] { -1, 1 })
            for (int i = r.StartIndex + 10; i < r.FinishIndex - 40; i += 3)
            {
                string kind = land.Edge(i, s); int length = kind == "bridge" ? 10 : 22; if (kind is not ("rail" or "wall" or "blocks" or "bridge")) continue;
                if (Enumerable.Range(i, length).All(k => land.Edge(k, s) == kind && r.Curve[k] * s < 1 / 150f)) { places.Add((kind, i, s)); i += 20; }
            }
        var chosen = places.GroupBy(p => p.kind).SelectMany(g => { var all = g.ToArray(); int n = Math.Min(all.Length, 6); return Enumerable.Range(0, n).Select(k => all[k * all.Length / n]); }).ToArray();
        world.OnRoad = 0; world.BuildCrowd(0);
        foreach (var (kind, i, s) in chosen)
            foreach (var (speed, angle) in new[] { (15f, 8f), (25, 5), (25, 12), (25, 20), (35, 8), (35, 15), (20, 30), (15, 45) })
            {
                // Aimed so that the nose arrives at the barrier a few metres further on.
                float half = r.Width[i] / 2, a = Mathf.DegToRad(angle), reach = kind is "rail" ? 0.6f : 0.65f, nose = 2.1f * Mathf.Sin(a) + 0.85f * Mathf.Cos(a), side = Mathf.Max(half + reach - nose - Mathf.Tan(a) * 6, -half + nose); // but not with its tail in the other wall
                    var d = r.Dir[i];
                var along = new Vector3(d.X, 0, d.Y); var outward = new Vector3(-d.Y, 0, d.X) * s; var way = along * Mathf.Cos(a) + outward * Mathf.Sin(a); var p = r.Pos[i];
                var at = new Vector3(p.X, land.RoadHeight(i, s * side) + car.Sim.Spec.CgHeight + 0.03f, p.Z) + outward * side; float climb = (r.Pos[i + 2].Y - r.Pos[i - 2].Y) / 8;
                car.Teleport(new Transform3D(Basis.LookingAt(way + Vector3.Up * climb * Mathf.Cos(a), Vector3.Up), at), speed); await Physics(); await Physics(); car.Sim.RequestGear(speed > 30 ? 4 : speed > 20 ? 3 : 2);
                float slowest = 999, back = 0, turned = 0, tilt = 0, last = 0, shock = 0, before = speed; bool through = false; var velocity = car.LinearVelocity; int struck = -1; string touched = "";
                // From the first touch on for 0.7 s: long enough to be stopped or thrown back, too short for the road to turn away.
                for (int k = 0; k < 240 * 1.6f && (struck < 0 || k < struck + 168); k++)
                {
                    await Physics(); var now = car.GlobalPosition; int n = r.Nearest(now.X, now.Z, i); var dn = r.Dir[n]; Vector3 v = car.LinearVelocity, ahead = new(dn.X, 0, dn.Y), off = new Vector3(-dn.Y, 0, dn.X) * s;
                    if (struck < 0 && car.Struck > 0.3f) struck = k; foreach (var body in car.GetCollidingBodies()) if (body is Node n0 && !touched.Contains(n0.Name)) touched += $" {n0.Name}({body.GetParent().Name})@{k - struck}";
                    last = v.Dot(ahead); slowest = Mathf.Min(slowest, last); if (struck >= 0 && k < struck + 72) back = Mathf.Max(back, -v.Dot(off)); shock = Mathf.Max(shock, (v - velocity).Length()); velocity = v;
                    turned = Mathf.Max(turned, Mathf.RadToDeg((-car.GlobalBasis.Z with { Y = 0 }).AngleTo(ahead))); tilt = Mathf.Max(tilt, Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(car.GlobalBasis.Y.Y, -1, 1))));
                    through |= s * r.Side(n, now.X, now.Z) > r.Width[n] / 2 + 1.2f;
                }
                if (struck < 0 && touched == "") continue; // it missed, on a road that turns away
                var h = new Hit(kind, r.At(i), s, speed, angle, last / (speed * Mathf.Cos(a)), back, turned, tilt, through, shock); hits.Add(h);
                if (trace) GD.Print($"WALL {kind} at {h.At:F0} m, {speed * 3.6f:F0} km/h, {angle:F0} deg: keeps {h.Kept:P0} of its way, thrown back at {back:F1} m/s, turned {turned:F0} deg, tilt {tilt:F0}{(through ? ", THROUGH" : "")}{(struck < 0 ? ", never touched it" : "")}{(touched != "" ? ", body on" + touched : "")}");
            }
        bool ok = hits.Count > 0;
        foreach (var g in hits.GroupBy(h => (h.Kind, flat: h.Angle <= 20)).OrderBy(g => g.Key.Kind))
        {
            var all = g.ToArray(); float Mean(Func<Hit, float> f) => all.Average(f); int stuck = all.Count(h => h.Kept < 0.6f), thrown = all.Count(h => h.Back > 4), spun = all.Count(h => h.Turned > h.Angle + 25), through = all.Count(h => h.Through);
            bool fine = through == 0 && all.All(h => h.Tilt < 40) && (!g.Key.flat || stuck == 0 && thrown == 0 && spun == 0); ok &= fine;
            GD.Print($"WALL {(fine ? "PASS" : "FAIL")}: {g.Key.Kind}, {(g.Key.flat ? "5 to 20" : "30 and 45")} degrees, {all.Length} hits: keeps {Mean(h => h.Kept):P0} of its speed along it, worst {all.Min(h => h.Kept):P0}; {stuck} stopped, {thrown} thrown back (at most {all.Max(h => h.Back):F1} m/s), {spun} turned round, {through} went through, tilt up to {all.Max(h => h.Tilt):F0} deg");
        }
        ok &= Seen(trace) & await Hard(trace);
        GetTree().Quit(ok ? 0 : 1);
    }

    /// <summary>What the drawing shows from one sample to the next: where the wall begins beside the road, how thick it is and how high.</summary>
    (float Off, float Thick, float Top)? Drawn(int i, int s)
    {
        if (world.Walls!.At(i, s) is not { } it || it.Kind == "blocks" || it.Up1 < 0.5f) return null; var (_, thick, high) = Barriers.Size(it.Kind); // kerb stones have gaps, and the last of a rail is in the ground
        return ((it.Off + it.Off1) / 2, thick, high * Mathf.Min(it.Up, it.Up1));
    }

    /// <summary>Whatever is drawn beside the road is solid, in the same place, and nothing is solid that isn't drawn. Kerb stones may have gaps between them.</summary>
    bool Seen(bool trace)
    {
        var r = world.Route; var space = car.GetWorld3D().DirectSpaceState; int looked = 0, missing = 0, unseen = 0; float worst = 0; string where = "";
        for (int i = 3; i < r.Count - 4; i++)
            foreach (int s in new[] { -1, 1 })
            {
                var d = r.Dir[i]; var along = new Vector3(d.X, 0, d.Y); var outward = new Vector3(-d.Y, 0, d.X) * s; float half = r.Width[i] / 2; var from = new Vector3(r.Pos[i].X, world.Land.RoadHeight(i, s * half) + 0.5f, r.Pos[i].Z) + along * 0.9f + outward * (half - 0.4f);
                var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + outward * 2, World.WallLayer)); float? drawn = hit.Count > 0 ? ((Vector3)hit["position"] - from).Length() - 0.4f : null; var it = world.Walls!.At(i, s); if (it is { End: true } or { Kind: "blocks" } && drawn == null) continue;
                looked++; float off = drawn is { } q && it is { } w ? q - Mathf.Lerp(w.Off, w.Off1, 0.45f) - (r.Width[i + 1] - r.Width[i]) / 2 * 0.45f : 0; worst = Mathf.Max(worst, Mathf.Abs(off)); bool bad = Mathf.Abs(off) > (it?.Kind == "blocks" ? 0.5f : 0.25f);
                if (drawn != null && (it == null || bad)) missing++; else if (drawn == null && it != null) unseen++; else continue;
                if (trace || where == "") where += $", {(drawn != null ? it == null ? "drawn but not solid" : $"{off:F2} m apart" : "solid but not drawn")} at {r.At(i):F0} m on side {s} ({it?.Kind})";
            }
        bool ok = missing + unseen == 0; GD.Print($"WALL {(ok ? "PASS" : "FAIL")}: what is drawn is solid: {looked} places, {missing} drawn without being solid there, {unseen} solid without being drawn, at most {worst * 100:F0} cm apart{where}"); return ok;
    }

    /// <summary>How far the body sticks through a wall: metres on the far side of it from where its middle is. 0 if it doesn't.</summary>
    float Straddles(Vector3[] outline)
    {
        var r = world.Route; var at = car.GlobalTransform; var middle = at.Origin; int near = world.Land.Nearest(middle.X, middle.Z).index; float worst = 0;
        foreach (var local in outline)
        {
            var p = at * local; int i = near; float best = 1e9f; for (int k = Math.Max(1, near - 4); k <= Math.Min(r.Count - 3, near + 4); k++) { float ahead = (p.X - r.Pos[k].X) * r.Dir[k].X + (p.Z - r.Pos[k].Z) * r.Dir[k].Y; if (ahead >= 0 && ahead < 2.4f && ahead < best) { best = ahead; i = k; } }
            if (best > 9) continue;
            foreach (int s in new[] { -1, 1 })
            {
                if (Drawn(i, s) is not { } w || p.Y > world.Land.RoadHeight(i, s * r.Width[i] / 2) + w.Top || p.Y < world.Land.RoadHeight(i, s * r.Width[i] / 2) - 1) continue;
                float line = r.Width[i] / 2 + w.Off + w.Thick / 2, mine = s * r.Side(i, middle.X, middle.Z) - line, its = s * r.Side(i, p.X, p.Z) - line; if (Mathf.Abs(its) > 2.5f) continue;
                if (mine * its < 0) worst = Mathf.Max(worst, Mathf.Abs(its) - w.Thick / 2);
            }
        }
        return worst;
    }

    /// <summary>
    /// What players do and a clean hit doesn't: along the end of a wall or rail, half beside the road; over a crest against it; leaning; from behind. The body may never stick
    /// through a wall for more than a moment, and nothing may stop it dead.
    /// </summary>
    async Task<bool> Hard(bool trace)
    {
        var r = world.Route; var low = car.Info.Boxes[0]; float ground = -(car.Sim.Spec.CgHeight - car.Sim.Spec.RideHeight); var outline = Barriers.Outline(low.size.X, low.size.Z, low.back, ground + low.up - low.size.Y / 2).Select(p => new Vector3(p.X, p.Y, p.Z)).ToArray();
        var tries = new List<(string What, int At, int Side, int Way, float Off, float Angle, float Speed, float Up, float Lean)>(); bool Any(int i, int s) => Drawn(i, s) != null; string Kind(int i, int s) => world.Walls!.At(i, s)!.Value.Kind;
        foreach (int s in new[] { -1, 1 })
        {
            var ends = new List<(int i, int way, string kind)>(); var middles = new List<(int i, string kind)>();
            for (int i = r.StartIndex + 12; i < r.FinishIndex - 20; i++)
            {
                if (!Any(i - 1, s) && Any(i, s)) ends.Add((i, 1, Kind(i, s))); if (Any(i - 1, s) && !Any(i, s)) ends.Add((i, -1, Kind(i - 1, s)));
                if (i % 9 == 0 && Enumerable.Range(i, 9).All(k => Any(k, s))) middles.Add((i, Kind(i, s)));
            }
            foreach (var g in ends.GroupBy(e => (e.kind, e.way))) { var all = g.ToArray(); int n = Math.Min(all.Length, 4); for (int q = 0; q < n; q++) { var e = all[q * all.Length / n]; foreach (float off in new[] { -0.7f, -0.3f, 0.2f, 0.7f }) foreach (float speed in new[] { 12f, 26 }) tries.Add(($"end of {g.Key.kind}", e.i, s, e.way, off, 0, speed, 0, 0)); } }
            foreach (var g in middles.GroupBy(m => m.kind)) { var all = g.ToArray(); int n = Math.Min(all.Length, 4); for (int q = 0; q < n; q++) { var m = all[q * all.Length / n]; foreach (var (up, lean, angle, speed) in new[] { (0.5f, 0f, 12f, 27f), (0.8f, 12f, 15f, 27f), (0.2f, -14f, 20f, 22f), (0f, 0f, 35f, 30f), (0f, 0f, 70f, 14f) }) tries.Add(($"hop into {g.Key}", m.i, s, 1, -2.6f, angle, speed, up, lean)); } }
        }
        // Aimed at the very tip of a wall, which is low there, a car needs a moment to be led past it.
        float Most(string what) => what.StartsWith("end") ? 0.4f : 0.1f;
        bool ok = true; var results = new List<(string What, float Through, float Time, float Shock, string Text)>();
        foreach (var t in tries)
        {
            int from = Math.Clamp(t.What.StartsWith("end") ? t.At - t.Way * 5 : t.At, 3, r.Count - 4); var wall = Drawn(t.What.StartsWith("end") ? t.Way > 0 ? t.At : t.At - 1 : t.At, t.Side)!.Value; var d = r.Dir[from]; var along = new Vector3(d.X, 0, d.Y) * t.Way; var outward = new Vector3(-d.Y, 0, d.X) * t.Side; float a = Mathf.DegToRad(t.Angle), side = r.Width[from] / 2 + wall.Off + wall.Thick / 2 + t.Off;
            if (t.What.StartsWith("hop")) side = Mathf.Max(side, -r.Width[from] / 2 + 1.2f);
            var way = along * Mathf.Cos(a) + outward * Mathf.Sin(a); var p = new Vector3(r.Pos[from].X, 0, r.Pos[from].Z) + outward * side; p.Y = Mathf.Max(world.GroundHeight(p.X, p.Z), r.Bridge[from] > 0 ? r.Pos[from].Y : -1e9f) + car.Sim.Spec.CgHeight + 0.05f + t.Up;
            var basis = Basis.LookingAt(way, Vector3.Up) * new Basis(Vector3.Back, Mathf.DegToRad(t.Lean)); car.Teleport(new Transform3D(basis, p), t.Speed); await Physics(); await Physics(); car.Sim.RequestGear(2);
            float worst = 0, time = 0, shock = 0;
            for (int k = 0; k < 240 * 1.5f; k++) { await Physics(); float through = Straddles(outline); if (through > 0.3f) time += 1 / 240f; worst = Mathf.Max(worst, through); shock = Mathf.Max(shock, car.Struck); }
            string text = $"{t.What} at {r.At(t.At):F0} m, side {t.Side}, way {t.Way}, {t.Off:F1} m beside it, {t.Angle:F0} deg, {t.Speed * 3.6f:F0} km/h, {t.Up:F1} m up: {worst:F2} m through for {time:F2} s, hit with {shock:F0} m/s"; results.Add((t.What, worst, time, shock, text)); if (trace && time > Most(t.What)) GD.Print("WALL " + text);
        }
        foreach (var g in results.GroupBy(x => x.What).OrderBy(g => g.Key))
        {
            int bad = g.Count(x => x.Time > Most(x.What)); ok &= bad == 0; GD.Print($"WALL {(bad == 0 ? "PASS" : "FAIL")}: {g.Key}, {g.Count()} tries: {bad} ride on it or stick through it, longest {g.Max(x => x.Time):F2} s; the wall takes {g.Max(x => x.Shock):F0} m/s at most");
        }
        return ok;
    }

    SignalAwaiter Physics() => ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
}
