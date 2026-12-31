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
        GetTree().Quit(ok ? 0 : 1);
    }

    SignalAwaiter Physics() => ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
}
