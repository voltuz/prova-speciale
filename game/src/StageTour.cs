using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Started with "-- --tour folder --track name". Photographs a stage along the way, without driving it.</summary>
public partial class StageTour(StageWorld world, CarCamera camera, PlayerCar car, Hud hud, SkyLight sky, string folder) : Node
{
    public override void _Input(InputEvent e) => GetViewport().SetInputAsHandled(); // nobody at the keyboard or gamepad may open a menu over the pictures

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        camera.SetProcess(false);
        hud.Visible = false; car.Controls.Deaf = true;
        var r = world.Route; int n = 0;
        async Task Shot(string name)
        {
            for (int k = 0; k < 3; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Picture.Take(GetViewport()).SavePng($"{folder}/{name}.png");
        }
        var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--at");
        if (Array.IndexOf(args, "--crowd") is var c and >= 0) world.BuildCrowd(int.Parse(args[c + 1]));
        float[] places = at >= 0 ? [.. args[at + 1].Split(',').Select(float.Parse)] : [10, 330, 560, 690, 790, 925, 1010, 1250, 1540, 1830, 1960, 2215, 2480, 2640, 2800, 2960, 3230, 3480, 3700, 3870];
        if (Array.IndexOf(args, "--hours") is var h and >= 0)
        {
            // The same places at different hours, as the player sees them: from behind the car and from the driver's seat.
            camera.SetProcess(true); string rates = "";
            foreach (float m in places)
            {
                car.Teleport(world.PoseAt(r.IndexAt(m))); await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
                foreach (float hour in args[h + 1].Split(',').Select(float.Parse))
                    foreach (int view in new[] { 0, 2 })
                    {
                        sky.Set(hour); camera.View = view; camera.Snap(); for (int k = 0; k < 6; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        await Shot($"m{m:0000}_{(view == 0 ? "chase" : "seat")}_{hour:00.0}");
                        if (view == 2)
                        {
                            // How bright the road is ahead, out of 255, wherever it can be seen
                            var picture = Picture.Take(GetViewport()); var from = r.IndexAt(m); var road = new List<string>();
                            foreach (int far in new[] { 20, 40, 60, 90 })
                            {
                                float sum = 0; int count = 0;
                                foreach (float side in new[] { -1.2f, 0, 1.2f })
                                {
                                    int i = Math.Min(from + far / 2, r.Count - 1); var p = new Vector3(r.Pos[i].X - r.Dir[i].Y * side, r.Pos[i].Y + 0.05f, r.Pos[i].Z + r.Dir[i].X * side); if (camera.IsPositionBehind(p)) continue;
                                    var hit = car.GetWorld3D().DirectSpaceState.IntersectRay(new PhysicsRayQueryParameters3D { From = camera.GlobalPosition, To = p + Vector3.Up * 0.1f, Exclude = [car.GetRid()] }); if (hit.Count > 0) continue;
                                    var dot = (Vector2I)camera.UnprojectPosition(p); if (dot.X < 1 || dot.Y < 1 || dot.X >= picture.GetWidth() - 1 || dot.Y >= picture.GetHeight() - 1) continue;
                                    for (int x = -1; x < 2; x++) for (int y = -1; y < 2; y++) { sum += picture.GetPixel(dot.X + x, dot.Y + y).Luminance; count++; }
                                }
                                if (count > 0) road.Add($"{far} m {sum / count * 255:F0}");
                            }
                            rates += $"\nTOUR road at {m:F0} m, {RallySim.Daylight.Clock(hour)}: {string.Join(", ", road)}\nTOUR "; continue;
                        }
                        var clock = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 60; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        rates += $"{m:F0} m at {RallySim.Daylight.Clock(hour)}: {60 / clock.Elapsed.TotalSeconds:F0} fps{(sky.Open < 1 ? $" (sun or moon {sky.Open:P0} clear)" : "")}  ";
                    }
            }
            // Sun and moon themselves, wherever they stand
            camera.SetProcess(false); camera.Fov = 22; car.Cockpit.Visible = false; var from0 = car.GlobalPosition + Vector3.Up * 60;
            foreach (float hour in args[h + 1].Split(',').Select(float.Parse))
            {
                sky.Set(hour);
                foreach (var (name, way) in new[] { ("sun", sky.Now.Sun), ("moon", sky.Now.Moon) }) if (way.Y > -0.02f) { camera.LookAtFromPosition(from0, from0 + new Vector3(way.X, Mathf.Max(way.Y, 0.05f), way.Z), Vector3.Up); await Shot($"{name}_{hour:00.0}"); }
            }
            GD.Print($"TOUR {rates}"); GetTree().Quit(); return;
        }
        if (Array.IndexOf(args, "--tape") is var film and >= 0)
        {
            // A drive kept by "--check --replay --tape": each place as the car comes by, with its dust, from behind, from the seat and from beside the road.
            var tape = ReplayTape.Load(args[film + 1]); float Metres(float t) { var q = tape.At(t).Position; return r.At(r.Nearest(q.X, q.Z)); }
            if (args.Contains("--crash"))
            {
                // Sends the car off the road into the people at each place and photographs how they give it room: at once, later, and from the side.
                camera.SetProcess(false); var folk = world.Daring!; folk.SetProcess(false);
                foreach (float m in places)
                {
                    int i = r.IndexAt(m); var d = r.Dir[i]; var way = new Vector3(d.X, 0, d.Y).Rotated(Vector3.Up, -0.35f * (world.Land.Edge(i, 1) is "none" or "ditch" ? 1 : -1)); var here = world.OnGround(i, 0) + Vector3.Up * 0.45f; folk.Restart(); int picture = 0;
                    for (int f = 0; f < 60 * 9; f++)
                    {
                        bool drives = f < 45; if (drives) here += way * 12 / 60; here.Y = world.GroundHeight(here.X, here.Z) + 0.45f; var facing = Basis.LookingAt(way, Vector3.Up); folk.Step(1 / 60f, here, facing, drives ? way * 12 : Vector3.Zero); if (f is not (20 or 46 or 90 or 530)) continue;
                        car.Show(tape.At(0) with { Position = new(here.X, here.Y, here.Z), Rotation = facing.GetRotationQuaternion() is var q ? new(q.X, q.Y, q.Z, q.W) : default }); camera.Fov = 52; camera.LookAtFromPosition(here + new Vector3(d.X, 0, d.Y) * -11 + Vector3.Up * 6.5f, here + Vector3.Up * 0.5f, Vector3.Up); world.CrowdChanged();
                        for (int k = 0; k < 6; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Picture.Take(GetViewport()).SavePng($"{folder}/crash{m:0000}_{picture++}.png");
                    }
                }
                GetTree().Quit(); return;
            }
            if (args.Contains("--pace"))
            {
                // Plays the drive in real time and looks at every single frame: start with --disable-vsync in front of the "--".
                camera.SetProcess(true); camera.View = 0; car.Dust.Clear(); var times = new List<(float ms, float at)>(); var clock = System.Diagnostics.Stopwatch.StartNew(); double was = 0; Main.TidyUp(); int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2); long made = GC.GetTotalAllocatedBytes(); var paused = GC.GetTotalPauseDuration(); float from = 6, until = Mathf.Min(tape.Length - 1, from + 75);
                for (float t = from; t < until; t = from + (float)clock.Elapsed.TotalSeconds) { car.Show(tape.At(t)); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double now = clock.Elapsed.TotalMilliseconds; times.Add(((float)(now - was), Metres(t))); was = now; }
                var sorted = times.Skip(20).Select(f => f.ms).Order().ToArray(); var slow = times.Skip(20).OrderByDescending(f => f.ms).Take(8);
                GD.Print($"PACE {world.People} people, {sorted.Length} frames: half of them in {sorted[sorted.Length / 2]:F1} ms, 99% in {sorted[(int)(sorted.Length * 0.99)]:F1}, 99.9% in {sorted[(int)(sorted.Length * 0.999)]:F1}, slowest {sorted[^1]:F1}; {sorted.Count(f => f > 7)} over 7 ms, {sorted.Count(f => f > 16)} over 16; slowest at {string.Join(", ", slow.Select(f => $"{f.at:F0} m {f.ms:F0}"))}; memory cleaned up {GC.CollectionCount(0) - g0}/{GC.CollectionCount(1) - g1}/{GC.CollectionCount(2) - g2} times, {(GC.GetTotalPauseDuration() - paused).TotalMilliseconds:F0} ms in all, {(GC.GetTotalAllocatedBytes() - made) / 1e6:F0} MB made");
                GetTree().Quit(); return;
            }
            foreach (float m in places)
            {
                float t = 0; while (t < tape.Length - 1 && Metres(t) < m) t += 0.25f;
                foreach (int view in new[] { 0, CarCamera.Driver, 9 })
                {
                    camera.SetProcess(view != 9); if (view != 9) camera.View = view; car.Dust.Clear();
                    for (float now = Mathf.Max(0, t - 4.5f); now < t; now += 1 / 60f) { car.Show(tape.At(now)); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
                    if (view == 9) { var body = car.GlobalPosition; var way = car.Motion.Normalized(); camera.Fov = 48; camera.LookAtFromPosition(body + way * 9 + way.Cross(Vector3.Up) * 4.2f + Vector3.Up * 1.6f, body - way * 4 + Vector3.Up * 0.8f, Vector3.Up); }
                    await Shot($"film{m:0000}_{(view == 0 ? "chase" : view == 9 ? "side" : "seat")}");
                }
            }
            GetTree().Quit(); return;
        }
        if (args.Contains("--walls"))
        {
            // Walls, rails and bridges at these places close up: from the driver's height before and behind, from outside over the top, and from above.
            hud.Visible = false; car.Teleport(world.PoseAt(r.Count / 2)); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); car.Visible = false;
            foreach (float m in places) foreach (int s in new[] { -1, 1 })
            {
                int i = r.IndexAt(m); var d = new Vector3(r.Dir[i].X, 0, r.Dir[i].Y); var o = new Vector3(-d.Z, 0, d.X) * s; var p = new Vector3(r.Pos[i].X, r.Pos[i].Y, r.Pos[i].Z) + o * (r.Width[i] / 2 + 0.5f) + Vector3.Up * 0.5f; string name = $"wall{m:0000}{(s < 0 ? "L" : "R")}";
                camera.Fov = 58;
                foreach (var (tag, from) in new[] { ("before", p - d * 7 - o * 2 + Vector3.Up * 0.8f), ("behind", p + d * 7 - o * 2 + Vector3.Up * 0.8f), ("outside", p - d * 4 + o * 4 + Vector3.Up * 2.2f), ("above", p - d * 2 - o * 3 + Vector3.Up * 9) }) { camera.LookAtFromPosition(from, p, Vector3.Up); await Shot($"{name}_{tag}"); }
            }
            GetTree().Quit(); return;
        }
        foreach (float m in places)
        {
            int i = r.IndexAt(m); var d = new Vector3(r.Dir[i].X, 0, r.Dir[i].Y);
            car.Teleport(world.PoseAt(i + 4));
            var p = new Vector3(r.Pos[i].X, r.Pos[i].Y, r.Pos[i].Z);
            camera.Fov = 64;
            camera.LookAtFromPosition(p + Vector3.Up * 2.1f, p + d * 12 + Vector3.Up * (1.0f + 12 * (r.Pos[Math.Min(i + 8, r.Count - 1)].Y - r.Pos[i].Y) / 16), Vector3.Up);
            await Shot($"tour{n++:00}");
        }
        if (world.Id == "passo_del_falco") foreach (var (name, m, up, back, side) in new[] { ("air_village", 760f, 75f, 95f, 60f), ("air_hairpins", 2150f, 120f, 170f, -90f), ("air_gorge", 2812f, 26f, 48f, 58f), ("air_bridge", 940f, 14f, 6f, 52f) })
        {
            int i = r.IndexAt(m); var d = new Vector3(r.Dir[i].X, 0, r.Dir[i].Y); var p = new Vector3(r.Pos[i].X, r.Pos[i].Y, r.Pos[i].Z);
            camera.LookAtFromPosition(p - d * back + d.Cross(Vector3.Up) * side + Vector3.Up * up, p, Vector3.Up);
            await Shot(name);
        }
        // A close look at the people, high above everything else.
        foreach (bool summer in new[] { false, true })
        {
            var spot = new Vector3(0, summer ? 700 : 600, 0); world.LineUp(spot, summer);
            camera.Fov = 44; camera.LookAtFromPosition(spot + new Vector3(0, 3.6f, 14.5f), spot + new Vector3(0, 1.9f, -3), Vector3.Up);
            await Shot(summer ? "people_summer" : "people_alps");
        }
        // Real frame times at the heaviest places, chase camera height.
        string speeds = "";
        foreach (float m in new[] { 330f, 790f, 1250f, 2215f, 3480f })
        {
            int i = r.IndexAt(m); var p = world.PoseAt(i); camera.GlobalTransform = p.Translated(Vector3.Up * 1.6f); car.Teleport(world.PoseAt(i + 4));
            for (int k = 0; k < 15; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var watch = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 120; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            speeds += $"{m:F0} m: {120 / watch.Elapsed.TotalSeconds:F0} fps  ";
        }
        GD.Print($"TOUR frame rate {speeds}");
        GD.Print($"TOUR {n} pictures, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000}k triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draw calls");
        GetTree().Quit();
    }
}
