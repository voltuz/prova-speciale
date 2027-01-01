using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Added to an automatic stage run by "--replay": opens the replay from the result like a player, watches all of the TV
/// broadcast and measures it, then tries the controls and the other cameras. With "--shots folder" it photographs every shot.
/// </summary>
public sealed class ReplayCheck(Main main, string? shots, bool trace)
{
    int _failed;
    void Expect(bool ok, string what) { if (!ok) _failed++; GD.Print($"CHECK {(ok ? "PASS" : "FAIL")}: replay, {what}"); }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Tap(Key k) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = d }); await Frames(2); } }
    async Task Photo(string name)
    {
        await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Picture.Take(main.GetViewport()).SaveJpg($"{shots}/{name}.jpg", 0.85f);
    }
    static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    public async Task<bool> Run()
    {
        for (int i = 0; i < 400 && main.Finish == null; i++) await Frames(1);
        await Frames(240);
        var car = main.Car; var tape = main.Run!.Tape; var world = main.Run.World; var stood = car.GlobalPosition; float clock = main.Run.Clock;
        RenderingServer.RenderLoopEnabled = true; // CheckRun turned it off for the lap
        main.Finish!.Pick("Watch"); await Tap(Key.Enter);
        if (main.Replaying is not { } r) { Expect(false, "it opens from the results"); return false; }
        Expect(r.Tv != null && main.Camera.View == Replay.TvView && !main.Finish.Visible, $"it opens from the results with the TV cameras on, put together in {r.Prepared:F0} ms; {tape.Length:F0} s of tape, {world.Crew(car.GetRid()).Count} cameramen");
        if (r.Tv == null) return false;

        // Watch all of it.
        var list = r.Tv.Shots; var frames = new int[list.Count]; var inside = new int[list.Count]; var clear = new int[list.Count]; var framing = new List<float>();
        float nearest = 99, lowest = 99, drift = 0, hardest = 0; int blocked = 0, open = 0, last = -1, wide = 0; double late = 0; int lampsWrong = 0; float feet = 0; var pressed = System.Numerics.Vector3.Zero; double started = main.Run.HourAt(0), after = main.Run.HourAt(tape.Length); CameraPose was = default; Vector2 turning = default; string where = "";
        var space = car.GetWorld3D().DirectSpaceState; var ray = new PhysicsRayQueryParameters3D { Exclude = [car.GetRid()] };
        var watch = System.Diagnostics.Stopwatch.StartNew(); r.Jump(0); var seenAt = new Dictionary<int, (int all, int seen)>(); int pictures = 0, crowded = 0; float extreme = 0, shown = 0, emptiest = 0, emptyAt = 0;
        // "--wav file" writes down everything that can be heard in the broadcast.
        var args = OS.GetCmdlineUserArgs(); string? wav = Array.IndexOf(args, "--wav") is var at and >= 0 ? args[at + 1] : null; var sound = new List<Vector2>(); var block = new Vector2[44100 / 60]; if (wav != null) r.Audio.ByHand();
        while (r.Time < tape.Length - 0.05f && r.Shot < list.Count)
        {
            await Frames(1); if (wav != null) { r.Audio.Render(block); sound.AddRange(block); }
            int s = r.Shot; var m = tape.At(r.Time); var eye = main.Camera.GlobalPosition; var e = main.Camera.GlobalRotation; var pose = new CameraPose(new(eye.X, eye.Y, eye.Z), e.Y, e.X, e.Z, main.Camera.Fov);
            late = Math.Max(late, Math.Abs(main.Sky.Hour - started - r.Time / 3600) * 3600); if (car.Lights.Mode != m.Lamps) lampsWrong++; feet = Mathf.Max(feet, (car.Pedals - m.Pedals).Length()); pressed = System.Numerics.Vector3.Max(pressed, m.Pedals);
            drift = Mathf.Max(drift, car.GlobalPosition.DistanceTo(V(m.Position))); float d = eye.DistanceTo(V(m.Position)), off = pose.OffCentre(m.Position); bool ok = off < 1;
            ray.From = eye; ray.To = V(m.Position) + Vector3.Up * 0.3f; bool view = space.IntersectRay(ray).Count == 0 && world.Clear(eye, ray.To, false); if (world.Daring is { } folk) { Vector2 from = new(eye.X, eye.Z), line = new Vector2(ray.To.X, ray.To.Z) - from; foreach (var q in folk.Runners) if (new Vector2(q.Where.X, q.Where.Z) - from is var w && w.Dot(line) / line.LengthSquared() is > 0 and < 0.97f and var t && (w - line * t).Length() < 0.25f && Mathf.Lerp(eye.Y, ray.To.Y, t) - q.Where.Y is > 0 and < 1.75f) { crowded++; view = false; break; } } frames[s]++; if (view) clear[s]++; if (ok && view) { inside[s]++; shown = r.Time; } else if (r.Time - shown > emptiest) { emptiest = r.Time - shown; emptyAt = r.Time; }
            if (list[s].Take.Seen((int)(r.Time / Editor.Beat))) { if (view) { open++; if (list[s].Take.Spot.Mount != Mount.Ground) framing.Add(off); } else blocked++; if (!ok && list[s].Take.Spot.Mount != Mount.Ground) wide++; }
            if (d < nearest) { nearest = d; where = $"shot {s}"; }
            lowest = Mathf.Min(lowest, eye.Y - world.GroundHeight(eye.X, eye.Z));
            if (s == last)
            {
                Vector2 now = new(Mathf.AngleDifference(was.Yaw, pose.Yaw) * 60, (pose.Pitch - was.Pitch) * 60); float jerk = (now - turning).Length() * 60; // rad/s²
                if (frames[s] > 3 && list[s].Take.Spot.Mount == Mount.Tripod) hardest = Mathf.Max(hardest, jerk); if (frames[s] > 3) extreme = Mathf.Max(extreme, now.Length()); turning = now;
            }
            else turning = default;
            if (trace && s is > 5 and < 12 && frames[s] % 12 == 1) GD.Print($"FRAME {s} {r.Time:F1} s: {d:F0} m, off centre {off:F2}, zoom {pose.Fov:F1} deg, turning {Mathf.RadToDeg(turning.X):F0} deg/s, {(view ? "clear" : "hidden")}");
            was = pose; last = s;
            int i = world.Route.Nearest(m.Position.X, m.Position.Z);
            for (int k = 0; k < world.Route.Notes.Count; k++) { var n = world.Route.Notes[k]; if (n.Severity <= 5 && world.Route.At(i) > n.At && world.Route.At(i) < n.At + n.Length) { var (a, b) = seenAt.GetValueOrDefault(k); seenAt[k] = (a + 1, b + (ok && view ? 1 : 0)); } }
            if (shots != null) { float into = r.Time - list[s].From, length = list[s].To - list[s].From; int want = into > length - 0.35f ? 3 : into > length * 0.5f ? 2 : into > 0.4f ? 1 : 0; if (want > pictures % 10 || pictures / 10 != s) { if (pictures / 10 != s) { pictures = s * 10; if (want == 0) continue; } pictures = s * 10 + want; await Photo($"tv{s:00}_{want}"); } }
        }
        if (wav != null)
        {
            using var w = new BinaryWriter(File.Create(wav)); int bytes = sound.Count * 4;
            w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(44100); w.Write(44100 * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
            foreach (var f in sound) { w.Write((short)(Mathf.Clamp(f.X, -1, 1) * 32000)); w.Write((short)(Mathf.Clamp(f.Y, -1, 1) * 32000)); }
        }
        Expect(late < 0.1 && lampsWrong < 3 && Math.Abs(started - main.Run.Hour) < 0.01, $"the sky shows the hour of the drive, from {Daylight.Clock((float)started)} to {Daylight.Clock((float)after)}, at most {late:F2} s off, with the headlights as they were: {(tape[tape.Count / 2].Lamps > 0 ? "on" : "off")}");
        float[] lengths = [.. list.Select(s => Mathf.Min(s.To, tape.Length) - s.From)]; int total = frames.Sum();
        if (trace) GD.Print($"BREAKS {string.Join(" ", tape.Breaks.Select(b => $"{b / (float)ReplayTape.Rate:F2}"))}");
        if (trace) for (int s = 0; s < list.Count; s++) { var p = list[s].Take.Spot; GD.Print($"SHOT {s} {list[s].From:F1} s, {lengths[s]:F1} s long, {p.Mount} at {world.Route.At(p.Index):F0} m, {world.Route.Side(p.Index, p.Eye.X, p.Eye.Z):F1} m aside, {p.Eye.Y - world.Route.Pos[p.Index].Y:F1} m up, in view {100f * inside[s] / Math.Max(1, frames[s]):F0}%, clear {100f * clear[s] / Math.Max(1, frames[s]):F0}%"); }
        var corners = seenAt.Values.Where(v => v.all > 5).ToArray(); int caught = corners.Count(v => v.seen > v.all * 0.6f);
        Expect(crowded < total * 0.06f, $"people in the road stand before the car {100f * crowded / total:F1}% of the time"); int poorest = Enumerable.Range(0, list.Count).MinBy(s => (float)inside[s] / Math.Max(1, frames[s])); float poor = 100f * inside[poorest] / Math.Max(1, frames[poorest]);
        Expect(emptiest < 1 && poor > 45, $"the picture is never without the car for more than {emptiest:F1} s (at {emptyAt:F0} s), and even the worst shot, number {poorest}, shows it {poor:F0}% of the time");
        int people = list.Select(s => s.Take.Spot).Distinct().Count();
        Expect(lengths.Average() is > 3.5f and < 8.5f && lengths.Max() < 12.5f && lengths.SkipLast(1).Min() > 1.2f, $"{list.Count} shots by {people} cameramen, {lengths.Min():F1} to {lengths.Max():F1} s long, {lengths.Average():F1} s on average");
        int row = 0, longest = 0, left = list.Count(s => s.Take.Spot.Side < 0); for (int s = 0; s < list.Count; s++) longest = Math.Max(longest, row = s > 0 && list[s].Take.Spot.Side == list[s - 1].Take.Spot.Side ? row + 1 : 1);
        Expect(longest <= Editor.SameSide && left > list.Count * 0.35f && left < list.Count * 0.65f, $"the cameras change sides: {left} shots from the left of the road, {list.Count - left} from the right, at most {longest} in a row from one side");
        Expect(inside.Sum() > total * 0.86f, $"the car is in the picture {100f * inside.Sum() / total:F0}% of the time; followed but lost {100f * wide / total:F1}%");
        if (world.Dark > 0.3f && world.Crowd > 0) Expect(world.Flashed > world.Photographers * 0.5f, $"{world.Flashed} flashes went off along the stage, from {world.Photographers} people with cameras");
        framing.Sort(); float Off(float share) => framing[(int)(share * (framing.Count - 1))];
        Expect(Off(0.5f) < 0.10f && Off(0.9f) < 0.25f && Off(0.99f) < 0.6f, $"the car sits near the middle: half of the time within {Off(0.5f):P0} of the way to the edge, 90% within {Off(0.9f):P0}, 99% within {Off(0.99f):P0}");
        Expect(blocked < (open + blocked) * 0.05f, $"something hides it in {100f * blocked / Math.Max(1, open + blocked):F1}% of what was planned as a clear view");
        Expect(caught >= corners.Length * 0.85f, $"{caught} of {corners.Length} bends are shown");
        Expect(nearest > 1.9f && lowest > 0.25f, $"the car never comes closer than {nearest:F1} m to a camera ({where}), and none is less than {lowest:F2} m above the ground");
        Expect(hardest < 60 && extreme < 7, $"tripods turn smoothly, at most {hardest:F0} rad/s² sudden, fastest pan {Mathf.RadToDeg(extreme):F0} deg/s");
        Expect(drift < 0.02f && total > 100, $"the car is where it was, within {drift * 100:F1} cm; watched {total} frames in {watch.Elapsed.TotalSeconds:F0} s");

        Expect(feet < 0.1f && pressed is { X: > 0.9f, Y: > 0.3f, Z: > 0.9f }, $"the pedals move as they did, up to {pressed.X:F2} throttle, {pressed.Y:F2} brake and {pressed.Z:F2} clutch");
        // Controls and the other cameras
        await Frames(30); bool waits = r.Paused; await Tap(Key.Enter); await Frames(3); bool again = !r.Paused && r.Time < 1;
        await Tap(Key.Right); await Tap(Key.Right); bool skipped = r.Time is > 9.5f and < 11.5f; await Tap(Key.Space); float held = r.Time; await Frames(20); bool still = r.Paused && r.Time == held;
        Expect(waits && again && skipped && still, $"it stops at the end and plays again; skipping and pausing work ({waits} {again} {skipped} {still})");
        await Tap(Key.Space); string views = ""; bool fine = true;
        int[] order = [0, 1, CarCamera.Driver, CarCamera.Close, Replay.TvView];
        for (int k = 0; k < order.Length; k++)
        {
            await Tap(Key.C); await Frames(40); int v = main.Camera.View; views += $" {v}"; float away = main.Camera.GlobalPosition.DistanceTo(car.GlobalPosition);
            bool seated = v is CarCamera.Driver or CarCamera.Close; fine &= v == order[k] && (v == Replay.TvView || away < (seated ? 2 : 10)) && car.Cockpit.Visible == seated && main.Camera.Fov is > 3 and < 90 && (!seated || Mathf.Abs(car.Cockpit.ShownRpm - car.Sim.Rpm) < 900);
            if (shots != null) await Photo($"view{v}");
        }
        Expect(fine, $"the camera button goes round all five views:{views}");
        await Tap(Key.C); await Tap(Key.Escape); await Frames(60);
        Expect(main.Replaying == null && main.Finish.Visible && main.Camera.View == 0 && car.GlobalPosition.DistanceTo(tape.Count > 0 ? V(tape[tape.Count - 1].Position) : stood) < 0.5f && car.LinearVelocity.Length() < 0.5f && main.Run.Clock == clock && !main.GetTree().Paused, "Esc leads back to the results, with the car where it stopped and the old camera");
        main.Finish.Pick("Drive"); await Tap(Key.Enter); await Frames(30);
        Expect(main.Run.State is StageRun.Phase.Waiting or StageRun.Phase.Countdown && !car.Replaying && car.GlobalPosition.DistanceTo(world.StartPose.Origin) < 1.5f, "and the stage can be driven again");
        return _failed == 0;
    }
}
