using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Automatic check, started with "-- --check". Drives a lap of the loop inside the real engine and reports problems.
/// With "--shots folder" it also saves pictures.
/// </summary>
public partial class CheckRun(Main main, PlayerCar car, World area, Controls controls, CarCamera camera, Hud hud, Menu menu, StageRun? run) : Node
{
    float MaxTime => run == null ? 150 : 330 * Math.Max(1, run.World.Route.Length / 4000);
    int Goal => run == null ? area.Count : ((StageWorld)area).Route.FinishIndex - _start;
    readonly Dictionary<Surface, float> _top = [];
    readonly SteeringFilter _filter = new();
    float _time, _air, _maxAir, _worstTilt = 1, _maxOff, _slowest = 99;
    int _start = -1, _last, _progress, _shot;
    string? _shots;
    int _runs;
    float _lastRun;
    bool _trace;
    float _nextTrace;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        int i = Array.IndexOf(args, "--shots");
        if (i >= 0 && i + 1 < args.Length) _shots = args[i + 1];
        _trace = args.Contains("--trace");
        if (args.Contains("--replay")) RenderingServer.RenderLoopEnabled = false; // only the replay is worth looking at
        hud.Telemetry = run == null || _shots != null; // drawing it takes time, and the laps of the test area try it often enough
        int fit = Array.IndexOf(args, "--tyres");
        if (fit >= 0 && fit + 1 < args.Length) { car.Fit(args[fit + 1]); car.Teleport(area.StartPose); }
        controls.AutoDriver = Drive;
        // The laps of the test area also listen to the engine at the pace of the check, so its flames come when they should.
        if (run == null && !_shotsOnly) { _audio = (CarAudio)main.FindChild("CarAudio", true, false); _audio.ByHand(); }
        // "--tape file" keeps the drive, and once the file is there goes straight to the replay.
        if (Array.IndexOf(args, "--tape") is var tape and >= 0 && run != null && File.Exists(args[tape + 1]))
        {
            SetProcess(false); controls.AutoDriver = null;
            Callable.From((Action)(async () => { for (int k = 0; k < 10; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); run.Finished(ReplayTape.Load(args[tape + 1])); GetTree().Quit(await new ReplayCheck(main, _shots, _trace).Run() ? 0 : 1); })).CallDeferred();
        }
        // Headless there is nothing to look at, so run faster than real time.
        if (DisplayServer.GetName() == "headless") Engine.TimeScale = 1;
    }

    float _flapLow = 9, _flapHigh = -9; readonly double[] _flapSum = new double[2]; readonly int[] _flapCount = new int[2]; bool _flapsWrong;
    void WatchFlaps()
    {
        for (int k = 0; k < 4; k++) if (car.Model.Flaps.All[k] is { } f) { float away = f.Lower - car.Model.Flaps.Rests[k]; _flapLow = Mathf.Min(_flapLow, away); _flapHigh = Mathf.Max(_flapHigh, away); float speed = car.Motion.Length(); int pace = speed < 8 ? 0 : speed > 20 ? 1 : -1; if (pace >= 0) { _flapSum[pace] += away; _flapCount[pace]++; } _flapsWrong |= !float.IsFinite(f.Upper + f.Lower + f.Sway + f.Twist); }
    }
    CarAudio? _audio; readonly Vector2[] _heard = new Vector2[44100 / 60]; bool _shotsOnly => DisplayServer.GetName() != "headless";

    string _plants = "";
    bool _plantsBad;
    /// <summary>Drops a ray on every plant near the road and compares its foot with the real ground.</summary>
    void CheckPlants(StageWorld stage)
    {
        var space = car.GetWorld3D().DirectSpaceState; int n = 0, floating = 0, buried = 0; float worst = 0; Vector3 where = default;
        foreach (var p in stage.Planted)
        {
            if (stage.Land.Nearest(p.X, p.Z).distance > 16) continue;
            var hit = space.IntersectRay(new PhysicsRayQueryParameters3D { From = p + Vector3.Up * 2.5f, To = p + Vector3.Down * 6, Exclude = [car.GetRid()] });
            if (hit.Count == 0 || !stage.Surfaces.ContainsKey((Rid)hit["rid"])) continue; // a wall or a block stands there
            float gap = p.Y - ((Vector3)hit["position"]).Y; n++;
            if (gap > 0.10f) floating++; else if (gap < -0.35f) buried++;
            if (_trace && Mathf.Abs(gap) > 0.12f) GD.Print($"PLANT {gap:F2} at {stage.Route.At(stage.Land.Nearest(p.X, p.Z).index):F0} m, {stage.Land.Nearest(p.X, p.Z).distance:F1} m out");
            if (Mathf.Abs(gap) > Mathf.Abs(worst)) { worst = gap; where = p; }
        }
        _plants = $", {n} plants: {floating} floating, {buried} buried, worst {worst:F2} m at {stage.Route.At(stage.Land.Nearest(where.X, where.Z).index):F0} m";
        _plantsBad = floating + buried > n / 200;
        // Where the co-driver says "cut", two wheels must fit beside the asphalt without hitting anything or falling into a hole.
        int cuts = 0; var ball = new SphereShape3D { Radius = 0.35f };
        foreach (var c in stage.Route.Calls) if (c.Words.Contains("cut"))
        {
            cuts++; int side = c.Right ? 1 : -1;
            for (float at = c.At + c.Length * 0.25f; at < c.At + c.Length * 0.8f; at += 2)
            {
                int i = stage.Route.IndexAt(at); var p = stage.Route.Pos[i]; var d = stage.Route.Dir[i]; float half = stage.Route.Width[i] / 2, off = side * (half + 0.7f);
                var spot = new Vector3(p.X - d.Y * off, 0, p.Z + d.X * off); float ground = stage.GroundHeight(spot.X, spot.Z), edge = p.Y + stage.Route.Shape(i * StageRoute.Step, side * half, half, stage.Route.Bank[i], stage.Route.Rough[i]);
                var hits = space.IntersectShape(new PhysicsShapeQueryParameters3D { Shape = ball, Transform = new(Basis.Identity, spot with { Y = ground + 0.75f }), Exclude = [car.GetRid()] });
                if (hits.Count == 0 && Mathf.Abs(ground - edge) < 0.35f) continue;
                _plants += $"; can't cut at {at:F0} m ({(hits.Count > 0 ? "something in the way" : $"ground {ground - edge:F2} m off")})"; _plantsBad = true; break;
            }
        }
        _plants += $"; {cuts} cuts free"; if (stage.Homeless.Count > 0) { _plants += $"; no room for {string.Join(", ", stage.Homeless)}"; _plantsBad = true; }

        // Spectators: feet on the ground, nobody on the road, at every crowd size.
        int before = stage.Crowd; string crowd = "";
        for (int level = 0; level < StageWorld.CrowdLevels.Length; level++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew(); stage.BuildCrowd(level); int air = 0, road = 0;
            foreach (var p in stage.Standing)
            {
                var hit = space.IntersectRay(new PhysicsRayQueryParameters3D { From = p + Vector3.Up * 2.5f, To = p + Vector3.Down * 6, Exclude = [car.GetRid()] });
                if (hit.Count > 0 && stage.Surfaces.ContainsKey((Rid)hit["rid"]) && Mathf.Abs(p.Y - ((Vector3)hit["position"]).Y) > 0.15f) { air++; if (_trace && level == 2) GD.Print($"PERSON {p.Y - ((Vector3)hit["position"]).Y:F2} at {stage.Route.At(stage.Land.Nearest(p.X, p.Z).index):F0} m, side {stage.Route.Side(stage.Land.Nearest(p.X, p.Z).index, p.X, p.Z):F1}, bend {1 / stage.Route.Curve[stage.Land.Nearest(p.X, p.Z).index]:F0} m, on {stage.Surfaces[(Rid)hit["rid"]]}"); }
                var (i, d) = stage.Land.Nearest(p.X, p.Z); if (d < stage.Route.Width[i] / 2 + 2.4f) road++;
            }
            crowd += $" {StageWorld.CrowdLevels[level]} {stage.People} ({watch.ElapsedMilliseconds} ms)"; _plantsBad |= air > Math.Max(3, stage.People / 100) || road > 0 || (level > 0 && stage.People < 30);
            crowd += $" with {stage.Photographers} cameras and {stage.Fires} flares and smokes"; _plantsBad |= stage.Fires * 1.5f > stage.Photographers || level > 0 && stage.Fires == 0;
            if (air + road > 0) crowd += $" [{air} not on the ground, {road} on the road]";
        }
        stage.BuildCrowd(before);

        // The daring ones against a driver who aims at them, slow, fast and flat out. Nobody may be touched.
        bool whole = OS.GetCmdlineUserArgs().Contains("--spectators"); foreach (int size in whole ? new[] { before, 4 } : [before]) { stage.BuildCrowd(size);
        var daring = stage.Daring!; daring.KeepAwake = true; var route = stage.Route; string aimed = "";
        foreach (float v in size == 4 ? new[] { 9f, 25f, 50f } : new[] { 6f, 25f, 40f, 55f })
        {
            daring.Restart(); float side = 0, drift = 0, s = 0, end = size == 4 ? Mathf.Min(route.FinishIndex * StageRoute.Step, v < 20 ? 1500 : 4000) : route.FinishIndex * StageRoute.Step; int steps = 0; var took = System.Diagnostics.Stopwatch.StartNew(); // Group B is the same all along
            for (; s < end; s += v / 60, steps++)
            {
                int i = Math.Clamp((int)(s / StageRoute.Step), 0, route.Count - 2); float t = s / StageRoute.Step - i; var d = new Vector3(route.Dir[i].X, 0, route.Dir[i].Y); var right = new Vector3(-d.Z, 0, d.X);
                var next = daring.Runners.Where(r => !r.Passed && r.At_m > route.At(i) + 2).MinBy(r => r.At_m); // steer at whoever is next, wherever they run
                float aim = next == null ? 0 : Mathf.Clamp(route.Side(next.Index, next.Where.X, next.Where.Z), -5, 5); float held = side; drift = Mathf.MoveToward(drift, Mathf.Clamp((aim - side) * 2, -Mathf.Min(4, v * 0.35f), Mathf.Min(4, v * 0.35f)), 9f / 60); side += drift / 60; var go = (d * v + right * drift).Normalized(); // as a car swerves, not as a chess piece
                var a = route.Pos[i]; var b = route.Pos[i + 1]; var at = new Vector3(Mathf.Lerp(a.X, b.X, t), Mathf.Lerp(a.Y, b.Y, t) + 0.45f, Mathf.Lerp(a.Z, b.Z, t)) + right * side;
                if (Mathf.Abs(side) > route.Width[i] / 2 - 1.2f && daring.Between(at - right * side, at + right * Mathf.Sign(side) * 1.1f)) { side = Mathf.MoveToward(held, 0, 6f / 60); drift = 0; at += right * (side - held); } // no car gets through a wall
                daring.Step(1 / 60f, at, Basis.LookingAt(go, Vector3.Up), go * v);
            }
            float closest = daring.Runners.Min(r => r.Closest); int still = daring.Runners.Count(r => !r.Ran && !r.Bystander && r.Index * StageRoute.Step < end - 30), moved = daring.Runners.Count(r => r.Jump > 0.25f);
            aimed += $" at {v * 3.6f:F0} km/h {closest:F2} m, {moved} teleported ({took.Elapsed.TotalMilliseconds / steps:F2} ms a step),"; _plantsBad |= closest < 0.2f || still > 0 || moved > 3 + daring.Runners.Count / 30; if (still > 0) aimed += $" ({still} never moved)";
        }
        // And against one who leaves the road after them, on either side, as far as the ground lets a car go.
        foreach (float v in !whole ? [] : size == 4 ? new[] { 8f, 25f } : new[] { 5f, 10f, 20f, 32f })
        {
            daring.Restart(); float far = 0, high = 0, steep = 0, near = 99; int jumped = 0, kept = 0, asleep = 0; var all = daring.Runners.Where(r => !r.Bystander).ToArray(); var fled = all.Where((_, k) => k % Math.Max(1, all.Length / (size == 4 ? 14 : 24)) == 0).ToArray();
            foreach (var r in fled)
            {

                daring.Restart(); int i = Math.Max(r.Index - (int)(v * 2.2f / StageRoute.Step), 2); var d = route.Dir[i]; var from = route.Pos[i]; var at = new Vector3(from.X, from.Y + 0.45f, from.Z); var way = new Vector3(d.X, 0, d.Y);
                for (float t = 0; t < 2.2f + 25 / v; t += 1 / 60f)
                {
                    // It turns toward them as fast as a sliding car might, and goes on into the meadow.
                    var to = r.Where - at; to.Y = 0; if (to.Length() > 2 && to.Dot(way) > 0) { float turn = Mathf.Clamp(way.SignedAngleTo(to, Vector3.Up), -Mathf.Min(0.9f, 9 / v) / 60, Mathf.Min(0.9f, 9 / v) / 60); way = way.Rotated(Vector3.Up, turn).Normalized(); }
                    var was = at; at += way * v / 60; if (daring.Between(was, at)) break; at.Y = stage.GroundHeight(at.X, at.Z) + 0.45f; if (stage.Land.Nearest(at.X, at.Z) is var (road, off) && off > route.Width[road] / 2 + 12) break; daring.Step(1 / 60f, at, Basis.LookingAt(way, Vector3.Up), way * v);
                    var beside = way.Cross(Vector3.Up); if (stage.Sleeping(at, 2.6f).Any(q => q.At.Origin - at is var e && Mathf.Abs(e.Dot(beside)) < 0.95f && e.Dot(way) is > -1.7f and < 2.3f && Mathf.Abs(e.Y) < 1.5f)) asleep++;
                }
                foreach (var q in daring.Runners) { far = Mathf.Max(far, q.Far); high = Mathf.Max(high, q.High); steep = Mathf.Max(steep, q.Steep); near = Mathf.Min(near, q.Closest); if (q.Jump > 0.25f) jumped++; if (q.TooFar) { kept++; if (_trace) GD.Print($"FAR {q.Far:F1} m out (stands {Mathf.Abs(route.Side(q.Index, q.Rest.X, q.Rest.Z)) - route.Width[q.Index] / 2:F1}), {q.High:F1} m high (stands {q.Rest.Y - route.Pos[q.Index].Y:F1}), leapt {q.Leapt} at {q.At_m:F0} m, bystander {q.Bystander}"); } }
            }
            aimed += $"; chased off the road at {v * 3.6f:F0} km/h {near:F2} m, {jumped} teleported, up to {far:F1} m beside the road, {high:F1} m above or below it, ground up to {steep:P0} steep, {kept} ran too far, {asleep} moments in someone who never woke up";
            _plantsBad |= kept > 2 || jumped > (size == 4 ? 10 : 4) || asleep > 0 || near < 0.2f;
        }
        // A car that leaves the road among people, hits something, stands there for a while and drives back: they must give it room, and its way to the road.
        if (whole && stage.Standing.Count > 0)
        {
            int crashes = 0, close0 = 0, close1 = 0, walled = 0, woken = 0, jumped = 0, back = 0; float near = 99; var line = stage.Standing.Where(p => stage.Land.Nearest(p.X, p.Z) is var (i, d) && d - route.Width[i] / 2 < 5 && i > 60 && i < route.FinishIndex - 40).ToArray();
            for (int k = 0; k < 16 && line.Length > 0; k++)
            {
                var aimAt = line[(int)((k + 0.5f) / 16 * line.Length)]; int i = stage.Land.Nearest(aimAt.X, aimAt.Z).index - 9; daring.Restart(); var d = route.Dir[i]; var at = stage.OnGround(i, 0) + Vector3.Up * 0.45f; var way = new Vector3(d.X, 0, d.Y); var path = new List<Vector3>();
                void Go(Vector3 velocity) { at.Y = stage.GroundHeight(at.X, at.Z) + 0.45f; daring.Step(1 / 60f, at, Basis.LookingAt(way, Vector3.Up), velocity); }
                for (float t = 0; t < 3; t += 1 / 60f)
                {
                    var to = aimAt - at; to.Y = 0; if (to.Length() > 2 && to.Dot(way) > 0) way = way.Rotated(Vector3.Up, Mathf.Clamp(way.SignedAngleTo(to, Vector3.Up), -0.9f / 60, 0.9f / 60)).Normalized();
                    var next = at + way * 14 / 60; var (road, off) = stage.Land.Nearest(next.X, next.Z); if (daring.Between(at, next + way * 2.3f) || off > route.Width[road] / 2 + 2.2f) break; path.Add(at); at = next; Go(way * 14);
                }
                int Crowd() => daring.Runners.Count(r => daring.InTheRoom(r.Where) > 0.6f && !daring.Between(at, r.Where)) + stage.Sleeping(at, 13).Count(q => daring.InTheRoom(q.At.Origin) > 0.6f && !daring.Between(at, q.At.Origin));
                Go(Vector3.Zero); if (!daring.Stranded) continue; crashes++; close0 += Crowd(); for (int f = 0; f < 420; f++) Go(Vector3.Zero); int left = Crowd(); close1 += left; if (left > 2 && _trace) GD.Print($"CRASH {left} too close at {route.At(i):F0} m");
                var behind = stage.Sleeping(at, 13).Count(q => daring.Between(at, q.At.Origin)); walled += behind; woken += daring.Runners.Count(r => r.Bystander && r.Ran && r.Rest.DistanceTo(at) < 12 && daring.Between(at, r.Rest) && Deep(r.Rest)); bool Deep(Vector3 p) { int q = route.Nearest(p.X, p.Z), s = route.Side(q, p.X, p.Z) < 0 ? -1 : 1; return Enumerable.Range(q - 4, 8).All(j => stage.Walls!.At(j, s) is { End: false }); } // beside its end they may run, a car can come round
                for (int q = path.Count - 1; q > 0; q--) for (int f = 0; f < 4; f++) { var was = at; at = path[q].Lerp(path[q - 1], f / 4f); Go((at - was) * 60); } // backwards, the way it came
                near = Mathf.Min(near, daring.Runners.Min(r => r.Closest)); jumped += daring.Runners.Count(r => r.Jump > 0.25f);
                way = new(d.X, 0, d.Y); for (int f = 0; f < 90; f++) { at += way * 12 / 60; Go(way * 12); } if (!daring.Stranded) back++;
            }
            aimed += $"; {crashes} crashes among people: {close0} stood in the car's way, {close1} after 7 s, {near:F2} m from it as it went back, {jumped} teleported, {walled} stayed calm behind walls, {woken} did not, {back} times all was over afterwards"; _plantsBad |= crashes < 6 || close1 > Math.Max(6, close0 / 8) || near < 0.2f || jumped > 4 || woken > 0;
        }
        daring.Restart(); daring.KeepAwake = false;
        _plants += $"; {StageWorld.CrowdLevels[size]}: {daring.Runners.Count(r => !r.Bystander)} in the road, closest call with a car aiming at them:{aimed}";
        }
        stage.BuildCrowd(before);
        _plants += $"; spectators:{crowd}";
    }

    CarInput Drive(Vehicle v)
    {
        const float dt = 1f / 240;
        var p3 = car.GlobalPosition; var p = new Vector2(p3.X, p3.Z);
        if (_plants == "" && area is StageWorld stage) CheckPlants(stage);
        if (controls.Held) return new CarInput();
        int n = area.Count; int Wrap(int k) => area.Closed ? Mathf.PosMod(k, n) : Math.Clamp(k, 0, n - 1);
        var (i, off) = area.NearestRoad(p);
        if (_start < 0) _start = _last = i;
        int step = Mathf.PosMod(i - _last, n);
        if (step < n / 2) { _progress += step; _last = i; }

        _time += dt;
        if (_time > 1) _maxOff = Mathf.Max(_maxOff, off);
        _worstTilt = Mathf.Min(_worstTilt, car.GlobalBasis.Y.Y);
        _air = v.GroundedWheels == 0 ? _air + dt : 0;
        _maxAir = Mathf.Max(_maxAir, _air);
        if (_time > 6) _slowest = Mathf.Min(_slowest, v.ForwardSpeed);
        foreach (var w in v.Wheels) if (w.Grounded) _top[w.Surface] = Mathf.Max(_top.GetValueOrDefault(w.Surface), v.ForwardSpeed * 3.6f);

        // Steer at a point ahead; pick a speed from the tightest bend within braking distance.
        float speed = Mathf.Max(v.ForwardSpeed, 0);
        int ahead = (int)((5 + speed * 0.45f) / area.Spacing);
        Vector2 to = area.Point(Wrap(i + ahead)) - p, fwd = new(-car.GlobalBasis.Z.X, -car.GlobalBasis.Z.Z);
        float angle = fwd.AngleTo(to);
        float target = 33;
        for (int k = 2; k < 70; k += 2)
        {
            int j = Wrap(i + k);
            float turn = Mathf.Abs(area.Heading(Wrap(j - 3)).AngleTo(area.Heading(Wrap(j + 3)))) / (6 * area.Spacing);
            // On a gravel stage loose stones lie wherever the swept tracks don't, so it leaves more in hand.
            float mu = v.Spec.On(area.SurfaceAt(j)).Mu * (area is StageWorld { Route: var road } && road.Loose[j] ? road.Piece[j].Paint == "stony" ? 0.42f : 0.50f : 0.66f);
            float corner = Mathf.Sqrt(mu * 9.81f / Mathf.Max(turn, 0.001f));
            target = Mathf.Min(target, Mathf.Sqrt(corner * corner + 2 * mu * 0.7f * 9.81f * k * area.Spacing));
        }
        float e = target - speed;
        float spin = Mathf.Max(Mathf.Max(v.Wheels[2].SlipX, v.Wheels[3].SlipX), Mathf.Abs(v.SlipAngle) * 2.5f);
        float feather = Mathf.Clamp(1.9f - spin, 0.15f, 1); // back off as the rear tyres let go
        if (_trace && _time >= _nextTrace)
        {
            _nextTrace += 0.5f;
            GD.Print($"t{_time:F1} at {i * 100 / n}% off {off:F1} v {speed * 3.6f:F0}/{target * 3.6f:F0} gear {v.Gear} steer {Mathf.RadToDeg(car.LastInput.Steer):F0} slide {Mathf.RadToDeg(v.SlipAngle):F0} aim {Mathf.RadToDeg(angle):F0} wheels {v.GroundedWheels} {v.Wheels[2].Surface}");
        }
        return new CarInput
        {
            // Ease off when pointing the wrong way, or the car just spins on the spot.
            Throttle = feather * Mathf.Clamp(e * 0.35f + 0.15f, 0, Mathf.Clamp(1.4f - Mathf.Abs(angle) * 1.6f, 0.25f, 1)), Brake = Mathf.Clamp(-e * 0.25f - 0.1f, 0, 1),
            Steer = _filter.Update(dt, Mathf.Clamp(angle * 3.5f, -1, 1), false, v),
        };
    }

    public override void _Process(double delta)
    {
        _audio?.Render(_heard); WatchFlaps();
        if (_shots != null && area is not StageWorld && _shot < 9 && _time > 3 + _shot * 7) { camera.View = _shot % 3; Capture($"drive{_shot++}"); }
        int n = _start < 0 ? int.MaxValue : Goal;
        // Pictures of people running, two of each: just starting and nearly clear.
        if (_shots != null && _runs < 10 && !OS.GetCmdlineUserArgs().Contains("--replay") && _time > 3 && area is StageWorld { Daring: { } daring })
        {
            var near = daring.Runners.FirstOrDefault(r => r.Ran && !r.Passed && r.Where.DistanceTo(car.GlobalPosition) is > 5 and < 17);
            if (near != null && _time - _lastRun > (_runs % 2 == 1 ? 0.18f : 4)) { camera.View = 0; _lastRun = _time; Capture($"run{_runs++}"); }
        }
        bool portraits = OS.GetCmdlineUserArgs().Contains("--portraits"); // only the pictures of the car
        if (!portraits && _progress < n && _time < MaxTime) return;
        SetProcess(false);
        Finish(_progress >= n);
    }

    async void Capture(string name)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Picture.Take(GetViewport()).SavePng($"{_shots}/{name}.png");
    }

    async void Finish(bool lap)
    {
        string tops = string.Join(", ", _top.Select(t => $"{t.Key} {t.Value:F0}"));
        bool ok = lap && !_plantsBad && _worstTilt > 0.8f && _maxOff < 6 && (run != null || _maxAir > 0.1f) && _maxAir < 1.5f && (run == null || run.State == StageRun.Phase.Finished && run.Splits.Count == run.World.Route.File.Splits.Length);
        if (!OS.GetCmdlineUserArgs().Contains("--portraits")) GD.Print($"CHECK {(ok ? "PASS" : "FAIL")}: {car.Info.Name}, {car.Setup} tyres, lap {(lap ? $"{_time:F1} s" : $"not finished, {_progress * 100 / Goal}%")}, length {Goal * area.Spacing:F0} m, furthest from centre {_maxOff:F1} m, longest jump {_maxAir:F2} s, worst tilt {Mathf.RadToDeg(Mathf.Acos(_worstTilt)):F0} deg, slowest {_slowest * 3.6f:F0} km/h, top km/h: {tops}, {Engine.GetFramesPerSecond()} fps{_plants}");
        if (_audio != null && lap)
        {
            int have = car.Model.Flaps.All.Count(f => f != null), should = car.Info.Id is "stratos" or "gta" or "xsara" ? 2 : 4; float Mean(int pace) => Mathf.RadToDeg((float)(_flapSum[pace] / Math.Max(1, _flapCount[pace]))); float blown = Mean(1) - Mean(0), low = Mathf.RadToDeg(_flapLow), high = Mathf.RadToDeg(_flapHigh); bool fine = have == should && !_flapsWrong && _flapCount[0] > 0 && _flapCount[1] > 0 && blown is > 8 and < 60 && low < -5 && high is > 30 and < 98; ok &= fine;
            GD.Print($"CHECK {(fine ? "PASS" : "FAIL")}: {have} mud flaps, trailing {blown:F0} deg further back above 72 km/h than below 29, and moving between {low:F0} and {high:F0} deg from where they were built");
        }
        if (_audio != null && lap)
        {
            var f = car.Fire; float share = f.Burning / _time; bool fine = f.Count.All(c => c >= 3) && f.Longest <= car.Info.Flames.Reach * 1.16f && share is > 0.002f and < 0.15f; ok &= fine;
            GD.Print($"CHECK {(fine ? "PASS" : "FAIL")}: flames, {string.Join(" and ", f.Count)} from the {(f.Count.Length > 1 ? "left and right pipe" : "pipe")}, up to {f.Longest * 100:F0} cm long, burning {share:P1} of the lap");
        }
        if (_audio != null && lap)
        {
            // The mirrors from both seats: the road behind, on its own side of the car, and a bit of the car itself.
            controls.AutoDriver = _ => new CarInput { Brake = 1, Handbrake = 1 }; string wrong = ""; // the brake alone would select reverse
            car.Teleport(area.StartPose); for (int i = 0; i < 10; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // on a slope the driver's head slides to the side, and the lap may end on one
            int drawn = 0; for (int i = 0, calm = 0; i < 900 && calm < 60; i++) { calm = car.LinearVelocity.Length() < 0.05f ? calm + 1 : 0; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } // and it must have stopped rocking
            car.Mirrors.Always = true; // without a window the picture is too narrow for most of them
            foreach (int v in new[] { CarCamera.Driver, CarCamera.Close })
            {
                camera.View = v; for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); drawn = Math.Max(drawn, car.Mirrors.Drawn);
                foreach (var (at, eye) in car.Mirrors.All)
                {
                    int side = Mathf.Sign(at.X); var tail = CarModel.Origin(car.Sim.Spec) + car.Info.Corner; bool Sees(Vector3 p) => eye.IsPositionInFrustum(car.GlobalTransform * p);
                    string which = $" {(side < 0 ? "left" : "right")} in view {v}"; if (!Sees(new(side * 2.2f, 0.4f, 25))) wrong += which + " misses the road behind;"; if (Sees(new(-side * 3.5f, 0.4f, 25))) wrong += which + " sees through the car;"; if (!Sees(new(side * (tail.X - 0.02f), tail.Y, tail.Z))) wrong += which + " misses the car's own side;"; if ((eye.CullMask & 4) != 0) wrong += which + " can see itself;";
                }
            }
            camera.View = 0; for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); int want = car.Info.Id is "stratos" or "gta" ? 1 : 2; bool fine = wrong == "" && drawn == want && car.Mirrors.Count == want && car.Mirrors.Drawn == 0; ok &= fine;
            GD.Print($"CHECK {(fine ? "PASS" : "FAIL")}: {car.Mirrors.Count} side mirror{(want > 1 ? "s" : "")}, {(wrong == "" ? "each showing the road behind and a strip of the car from both seats, " : "")}{car.Mirrors.Drawn} drawn from outside{wrong}");
        }
        if (main.Voice is { } voice && !OS.GetCmdlineUserArgs().Contains("--portraits") && lap)
        {
            var calls = voice.Calls; int notes = ((StageWorld)area).Route.Calls.Count, late = calls.Count(q => q.Missed); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool heard = calls.Count == notes && late == 0 && voice.Missing.Count == 0 && string.Join(" ", voice.Said).StartsWith("n5 n4 n3 n2 n1 go") && voice.Said[^1].StartsWith("finish") && voice.Shaken is > 0.004f and < 0.05f && voice.Breaths > notes / 6;
            ok &= heard; GD.Print($"CHECK {(heard ? "PASS" : "FAIL")}: co-driver, {calls.Count} of {notes} notes called, {late} too late, {calls.Count(q => q.Short)} shortened, {voice.Said.Count} recordings played, {voice.Breaths} breaths, bumps move the voice by up to {voice.Shaken * 100:F1}%, {voice.Missing.Count} missing{(voice.Missing.Count > 0 ? ": " + string.Join(" ", voice.Missing.Distinct().Take(6)) : "")}");
        }
        if (_shots != null && !OS.GetCmdlineUserArgs().Contains("--replay"))
        {
            // Portraits of the car on the skidpad, from the same angles as the reference photos.
            controls.AutoDriver = _ => new CarInput { Brake = 0.04f };
            hud.Visible = false;
            car.Fit("tarmac");
            car.Teleport(area is TestArea pad ? new Transform3D(Basis.Identity, pad.PadPoint + Vector3.Up * 0.6f) : area.StartPose);
            await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
            camera.SetProcess(false);
            camera.Fov = 34;
            var c = car.GlobalPosition;
            foreach (var (name, from) in new[] { ("front", new Vector3(-3.6f, 1.35f, -4.2f)), ("rear", new Vector3(-3.6f, 1.6f, 4.0f)), ("side", new Vector3(-5.6f, 0.5f, 0)), ("tail", new Vector3(0.5f, 0.8f, 5.6f)), ("corner", new Vector3(1.6f, 0.35f, 3.6f)), ("slats", new Vector3(0.3f, 1.7f, 4.6f)), ("wing", new Vector3(-3.1f, 0.95f, -3.0f)), ("above", new Vector3(-0.9f, 2.6f, -3.4f)) })
            {
                camera.LookAtFromPosition(c + from, c + Vector3.Up * 0.08f, Vector3.Up);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Picture.Take(GetViewport()).SavePng($"{_shots}/{name}.png");
            }
            car.Cockpit.Visible = true;
            for (int k = 0; k < 4; k++)
            {
                camera.Fov = k == 0 ? 60 : 72;
                var eye = car.GlobalTransform * (car.Cockpit.Eye + (k == 3 ? new Vector3(0.75f, -0.05f, 0.05f) : Vector3.Zero));
                var turn = new[] { new Vector2(0, -0.17f), new(-0.75f, -0.38f), new(0.95f, -0.25f), new(0.75f, -0.42f) }[k];
                camera.GlobalTransform = new Transform3D(car.GlobalBasis * Basis.FromEuler(new Vector3(turn.Y, turn.X, 0)), eye);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Picture.Take(GetViewport()).SavePng($"{_shots}/cabin{k}.png");
            }
            hud.Visible = true;
            var tabs = menu.FindChildren("*", "TabContainer", true, false)[0] as TabContainer;
            menu.Visible = true;
            for (int t = 0; t < tabs!.GetTabCount(); t++)
            {
                tabs.CurrentTab = t;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Picture.Take(GetViewport()).SavePng($"{_shots}/menu{t}.png");
            }
        }
        if (area is StageWorld { Daring: { } daring } stands)
        {
            // How it went in the real drive.
            var ran = daring.Runners.Where(r => r.Ran).ToArray(); var spare = ran.Where(r => r.Spare < 50).Select(r => r.Spare).Order().ToArray(); bool fine = ran.Length >= daring.Runners.Count - 1 && daring.Runners.All(r => r.Closest > 0.25f) && spare.Length > 5 && (stands.Crowd == 4 ? spare[spare.Length / 100] > 0.1f && spare[spare.Length / 2] is > 0.4f and < 1.5f : spare[0] > 0.6f && spare[spare.Length / 2] is > 0.9f and < 2.2f) && daring.Runners.All(r => r.Jump < 0.25f) && daring.Runners.Count(r => r.Leapt) <= (stands.Crowd == 4 ? daring.Runners.Count / 200 : 0); // in a wall of thousands a few are always too slow
            ok &= fine; GD.Print($"CHECK {(fine ? "PASS" : "FAIL")}: {ran.Length} of {daring.Runners.Count} ran from the road, clear of it {spare.FirstOrDefault():F2} to {spare.LastOrDefault():F2} s before the car, typically {(spare.Length > 0 ? spare[spare.Length / 2] : 0):F2} s; {daring.Runners.Count(r => r.Leapt)} had to leap, nearest {daring.Runners.Min(r => r.Closest):F2} m");
        }
        if (run != null && OS.GetCmdlineUserArgs().Contains("--replay")) 
        {
            var args = OS.GetCmdlineUserArgs(); if (Array.IndexOf(args, "--tape") is var tape and >= 0) run.Tape.Save(args[tape + 1]);
            controls.AutoDriver = null; ok &= await new ReplayCheck(main, _shots, _trace).Run();
        }
        GetTree().Quit(ok ? 0 : 1);
    }
}
