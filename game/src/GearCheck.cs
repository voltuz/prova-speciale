using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-gears --track name [--car car] [--seed n] [--keys] [--trace]". HardDriver attacks a whole stage in the real engine, with its hills, trees and walls,
/// then climbs back to the road from below at several places, and GearWatch judges the automatic gearbox.
/// </summary>
public partial class GearCheck(StageWorld world, PlayerCar car, Controls controls) : Node
{
    static System.Numerics.Vector3 V(Vector3 v) => new(v.X, v.Y, v.Z);
    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs(); var r = world.Route; bool trace = args.Contains("--trace"), keys = args.Contains("--keys"); int seed = Array.IndexOf(args, "--seed") is var q and >= 0 ? int.Parse(args[q + 1]) : 1;
        car.Fit(r.File.Surface); car.Teleport(world.StartPose); world.BuildCrowd(0); var driver = new HardDriver(r, seed, keys); var watch = new GearWatch(); bool climbing = false, ended = false, good = true; float time = 0, limit = r.Length / 7; int lost = 0; const float Dt = 1 / 240f;
        controls.AutoDriver = v =>
        {
            time += Dt; if (ended) return new CarInput { Brake = 0.3f };
            var input = driver.Drive(Dt, v, V(car.GlobalPosition), V(-car.GlobalBasis.Z)); watch.Step(Dt, v, input, car.LinearVelocity.Length(), r.At(driver.Index), driver.Away || climbing); return input;
        };
        for (int i = 0; i < 20; i++) await Physics();
        while (time < limit && driver.Index < r.FinishIndex)
        {
            await Physics(); if (!driver.Lost && car.GlobalBasis.Y.Y > 0.2f) continue;
            lost++; car.Teleport(world.PoseAt(Math.Min(driver.Index + 3, r.FinishIndex - 5))); await Physics(); await Physics(); driver.Placed(); watch.Placed(car.Sim);
        }
        float stage = watch.Time, km = r.At(driver.Index) / 1000; Report("STAGE", watch, km, $"{km:F1} km in {stage:F0} s, off the road {driver.Trips} times, {driver.Reversed} times backwards, {lost} times reset");

        // From below back up to the road: standing, and arriving with some speed.
        var up = new GearWatch(); int hills = 0, home = 0; var free = car.GetWorld3D().DirectSpaceState; climbing = true;
        for (int i = r.StartIndex + 15; i < r.FinishIndex - 20 && hills < 12; i += 9)
            foreach (int s in new[] { -1, 1 })
            {
                if (world.Land.Edge(i, s) is not ("none" or "ditch" or "bank") || r.Bridge[i] > 0 || r.Bridge[i + 6] > 0) continue; var d = r.Dir[i]; var p = r.Pos[i]; var outward = new Vector3(-d.Y, 0, d.X) * s; float half = r.Width[i] / 2, far = half + 13; var foot = new Vector3(p.X, 0, p.Z) + outward * far; if (world.Land.Nearest(foot.X, foot.Z).distance < far - 1.5f) continue;
                float H(float o) { var g = new Vector3(p.X, 0, p.Z) + outward * o; return world.GroundHeight(g.X, g.Z); } float rise = (H(half + 1) - H(far)) / 12; if (rise is < 0.14f or > 0.42f || Enumerable.Range(0, 6).Any(k => H(half + 1 + k * 2) - H(half + 3 + k * 2) > 1.3f)) continue;
                var way = (-outward + new Vector3(d.X, 0, d.Y) * 0.5f).Normalized(); foot.Y = H(far) + car.Sim.Spec.CgHeight + 0.15f; if (free.IntersectRay(PhysicsRayQueryParameters3D.Create(foot + Vector3.Up * 0.4f, new Vector3(p.X, p.Y + 0.9f, p.Z) + outward * half, 0xffffffff, [car.GetRid()])).Count > 0) continue;
                hills++; float speed = hills % 3 == 0 ? 11 : hills % 3 == 1 ? 0 : 5; car.Teleport(new Transform3D(Basis.LookingAt(way + Vector3.Up * rise * 0.9f, Vector3.Up), foot), speed); await Physics(); await Physics(); driver.Placed(); up.Placed(car.Sim); if (speed > 8) car.Sim.RequestGear(2);
                watch = up; float until = time + 9, onRoad = 0; while (time < until && onRoad < 1.5f) { await Physics(); if (!driver.Away) onRoad += 1 / 240f; } if (onRoad >= 1.5f) home++;
                if (trace) GD.Print($"  hill {hills} at {r.At(i):F0} m, {rise:P0} steep, from {speed * 3.6f:F0} km/h: {(onRoad >= 1.5f ? "back on the road" : "not back")} after {time - until + 9:F1} s"); break;
            }
        ended = true; Report("HILLS", up, Math.Max(hills, 1), $"{hills} climbs back to the road, {home} got there");
        GetTree().Quit(good ? 0 : 1);

        void Report(string what, GearWatch w, float per, string about)
        {
            // Now and then the driver himself changes his mind. More than this is the gearbox.
            bool fine = w.Hunted.Count <= (what == "HILLS" ? 2 : 6) && w.Bogged.Count <= 2; good &= fine;
            GD.Print($"GEARS {(fine ? "" : "FAIL ")}{what} {car.Info.Id,-8} {r.File.Name,-18} {(keys ? "keys" : "pad "),-4} {seed}: {about}; {w.Changes.Count} changes, {w.Hunted.Count} hunting ({w.Hunted.Count(c => c.Away)} off the road), {w.Bogged.Count} times without power ({w.Weak:F0} s of {w.Flat:F0} s flat out, longest {w.Bogged.Select(b => b.seconds).DefaultIfEmpty().Max():F1} s), {w.Howled.Count} times howling ({w.Loud:F0} s), {w.Short} short stays");
            if (!trace) return;
            foreach (var c in w.Changes) GD.Print($"  {c.Time,6:F1} s {c.At,5:F0} m  {c.From}-{c.To}  {c.Kmh,4:F0} km/h {c.Rpm,5:F0} rpm gas {c.Gas:F1} brake {c.Brake:F1} slide {c.Slide,4:F0}{(c.Away ? " off road" : "")}{(w.Hunted.Contains(c) ? "  <- HUNTING" : "")}");
            foreach (var b in w.Bogged) GD.Print($"  NO POWER at {b.at:F0} m: gear {b.gear}, {b.kmh:F0} km/h, {b.seconds:F1} s{(b.away ? ", off the road" : "")}"); foreach (var b in w.Howled) GD.Print($"  HOWLING at {b.at:F0} m: gear {b.gear}, {b.kmh:F0} km/h, {b.seconds:F1} s{(b.away ? ", off the road" : "")}");
        }
    }
    async Task Physics() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
}
