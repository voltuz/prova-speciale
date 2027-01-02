using System.Diagnostics;
using System.Numerics;
using RallySim;

string data = Path.Combine(FindRoot(), "game", "data");
// "--car delta_gra" in front of other switches makes them measure that car. Without it, everything is about the Stratos.
string measured = "stratos_gr4";
if (args is ["--car", var chosenCar, ..]) { measured = chosenCar; args = args[2..]; }
string g4 = File.ReadAllText(Path.Combine(data, measured + ".json")), delta = File.ReadAllText(Path.Combine(data, "delta_gra.json")), impreza = File.ReadAllText(Path.Combine(data, "impreza_wrc98.json")), peugeot = File.ReadAllText(Path.Combine(data, "peugeot_106_gra.json")), gta = File.ReadAllText(Path.Combine(data, "alfa_gta_gr2.json")), xsara = File.ReadAllText(Path.Combine(data, "xsara_kit.json"));
CarSpec Fit(string setup) => CarSpec.Parse(g4, setup);
CarSpec G4(Surface s, string? car = null) => CarSpec.Parse(car ?? g4, s.ToString().ToLowerInvariant()); // the right setup for a surface
CarSpec Road() => CarSpec.Parse(File.ReadAllText(Path.Combine(data, "stratos_road.json")));
FuncGround Flat(Surface s) => FuncGround.Flat(s);
CarInput Straight(Rig r, float throttle, float brake = 0) =>
    new() { Throttle = throttle, Brake = brake, Steer = r.Car.Spec.Rear!.Solid ? Math.Clamp(-r.S.Position.X * 0.02f - r.Fwd.X * 0.6f - r.YawRate * 0.05f + r.Car.SlipAngle * 0.6f, -0.4f, 0.4f) : Math.Clamp(-r.S.Position.X * 0.003f - r.Fwd.X * 0.3f - r.YawRate * 0.05f, -0.1f, 0.1f) }; // the shaft of a live axle pulls the car aside, so its driver has to answer a slide

float TimeTo(Rig r, float kmh, float max = 60)
{
    while (r.Kmh < kmh && r.Time < max) r.Step(Straight(r, 1));
    return r.Time;
}
float BrakeDistance(Surface s, float abs, string? setup = null, string? car = null)
{
    var r = new Rig(setup == null ? G4(s, car) : Fit(setup), Flat(s), 100 / 3.6f); r.Car.Assists.Abs = abs; r.Car.RequestGear(3);
    r.Run(0.3f, q => Straight(q, 0.2f));
    float z0 = r.S.Position.Z, v0 = r.Kmh;
    while (r.Speed > 0.3f && r.Time < 20) r.Step(Straight(r, 0, 1));
    return (z0 - r.S.Position.Z) * (100 / v0) * (100 / v0);
}
// Hold a 40 m radius circle and creep up in speed until the car can't.
(float g, float balance) Skidpad(Surface s, string? car = null)
{
    const float R = 40;
    var r = new Rig(G4(s, car), Flat(s), 6); r.S.Position.X = 0; float best = 0, bal = 0, on = 0; // seconds on the circle: sliding across it doesn't count
    r.Run(40, q =>
    {
        var c = new Vector3(R, 0, 0); var p = q.S.Position; p.Y = 0;
        float err = (p - c).Length() - R, v = q.Speed;
        on = MathF.Abs(err) < 1.5f ? on + Rig.Dt : 0;
        if (on > 1 && v * v / R / 9.81f > best && q.Time > 5)
        { best = v * v / R / 9.81f; bal = (q.Car.Wheels[0].SlipY + q.Car.Wheels[1].SlipY - q.Car.Wheels[2].SlipY - q.Car.Wheels[3].SlipY) / 2; }
        float want = 6 + q.Time * 0.4f;
        return new CarInput { Throttle = Math.Clamp((want - v) * 0.6f + 0.1f, 0, 0.7f), Steer = Math.Clamp(q.Car.Spec.Wheelbase / R + err * 0.05f + (v * v / R / v - q.YawRate) * 0.15f + q.Car.SlipAngle * 0.3f, -0.5f, 0.5f) }; // and into a slide, as any driver would
    });
    return (best, bal);
}

// Turn in, brake to swing the tail, then release and drive out of it with on/off keys, like a player would.
(float slide, float after, float spinFree) BrakeTurn(Surface s, float brake, float speed, string? car = null, float shift = 0)
{
    var r = new Rig(G4(s, car), Flat(s), speed); r.Car.Assists.BrakeShift = shift; r.Car.RequestGear(speed > 20 ? 3 : 2); var f = new SteeringFilter(); float peak = 0, late = 0; bool caught = false;
    r.Run(5, q =>
    {
        float b = q.Car.SlipAngle * 57.3f, a = MathF.Abs(b); peak = MathF.Max(peak, a); if (q.Time > 4) late = MathF.Max(late, a);
        bool braking = q.Time is > 0.7f and < 1.7f && a < 22 && !caught;
        if (q.Time > 0.7f && !braking) caught = true;
        float key = !caught ? (q.Time > 0.4f ? 1 : 0) : a > 6 ? MathF.Sign(b) : 0;
        return new CarInput { Brake = braking ? brake : 0, Throttle = caught ? 0.3f : braking ? 0 : 0.25f, Steer = f.Update(Rig.Dt, key, true, q.Car) };
    });
    return (peak, late, r.Speed);
}
// Off the throttle in a bend at 80 km/h with moderate steering, every help off: how fast the car turns and how far the tail comes out.
(float yaw, float slide) BendBrake(Surface s, float brake, float shift, string? car = null)
{
    var r = new Rig(G4(s, car), Flat(s), 22); r.Car.Assists.Abs = 0; r.Car.Assists.BrakeShift = shift; r.Car.RequestGear(3); var f = new SteeringFilter { Help = 0 }; float yaw = 0, slide = 0;
    r.Run(2.8f, q => { bool on = q.Time > 1.3f; if (on && q.Speed > 5) { yaw = MathF.Max(yaw, q.YawRate); slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); }
        return new CarInput { Throttle = on ? 0 : 0.25f, Brake = on ? brake : 0, Steer = f.Update(Rig.Dt, q.Time > 0.5f ? 0.3f : 0, false, q.Car) }; });
    return (yaw, slide);
}
// With the balance where it belongs a light brake turns the car in without throwing it round. Moved to the rear it swings the tail.
(bool, string) BrakeIn(Surface s, float speed, float brake = 0.6f, string? car = null)
{
    var lift = BendBrake(s, 0, 0, car); var light = BendBrake(s, 0.25f, 0, car); var hard = BendBrake(s, 1, 0, car); float back = car == null ? -0.08f : car == gta ? -0.11f : -0.15f, rear = (car == peugeot || car == xsara ? new[] { 0.35f, 0.7f, 1 } : [0.35f, 0.7f]).Max(b => BendBrake(s, b, back, car).slide); var (_, caught, _) = BrakeTurn(s, brake, speed, car, back); // both end near half and half, or 62% for the Delta
    return (light.yaw > lift.yaw * 1.12f && light.slide < 34 && hard.yaw < light.yaw && hard.slide < 20 && rear > lift.slide + 15 && rear < 60 && caught < 8,
            $"turns at {lift.yaw:F2} rad/s off the throttle, {light.yaw:F2} with a light brake, {hard.yaw:F2} with a full one; tail out {lift.slide:F0}, {light.slide:F0} and {hard.slide:F0} deg, {rear:F0} with the balance at the rear, {caught:F0} after recovery");
}
// Pedal pressed slowly in a straight line without ABS: how far down it is when each axle passes its limit.
(float front, float rear) Locks(Surface s, string car)
{
    var r = new Rig(G4(s, car), Flat(s), 33); r.Car.Assists.AutoGears = r.Car.Assists.AutoClutch = false; r.Car.Assists.Abs = 0; r.Car.RequestGear(4); r.Run(0.4f, _ => new CarInput { Throttle = 0.1f });
    float from = r.Time, front = 9, rear = 9;
    r.Run(2.1f, q => { float pedal = MathF.Min(1, (q.Time - from) / 2); var w = q.Car.Wheels; if (front > 8 && -(w[0].SlipX + w[1].SlipX) / 2 > 1) front = pedal; if (rear > 8 && -(w[2].SlipX + w[3].SlipX) / 2 > 1) rear = pedal; return new CarInput { Brake = pedal, ClutchPedal = 1 }; });
    return (front, rear);
}
(bool, string) StraightStop(Surface s, float abs, string? car = null)
{
    var r = new Rig(G4(s, car), Flat(s), 28); r.Car.Assists.Abs = abs; r.Car.RequestGear(4); r.S.AngularVelocity = new(0, 0.05f, 0); float peak = 0;
    r.Run(6, q => { if (q.Speed > 3) peak = MathF.Max(peak, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Brake = 1 }; });
    return (peak < 10, $"worst angle {peak:F1} deg, hands off");
}

if (args is ["--wav", var folder])
{
    // Renders test sounds for analysis: steady notes, then a run through the gears with a lift at the end.
    void Save(string name, float seconds, Action<EngineSound, float> drive, Intercom? mic = null)
    {
        const int Fs = 44100; var e = new EngineSound(Fs, G4(Surface.Tarmac).Engine); int n = (int)(seconds * Fs); var l = new float[n]; var r = new float[n];
        for (int i = 0; i < n; i += 256) { drive(e, i / (float)Fs); int c = Math.Min(256, n - i); e.Fill(l.AsSpan(i, c), r.AsSpan(i, c)); }
        if (mic != null) for (int i = 0; i < n; i++) { float m = mic.Next((l[i] + r[i]) / 2); l[i] = l[i] * 0.8f + m * 0.27f; r[i] = r[i] * 0.8f + m * 0.32f; } // as in the game while he speaks, at the default volumes
        using var w = new BinaryWriter(File.Create(Path.Combine(folder, name + ".wav")));
        w.Write("RIFF"u8); w.Write(36 + n * 4); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(Fs); w.Write(Fs * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(n * 4);
        for (int i = 0; i < n; i++) { w.Write((short)(Math.Clamp(l[i], -1, 1) * 32000)); w.Write((short)(Math.Clamp(r[i], -1, 1) * 32000)); }
    }
    foreach (var (rpm, load) in new[] { (1100, 0.08f), (3000, 1f), (5000, 1f), (7800, 1f), (6000, 0f) })
        Save($"steady_{rpm}_{load * 100:F0}", 2, (e, t) => { e.Rpm = rpm; e.Throttle = e.Load = load; e.Boost = rpm > 3500 ? load : 0; });
    Save("microphone", 3, (e, _) => { e.Rpm = 7800; e.Throttle = e.Load = e.Boost = 1; e.Speed = 35; }, new Intercom(44100) { Open = true, Speed = 35, Shake = 0.3f });
    var lim = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel)); lim.Car.Assists.AutoGears = false;
    Save("limiter", 5, (e, t) => { while (lim.Time < t) lim.Step(Straight(lim, 1)); lim.Car.Feed(e, lim.Speed, 0); });
    foreach (float pops in new[] { 0f, 0.5f, 1f })
        Save($"lift_{pops * 100:F0}", 4, (e, t) => { e.Pops = pops; e.Throttle = e.Load = e.Boost = t < 1 ? 1 : 0; e.Rpm = t < 1 ? 7500 : MathF.Max(2200, 7500 - (t - 1) * 1900); });
    var rig = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel));
    Save("drive", 14, (e, t) =>
    {
        while (rig.Time < t) rig.Step(Straight(rig, rig.Time is > 1 and < 10.5f ? 1 : 0, rig.Time > 11 ? 0.6f : 0));
        rig.Car.Feed(e, rig.Speed, 0);
    });
    return 0;
}

(bool, string) EachStage(Func<string, (bool ok, string info)> test)
{
    var all = Directory.GetFiles(Path.Combine(data, "stages"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Select(n => (n, r: test(n))).ToArray();
    return (all.All(a => a.r.ok), string.Join("; ", all.Select(a => $"{(a.r.ok ? "" : "FAILS ")}{a.n}: {a.r.info}")));
}
StageRoute Stage(string name) => StageRoute.Parse(File.ReadAllText(Path.Combine(data, "stages", name + ".json")));
// Everything the co-driver could say on a stage: its notes in full, the same cut short, the distances and the words around the run.
IEnumerable<string> Recordings(StageRoute r) => r.Calls.SelectMany(c => c.Gap > 0 ? new[] { c.Clip, c.Brief, "d" + c.Gap } : [c.Clip, c.Brief]).Concat(["brake", "watch", "caution", "go", "finish", "finish_best", "n1", "n2", "n3", "n4", "n5"]).Distinct();
if (args is ["--calls"]) // for tools/speak_notes.py: all stages together
{
    foreach (string c in Directory.GetFiles(Path.Combine(data, "stages"), "*.json").SelectMany(f => Recordings(Stage(Path.GetFileNameWithoutExtension(f)!))).Distinct().Order(StringComparer.Ordinal)) Console.WriteLine(c);
    return 0;
}
if (args is ["--map", var stageName, var csv])
{
    var r = Stage(stageName);
    File.WriteAllLines(csv, Enumerable.Range(0, r.Count).Select(i => FormattableString.Invariant($"{r.Pos[i].X},{r.Pos[i].Z},{r.Pos[i].Y},{r.Width[i]},{r.Curve[i]},{r.Bridge[i]},{r.Piece[i].Look},{r.At(i)}")));
    Console.WriteLine(FormattableString.Invariant($"{r.File.Name}: {r.Length:F0} m, climbs {r.Pos[r.FinishIndex].Y - r.Pos[r.StartIndex].Y:F0} m, tightest radius {1 / r.Curve.Max(MathF.Abs):F1} m, width {r.Width.Min():F1} to {r.Width.Max():F1} m"));
    foreach (var n in r.Notes) Console.WriteLine(FormattableString.Invariant($"  {n.At,5:F0} m  {(n.Right ? "right" : "left"),-5} {n.Text,-8} {n.Extra} ({n.Length:F0} m)"));
    Console.WriteLine("Pace notes:"); foreach (var c in r.Calls) Console.WriteLine(FormattableString.Invariant($"  {c.At,5:F0} m {c.Speed * 3.6f,4:F0} km/h {c.Warn,-8}{c.Clip} {(c.Gap > 0 ? c.Gap.ToString() : "")} ({c.Length:F0} m)"));
    return 0;
}
if (args is ["--land", var landStage, var lx, var lz])
{
    var land = new StageLand(Stage(landStage)); float cx = float.Parse(lx, System.Globalization.CultureInfo.InvariantCulture), cz = float.Parse(lz, System.Globalization.CultureInfo.InvariantCulture);
    for (float z = cz - 16; z <= cz + 16; z += 4) Console.WriteLine(string.Join(" ", Enumerable.Range(-5, 11).Select(k => { float x = cx + k * 4; var (i, d) = land.Nearest(x, z); return FormattableString.Invariant($"{land.Height(x, z),6:F1}/{land.Route.At(i):F0}/{land.Route.Side(i, x, z):F0}"); })));
    return 0;
}
if (args.Contains("--assists"))
{
    // What does each driving help actually change, from off to full, with the player's manual gears and clutch?
    foreach (var surf in new[] { Surface.Tarmac, Surface.Gravel })
        foreach (float a in new[] { 0f, 1 / 3f, 2 / 3f, 1f })
        {
            Rig New(float v) { var q = new Rig(G4(surf), Flat(surf), v); q.Car.Assists.AutoGears = q.Car.Assists.AutoClutch = false; return q; }
            // ABS: panic stop from 100 in third
            var r = New(28); r.Car.Assists.Abs = a; r.Car.RequestGear(4); r.Run(0.3f, q => Straight(q, 0.2f)); float z = r.S.Position.Z, locked = 0, moving = 0;
            while (r.Speed > 1 && r.Time < 15) { r.Step(new CarInput { Brake = 1, ClutchPedal = 1 }); if (r.Speed > 4) { moving++; if (r.Car.Wheels.Any(w => w.Omega < 1)) locked++; } }
            float stop = z - r.S.Position.Z;
            // ABS while steering
            var t = New(25); t.Car.Assists.Abs = a; t.Car.RequestGear(3); t.Run(0.3f, q => Straight(q, 0.2f)); t.Run(1.5f, _ => new CarInput { Brake = 1, ClutchPedal = 1, Steer = 0.15f }); float turned = t.S.Position.X;
            // Traction control: floor it in first and second
            var c = New(3); c.Car.Assists.Traction = a; c.Run(1f, _ => new CarInput { Throttle = 0.4f }); float worst = 0; c.Run(4, q => { if (q.Time > 2.5f) q.Car.RequestGear(2); int driven = q.Car.Spec.FrontWheelDrive ? 0 : 2; worst = MathF.Max(worst, MathF.Max(q.Car.Wheels[driven].SlipX, q.Car.Wheels[driven + 1].SlipX)); return Straight(q, 1); });
            // Traction and stability in a bend: floor it mid-corner
            float Slide(Action<Assists> set) { var b = New(14); set(b.Car.Assists); b.Car.RequestGear(2); float m = 0; b.Run(3.5f, q => { m = MathF.Max(m, MathF.Abs(q.Car.SlipAngle)); return new CarInput { Throttle = q.Time > 0.8f ? 1 : 0.2f, Steer = 0.12f }; }); return m * 57.3f; }
            Console.WriteLine(FormattableString.Invariant($"{surf,-7} at {a:F2} | ABS: stop {stop,4:F0} m, a wheel locked {100 * locked / MathF.Max(moving, 1),3:F0}% of the time, steers {turned,4:F1} m | TC: peak wheelspin {worst,4:F1}, {c.Kmh,3:F0} km/h after 5 s, slide {Slide(x => x.Traction = a),3:F0} deg | stability: slide {Slide(x => x.Stability = a),3:F0} deg"));
        }
    return 0;
}

if (args.Contains("--brake"))
{
    // How the car reacts to the brake: pitch, load on the rear axle, and whether it turns the car in.
    foreach (var surf in new[] { Surface.Tarmac, Surface.Gravel })
    {
        var r = new Rig(G4(surf), Flat(surf), 25); r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.2f));
        float rear0 = r.Car.Wheels[2].Load + r.Car.Wheels[3].Load, pitch = 0, rear = 1e9f;
        r.Run(1.2f, q => { pitch = MathF.Max(pitch, MathF.Asin(-q.Fwd.Y) * 57.3f); if (q.Time > 1.5f) rear = MathF.Min(rear, q.Car.Wheels[2].Load + q.Car.Wheels[3].Load); return Straight(q, 0, 1); });
        Console.WriteLine(FormattableString.Invariant($"{surf}: nose dive {pitch:F1} deg, rear axle load {rear0 / 9.81f:F0} -> {rear / 9.81f:F0} kg"));
        foreach (var (name, thr, brk) in new[] { ("steady throttle", 0.25f, 0f), ("lift", 0f, 0f), ("brake 35%", 0f, 0.35f), ("brake 70%", 0f, 0.7f) })
            foreach (float help in new[] { 0f, 0.6f })
            {
                var q0 = new Rig(G4(surf), Flat(surf), 22); q0.Car.RequestGear(3); var f = new SteeringFilter { Help = help };
                float beta = 0, yaw = 0, at = 0;
                q0.Run(3f, q => { bool on = q.Time > 1.3f; if (on && MathF.Abs(q.Car.SlipAngle) * 57.3f > beta) { beta = MathF.Abs(q.Car.SlipAngle) * 57.3f; at = q.Time - 1.3f; } if (on) yaw = MathF.Max(yaw, q.YawRate);
                    return new CarInput { Throttle = on ? thr : 0.25f, Brake = on ? brk : 0, Steer = f.Update(Rig.Dt, q.Time > 0.5f ? 0.55f : 0, false, q.Car) }; });
                Console.WriteLine(FormattableString.Invariant($"   {name,-16} help {help:F1}: slide {beta,5:F1} deg at {at:F1} s, yaw peak {yaw:F2}"));
            }
    }
    return 0;
}

if (args.Contains("--turn"))
{
    // How willingly the car turns: at the limit, with full gamepad steering at three speeds, and what the tail does when the driver lifts off or floors it.
    foreach (var surf in new[] { Surface.Tarmac, Surface.Gravel })
    {
        var (g, push) = Skidpad(surf); var line = new List<string>();
        foreach (float kmh in new[] { 50f, 80f, 120f })
            {
                // Heading after one and two seconds of full steering at a steady throttle, and the radius from there on.
                var r = new Rig(G4(surf), Flat(surf), kmh / 3.6f); r.Car.RequestGear(kmh < 60 ? 2 : kmh < 100 ? 3 : 4); r.Run(0.5f, q => Straight(q, 0.2f)); var f = new SteeringFilter(); float turn = 0, one = 0, way = 0, last = 0, slide = 0;
                r.Run(2, q => { turn += q.YawRate * Rig.Dt; if (q.Time < 1.5f) one = turn; else { way += q.Speed * Rig.Dt; last += q.YawRate * Rig.Dt; } slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Throttle = Math.Clamp((kmh / 3.6f - q.Speed) * 0.4f + 0.2f, 0, 0.6f), Steer = f.Update(Rig.Dt, 1, false, q.Car) }; });
                line.Add(FormattableString.Invariant($"{kmh:F0} km/h {one * 57.3f:F0} deg in 1 s, {turn * 57.3f:F0} in 2, radius {way / last:F1} m, tail {slide:F0}"));
            }
        float Tail(float throttle) { var r = new Rig(G4(surf), Flat(surf), 22); r.Car.RequestGear(3); r.Run(1.5f, _ => new CarInput { Throttle = 0.3f, Steer = 0.09f }); float m = 0; r.Run(2.5f, q => { m = MathF.Max(m, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Throttle = throttle, Steer = 0.09f }; }); return m; }
        Console.WriteLine(FormattableString.Invariant($"{surf,-6} circle {g:F2} g, front minus rear slip {push:F2} | {string.Join(" | ", line)} | tail out {Tail(0):F0} deg lifting off, {Tail(1):F0} floored"));
    }
    return 0;
}

if (args.Contains("--fast"))
{
    // Turning in at speed, for every car: mean and greatest slide, and how many of 20 tries can't be caught.
    foreach (var s in new[] { Surface.Tarmac, Surface.Gravel }) foreach (var (name, car) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) }) Console.WriteLine($"{name,-8}{s,-7} {SlideBench.Speeds(G4(s, car), s)}");
    return 0;
}
if (args.Contains("--slides"))
{
    // How easy slides are with a gamepad, for every car, and what that costs drivers who don't want any: see SlideBench. "--slides 0.3" for another strength of the steering help.
    int at = Array.IndexOf(args, "--slides"); float help = args.Length > at + 1 ? float.Parse(args[at + 1], System.Globalization.CultureInfo.InvariantCulture) : new SteeringFilter().Help;
    if (args.Contains("--trace")) { foreach (var s in new[] { Surface.Gravel, Surface.Tarmac }) { Console.WriteLine(s); SlideBench.Hold(G4(s), s, 20, 1, help, true); } return 0; }
    var all = new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) };
    foreach (var (sheet, _) in all.AsParallel().AsOrdered().WithDegreeOfParallelism(5).Select(c => (SlideBench.Sheet(c.Item1, c.Item2, help), 0))) Console.WriteLine(sheet);
    var drives = (from st in new[] { "aetorachi", "passo_del_falco" } from how in new[] { StageDrive.Style.Pad, StageDrive.Style.Keys } from path in new[] { 0, 0.5f } from c in all select (c, st, how, path)).ToArray();
    foreach (var g in drives.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(j => { var road = Stage(j.st); return (j, d: new StageDrive(CarSpec.Parse(j.c.Item2, road.File.Surface), road, j.how, 2500, path: j.path)); }).GroupBy(x => (x.j.st, x.j.how, x.j.path)))
        Console.WriteLine(FormattableString.Invariant($"{g.Key.st,-16}{g.Key.how,-5}steering by the {(g.Key.path > 0 ? "path" : "nose")}: all cars {g.Sum(x => x.d.Time):F0} s, lost {g.Sum(x => x.d.Lost)}"));
    return 0;
}

if (args.Contains("--hand"))
{
    // The slide that the handbrake makes with the stick full to one side: alone, and with half and full foot brake at every level of the ABS.
    Console.WriteLine("greatest slide in degrees: handbrake alone > with half, full brake");
    foreach (var s in new[] { Surface.Tarmac, Surface.Gravel }) foreach (var (name, car) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) }) foreach (float kmh in new[] { 50f, 70, 90, 110 })
        Console.WriteLine(FormattableString.Invariant($"{name,-8}{s,-7}{kmh,4} km/h | {string.Join(" | ", new[] { ("ABS off", 0f), ("low", 1 / 3f), ("medium", 2 / 3f), ("full", 1) }.Select(a => $"{a.Item1} {string.Join(" > ", new[] { 0, 0.5f, 1 }.Select(b => $"{SlideBench.Hand(G4(s, car), s, kmh, b, a.Item2),2:F0}"))}"))}"));
    return 0;
}

if (args.Contains("--geometry"))
{
    // What the pivots in the car file make of the wheels: over the travel, then over the steering.
    foreach (string setup in new[] { "tarmac", "gravel" })
    {
        var spec = Fit(setup); var car = new Vehicle(spec); float share = spec.BrakeFront / (spec.BrakeFront + spec.BrakeRear), lever = spec.CgHeight / spec.Wheelbase;
        foreach (bool front in new[] { true, false })
        {
            if (!front && spec.Rear!.Solid) Console.WriteLine(FormattableString.Invariant($"{setup}, live rear axle: tilts about its guide {(spec.Rear.Beam[0] + spec.RideHeight) * 1000:F0} mm up, which is its roll centre, springs {spec.Rear.Beam[1] * 1000:F0} mm from the middle; going straight up:"));
            else Console.WriteLine($"{setup}, {(front ? "front" : "rear")} axle"); float half = (front ? spec.TrackFront : spec.TrackRear) / 2, own = front ? -share : 1 - share;
            foreach (float mm in new[] { -60f, -40, -20, 0, 20, 40, 60 })
            {
                var p = car.Axle(front).At(mm / 1000); float brake = p.HubBack + spec.WheelRadius * p.Turn;
                Console.WriteLine(FormattableString.Invariant($"  {mm,4:F0} mm: camber {p.Camber * 57.3f,5:F2} toe {p.Toe * 57.3f,5:F2} deg, roll centre {half * p.FootOut * 1000,4:F0} mm, {(front ? "anti-dive" : "anti-lift")} {100 * own * brake / lever,4:F0}%{((front ? !spec.DrivesFront : spec.FrontWheelDrive) ? "" : FormattableString.Invariant($", anti-squat {100 * (front ? -1 : 1) * p.HubBack / lever,4:F0}%"))}, foot {p.Foot.X * 1000,4:F0} mm out"));
            }
            if (front) foreach (float deg in new[] { -30f, -20, -10, -4, 0, 4, 10, 20, 30 })
            { var p = car.Axle(true).At(0, deg / 57.3f); Console.WriteLine(FormattableString.Invariant($"  steered {deg,3:F0} deg out: wheel {-p.Toe * 57.3f,5:F1}, camber {p.Camber * 57.3f,5:F2}, trail {-p.SteerOut * 1000,4:F0} mm, offset {p.SteerBack * 1000,4:F0} mm, spring {p.SteerSpring * 1000,5:F1} mm/rad")); }
        }
    }
    return 0;
}

if (args.Contains("--gears"))
{
    // How the automatic gearbox behaves on whole stages: "--gears" for all cars, "--gears gta aetorachi Keys" for every change of one drive.
    int at = Array.IndexOf(args, "--gears"); var cars = new[] { ("stratos", g4), ("delta", delta), ("impreza", impreza), ("106", peugeot), ("gta", gta), ("xsara", xsara) }; string one = args.Length > at + 3 ? args[at + 1] : "";
    var jobs = (from c in cars where one == "" || c.Item1 == one from st in one == "" ? new[] { "aetorachi", "xeropetra", "passo_del_falco" } : [args[at + 2]] from how in Enum.GetValues<StageDrive.Style>() where one == "" || $"{how}" == args[at + 3] select (c, st, how)).ToArray();
    foreach (var (line, _) in jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, Environment.ProcessorCount / 2)).Select(j => { var road = Stage(j.st); var d = new StageDrive(CarSpec.Parse(j.c.Item2, road.File.Surface), road, j.how, one == "" ? 4000 : 1e9f);
        string all = one == "" ? "" : string.Join("\n", d.Shifts.Select(s => FormattableString.Invariant($"  {s.Time,6:F1} s {road.At(s.Index),5:F0} m  {s.From}-{s.To}  {s.Kmh,4:F0} km/h {s.Rpm,5:F0} rpm  gas {s.Throttle:F1} brake {s.Brake:F1} tail {s.Slide:F0}"))) + "\n";
        return (FormattableString.Invariant($"{all}{j.c.Item1,-8}{j.st,-16}{j.how,-5} {d.Km:F1} km {d.Time,6:F1} s  {d.Shifts.Count / d.Km,5:F1} changes a km  hunting {d.Hunts,3}  wrong gear {100 * d.Wrong / MathF.Max(d.Pushing, 1),4:F1}% of {d.Pushing:F0} s  lost {d.Lost}"), 0); })) Console.WriteLine(line);
    return 0;
}
if (args.Contains("--trace"))
{
    void Line(Rig q) => Console.WriteLine(FormattableString.Invariant($"{q.Time,5:F2} v{q.Speed,5:F1} beta{q.Car.SlipAngle*57.3f,6:F1} yaw{q.YawRate,6:F2} steer{q.Car.Wheels[0].Steer*57.3f,6:F1} g{q.Car.Gear} thr{q.Car.Throttle:F1} rpm{q.Car.Rpm,5:F0} clu{q.Car.ClutchGrip:F1} | Fy-slip {q.Car.Wheels[0].SlipY,5:F2} {q.Car.Wheels[1].SlipY,5:F2} {q.Car.Wheels[2].SlipY,5:F2} {q.Car.Wheels[3].SlipY,5:F2} | rear x {q.Car.Wheels[2].SlipX,5:F2} {q.Car.Wheels[3].SlipX,5:F2} | N {q.Car.Wheels[0].Load,5:F0} {q.Car.Wheels[1].Load,5:F0} {q.Car.Wheels[2].Load,5:F0} {q.Car.Wheels[3].Load,5:F0}"));
    var a = new Rig(Road(), Flat(Surface.Tarmac), 45); a.Car.RequestGear(5); int k = 0;
    a.Run(24, q => { if (k++ % 480 == 0) Line(q); return Straight(q, 1); });
    Console.WriteLine("slalom");
    var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 22); r.Car.RequestGear(3); var f = new SteeringFilter(); k = 0;
    r.Run(6, q => { if (k++ % 36 == 0) Line(q); float phase = q.Time % 2.4f; return new CarInput { Throttle = q.Speed < 22 ? 0.7f : 0.2f, Steer = f.Update(Rig.Dt, phase < 0.6f ? 1 : phase is > 1.2f and < 1.8f ? -1 : 0, true, q.Car) }; });
    return 0;
}

var tests = new (string name, Func<(bool ok, string info)> run)[]
{
    ("road car 0-62 mph near 6.4 s", () => { float t = TimeTo(new Rig(Road(), Flat(Surface.Tarmac)), 100); return (t is > 5.6f and < 7.2f, $"{t:F2} s"); }),
    ("road car top speed over 230 km/h (published 143 mph)", () => { var r = new Rig(Road(), Flat(Surface.Tarmac), 45); r.Car.RequestGear(5); r.Run(50, q => Straight(q, 1)); return (r.Kmh is > 224 and < 242, $"{r.Kmh:F0} km/h, gear {r.Car.Gear}, {r.Car.Rpm:F0} rpm"); }),
    ("Gr.4 0-100 km/h on tarmac", () => { float t = TimeTo(new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac)), 100); return (t is > 3.8f and < 5.8f, $"{t:F2} s"); }),
    ("Gr.4 0-100 km/h on gravel is slower", () => { float t = TimeTo(new Rig(G4(Surface.Gravel), Flat(Surface.Gravel)), 100); return (t is > 5f and < 8f, $"{t:F2} s"); }),
    ("Gr.4 top speed fits the rally gearing", () => { var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 40); r.Car.RequestGear(4); r.Run(25, q => Straight(q, 1)); return (r.Kmh is > 180 and < 205, $"{r.Kmh:F0} km/h, gear {r.Car.Gear}, {r.Car.Rpm:F0} rpm"); }),
    ("braking 100-0 tarmac", () => { float d = BrakeDistance(Surface.Tarmac, 0.5f); return (d is > 29 and < 42, $"{d:F1} m"); }),
    ("braking 100-0 gravel", () => { float d = BrakeDistance(Surface.Gravel, 0.5f); return (d is > 48 and < 75, $"{d:F1} m"); }),
    ("cornering grip tarmac", () => { var (g, b) = Skidpad(Surface.Tarmac); return (g is > 0.85f and < 1.2f, $"{g:F2} g, front minus rear slip {b:F2}"); }),
    ("cornering grip gravel", () => { var (g, b) = Skidpad(Surface.Gravel); return (g is > 0.55f and < 0.85f, $"{g:F2} g, front minus rear slip {b:F2}"); }),
    ("parked car stays put on a 15% slope", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), new FuncGround((x, z) => -z * 0.15f, (_, _) => Surface.Tarmac)); r.Car.Assists.AutoGears = false;
        r.Run(2, _ => new CarInput { Brake = 1 }); var p = r.S.Position; r.Run(8, _ => new CarInput { Brake = 1 });
        float d = (r.S.Position - p).Length(); return (d < 0.05f && r.Speed < 0.02f, $"moved {d * 1000:F0} mm, {r.Speed * 1000:F1} mm/s");
    }),
    ("idles still with no input", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel)); r.Run(10, _ => default);
        return (r.S.Position.Z is > -0.3f and < 0.3f && MathF.Abs(r.Car.Rpm - 1100) < 150, $"moved {r.S.Position.Z:F2} m, {r.Car.Rpm:F0} rpm");
    }),
    ("rides at the design height", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac)); r.Run(4, _ => new CarInput { Brake = 0.2f });
        float e = r.S.Position.Y - r.Car.Spec.CgHeight; return (MathF.Abs(e) < 0.01f, $"{e * 1000:F1} mm off");
    }),
    ("reverse works and stays slow to select", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel)); r.Run(4, _ => new CarInput { Brake = 1 });
        return (r.Car.Gear == -1 && r.Car.ForwardSpeed < -3, $"gear {r.Car.Gear}, {r.Car.ForwardSpeed:F1} m/s");
    }),
    ("the automatic gearbox waits in first on the start line, however the engine is revved, then goes up gear by gear", () =>
    {
        // As in the game: five seconds with brake, handbrake and clutch held, and the throttle floored, blipped or half open.
        string bad = "", seen = "";
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
            foreach (var s in new[] { Surface.Tarmac, Surface.Gravel })
                foreach (var (how, gas) in new (string, Func<float, float>)[] { ("floored", _ => 1), ("blipped", t => t % 0.9f < 0.6f ? 1 : 0), ("half", _ => 0.5f) })
                {
                    var r = new Rig(G4(s, car), Flat(s)); int shifts = 0, last = r.Car.Gear; string way = "";
                    void Watch() { if (r.Car.Gear == last) return; way += $" {last}-{r.Car.Gear} at {r.Time - 5:F1} s, {r.Kmh:F0} km/h"; last = r.Car.Gear; shifts++; }
                    r.Run(5, q => { Watch(); return new CarInput { Throttle = gas(q.Time), Brake = 1, Handbrake = 1, ClutchPedal = 1 }; }); Watch(); int waiting = shifts; float revs = r.Car.Rpm;
                    int down = 0; r.Run(9, q => { int was = last; Watch(); if (last < was) down++; return Straight(q, 1); });
                    if (waiting > 0 || down > 0) bad += $" {name}, {s}, {how}: {waiting} shifts waiting, {down} down after the start:{way};";
                    if (how == "floored") seen += $" {name} {s}{way}, {r.Kmh:F0} km/h;";
                }
        return (bad == "", bad == "" ? "never leaves first before the start:" + seen : bad);
    }),
    ("the automatic gearbox does not hunt between gears on gravel, however the throttle is used", () =>
    {
        // Keys lift all the way and floor it again, so the speed itself goes up and down by a third. The hard test of the gearbox is --check-gears in the game.
        // Before 0.29.1 it went up because the wheels spun and straight down again on full throttle: up to 40 changes a kilometre, most of them taken back at once.
        var drives = (from c in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) } from st in new[] { "aetorachi", "xeropetra" } from how in Enum.GetValues<StageDrive.Style>() select (c, st, how)).ToArray()
            .AsParallel().AsOrdered().Select(j => { var road = Stage(j.st); return (j, d: new StageDrive(CarSpec.Parse(j.c.Item2, road.File.Surface), road, j.how, 2500)); }).ToArray();
        var bad = drives.Where(x => x.d.Hunts > (x.j.how == StageDrive.Style.Keys ? 10 : 3) || x.d.Shifts.Count / x.d.Km > (x.j.how == StageDrive.Style.Keys ? 20 : 16)).Select(x => $"{x.j.c.Item1} {x.j.st} {x.j.how}: {x.d.Shifts.Count} changes, {x.d.Hunts} taken back;").ToArray();
        return (bad.Length == 0, bad.Length > 0 ? string.Join(" ", bad) : string.Join("; ", drives.GroupBy(x => x.j.c.Item1).Select(g => FormattableString.Invariant($"{g.Key} {g.Sum(x => x.d.Shifts.Count) / g.Sum(x => x.d.Km):F1} changes a km, {g.Sum(x => x.d.Hunts)} of {g.Sum(x => x.d.Shifts.Count)} taken back"))));
    }),
    ("lands a 1.5 m drop at 90 km/h upright", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 25, 1.5f); r.Car.RequestGear(3); float low = 9;
        r.Run(4, q => { low = MathF.Min(low, q.S.Position.Y); return Straight(q, 0.4f); });
        return (r.Up.Y > 0.99f && low > 0.18f, $"lowest CG {low:F2} m, up {r.Up.Y:F3}");
    }),
    ("crosses rough ground at 80 km/h without upset", () =>
    {
        var r = new Rig(G4(Surface.Gravel), new FuncGround((x, z) => 0.05f * MathF.Sin(z * 0.9f) + 0.03f * MathF.Sin(x * 2 + z * 0.37f), (_, _) => Surface.Gravel), 22);
        r.Car.RequestGear(3); float min = 1; r.Run(10, q => { min = MathF.Min(min, q.Up.Y); return Straight(q, 0.4f); });
        return (min > 0.95f && MathF.Abs(r.S.Position.X) < 15, $"worst tilt {MathF.Acos(min) * 57.3f:F1} deg, drift {r.S.Position.X:F1} m");
    }),
    ("braking turns the car in; with the balance at the rear it swings the tail, tarmac", () => BrakeIn(Surface.Tarmac, 24, 0.35f)),
    ("braking turns the car in; with the balance at the rear it swings the tail, gravel", () => BrakeIn(Surface.Gravel, 22)),
    ("braking into a bend and easing off the pedal brings the car round clearly more than turning in without the brake", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car, s, speed, least) in new[] { ("Stratos", g4, Surface.Tarmac, 28f, 1.25f), ("Stratos", g4, Surface.Gravel, 22f, 1.05f), ("Delta", delta, Surface.Tarmac, 28f, 1.05f), ("Delta", delta, Surface.Gravel, 22f, 1.05f), ("Impreza", impreza, Surface.Tarmac, 28f, 1.05f), ("Impreza", impreza, Surface.Gravel, 22f, 1.05f) }) // the Peugeot has a test of its own: with front-wheel drive, lifting off alone does most of it
        {
            // Heading won per metre with the same steering from the same speed.
            (float turn, float slide, float from) Go(float brake, float v)
            {
                var r = new Rig(G4(s, car), Flat(s), v); r.Car.Assists.Abs = 0; r.Car.Assists.AutoGears = false; r.Car.RequestGear(3); r.Run(0.5f, _ => new CarInput { Throttle = 0.2f }); r.Run(0.6f, _ => new CarInput { Brake = brake, Throttle = brake > 0 ? 0 : 0.15f });
                float from = r.Speed, t0 = r.Time, way = 0, turn = 0, slide = 0, limit = MathF.Atan(r.Car.Spec.On(s).AnglePeak) + r.Car.Spec.Wheelbase * r.Car.Spec.On(s).Mu * 8.3f / (from * from);
                r.Run(1.6f, q => { float t = q.Time - t0; way += q.Speed * Rig.Dt; turn += q.YawRate * Rig.Dt; slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Brake = brake * MathF.Max(0, 1 - t / 1.2f), Steer = limit * 0.5f * MathF.Min(1, t * 4) }; }); return (turn / way, slide, from);
            }
            var with = Go(0.45f, speed); var without = Go(0, with.from); float more = with.turn / without.turn; ok &= more > least && with.slide < 35; text.Add($"{name} {s} {100 * (more - 1):F0}% more, tail out {with.slide:F0} deg");
        }
        return (ok, string.Join("; ", text));
    }),
    ("without ABS both axles lock close together, with four-wheel drive the front first, and a panic stop stays straight", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
            foreach (var s in new[] { Surface.Tarmac, Surface.Gravel }) { var (f, b) = Locks(s, car); ok &= MathF.Max(f, b) < 0.95f && MathF.Abs(b - f) < 0.12f && (car == g4 || b >= f) && StraightStop(s, 0, car).Item1; text.Add($"{name} {s} at {100 * f:F0}% and {100 * b:F0}% of the pedal"); }
        return (ok, string.Join(", ", text));
    }),
    ("rods guide a wheel as the textbooks say", () =>
    {
        // Seen from the front, the wheel turns about the point where the lines of its arms cross, and the roll centre lies on the line
        // from the tyre to that point. Level arms of equal length have no such point: the wheel stays upright.
        const float Half = 0.7f, R = 0.3f; float[] P(float x, float y, float z) => [x, y, z];
        AxleSpec Arms(float inLow, float yLow, float inHigh, float yHigh) => new() { Hub = R, Links = [[P(inLow, yLow, -0.15f), P(0.65f, 0.18f, 0)], [P(inLow, yLow, 0.15f), P(0.65f, 0.18f, 0)], [P(inHigh, yHigh, -0.1f), P(0.62f, 0.42f, 0)], [P(inHigh, yHigh, 0.1f), P(0.62f, 0.42f, 0)], [P(inLow, yLow, 0.12f), P(0.65f, 0.18f, 0.12f)]] };
        Suspension Build(AxleSpec a) => Suspension.Of(a, "test", Half, R, 0, 0.08f, 0.08f, 0, 0, 0, 0);
        float Centre(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            float m = (by - ay) / (bx - ax), n = (dy - cy) / (dx - cx), x = (cy - ay + m * ax - n * cx) / (m - n), y = ay + m * (x - ax); return Half * y / (Half - x);
        }
        var level = Build(Arms(0.35f, 0.18f, 0.32f, 0.42f)); var up = level.At(0.05f); bool upright = MathF.Abs(up.Camber) < 0.0005f && MathF.Abs(up.Toe) < 0.0005f && MathF.Abs(Half * level.At(0).FootOut) < 0.002f;
        var wish = Build(Arms(0.33f, 0.20f, 0.40f, 0.38f)); float w = Half * wish.At(0).FootOut, wb = Centre(0.33f, 0.20f, 0.65f, 0.18f, 0.40f, 0.38f, 0.62f, 0.42f);
        var leg = new AxleSpec { Hub = R, Links = [[P(0.33f, 0.21f, -0.15f), P(0.68f, 0.18f, 0)], [P(0.33f, 0.21f, 0.15f), P(0.68f, 0.18f, 0)], [P(0.33f, 0.21f, 0.12f), P(0.68f, 0.18f, 0.12f)]], Strut = [P(0.58f, 0.78f, 0), P(0.64f, 0.36f, 0)] };
        float s = Half * Build(leg).At(0).FootOut, sb = Centre(0.33f, 0.21f, 0.68f, 0.18f, 0.58f, 0.78f, 0.58f + 0.42f, 0.78f + 0.06f);
        return (upright && MathF.Abs(w - wb) < 0.003f && MathF.Abs(s - sb) < 0.003f, $"level arms keep the wheel upright: {upright}; roll centre with wishbones {w * 1000:F0} mm, drawn {wb * 1000:F0}; with a strut {s * 1000:F0} mm, drawn {sb * 1000:F0}");
    }),
    ("wheels stand as the car files say, alike on both sides, and hardly steer by themselves over bumps", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
            foreach (string setup in new[] { "tarmac", "gravel" })
            {
                var spec = CarSpec.Parse(car, setup); var r = new Rig(spec, Flat(Surface.Tarmac)); r.Run(3, _ => new CarInput { Brake = 0.3f }); var c = r.Car; float worst = 0;
                for (int i = 0; i < 4; i += 2)
                {
                    var p = c.Axle(i == 0).At(0); var (l, right) = (c.AxleDirection(i), c.AxleDirection(i + 1)); var (hl, hr) = (c.HubPosition(i), c.HubPosition(i + 1));
                    ok &= MathF.Abs(p.Camber * 57.3f - (i == 0 ? spec.CamberFront : spec.CamberRear)) < 0.02f && MathF.Abs(p.Toe * 57.3f - (i == 0 ? spec.ToeFront : spec.ToeRear)) < 0.02f;
                    ok &= MathF.Abs(l.X - right.X) + MathF.Abs(l.Y + right.Y) + MathF.Abs(l.Z + right.Z) < 0.001f && MathF.Abs(hl.X + hr.X) + MathF.Abs(hl.Y - hr.Y) + MathF.Abs(hl.Z - hr.Z) < 0.002f && MathF.Abs(c.Wheels[i].Camber - p.Camber) < 0.003f;
                    foreach (float y in new[] { -0.04f, 0.04f }) worst = MathF.Max(worst, MathF.Abs(c.Axle(i == 0).At(y).Toe - p.Toe) * 57.3f);
                }
                ok &= worst < 0.25f; text.Add($"{name} {setup} {worst:F2} deg over 40 mm");
            }
        // Caster shows as camber that comes with steering. The road car has 3.67 to 4.67 degrees.
        var front = new Vehicle(CarSpec.Parse(delta, "tarmac")).Axle(true); float caster = MathF.Asin((front.At(0, 0.07f).Camber - front.At(0, -0.07f).Camber) / 0.14f) * 57.3f; ok &= caster is > 3.6f and < 4.8f;
        return (ok, $"toe moves by at most {string.Join(", ", text)}; Delta caster {caster:F1} deg");
    }),
    ("rods that slope against the dive hold the nose up", () =>
    {
        float Dive(float tilt) { var spec = G4(Surface.Tarmac, delta); foreach (var l in spec.Front!.Links) l[0][1] += tilt * (l[0][2] > 0.1f ? 1 : 0); var r = new Rig(spec, Flat(Surface.Tarmac), 28); r.Car.RequestGear(4); r.Run(0.5f, q => Straight(q, 0.2f)); float d = 0; r.Run(1, q => { d = MathF.Max(d, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 0.6f); }); return d; }
        float level = Dive(0), sloped = Dive(0.03f); return (level > sloped + 0.15f && sloped > 0.5f, $"{level:F2} deg as it is, {sloped:F2} with the arm's rear pivot 30 mm higher");
    }),
    ("full braking stays straight, tarmac", () => StraightStop(Surface.Tarmac, 0.5f)),
    ("full braking stays straight, gravel", () => StraightStop(Surface.Gravel, 0.5f)),
    ("traction and stability control tame a floored throttle in a gravel bend, more at each level", () =>
    {
        float Slide(Action<Assists, float> set, float level)
        {
            var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 14); r.Car.Assists.AutoGears = false; set(r.Car.Assists, level); r.Car.RequestGear(2); float m = 0;
            r.Run(3.5f, q => { m = MathF.Max(m, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Throttle = q.Time > 0.8f ? 1 : 0.2f, Steer = 0.12f }; }); return m;
        }
        bool Falls(float[] v) => v[0] > 22 && v[1] < v[0] - 3 && v[2] < v[1] - 4 && v[3] < v[2] - 4 && v[3] < 12;
        float[] levels = [0, 1 / 3f, 2 / 3f, 1]; var tc = levels.Select(l => Slide((a, v) => a.Traction = v, l)).ToArray(); var st = levels.Select(l => Slide((a, v) => a.Stability = v, l)).ToArray();
        return (Falls(tc) && Falls(st), $"slide with traction control {string.Join(" / ", tc.Select(v => v.ToString("F0")))} deg, with stability {string.Join(" / ", st.Select(v => v.ToString("F0")))} deg");
    }),
    ("ABS lets you steer under full braking, more at each level", () =>
    {
        float Steered(float level)
        {
            var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 25); r.Car.Assists.AutoGears = r.Car.Assists.AutoClutch = false; r.Car.Assists.Abs = level; r.Car.RequestGear(3);
            r.Run(0.3f, q => Straight(q, 0.2f)); r.Run(1.5f, _ => new CarInput { Brake = 1, ClutchPedal = 1, Steer = 0.15f }); return r.S.Position.X;
        }
        var v = new[] { 0, 1 / 3f, 2 / 3f, 1 }.Select(Steered).ToArray();
        return (v[0] < 0.3f && v[1] > v[0] + 0.6f && v[2] > v[1] + 1 && v[3] > v[2] + 0.2f, $"moves aside {string.Join(" / ", v.Select(x => x.ToString("F1")))} m in 1.5 s");
    }),
    ("nose dives clearly under braking on gravel", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 25); r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.2f)); float dive = 0;
        r.Run(1, q => { dive = MathF.Max(dive, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 1); });
        return (dive is > 2.8f and < 5.5f, $"{dive:F1} deg");
    }),
    ("each tyre stops shortest on its own surface", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var s in new[] { Surface.Tarmac, Surface.Gravel })
        {
            var d = new[] { "tarmac", "gravel" }.ToDictionary(t => t, t => BrakeDistance(s, 0.5f, t));
            ok &= d.MinBy(p => p.Value).Key == s.ToString().ToLowerInvariant();
            text.Add($"on {s}: " + string.Join(" ", d.Select(p => $"{p.Key} {p.Value:F0} m")));
        }
        return (ok, string.Join("; ", text));
    }),
    ("does not roll over in a full-lock tarmac turn", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 25); r.Car.RequestGear(3); var f = new SteeringFilter { Help = 0 }; float min = 1;
        r.Run(5, q => { min = MathF.Min(min, q.Up.Y); return new CarInput { Throttle = 0.3f, Steer = f.Update(Rig.Dt, 1, true, q.Car) }; });
        return (min > 0.96f, $"worst tilt {MathF.Acos(min) * 57.3f:F1} deg");
    }),
    ("settles by itself after a steering kick at 180 km/h", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 50); r.Car.RequestGear(5); float early = 0, late = 0;
        r.Run(5, q => { float y = MathF.Abs(q.YawRate); if (q.Time < 2) early = MathF.Max(early, y); if (q.Time > 4) late = MathF.Max(late, y);
            return new CarInput { Throttle = 0.6f, Steer = q.Time is > 1f and < 1.2f ? 0.03f : 0 }; });
        return (early > 0.05f && late < early * 0.1f, $"yaw peak {early:F3}, after 3 s {late:F4} rad/s");
    }),
    ("tarmac tyres on grass: clearly less grip than on the road, but the car still stops, turns and pulls away", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
        {
            float Stop(Surface s, string tyres) { var r = new Rig(CarSpec.Parse(car, tyres), Flat(s), 80 / 3.6f); r.Car.Assists.Abs = 0.5f; r.Car.RequestGear(3); r.Run(0.3f, q => Straight(q, 0.2f)); float z = r.S.Position.Z; while (r.Speed > 0.5f && r.Time < 20) r.Step(Straight(r, 0, 1)); return z - r.S.Position.Z; }
            float road = Stop(Surface.Tarmac, "tarmac"), grass = Stop(Surface.Grass, "tarmac"), block = Stop(Surface.Grass, "gravel");
            var go = new Rig(CarSpec.Parse(car, "tarmac"), Flat(Surface.Grass)); while (go.Kmh < 50 && go.Time < 20) go.Step(Straight(go, 0.6f));
            var t = new Rig(CarSpec.Parse(car, "tarmac"), Flat(Surface.Grass), 80 / 3.6f); t.Car.RequestGear(3); float slide = 0;
            float Heading() => MathF.Atan2(t.S.Velocity.X, -t.S.Velocity.Z); CarInput Bend(Rig q) { slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Steer = 0.1f }; } // off the throttle, where the tail is lightest
            t.Run(1, q => Straight(q, 0.2f)); t.Run(0.5f, Bend); float from = Heading(); t.Run(1, Bend); float turn = (Heading() - from) * t.Speed / 9.81f;
            ok &= grass > road * (car == gta ? 1.5f : 1.6f) && grass > block && grass < 38 && turn is > 0.52f and < 0.68f && slide < 18 && go.Time < (car == peugeot ? 12.5f : car == xsara ? 10.5f : car == gta ? 11f : 8.5f); // front-wheel drive takes the weight off the wheels that pull
            text.Add($"{name}: from 80 in {grass:F0} m (road {road:F0}, gravel tyres {block:F0}), turns {turn:F2} g with the tail {slide:F0} deg out, 0-50 in {go.Time:F1} s");
        }
        return (ok, string.Join("; ", text));
    }),
    ("the Stratos has a cable handbrake: a small pull does little, a good one swings the tail, only a hard one locks the wheels", () =>
    {
        (float slide, float locked) Pull(float lever, bool clutch)
        {
            var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 60 / 3.6f); r.Car.Assists.AutoGears = r.Car.Assists.AutoClutch = false; r.Car.RequestGear(2); r.Run(0.5f, _ => new CarInput { Throttle = 0.1f });
            r.Run(0.35f, _ => new CarInput { ClutchPedal = clutch ? 1 : 0, Steer = 0.12f }); float from = r.Time, slide = 0, locked = 9;
            r.Run(1, q =>
            {
                slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); if (locked > 8 && q.Car.Wheels[2].Omega < 2 && q.Car.Wheels[3].Omega < 2) locked = q.Time - from;
                return new CarInput { ClutchPedal = clutch ? 1 : 0, Steer = 0.12f, Handbrake = lever };
            });
            return (slide, locked);
        }
        var small = Pull(0.3f, true); var good = Pull(0.7f, true); var hard = Pull(1, true); var geared = Pull(1, false);
        return (small.slide < 4 && small.locked > 8 && good.slide is > 20 and < 60 && good.locked > 8 && hard.locked is > 0.2f and < 0.6f && geared.slide > 20,
                $"tail {small.slide:F0} deg at 30%, {good.slide:F0} at 70% without locking, wheels locked after {hard.locked:F2} s at a full pull; {geared.slide:F0} deg with the clutch left in");
    }),
    ("handbrake swings the tail on gravel", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 18); r.Car.RequestGear(2); float slip = 0;
        r.Run(1.6f, q => { slip = MathF.Max(slip, MathF.Abs(q.Car.SlipAngle)); return new CarInput { Handbrake = q.Time > 0.3f ? 1 : 0, Steer = 0.35f }; });
        return (slip > 0.5f, $"slip angle {slip * 57.3f:F0} deg");
    }),
    ("a keyboard driver can hold a gravel power slide", () =>
    {
        // Only on/off keys: steer to keep a constant turn, stay on the throttle.
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 15); r.Car.RequestGear(2); var f = new SteeringFilter(); float max = 0, sum = 0; int n = 0;
        r.Run(10, q =>
        {
            float want = 0.45f, e = want - q.YawRate; float key = e > 0.08f ? 1 : e < -0.08f ? -1 : 0;
            if (q.Time > 2) { max = MathF.Max(max, MathF.Abs(q.Car.SlipAngle)); sum += MathF.Abs(q.Car.SlipAngle); n++; }
            return new CarInput { Throttle = q.Speed < 17 ? 1 : 0.5f, Steer = f.Update(Rig.Dt, key, true, q.Car) };
        });
        return (max < 1.0f && r.Speed > 9, $"mean slip {sum / n * 57.3f:F0} deg, worst {max * 57.3f:F0} deg, {r.Kmh:F0} km/h");
    }),
    ("keyboard slalom at 80 km/h on gravel stays in control", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 22); r.Car.RequestGear(3); var f = new SteeringFilter(); float max = 0;
        r.Run(12, q =>
        {
            max = MathF.Max(max, MathF.Abs(q.Car.SlipAngle)); float phase = q.Time % 2.4f;
            return new CarInput { Throttle = q.Speed < 22 ? 0.7f : 0.2f, Steer = f.Update(Rig.Dt, phase < 0.6f ? 1 : phase is > 1.2f and < 1.8f ? -1 : 0, true, q.Car) };
        });
        return (max < 0.9f, $"worst slip {max * 57.3f:F0} deg");
    }),
    ("slides come easily and wait for the driver, by the tyres alone: in every car a clumsy thumb that steers against them itself holds them, and nothing spins", () =>
    {
        // Once with the little steering help the game starts with and once without any, as the physics must do it.
        bool ok = true; var text = new List<string>();
        foreach (var (name, a, b) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) }.AsParallel().AsOrdered().Select(c => (c.Item1, SlideBench.Sums(c.Item2), SlideBench.Sums(c.Item2, 0))))
        {
            float least = name is "Peugeot" or "Xsara" ? 0.18f : 0.5f; // pulled by its front wheels, it lives on its momentum alone
            ok &= a.begin > 0.45f && a.thumb > least && b.thumb > least && a.spins + b.spins == 0;
            text.Add($"{name} {100 * a.begin:F0}% of the tricks work, held {100 * a.thumb:F0}% of the time, {100 * b.thumb:F0}% without help, {a.spins + b.spins} spins");
        }
        return (ok, string.Join("; ", text));
    }),
    ("handbrake and full brake together slide the car about as far as the handbrake alone: every car, both surfaces, 50 to 110 km/h, to either side, with the ABS at medium and full", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) })
            foreach (var s in new[] { Surface.Tarmac, Surface.Gravel })
            {
                float least = 9, most = 0, widest = 0, uneven = 0;
                foreach (float kmh in new[] { 50f, 70, 90, 110 }) foreach (float abs in new[] { 2 / 3f, 1 }) foreach (float brake in new[] { 0.5f, 1 })
                {
                    float alone = SlideBench.Hand(G4(s, car), s, kmh, 0, abs), both = SlideBench.Hand(G4(s, car), s, kmh, brake, abs), other = SlideBench.Hand(G4(s, car), s, kmh, brake, abs, -1);
                    least = MathF.Min(least, both / alone); most = MathF.Max(most, both / alone); widest = MathF.Max(widest, MathF.Max(both, other)); uneven = MathF.Max(uneven, MathF.Abs(both - other));
                }
                ok &= least > 0.7f && most < 1.6f && widest < 82 && uneven < (car == gta ? 12 : 3); // a live axle is not the same to both sides
                text.Add($"{name} {s} {100 * least:F0} to {100 * most:F0}%, {widest:F0} deg at most, left and right {uneven:F0} deg apart");
            }
        return (ok, string.Join("; ", text));
    }),
    ("fast bends on tarmac stay calm: at 110 to 170 km/h neither power, lifting off nor the brake throws the tail out, whatever the stick does", () =>
    {
        // Asked for by the player: easy slides at low speed had made the cars swing round at high speed. The flick from one side to the other may do more.
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) })
        {
            float Most(bool flick) => (from v in new[] { 110, 140, 170 } from st in new[] { 0.3f, 0.5f, 0.75f, 1 } from how in Enum.GetValues<SlideBench.Turn>() where flick == (how == SlideBench.Turn.Flick) select SlideBench.Fast(G4(Surface.Tarmac, car), Surface.Tarmac, v / 3.6f, st, how).most).Max();
            float plain = Most(false), flick = Most(true); ok &= plain < 20 && flick < 40; text.Add($"{name} {plain:F0} deg, flicked {flick:F0}");
        }
        return (ok, string.Join("; ", text));
    }),
    ("fast bends on gravel slide, but can be caught: at 110 to 170 km/h a driver who reacts late loses no car, whatever he does", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) })
        {
            var all = (from v in new[] { 110, 140, 170 } from st in new[] { 0.3f, 0.5f, 0.75f, 1 } from how in Enum.GetValues<SlideBench.Turn>() select SlideBench.Fast(G4(Surface.Gravel, car), Surface.Gravel, v / 3.6f, st, how)).ToArray();
            ok &= all.All(a => !a.lost) && all.Average(a => a.most) < 17; text.Add($"{name} {all.Average(a => a.most):F0} deg on average, {all.Max(a => a.most):F0} at most, {all.Count(a => a.lost)} lost");
        }
        return (ok, string.Join("; ", text));
    }),
    ("full power in a bend slides the cars instead of throwing them round, and the handbrake turns them without spinning them", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("GTA", gta), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("Xsara", xsara) })
            foreach (var s in new[] { Surface.Tarmac, Surface.Gravel })
            {
                float power = SlideBench.Begin(G4(s, car), s, 20, SlideBench.Way.Power), hand = SlideBench.Begin(G4(s, car), s, 20, SlideBench.Way.Handbrake);
                ok &= (power > 15 || name is "Peugeot" or "Xsara" && s == Surface.Tarmac) && power < 60 && hand is > 20 and < 70; text.Add($"{name} {s} {power:F0} and {hand:F0} deg");
            }
        return (ok, string.Join("; ", text));
    }),
    ("steering goes light past the grip limit", () =>
    {
        float At(float steer) { var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 20); r.Car.RequestGear(3); r.Run(0.6f, q => new CarInput { Throttle = 0.2f, Steer = steer }); return -r.Car.SteerTorque; }
        float small = At(0.05f), big = At(0.4f); return (small > 20 && big < small, $"{small:F0} Nm at 3 deg, {big:F0} Nm at 23 deg");
    }),
    ("a steering wheel that nobody holds stays calm, parked on any slope and pulling away on rough, leaning roads", () =>
    {
        // A light wheel with little friction, 3.9 Nm at full force and an answer 12 ms late, like a desktop one. Degrees at the rim.
        (float far, float end) Free(string car, Surface s, float lean, float climb, bool rough, float throttle, float nudge)
        {
            var r = new Rig(G4(s, car), new BumpyGround(rough ? 1 : 0, new FuncGround((x, z) => x * lean - z * climb, (_, _) => s)), 0, 0.02f); r.Car.Assists.Abs = 0; bool parked = throttle == 0;
            float ratio = r.Car.Spec.SteerTurns * 180 / r.Car.Spec.MaxSteerDeg / 1.5f, hand = 0, speed = 0, far = 0; var late = new Queue<float>(new float[3]); bool nudged = false;
            r.Run(4.5f, q =>
            {
                bool go = q.Time > 1; if (go && !nudged) { nudged = true; hand = nudge / 57.3f; }
                late.Enqueue(Math.Clamp(q.Car.WheelForce(1.5f) * 0.6f, -1, 1)); float push = late.Dequeue() * 3.9f;
                if (go) { speed += (push - speed * 0.02f) / 0.035f * Rig.Dt; speed -= MathF.Sign(speed) * MathF.Min(MathF.Abs(speed), 0.05f / 0.035f * Rig.Dt); hand = Math.Clamp(hand + speed * Rig.Dt, -5.2f, 5.2f); far = MathF.Max(far, MathF.Abs(hand) * 57.3f); }
                return new CarInput { Throttle = go ? throttle : 0, Handbrake = go && !parked ? 0 : 1, ClutchPedal = parked ? 1 : 0, Steer = hand / ratio };
            });
            return (far, MathF.Abs(hand) * 57.3f);
        }
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
        {
            float still = 0, rest = 0, going = 0;
            foreach (float n in new[] { 15f, -15f })
            {
                foreach (var (lean, climb) in new[] { (0f, 0f), (0.04f, 0f), (0f, 0.08f), (0f, -0.08f), (0.03f, 0.05f) }) { var (far, end) = Free(car, Surface.Tarmac, lean, climb, false, 0, n); still = MathF.Max(still, far); rest = MathF.Max(rest, end); }
                foreach (var s in new[] { Surface.Tarmac, Surface.Gravel }) foreach (float lean in new[] { 0f, 0.03f }) foreach (bool rough in new[] { false, true }) going = MathF.Max(going, Free(car, s, lean, 0, rough, 1, n).far);
            }
            ok &= still < 25 && rest < 15 && going < 70; text.Add($"{name}: nudged by 15 deg it swings to {still:F0} at most parked and rests by {rest:F0}, {going:F0} at full throttle");
        }
        return (ok, string.Join("; ", text));
    }),
    ("steering is light at a standstill, a slide helps the hands to countersteer, and road ripples don't rattle the wheel", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
        {
            var r = new Rig(G4(Surface.Tarmac, car), Flat(Surface.Tarmac)); r.Car.Assists.AutoClutch = false; r.Run(0.5f, _ => new CarInput { ClutchPedal = 1 }); float parked = 0;
            r.Run(0.5f, q => { parked = MathF.Max(parked, MathF.Abs(q.Car.WheelForce(1.5f)) * 0.6f); return new CarInput { ClutchPedal = 1, Steer = (q.Time - 0.5f) * 0.5f }; });
            // Tail out to the left on the handbrake at 45 km/h, then the wheels are turned from right to left, where the car is going.
            var d = new Rig(G4(Surface.Gravel, car), Flat(Surface.Gravel), 12.5f); d.Car.Assists.AutoClutch = false; d.Run(0.4f, _ => new CarInput { ClutchPedal = 1 }); d.Run(0.7f, _ => new CarInput { ClutchPedal = 1, Steer = 0.3f, Handbrake = 1 });
            float steer = 0.3f, most = -9; d.Run(0.45f, q => { steer -= 1.1f * Rig.Dt; if (q.Time > 1.2f) most = MathF.Max(most, q.Car.WheelForce(1.5f) * 0.6f); return new CarInput { ClutchPedal = 1, Steer = steer }; });
            // What is quicker than 8 Hz in the force on a bad road at full throttle.
            var b = new Rig(G4(Surface.Tarmac, car), new BumpyGround(1), 22); b.Car.RequestGear(3); float slow = 0, sum = 0; int n = 0; b.Run(5, q => { float f = q.Car.WheelForce(1.5f) * 0.6f; slow += (f - slow) * 0.19f; if (q.Time > 1) { sum += (f - slow) * (f - slow); n++; } return new CarInput { Throttle = q.Speed < 26 ? 1 : 0.5f, Steer = 0.05f * MathF.Sin(q.Time * 3.5f) }; });
            float shake = MathF.Sqrt(sum / n); ok &= parked < 0.4f && most < 0 && shake < 0.08f; text.Add($"{name} {100 * parked:F0}% of the wheel's force parked, in a slide {-100 * most:F0}% or more towards countersteering, {100 * shake:F1}% shaking");
        }
        return (ok, string.Join("; ", text));
    }),
    ("all cars load the steering wheel alike, without running out of force", () =>
    {
        // Strongest pull while the steering is slowly turned in, at the strength the game starts with.
        float Most(Surface s, string car) { var r = new Rig(G4(s, car), Flat(s), 22); r.Car.RequestGear(3); float m = 0; r.Run(2.5f, q => { if (q.Time > 0.3f) m = MathF.Max(m, MathF.Abs(q.Car.WheelForce(1.5f)) * 0.6f); return new CarInput { Throttle = 0.3f, Steer = q.Time * 0.14f }; }); return m; }
        var text = new List<string>(); bool ok = true;
        foreach (var s in new[] { Surface.Tarmac, Surface.Gravel }) { float a = Most(s, g4), b = Most(s, delta), c = Most(s, impreza), d = Most(s, peugeot), e = Most(s, gta), x = Most(s, xsara); ok &= new[] { a, b, c, d, e, x }.All(f => f is > 0.3f and < 1 && f / a is > 0.75f and < 1.33f); text.Add($"{s} {a:F2}, {b:F2}, {c:F2}, {d:F2}, {e:F2} and {x:F2}"); }
        return (ok, "Stratos, Delta, Impreza, Peugeot, GTA and Xsara: " + string.Join(", ", text));
    }),
    ("manual clutch and H-shifter drive away", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac)); r.Car.Assists.AutoGears = r.Car.Assists.AutoClutch = false;
        r.Run(5, q => { if (q.Time > 3) q.Car.RequestGear(2); return new CarInput { Throttle = 0.6f, ClutchPedal = q.Time is > 2.9f and < 3.3f ? 1 : MathF.Max(0, 1 - q.Time) }; });
        return (r.Car.Gear == 2 && r.Kmh is > 40 and < 60, $"gear {r.Car.Gear}, {r.Kmh:F0} km/h");
    }),
    // --- The Delta: four-wheel drive and a turbo ---
    ("Delta 0-100 km/h, revs held on the line, and quicker off it on gravel than the Stratos", () =>
    {
        float Go(Surface s, string car) { var r = new Rig(G4(s, car), Flat(s)); r.Run(3, _ => new CarInput { Throttle = 1, ClutchPedal = 1, Handbrake = 1, Brake = 1 }); float t0 = r.Time; while (r.Kmh < 100 && r.Time < 30) r.Step(new CarInput { Throttle = 1 }); return r.Time - t0; }
        float tarmac = Go(Surface.Tarmac, delta), gravel = Go(Surface.Gravel, delta), two = Go(Surface.Gravel, g4);
        return (tarmac is > 3.2f and < 4.2f && gravel is > 4f and < 5.2f && two - gravel > 1, $"tarmac {tarmac:F2} s, gravel {gravel:F2} s against {two:F2} s");
    }),
    ("Delta makes the published power and torque", () =>
    {
        var c = G4(Surface.Tarmac, delta); var peak = Enumerable.Range(20, 59).Select(k => k * 100f).MaxBy(n => n * c.TorqueAt(n, 1)); float hp = peak * c.TorqueAt(peak, 1) * MathF.Tau / 60 / 745.7f;
        return (hp is > 326 and < 334 && peak is > 6500 and < 7300 && c.PeakTorque == 535, $"{hp:F0} bhp at {peak:F0} rpm, {c.PeakTorque} Nm");
    }),
    ("Delta drives all four wheels, a little more at the back", () =>
    {
        var r = new Rig(G4(Surface.Tarmac, delta), Flat(Surface.Tarmac), 24); r.Car.RequestGear(3); float front = 0, all = 0;
        r.Run(2.5f, q => { if (q.Time > 1.5f) { front += q.Car.Wheels[0].ForceX + q.Car.Wheels[1].ForceX; all += q.Car.Wheels.Sum(w => w.ForceX); } return new CarInput { Throttle = 1 }; });
        return (front / all is > 0.42f and < 0.52f && all > 0, $"{100 * front / all:F0}% at the front");
    }),
    ("Delta turbo lags low down, answers quickly higher up, and drops when you lift", () =>
    {
        // From cruising to full throttle in third at two speeds.
        (float time, float lost) Lag(float rpm) { var spec = G4(Surface.Tarmac, delta); var r = new Rig(spec, Flat(Surface.Tarmac), rpm / 9.549f / spec.Ratio(3) * spec.WheelRadius); r.Car.Assists.AutoGears = false; r.Car.RequestGear(3); r.Run(0.6f, _ => new CarInput { Throttle = 0.08f });
            float t0 = r.Time; while (r.Car.Boost < 0.8f && r.Time < 9) r.Step(new CarInput { Throttle = 1 }); float t = r.Time - t0; r.Run(1, _ => default); return (t, r.Car.Boost); }
        var low = Lag(2600); var high = Lag(5000);
        return (low.time is > 0.8f and < 2.5f && high.time is > 0.2f and < 0.8f && high.lost < 0.2f, $"{low.time:F2} s from 2600 rpm, {high.time:F2} s from 5000, {100 * high.lost:F0}% left a second after lifting");
    }),
    ("Delta: braking turns the car in; with the balance at the rear it swings the tail, tarmac", () => BrakeIn(Surface.Tarmac, 24, 0.35f, delta)),
    ("Delta: braking turns the car in; with the balance at the rear it swings the tail, gravel", () => BrakeIn(Surface.Gravel, 22, 0.6f, delta)),
    ("Delta stops straight and in a sensible distance", () =>
    {
        var (a, ta) = StraightStop(Surface.Tarmac, 0.5f, delta); var (b, tb) = StraightStop(Surface.Gravel, 0.5f, delta); float t = BrakeDistance(Surface.Tarmac, 0.5f, null, delta), g = BrakeDistance(Surface.Gravel, 0.5f, null, delta);
        return (a && b && t is > 29 and < 38 && g is > 46 and < 62, $"{t:F0} m on tarmac, {g:F0} m on gravel; {ta}; {tb}");
    }),
    ("Delta corners hard and pushes on a little at the limit", () =>
    {
        var (t, bt) = Skidpad(Surface.Tarmac, delta); var (g, bg) = Skidpad(Surface.Gravel, delta);
        return (t is > 0.95f and < 1.25f && g is > 0.55f and < 0.85f && bt > 0.1f && bg > 0.1f, $"tarmac {t:F2} g, gravel {g:F2} g, front minus rear slip {bt:F2} and {bg:F2}");
    }),
    ("Delta loads its front wheels when braking and dives visibly", () =>
    {
        var r = new Rig(G4(Surface.Gravel, delta), Flat(Surface.Gravel), 25); r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.2f)); float Front() => r.Car.Wheels[0].Load + r.Car.Wheels[1].Load; float before = Front(), most = 0, dive = 0;
        r.Run(1, q => { most = MathF.Max(most, Front()); dive = MathF.Max(dive, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 1); });
        return (dive is > 2.5f and < 5.5f && most > before * 1.2f, $"{dive:F1} deg, front {before / 9.81f:F0} to {most / 9.81f:F0} kg");
    }),
    ("Delta is calmer than the Stratos on a floored throttle, and the helps still work", () =>
    {
        float Slide(string car, Action<Assists>? set = null) { var r = new Rig(G4(Surface.Gravel, car), Flat(Surface.Gravel), 14); r.Car.Assists.AutoGears = false; set?.Invoke(r.Car.Assists); r.Car.RequestGear(2); float m = 0; r.Run(3.5f, q => { m = MathF.Max(m, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Throttle = q.Time > 0.8f ? 1 : 0.2f, Steer = 0.12f }; }); return m; }
        float four = Slide(delta), two = Slide(g4), tc = Slide(delta, a => a.Traction = 1), st = Slide(delta, a => a.Stability = 1);
        return (four < two && tc < four && st < four, $"slide {four:F0} deg against {two:F0}, {tc:F0} with traction control, {st:F0} with stability");
    }),
    ("Delta handbrake swings the tail, and the car settles after a kick at 180 km/h", () =>
    {
        var r = new Rig(G4(Surface.Tarmac, delta), Flat(Surface.Tarmac), 16); r.Car.RequestGear(2); float slip = 0; r.Run(1.6f, q => { slip = MathF.Max(slip, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Handbrake = q.Time > 0.3f ? 1 : 0, Steer = 0.35f }; });
        var k = new Rig(G4(Surface.Tarmac, delta), Flat(Surface.Tarmac), 50); k.Car.RequestGear(5); float early = 0, late = 0;
        k.Run(5, q => { float y = MathF.Abs(q.YawRate); if (q.Time < 2) early = MathF.Max(early, y); if (q.Time > 4) late = MathF.Max(late, y); return new CarInput { Throttle = 0.6f, Steer = q.Time is > 1f and < 1.2f ? 0.03f : 0 }; });
        return (slip > 25 && early > 0.05f && late < early * 0.1f, $"{slip:F0} deg on tarmac; yaw {early:F2} then {late:F4} rad/s");
    }),
    ("Delta sound: a four's note that follows the revs, a turbo that is heard but never shrill, and it never breaks", () =>
    {
        const int Fs = 44100, N = 32768; var l = new float[N]; var r = new float[N]; bool ok = true; var text = new List<string>();
        float Power(float hz, float wide = 0) { float best = 0; for (float f = hz - wide; f <= hz + wide; f += 1.4f) { double a = 0, b = 0; for (int i = 0; i < N; i++) { double w = 0.5 - 0.5 * Math.Cos(Math.Tau * i / N), p = Math.Tau * f * i / Fs; a += l[i] * w * Math.Cos(p); b += l[i] * w * Math.Sin(p); } best = MathF.Max(best, (float)(a * a + b * b)); if (wide == 0) break; } return best; }
        foreach (int rpm in new[] { 2500, 4500, 7000 })
        {
            var e = new EngineSound(Fs, "I4 turbo") { Rpm = rpm, Throttle = 1, Load = 1, Boost = 1 }; for (int i = 0; i < 4; i++) e.Fill(l, r);
            float order = Enumerable.Range(1, 40).Select(k => k * 0.5f).MaxBy(k => Power(k * rpm / 60)), peak = l.Max(MathF.Abs), rms = MathF.Sqrt(l.Average(x => x * x));
            ok &= order % 2 == 0 && peak < 1 && rms is > 0.03f and < 0.6f; text.Add($"{rpm} rpm order {order}, level {rms:F2}");
        }
        var quiet = new EngineSound(Fs, "I4 turbo") { Rpm = 5000, Throttle = 1, Load = 1 }; for (int i = 0; i < 4; i++) quiet.Fill(l, r); float High() { float p = 0; for (float f = 4000; f < 9000; f += 100) p = MathF.Max(p, Power(f, 48)); return p; } float without = High();
        var blown = new EngineSound(Fs, "I4 turbo") { Rpm = 5000, Throttle = 1, Load = 1, Boost = 1 }; for (int i = 0; i < 4; i++) blown.Fill(l, r); float with = High(); ok &= with < without * 6; text.Add($"full boost adds {10 * MathF.Log10(with / without):F0} dB to the loudest high note");
        // The whistle itself: only air, engine all but off, while the turbo spins up.
        float Air(float boost) { var e = new EngineSound(Fs, "I4 turbo") { Rpm = 1000, Throttle = 1, Boost = boost }; float[] q = new float[Fs / 4], z = new float[Fs / 4]; e.Fill(q, z); float low = 0, s = 0; foreach (float v in q) { low += (v - low) * 0.12f; s += (v - low) * (v - low); } return s; }
        float breath = 10 * MathF.Log10(Air(1) / Air(0)); ok &= breath > 1; text.Add($"spinning up is heard, {breath:F0} dB");
        // Lifting off on full boost: a breath under the engine's own sound, and no rattle of separate beats.
        (float level, float beat) Lift(float boost)
        {
            var e = new EngineSound(Fs, "I4 turbo") { Rpm = 6500, Throttle = 1, Load = 1, Boost = boost, Pops = 0 }; e.Fill(l, r); e.Throttle = e.Load = e.Boost = 0; e.Fill(l, r);
            var steps = Enumerable.Range(4, 50).Select(k => { double s = 0; for (int i = 0; i < 220; i++) s += l[k * 220 + i] * l[k * 220 + i]; return Math.Sqrt(s / 220); }).ToArray(); return ((float)steps.Average(), (float)(steps.Zip(steps.Skip(1), (p, q) => Math.Abs(p - q)).Average() / steps.Average()));
        }
        var (calm, evenly) = Lift(0); var (after, unevenly) = Lift(1); ok &= after < calm * 1.35f && unevenly < evenly + 0.05f; text.Add($"lifting off is {20 * MathF.Log10(after / calm):F1} dB louder than without boost, beating {unevenly:F2} against {evenly:F2}");
        var rng = new Random(2); var x = new EngineSound(Fs, "I4 turbo"); var a = new float[512]; var b = new float[512];
        for (int i = 0; i < 500; i++) { x.Rpm = rng.Next(0, 9000); x.Throttle = rng.Next(2); x.Load = rng.NextSingle(); x.Boost = rng.NextSingle(); x.Slide = rng.NextSingle(); x.Speed = rng.Next(60); x.Pops = 1; x.Fill(a, b); foreach (float v in a) ok &= float.IsFinite(v) && MathF.Abs(v) <= 1; }
        return (ok, string.Join("; ", text));
    }),
    // --- The Impreza: active differentials, anti-lag and a boxer ---
    ("Impreza 0-100 km/h, power and torque as published, top speed fits the gearing", () =>
    {
        float Go(Surface s) { var r = new Rig(G4(s, impreza), Flat(s)); r.Run(3, _ => new CarInput { Throttle = 1, ClutchPedal = 1, Handbrake = 1, Brake = 1 }); float t0 = r.Time; while (r.Kmh < 100 && r.Time < 30) r.Step(new CarInput { Throttle = 1 }); return r.Time - t0; }
        var c = G4(Surface.Tarmac, impreza); var peak = Enumerable.Range(20, 59).Select(k => k * 100f).MaxBy(n => n * c.TorqueAt(n, 1)); float hp = peak * c.TorqueAt(peak, 1) * MathF.Tau / 60 / 745.7f;
        var v = new Rig(c, Flat(Surface.Tarmac), 45); v.Car.RequestGear(5); v.Run(25, q => Straight(q, 1)); float tarmac = Go(Surface.Tarmac), gravel = Go(Surface.Gravel);
        return (tarmac is > 3.3f and < 4.4f && gravel is > 4f and < 5.4f && hp is > 298 and < 303 && peak is > 5300 and < 5800 && c.PeakTorque == 471 && v.Kmh is > 190 and < 216, $"tarmac {tarmac:F2} s, gravel {gravel:F2} s, {hp:F0} bhp at {peak:F0} rpm, {c.PeakTorque} Nm, {v.Kmh:F0} km/h in gear {v.Car.Gear}");
    }),
    ("Impreza: braking turns the car in; with the balance at the rear it swings the tail, tarmac", () => BrakeIn(Surface.Tarmac, 24, 0.35f, impreza)),
    ("Impreza: braking turns the car in; with the balance at the rear it swings the tail, gravel", () => BrakeIn(Surface.Gravel, 22, 0.6f, impreza)),
    ("Impreza stops straight and in a sensible distance, and dives visibly", () =>
    {
        var (a, ta) = StraightStop(Surface.Tarmac, 0.5f, impreza); var (b, tb) = StraightStop(Surface.Gravel, 0.5f, impreza); float t = BrakeDistance(Surface.Tarmac, 0.5f, null, impreza), g = BrakeDistance(Surface.Gravel, 0.5f, null, impreza), dive = 0;
        var r = new Rig(G4(Surface.Gravel, impreza), Flat(Surface.Gravel), 25); r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.2f)); r.Run(1, q => { dive = MathF.Max(dive, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 1); });
        return (a && b && t is > 28 and < 38 && g is > 44 and < 62 && dive is > 2.5f and < 5.5f, $"{t:F0} m on tarmac, {g:F0} m on gravel, dive {dive:F1} deg; {ta}; {tb}");
    }),
    ("Impreza corners a little harder than the Delta and pushes on a little at the limit", () =>
    {
        // The sideways force it holds for a second while the steering is slowly wound on; Skidpad's driver weaves too much on gravel to compare cars.
        float Hold(Surface s, string car) { var r = new Rig(G4(s, car), Flat(s), 16); r.Car.RequestGear(2); float slow = 0, best = 0; r.Run(9, q => { slow += (MathF.Abs(q.Car.Wheels.Sum(w => w.ForceY)) / q.Car.Spec.Mass / 9.81f - slow) * Rig.Dt; if (q.Time > 2) best = MathF.Max(best, slow); return new CarInput { Throttle = Math.Clamp((16 - q.Speed) * 0.5f + 0.2f, 0, 1), Steer = q.Time * 0.03f }; }); return best; }
        float t = Hold(Surface.Tarmac, impreza), dt = Hold(Surface.Tarmac, delta), g = Hold(Surface.Gravel, impreza), dg = Hold(Surface.Gravel, delta), bt = Skidpad(Surface.Tarmac, impreza).balance, bg = Skidpad(Surface.Gravel, impreza).balance;
        return (t > dt && t < dt * 1.1f && g > dg && g < dg * 1.1f && bt > 0.05f && bg > 0.05f, $"tarmac {t:F2} g against {dt:F2}, gravel {g:F2} against {dg:F2}, front minus rear slip {bt:F2} and {bg:F2}");
    }),
    ("Impreza's active differentials close under power, open for the steering, and let the handbrake lock the rear wheels", () =>
    {
        // Full throttle with the left wheels on grass: how differently the two axles turn.
        float Slip(bool active) { var spec = G4(Surface.Tarmac, impreza); if (!active) spec.ActiveCentre = spec.ActiveFront = spec.ActiveRear = []; var r = new Rig(spec, new FuncGround((_, _) => 0, (x, z) => x < 0 ? Surface.Grass : Surface.Tarmac), 6); r.Car.Assists.AutoGears = false; r.Car.RequestGear(2); float a = 0; r.Run(1.5f, q => { var w = q.Car.Wheels; a = MathF.Max(a, MathF.Abs(w[0].Omega + w[1].Omega - w[2].Omega - w[3].Omega) / 2); return Straight(q, 1); }); return a; }
        float with = Slip(true), without = Slip(false);
        // A hairpin at walking pace: axles that are held together scrub and push the car straight on.
        float Turn(float release) { var spec = G4(Surface.Tarmac, impreza); spec.ActiveSteer = release; var r = new Rig(spec, Flat(Surface.Tarmac), 5); float yaw = 0; r.Run(1.6f, q => { yaw += q.YawRate * Rig.Dt; return new CarInput { Throttle = 0.5f, Steer = q.Time > 0.3f ? 0.5f : 0 }; }); return yaw * 57.3f; }
        float free = Turn(1), tight = Turn(0); var h = new Rig(G4(Surface.Tarmac, impreza), Flat(Surface.Tarmac), 16); h.Car.RequestGear(2); float slip = 0; h.Run(1.6f, q => { slip = MathF.Max(slip, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Handbrake = q.Time > 0.3f ? 1 : 0, Steer = 0.35f }; });
        return (with < without * 0.2f && free > tight * 1.03f && slip > 25, $"half on grass the axles differ by {with:F1} rad/s, {without:F1} without; a hairpin turns it {free:F0} deg opened, {tight:F0} closed; handbrake swings it {slip:F0} deg");
    }),
    ("Impreza anti-lag keeps the boost up while the throttle is shut, and answers at once", () =>
    {
        (float kept, float time) Lift(string car) { var spec = G4(Surface.Tarmac, car); var r = new Rig(spec, Flat(Surface.Tarmac), 5500 / 9.549f / spec.Ratio(3) * spec.WheelRadius); r.Car.Assists.AutoGears = false; r.Car.RequestGear(3); r.Run(1.2f, _ => new CarInput { Throttle = 1 }); r.Run(0.7f, _ => default); float kept = r.Car.Boost, t0 = r.Time; while (r.Car.Boost < 0.85f && r.Time < 9) r.Step(new CarInput { Throttle = 1 }); return (kept, r.Time - t0); }
        var on = Lift(impreza); var off = Lift(delta); var idle = new Rig(G4(Surface.Tarmac, impreza), Flat(Surface.Tarmac)); idle.Run(4, _ => new CarInput { Handbrake = 1 });
        return (on.kept is > 0.5f and < 0.75f && on.time < off.time * 0.75f && idle.Car.Boost < 0.05f && idle.Car.Rpm < 1800, $"{100 * on.kept:F0}% left after 0.7 s, full again in {on.time:F2} s; the Delta keeps {100 * off.kept:F0}% and needs {off.time:F2} s; {100 * idle.Car.Boost:F0}% idling at {idle.Car.Rpm:F0} rpm");
    }),
    ("Impreza is calmer than the Stratos on a floored throttle, and settles after a kick at 180 km/h", () =>
    {
        float Slide(string car) { var r = new Rig(G4(Surface.Gravel, car), Flat(Surface.Gravel), 14); r.Car.Assists.AutoGears = false; r.Car.RequestGear(2); float m = 0; r.Run(3.5f, q => { m = MathF.Max(m, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Throttle = q.Time > 0.8f ? 1 : 0.2f, Steer = 0.12f }; }); return m; }
        var k = new Rig(G4(Surface.Tarmac, impreza), Flat(Surface.Tarmac), 50); k.Car.RequestGear(5); float early = 0, late = 0, four = Slide(impreza), two = Slide(g4);
        k.Run(5, q => { float y = MathF.Abs(q.YawRate); if (q.Time < 2) early = MathF.Max(early, y); if (q.Time > 4) late = MathF.Max(late, y); return new CarInput { Throttle = 0.6f, Steer = q.Time is > 1f and < 1.2f ? 0.03f : 0 }; });
        return (four < two && early > 0.05f && late < early * 0.1f, $"slide {four:F0} deg against {two:F0}; yaw {early:F2} then {late:F4} rad/s");
    }),
    ("Impreza sound: the uneven rumble of a boxer, loud bangs on lifting and in every gear change, and it never breaks", () =>
    {
        const int Fs = 44100, N = 32768; var l = new float[N]; var r = new float[N]; bool ok = true; var text = new List<string>();
        float Power(float hz) { double a = 0, b = 0; for (int i = 0; i < N; i++) { double w = 0.5 - 0.5 * Math.Cos(Math.Tau * i / N), p = Math.Tau * hz * i / Fs; a += l[i] * w * Math.Cos(p); b += l[i] * w * Math.Sin(p); } return (float)(a * a + b * b); }
        // An even four only has every second order. What lies between them is the rumble.
        float Uneven(string engine, int rpm, float load) { var e = new EngineSound(Fs, engine) { Rpm = rpm, Throttle = load, Load = load, Boost = rpm > 3500 ? load : 0 }; for (int i = 0; i < 4; i++) e.Fill(l, r); float between = 0, even = 0; for (int k = 1; k <= 16; k++) { float p = Power(k * 0.5f * rpm / 60); if (k % 4 == 0) even += p; else between += p; } return 10 * MathF.Log10(between / even); }
        foreach (var (rpm, load) in new[] { (1500, 0.1f), (3000, 1f), (5000, 1f), (7000, 1f) }) { float boxer = Uneven("B4 turbo", rpm, load), peak = l.Max(MathF.Abs), rms = MathF.Sqrt(l.Average(x => x * x)), four = Uneven("I4 turbo", rpm, load); ok &= boxer > four + 6 && boxer > -6 && peak < 1 && (rpm < 2000 || rms is > 0.03f and < 0.6f); text.Add($"{rpm} rpm {boxer:F0} dB uneven against {four:F0}, level {rms:F2}"); }
        // Loudest 10 ms in the half second after shutting the throttle, and during an upshift, against full throttle before it.
        float Loud(float[] x, int from, int to) { float m = 0; for (int i = from; i + 441 <= to; i += 220) m = MathF.Max(m, MathF.Sqrt(x.AsSpan(i, 441).ToArray().Average(v => v * v))); return m; }
        float Bang(bool lag) { var e = new EngineSound(Fs, "B4 turbo") { Rpm = 6200, Throttle = 1, Load = 1, Boost = 1 }; for (int i = 0; i < 3; i++) e.Fill(l, r); float before = Loud(l, 0, N); e.Throttle = e.Load = 0; e.Boost = 0.6f; e.AntiLag = lag ? 1 : 0; e.Fill(l, r); return Loud(l, 0, Fs / 2) / before; }
        float with = Bang(true), without = Bang(false); ok &= with > 1.15f && with > without * 1.6f; text.Add($"lifting off: {with:F2} of full throttle, {without:F2} without anti-lag");
        var rig = new Rig(G4(Surface.Tarmac, impreza), Flat(Surface.Tarmac)); var s = new EngineSound(Fs, "B4 turbo") { Pops = 0.5f }; int shifts = 0, burned = 0, was = 1; bool hit = false;
        rig.Run(9, q => { q.Car.Feed(s, q.Speed, 0); if (q.Car.Shifting) hit |= s.AntiLag > 0.3f; else { if (q.Car.Gear > was) { shifts++; if (hit) burned++; was = q.Car.Gear; } hit = false; } return Straight(q, 1); }); ok &= shifts >= 4 && burned == shifts; text.Add($"{burned} of {shifts} upshifts set it off");
        var rng = new Random(2); var a = new float[512]; var b = new float[512]; var x = new EngineSound(Fs, "B4 turbo");
        for (int i = 0; i < 500; i++) { x.Rpm = rng.Next(0, 9000); x.Throttle = rng.Next(2); x.Load = rng.NextSingle(); x.Boost = rng.NextSingle(); x.AntiLag = rng.NextSingle(); x.Slide = rng.NextSingle(); x.Speed = rng.Next(60); x.Pops = 1; x.Fill(a, b); foreach (float v in a) ok &= float.IsFinite(v) && MathF.Abs(v) <= 1; }
        return (ok, string.Join("; ", text));
    }),
    // --- The Peugeot: front-wheel drive, trailing arms and a small engine ---
    ("Peugeot 0-100 km/h, power as in its file, top speed fits the gearing", () =>
    {
        float Go(Surface s) { var r = new Rig(G4(s, peugeot), Flat(s)); r.Run(3, _ => new CarInput { Throttle = 1, ClutchPedal = 1, Handbrake = 1, Brake = 1 }); float t0 = r.Time; while (r.Kmh < 100 && r.Time < 30) r.Step(new CarInput { Throttle = 1 }); return r.Time - t0; }
        var c = G4(Surface.Tarmac, peugeot); var peak = Enumerable.Range(20, 67).Select(k => k * 100f).MaxBy(n => n * c.TorqueAt(n)); float hp = peak * c.TorqueAt(peak) * MathF.Tau / 60 / 745.7f;
        var v = new Rig(c, Flat(Surface.Tarmac), 40); v.Car.RequestGear(5); v.Run(25, q => Straight(q, 1)); float tarmac = Go(Surface.Tarmac), gravel = Go(Surface.Gravel);
        return (tarmac is > 7f and < 9f && gravel > tarmac && gravel < 11 && hp is > 117 and < 119.5f && peak is > 7300 and < 7900 && v.Car.Gear == 6 && v.Kmh is > 160 and < 172, $"tarmac {tarmac:F2} s, gravel {gravel:F2} s, {hp:F0} hp at {peak:F0} rpm, {c.PeakTorque} Nm, {v.Kmh:F0} km/h in gear {v.Car.Gear} at {v.Car.Rpm:F0} rpm");
    }),
    ("Peugeot pulls with its front wheels alone; the handbrake locks the rear ones while the engine goes on pulling", () =>
    {
        var r = new Rig(G4(Surface.Gravel, peugeot), Flat(Surface.Gravel), 14); r.Car.Assists.AutoGears = false; r.Car.RequestGear(2); float front = 0, rear = 0; r.Run(1.5f, q => { if (q.Time > 0.5f) { front += q.Car.Wheels[0].ForceX + q.Car.Wheels[1].ForceX; rear = MathF.Max(rear, MathF.Max(q.Car.Wheels[2].ForceX, q.Car.Wheels[3].ForceX)); } return Straight(q, 1); });
        var h = new Rig(G4(Surface.Tarmac, peugeot), Flat(Surface.Tarmac), 14); h.Car.Assists.AutoGears = false; h.Car.RequestGear(2); h.Run(0.5f, q => Straight(q, 0.3f)); float locked = 9, pull = 0, grip = 1, from = h.Time;
        h.Run(0.8f, q => { var w = q.Car.Wheels; if (locked > 8 && w[2].Omega < 1 && w[3].Omega < 1) locked = q.Time - from; if (q.Time > from + 0.4f) { pull = MathF.Max(pull, w[0].ForceX + w[1].ForceX); grip = MathF.Min(grip, q.Car.ClutchGrip); } return new CarInput { Throttle = 0.6f, Handbrake = 1 }; });
        var line = new Rig(G4(Surface.Tarmac, peugeot), Flat(Surface.Tarmac)); line.Run(3, _ => new CarInput { Throttle = 1, Handbrake = 1 });   // held on the line by the handbrake only
        // Traction control watches the wheels that are driven.
        float Spin(float tc) { var t = new Rig(G4(Surface.Gravel, peugeot), Flat(Surface.Gravel), 3); t.Car.Assists.Traction = tc; t.Car.Assists.AutoGears = false; float m = 0; t.Run(2, q => { if (q.Time > 0.8f) m = MathF.Max(m, q.Car.Wheels[0].SlipX); return Straight(q, 1); }); return m; }
        float off = Spin(0), full = Spin(1);
        return (front > 0 && rear < 5 && locked < 0.4f && pull > 1000 && grip > 0.5f && line.Speed < 0.2f && full < off * 0.6f, $"rear tyres push with {rear:F0} N at most; rear wheels locked after {locked:F2} s, the front ones still pull with {pull:F0} N; stands on the handbrake at full throttle, {line.Car.Rpm:F0} rpm; wheelspin {off:F1}, with traction control {full:F1}");
    }),
    ("Peugeot's rear arms are hinges: the wheels lean with the body, not against it, and the brakes pull the tail down", () =>
    {
        var axle = new Vehicle(G4(Surface.Gravel, peugeot)).Axle(false); var still = axle.At(0); float lean = 0, steer = 0, wide = 0; foreach (float y in new[] { -0.08f, -0.04f, 0.04f, 0.08f }) { var p = axle.At(y); lean = MathF.Max(lean, MathF.Abs(p.Camber - still.Camber) * 57.3f); steer = MathF.Max(steer, MathF.Abs(p.Toe - still.Toe) * 57.3f); wide = MathF.Max(wide, MathF.Abs(p.Foot.X) * 1000); }
        return (lean < 0.1f && steer < 0.3f && wide < 2 && still.Turn > 2, $"over 80 mm each way they lean by {lean:F2} deg, steer by {steer:F2} deg and move {wide:F1} mm sideways");
    }),
    ("Peugeot: braking turns the car in; with the balance at the rear it swings the tail, tarmac", () => BrakeIn(Surface.Tarmac, 24, 0.35f, peugeot)),
    ("Peugeot: braking turns the car in; with the balance at the rear it swings the tail, gravel", () => BrakeIn(Surface.Gravel, 22, 0.6f, peugeot)),
    ("Peugeot stops straight and in a sensible distance, and dives visibly", () =>
    {
        var (a, ta) = StraightStop(Surface.Tarmac, 0.5f, peugeot); var (b, tb) = StraightStop(Surface.Gravel, 0.5f, peugeot); float t = BrakeDistance(Surface.Tarmac, 0.5f, null, peugeot), g = BrakeDistance(Surface.Gravel, 0.5f, null, peugeot), dive = 0;
        var r = new Rig(G4(Surface.Gravel, peugeot), Flat(Surface.Gravel), 25); r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.2f)); r.Run(1, q => { dive = MathF.Max(dive, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 1); });
        return (a && b && t is > 28 and < 38 && g is > 44 and < 62 && dive is > 2f and < 5.5f, $"{t:F0} m on tarmac, {g:F0} m on gravel, dive {dive:F1} deg; {ta}; {tb}");
    }),
    ("Peugeot in a bend: throttle widens the line, lifting off tightens it, a light brake more so, the handbrake swings the tail, and the inner rear wheel lifts", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (s, steer) in new[] { (Surface.Tarmac, 0.11f), (Surface.Gravel, 0.13f) })
        {
            // Two seconds at 65 km/h with the same steering throughout, then the pedal. Radius from there on, in metres.
            (float radius, float slide, float inner, float g) Go(float throttle, float brake, float hand)
            {
                var r = new Rig(G4(s, peugeot), Flat(s), 18); r.Car.Assists.Abs = 0; r.Car.Assists.AutoGears = false; r.Car.RequestGear(3); r.Run(2, q => new CarInput { Throttle = Math.Clamp((18 - q.Speed) * 0.8f + 0.3f, 0, 1), Steer = steer * MathF.Min(1, q.Time * 2) });
                float inner = r.Car.Wheels[3].Load, g = r.YawRate * r.Speed / 9.81f, slide = 0, way = 0, turn = 0; r.Run(1.2f, q => { slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); way += q.Speed * Rig.Dt; turn += q.YawRate * Rig.Dt; return new CarInput { Throttle = throttle, Brake = brake, Handbrake = hand, Steer = steer }; });
                return (way / turn, slide, inner, g);
            }
            var hold = Go(0.3f, 0, 0); var gas = Go(1, 0, 0); var lift = Go(0, 0, 0); var trail = Go(0, 0.2f, 0); var hand = Go(0.3f, 0, 1);
            ok &= gas.radius > hold.radius * 1.08f && lift.radius < hold.radius * 0.95f && trail.radius < lift.radius && lift.slide < 12 && trail.slide < 25 && hand.slide > 20 && hold.inner < 250;
            text.Add($"{s} at {hold.g:F2} g: {hold.radius:F0} m, {gas.radius:F0} at full throttle, {lift.radius:F0} lifting off, {trail.radius:F0} braking lightly, handbrake {hand.slide:F0} deg, inner rear wheel {hold.inner / 9.81f:F0} kg");
        }
        return (ok, string.Join("; ", text));
    }),
    ("Peugeot corners about as hard as the Stratos, and settles after a kick at 160 km/h", () =>
    {
        float Hold(Surface s, string car) { var r = new Rig(G4(s, car), Flat(s), 16); r.Car.RequestGear(2); float slow = 0, best = 0; r.Run(9, q => { slow += (MathF.Abs(q.Car.Wheels.Sum(w => w.ForceY)) / q.Car.Spec.Mass / 9.81f - slow) * Rig.Dt; if (q.Time > 2) best = MathF.Max(best, slow); return new CarInput { Throttle = Math.Clamp((16 - q.Speed) * 0.5f + 0.2f, 0, 1), Steer = q.Time * 0.03f }; }); return best; }
        float t = Hold(Surface.Tarmac, peugeot), dt = Hold(Surface.Tarmac, delta), g = Hold(Surface.Gravel, peugeot), dg = Hold(Surface.Gravel, delta); var (st, bt) = Skidpad(Surface.Tarmac, peugeot); var (sg, bg) = Skidpad(Surface.Gravel, peugeot); var (a, _) = Skidpad(Surface.Tarmac);
        var k = new Rig(G4(Surface.Tarmac, peugeot), Flat(Surface.Tarmac), 44); k.Car.RequestGear(6); float early = 0, late = 0;
        k.Run(5, q => { float y = MathF.Abs(q.YawRate); if (q.Time < 2) early = MathF.Max(early, y); if (q.Time > 4) late = MathF.Max(late, y); return new CarInput { Throttle = 0.6f, Steer = q.Time is > 1f and < 1.2f ? 0.03f : 0 }; });
        return (t / dt is > 0.85f and < 1.03f && g / dg is > 0.85f and < 1.05f && bt > 0 && bg > 0 && early > 0.05f && late < early * 0.1f, $"tarmac {t:F2} g against {dt:F2} for the Delta, gravel {g:F2} against {dg:F2}; circle {st:F2} g (Stratos {a:F2}) and {sg:F2}, front minus rear slip {bt:F2} and {bg:F2}; yaw {early:F2} then {late:F4} rad/s");
    }),
    ("Xsara 0-100 km/h, power as published, top speed fits the gearing, gears change quicker than in the others", () =>
    {
        float Go(Surface s) { var r = new Rig(G4(s, xsara), Flat(s)); r.Run(3, _ => new CarInput { Throttle = 1, ClutchPedal = 1, Handbrake = 1, Brake = 1 }); float t0 = r.Time; while (r.Kmh < 100 && r.Time < 30) r.Step(new CarInput { Throttle = 1 }); return r.Time - t0; }
        float Change(string car) { var r = new Rig(G4(Surface.Tarmac, car), Flat(Surface.Tarmac), 30); r.Car.Assists.AutoGears = false; r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.5f)); r.Car.ShiftUp(); float t = r.Time; while (r.Car.Shifting) r.Step(Straight(r, 1)); return r.Time - t; }
        var c = G4(Surface.Tarmac, xsara); var peak = Enumerable.Range(20, 75).Select(k => k * 100f).MaxBy(n => n * c.TorqueAt(n)); float hp = peak * c.TorqueAt(peak) * MathF.Tau / 60 / 745.7f;
        var v = new Rig(c, Flat(Surface.Tarmac), 45); v.Car.RequestGear(5); v.Run(25, q => Straight(q, 1)); float tarmac = Go(Surface.Tarmac), gravel = Go(Surface.Gravel), quick = Change(xsara), slow = Change(peugeot);
        return (tarmac is > 4.8f and < 6.5f && gravel > tarmac && gravel < 10 && hp is > 277 and < 283 && peak is > 8400 and < 9000 && v.Car.Gear == 6 && v.Kmh is > 190 and < 204 && quick < slow * 0.7f, $"tarmac {tarmac:F2} s, gravel {gravel:F2} s, {hp:F0} hp at {peak:F0} rpm, {c.PeakTorque} Nm, {v.Kmh:F0} km/h in gear {v.Car.Gear} at {v.Car.Rpm:F0} rpm; a change takes {quick:F2} s, {slow:F2} in the 106");
    }),
    ("Xsara: braking turns the car in; with the balance at the rear it swings the tail, tarmac", () => BrakeIn(Surface.Tarmac, 24, 0.35f, xsara)),
    ("Xsara: braking turns the car in; with the balance at the rear it swings the tail, gravel", () => BrakeIn(Surface.Gravel, 22, 0.6f, xsara)),
    ("Xsara stops straight and in a sensible distance, and dives visibly", () =>
    {
        var (a, ta) = StraightStop(Surface.Tarmac, 0.5f, xsara); var (b, tb) = StraightStop(Surface.Gravel, 0.5f, xsara); float t = BrakeDistance(Surface.Tarmac, 0.5f, null, xsara), g = BrakeDistance(Surface.Gravel, 0.5f, null, xsara), dive = 0;
        var r = new Rig(G4(Surface.Gravel, xsara), Flat(Surface.Gravel), 25); r.Car.RequestGear(2); r.Run(1, q => Straight(q, 0.2f)); r.Run(1, q => { dive = MathF.Max(dive, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 1); });
        return (a && b && t is > 28 and < 38 && g is > 44 and < 62 && dive is > 1.5f and < 5.5f, $"{t:F0} m on tarmac, {g:F0} m on gravel, dive {dive:F1} deg; {ta}; {tb}");
    }),
    ("Xsara in a bend: throttle widens the line, lifting off tightens it, a light brake more so, the handbrake swings the tail, and the inner rear wheel gets light", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (s, steer) in new[] { (Surface.Tarmac, 0.11f), (Surface.Gravel, 0.13f) })
        {
            (float radius, float slide, float inner, float g) Go(float throttle, float brake, float hand)
            {
                var r = new Rig(G4(s, xsara), Flat(s), 18); r.Car.Assists.Abs = 0; r.Car.Assists.AutoGears = false; r.Car.RequestGear(3); r.Run(2, q => new CarInput { Throttle = Math.Clamp((18 - q.Speed) * 0.8f + 0.2f, 0, 1), Steer = steer * MathF.Min(1, q.Time * 2) });
                float inner = r.Car.Wheels[3].Load, g = r.YawRate * r.Speed / 9.81f, slide = 0, way = 0, turn = 0; r.Run(1.2f, q => { slide = MathF.Max(slide, MathF.Abs(q.Car.SlipAngle) * 57.3f); way += q.Speed * Rig.Dt; turn += q.YawRate * Rig.Dt; return new CarInput { Throttle = throttle, Brake = brake, Handbrake = hand, Steer = steer }; });
                return (way / turn, slide, inner, g);
            }
            var hold = Go(0.2f, 0, 0); var gas = Go(1, 0, 0); var lift = Go(0, 0, 0); var trail = Go(0, 0.2f, 0); var hand = Go(0.2f, 0, 1);
            ok &= gas.radius > hold.radius * 1.08f && lift.radius < hold.radius * 0.985f && trail.radius < lift.radius && lift.slide < 12 && trail.slide < 25 && hand.slide > 20 && hold.inner < (s == Surface.Tarmac ? 300 : 700);
            text.Add($"{s} at {hold.g:F2} g: {hold.radius:F0} m, {gas.radius:F0} at full throttle, {lift.radius:F0} lifting off, {trail.radius:F0} braking lightly, handbrake {hand.slide:F0} deg, inner rear wheel {hold.inner / 9.81f:F0} kg");
        }
        return (ok, string.Join("; ", text));
    }),
    ("Xsara corners about as hard as the Delta, and settles after a kick at 160 km/h", () =>
    {
        var (st, bt) = Skidpad(Surface.Tarmac, xsara); var (sg, bg) = Skidpad(Surface.Gravel, xsara); var (dt, _) = Skidpad(Surface.Tarmac, delta); var (dg, _) = Skidpad(Surface.Gravel, delta); var k = new Rig(G4(Surface.Tarmac, xsara), Flat(Surface.Tarmac), 44); k.Car.RequestGear(5); float early = 0, late = 0;
        k.Run(5, q => { float y = MathF.Abs(q.YawRate); if (q.Time < 2) early = MathF.Max(early, y); if (q.Time > 4) late = MathF.Max(late, y); return new CarInput { Throttle = 0.5f, Steer = q.Time is > 1f and < 1.2f ? 0.03f : 0 }; });
        return (st / dt is > 0.88f and < 1.10f && sg / dg is > 0.85f and < 1.08f && bt > 0 && bg > 0 && early > 0.05f && late < early * 0.1f, $"circle {st:F2} g against {dt:F2} for the Delta, gravel {sg:F2} against {dg:F2}, front minus rear slip {bt:F2} and {bg:F2}; yaw {early:F2} then {late:F4} rad/s");
    }),
    ("Xsara sound: a four that follows the revs to 9,000, louder wide open, brighter the higher it turns, a crackle on lifting, and it never breaks", () =>
    {
        const int Fs = 44100; bool sane = true;
        float[] Play(string engine, float seconds, Action<EngineSound, float> drive) { var e = new EngineSound(Fs, engine); int n = (int)(seconds * Fs) / 256 * 256; var l = new float[n]; var r = new float[n]; for (int i = 0; i < n; i += 256) { drive(e, i / (float)Fs); e.Fill(l.AsSpan(i, 256), r.AsSpan(i, 256)); } sane &= l.All(v => float.IsFinite(v) && MathF.Abs(v) <= 1); return l; }
        float Loud(float[] x) { var y = x[(int)(1.2f * Fs)..(int)(1.9f * Fs)]; return MathF.Sqrt(y.Sum(v => v * v) / y.Length); }
        float Bright(float[] x) { float low = 0, a = 0, b = 0; for (int i = Fs; i < x.Length; i++) { low += (x[i] - low) * 0.16f; a += (x[i] - low) * (x[i] - low); b += x[i] * x[i]; } return a / b; }
        float Note(float[] x) { var y = x[(Fs / 2)..(Fs / 2 + 16384)]; float best = 0, at = 0; for (float f = 60; f < 640; f += 1) { double re = 0, im = 0; for (int i = 0; i < y.Length; i++) { double p = Math.Tau * f * i / Fs; re += y[i] * Math.Cos(p); im += y[i] * Math.Sin(p); } float a = (float)(re * re + im * im); if (a > best) { best = a; at = f; } } return at; }
        float[] Steady(string engine, float rpm, float load, float cabin = 0) => Play(engine, 2, (e, _) => { e.Rpm = rpm; e.Throttle = e.Load = load; e.Pops = 0; e.Cabin = cabin; });
        var open = Steady("I4 kit", 8500, 1); float note = Note(open), firing = 8500 / 60f * 2; int bangs = 0; Play("I4 kit", 4, (e, t) => { e.Pops = 0.5f; e.Rpm = t < 1 ? 8800 : MathF.Max(2500, 8800 - (t - 1) * 2400); e.Throttle = e.Load = t < 1 ? 1 : 0; while (e.Fired.TryDequeue(out _)) bangs++; });
        bool fits = new[] { 0.5f, 1, 1.5f, 2 }.Any(k => MathF.Abs(note / (firing * k) - 1) < 0.03f); float shut = Loud(Steady("I4 kit", 8500, 0.1f)), v6 = Loud(Steady("V6", 7000, 1)), twin = Loud(Steady("I4 twin cam", 7500, 1)), inside = Loud(Steady("I4 kit", 8000, 1, 1)), v6in = Loud(Steady("V6", 7000, 1, 1)), low = Bright(Steady("I4 kit", 4000, 1)), high = Bright(open);
        return (sane && fits && Loud(open) > shut * 1.7f && Loud(open) / v6 is > 0.7f and < 1.4f && Loud(open) / twin is > 0.7f and < 1.4f && inside / v6in is > 0.7f and < 1.4f && high > low && bangs is > 3 and < 30, $"note at {note:F0} Hz with {firing:F0} firings a second; {Loud(open) / shut:F1} times as loud open as shut, {Loud(open) / v6:F2} of the Stratos, {Loud(open) / twin:F2} of the GTA, {inside / v6in:F2} of the Stratos from inside; upper half {100 * low:F0}% at 4,000 and {100 * high:F0}% at 8,500 rpm; {bangs} crackles on lifting");
    }),
    ("GTA 0-100 km/h, power as published, top speed fits the gearing", () =>
    {
        float Go(Surface s) { var r = new Rig(G4(s, gta), Flat(s)); r.Run(3, _ => new CarInput { Throttle = 1, ClutchPedal = 1, Handbrake = 1, Brake = 1 }); float t0 = r.Time; while (r.Kmh < 100 && r.Time < 40) r.Step(Straight(r, 1)); return r.Time - t0; }
        var c = G4(Surface.Tarmac, gta); var peak = Enumerable.Range(20, 72).Select(k => k * 100f).MaxBy(n => n * c.TorqueAt(n)); float hp = peak * c.TorqueAt(peak) * MathF.Tau / 60 / 735.5f;
        var top = new Rig(G4(Surface.Tarmac, gta), Flat(Surface.Tarmac), 40); top.Car.RequestGear(4); top.Run(30, q => Straight(q, 1)); float a = Go(Surface.Tarmac), b = Go(Surface.Gravel);
        return (a is > 4.8f and < 7f && b > a && b < 9.5f && hp is > 156 and < 164 && peak is >= 7600 and <= 8200 && top.Kmh is > 195 and < 215, $"{a:F1} s on tarmac, {b:F1} on gravel, {hp:F0} PS at {peak:F0}, {top.Kmh:F0} km/h");
    }),
    ("GTA's live axle: its wheels stay upright while the body leans, it leans itself over a bump, and the propeller shaft presses the left one down", () =>
    {
        var r = new Rig(G4(Surface.Tarmac, gta), Flat(Surface.Tarmac), 15); r.Car.Assists.AutoGears = false; r.Car.RequestGear(2); float lean = 0, wheel = 0, front = 0;
        r.Run(3, q => { if (q.Time > 2) { lean = MathF.Max(lean, MathF.Asin(MathF.Abs(Vector3.Transform(Vector3.UnitX, q.S.Rotation).Y)) * 57.3f); wheel = MathF.Max(wheel, MathF.Abs(q.Car.Wheels[3].Camber) * 57.3f); front = MathF.Max(front, MathF.Abs(q.Car.Wheels[1].Camber - q.Car.Axle(true).At(0).Camber) * 57.3f); } return new CarInput { Throttle = 0.3f, Steer = 0.11f }; });
        var one = new Rig(G4(Surface.Tarmac, gta), new FuncGround((x, z) => x > 0 && z > 0.5f ? 0.05f : 0, (_, _) => Surface.Tarmac)); one.Run(3, _ => new CarInput { Brake = 0.3f }); var a = one.Car.AxleDirection(2); var b = one.Car.AxleDirection(3); float same = Vector3.Dot(a, b);
        var pull = new Rig(G4(Surface.Tarmac, gta), Flat(Surface.Tarmac), 14); pull.Car.Assists.AutoGears = false; pull.Car.RequestGear(2); pull.Run(1, q => Straight(q, 0.2f)); pull.Run(1, q => Straight(q, 1)); float more = pull.Car.Wheels[2].Load - pull.Car.Wheels[3].Load; pull.Run(1.2f, q => Straight(q, 0, 0.3f)); float after = MathF.Abs(pull.Car.Wheels[2].Load - pull.Car.Wheels[3].Load);
        return (lean > 1.2f && wheel < 0.12f && same > 0.99999f && MathF.Abs(b.Y) > 0.01f && more is > 120 and < 900 && after < 120, $"body leans {lean:F1} deg, its wheels {wheel:F2}; with the right rear wheel 5 cm up both rear wheels lean {MathF.Asin(MathF.Abs(b.Y)) * 57.3f:F1} deg; in second gear at full throttle the left carries {more / 9.81f:F0} kg more, on the brakes {after / 9.81f:F0}");
    }),
    ("GTA: braking turns the car in; with the balance at the rear it swings the tail, tarmac", () => BrakeIn(Surface.Tarmac, 24, 0.35f, gta)),
    ("GTA: braking turns the car in; with the balance at the rear it swings the tail, gravel", () => BrakeIn(Surface.Gravel, 22, 0.6f, gta)),
    ("GTA stops straight and in a sensible distance, dives visibly, and settles after a kick at 160 km/h", () =>
    {
        var (a, ta) = StraightStop(Surface.Tarmac, 0.5f, gta); var (b, tb) = StraightStop(Surface.Gravel, 0.5f, gta); float t = BrakeDistance(Surface.Tarmac, 0.5f, null, gta), g = BrakeDistance(Surface.Gravel, 0.5f, null, gta), dive = 0;
        var r = new Rig(G4(Surface.Gravel, gta), Flat(Surface.Gravel), 25); r.Car.RequestGear(3); r.Run(1, q => Straight(q, 0.2f)); r.Run(1, q => { dive = MathF.Max(dive, MathF.Asin(-q.Fwd.Y) * 57.3f); return Straight(q, 0, 1); });
        var k = new Rig(G4(Surface.Tarmac, gta), Flat(Surface.Tarmac), 44); k.Car.RequestGear(5); float early = 0, late = 0;
        k.Run(5, q => { float y = MathF.Abs(q.YawRate); if (q.Time < 2) early = MathF.Max(early, y); if (q.Time > 4) late = MathF.Max(late, y); return new CarInput { Throttle = 0.6f, Steer = q.Time is > 1f and < 1.2f ? 0.03f : 0 }; });
        return (a && b && t is > 30 and < 40 && g is > 44 and < 62 && dive is > 2f and < 5.5f && early > 0.05f && late < early * 0.1f, $"{t:F0} m on tarmac, {g:F0} m on gravel, dive {dive:F1} deg; {ta}; {tb}; yaw {early:F2} then {late:F4} rad/s");
    }),
    ("GTA corners no harder than the later cars and pushes on a little; power brings its tail out without spinning it, and lifting off doesn't spin it", () =>
    {
        var (t, bt) = Skidpad(Surface.Tarmac, gta); var (g, bg) = Skidpad(Surface.Gravel, gta); var (d, _) = Skidpad(Surface.Tarmac, delta);
        float Tail(string car, Surface s, float throttle) { var r = new Rig(G4(s, car), Flat(s), 14); r.Car.Assists.AutoGears = false; r.Car.RequestGear(2); float m = 0; r.Run(3.5f, q => { m = MathF.Max(m, MathF.Abs(q.Car.SlipAngle) * 57.3f); return new CarInput { Throttle = q.Time > 0.8f ? throttle : 0.2f, Steer = 0.12f }; }); return m; }
        float gas = Tail(gta, Surface.Gravel, 1), lift = Tail(gta, Surface.Gravel, 0), strong = Tail(g4, Surface.Gravel, 1), road = Tail(gta, Surface.Tarmac, 1);
        return (t < d * 1.03f && t > 0.95f && g is > 0.6f and < 0.9f && bt > 0 && bg > 0.05f && gas is > 25 and < 70 && lift < 15 && road < 70, $"tarmac {t:F2} g (Delta {d:F2}), gravel {g:F2} g, front minus rear slip {bt:F2} and {bg:F2}; tail out {gas:F0} deg floored on gravel (Stratos {strong:F0}), {lift:F0} lifting off, {road:F0} floored on tarmac");
    }),
    ("GTA sound: four carburettor throats that howl with the revs, louder wide open, crackles on lifting, and it never breaks", () =>
    {
        const int Fs = 44100; bool sane = true;
        float[] Play(string engine, float seconds, Action<EngineSound, float> drive) { var e = new EngineSound(Fs, engine); int n = (int)(seconds * Fs) / 256 * 256; var l = new float[n]; var r = new float[n]; for (int i = 0; i < n; i += 256) { drive(e, i / (float)Fs); e.Fill(l.AsSpan(i, 256), r.AsSpan(i, 256)); } sane &= l.All(v => float.IsFinite(v) && MathF.Abs(v) <= 1); return l; }
        float Loud(float[] x, float from, float to) { var y = x[(int)(from * Fs)..(int)(to * Fs)]; return MathF.Sqrt(y.Sum(v => v * v) / y.Length); }
        float Note(float[] x) { var y = x[(Fs / 2)..(Fs / 2 + 16384)]; float best = 0, at = 0; for (float f = 60; f < 420; f += 1) { double re = 0, im = 0; for (int i = 0; i < y.Length; i++) { double p = Math.Tau * f * i / Fs; re += y[i] * Math.Cos(p); im += y[i] * Math.Sin(p); } float a = (float)(re * re + im * im); if (a > best) { best = a; at = f; } } return at; }
        void Steady(EngineSound e, float rpm, float load) { e.Rpm = rpm; e.Throttle = e.Load = load; e.Pops = 0; }
        var open = Play("I4 twin cam", 3, (e, _) => Steady(e, 6000, 1)); var shut = Play("I4 twin cam", 3, (e, _) => Steady(e, 6000, 0.1f)); var v6 = Play("V6", 3, (e, _) => Steady(e, 6000, 1)); var small = Play("I4 na", 3, (e, _) => Steady(e, 6000, 1));
        float note = Note(open), firing = 6000 / 60f * 2; int bangs = 0; Play("I4 twin cam", 4, (e, t) => { e.Pops = 0.5f; e.Rpm = t < 1 ? 8000 : MathF.Max(2500, 8000 - (t - 1) * 2200); e.Throttle = e.Load = t < 1 ? 1 : 0; while (e.Fired.TryDequeue(out _)) bangs++; });
        // Once the growl of the first moment has settled
        float a = Loud(open, 2.2f, 2.9f), b = Loud(shut, 2.2f, 2.9f), c = Loud(v6, 2.2f, 2.9f), d = Loud(small, 2.2f, 2.9f);
        bool fits = new[] { 0.5f, 1, 1.5f, 2 }.Any(k => MathF.Abs(note / (firing * k) - 1) < 0.03f);
        // Each quick stab at the throttle growls; squeezing it open is calmer. The same revs throughout, so that only the foot makes the difference.
        float Stab(float takes, float rpm, float cabin) { var x = Play("I4 twin cam", 2.6f, (e, t) => { Steady(e, rpm, Math.Clamp((t - 1) / takes, 0.08f, 1)); e.Cabin = cabin; }); return Loud(x, 1.08f + takes, 1.33f + takes) / Loud(x, 2.2f, 2.55f); }
        // The growl is made of single cracks: in the upper half of the sound the loudest moments stand far above the quiet ones between them.
        float Rough(float rpm) { var x = Play("I4 twin cam", 1.6f, (e, t) => { Steady(e, rpm, t < 1 ? 0.08f : 1); e.Cabin = 1; }); var bits = new List<float>(); float low = 0, sum = 0; for (int i = (int)(1.1f * Fs), n = 0; i < 1.35f * Fs; i++) { low += (x[i] - low) * 0.12f; sum += (x[i] - low) * (x[i] - low); if (++n == Fs / 330) { bits.Add(MathF.Sqrt(sum / n)); n = 0; sum = 0; } } bits.Sort(); return bits[(int)(bits.Count * 0.97f)] / bits[bits.Count / 2]; }
        // Traction control flutters the throttle on gravel, which is no foot: only the start and the gear changes may punch.
        (int stabs, int shifts) Flutter(Surface on, float help) { var r = new Rig(G4(on, gta), Flat(on)); r.Car.Assists.Traction = help; var e = new EngineSound(Fs, "I4 twin cam"); var l = new float[735]; var q = new float[735]; int was = r.Car.Gear, shifts = 0; for (float t = 0; t < 12; t += 1 / 60f) { while (r.Time < t) r.Step(Straight(r, 1)); r.Car.Feed(e, r.Speed, 1); e.Fill(l, q); if (r.Car.Gear != was) { was = r.Car.Gear; shifts++; } } return (e.Stabs, shifts); }
        var drives = new[] { Flutter(Surface.Gravel, 1), Flutter(Surface.Gravel, 0.5f), Flutter(Surface.Gravel, 0), Flutter(Surface.Tarmac, 0.5f) }; bool calm = drives.All(d => d.stabs <= d.shifts + 2);
        float punch = MathF.Min(Stab(0.03f, 2500, 1), Stab(0.03f, 2500, 0)), high = Stab(0.03f, 6000, 1), squeeze = Stab(0.8f, 2500, 1);
        return (sane && fits && a > b * 1.7f && a / c is > 0.7f and < 1.4f && a > d * 0.9f && bangs is > 2 and < 20 && punch > 1.3f && high > 1 && squeeze < 1.15f && Rough(2000) > 2.5f && calm, $"{string.Join(", ", drives.Select(d => $"{d.stabs} stabs with {d.shifts} changes of gear"))}; its cracks stand out {Rough(2000):F1} times at 2000 rpm; a stab is {punch:F1} times as loud as the same throttle held, {high:F1} at 6000 rpm, squeezed open {squeeze:F1}; note at {note:F0} Hz with {firing:F0} firings a second; {a / b:F1} times as loud open as shut, {a / c:F2} of the Stratos, {a / d:F2} of the 106; {bangs} crackles on lifting");
    }),
    ("every car turns in a little harder than the real figures alone would have it, and brakes and pulls exactly as before", () =>
    {
        bool ok = true; var text = new List<string>();
        foreach (var (name, car) in new[] { ("Stratos", g4), ("Delta", delta), ("Impreza", impreza), ("Peugeot", peugeot), ("GTA", gta), ("Xsara", xsara) })
            foreach (var s in new[] { Surface.Tarmac, Surface.Gravel })
            {
                CarSpec Spec(bool real) { var spec = G4(s, car); if (real) spec.SideGrip = [1, 1]; return spec; }
                float Turn(bool real) { var r = new Rig(Spec(real), Flat(s), 14); r.Car.RequestGear(2); r.Run(0.5f, q => Straight(q, 0.2f)); var f = new SteeringFilter(); float turn = 0; r.Run(1.5f, q => { turn += q.YawRate * Rig.Dt; return new CarInput { Throttle = Math.Clamp((14 - q.Speed) * 0.4f + 0.2f, 0, 0.6f), Steer = f.Update(Rig.Dt, 1, false, q.Car) }; }); return turn; }
                float Line(bool real) { var r = new Rig(Spec(real), Flat(s)); r.Run(4, _ => new CarInput { Throttle = 1 }); r.Run(2, _ => new CarInput { Brake = 1 }); return -r.S.Position.Z; }
                float more = Turn(false) / Turn(true), way = MathF.Abs(Line(false) / Line(true) - 1); ok &= more is > 1.03f and < 1.20f && way < 0.01f; text.Add($"{name} {s} {100 * (more - 1):F0}%");
            }
        return (ok, "turned after 1.5 s of full steering at 50 km/h, more by " + string.Join(", ", text));
    }),
    ("Peugeot sound: an even four that follows the revs, drier than the turbos and as loud as the others, crackles on lifting, and it never breaks", () =>
    {
        const int Fs = 44100, N = 16384; var l = new float[N]; var r = new float[N]; bool ok = true; var text = new List<string>();
        float Power(float hz) { double a = 0, b = 0; for (int i = 0; i < N; i++) { double w = 0.5 - 0.5 * Math.Cos(Math.Tau * i / N), p = Math.Tau * hz * i / Fs; a += l[i] * w * Math.Cos(p); b += l[i] * w * Math.Sin(p); } return (float)(a * a + b * b); }
        float Rms(float[] x) => MathF.Sqrt(x.Average(v => v * v));
        // How much of the sound lies above 2 kHz: the edge that a turbine takes off.
        float Edge() { float low = 0, s = 0; foreach (float v in l) { low += (v - low) * 0.25f; s += (v - low) * (v - low); } return MathF.Sqrt(s / N) / Rms(l); }
        EngineSound Run(string engine, int rpm, float gas) { var e = new EngineSound(Fs, engine) { Rpm = rpm, Throttle = gas, Load = gas, Boost = engine.Contains("turbo") ? gas : 0 }; for (int i = 0; i < 5; i++) e.Fill(l, r); return e; }
        foreach (int rpm in new[] { 1200, 3000, 5000, 7600, 8300 })
        {
            Run("V6", rpm, 1); float v6 = Rms(l); Run("I4 turbo", rpm, 1); float blown = Rms(l), dull = Edge(); Run("I4 na", rpm, 1);
            float even = 0, between = 0; for (int k = 1; k <= 24; k++) if (k % 4 == 0) even += Power(k * 0.5f * rpm / 60); else between += Power(k * 0.5f * rpm / 60);
            float level = Rms(l), peak = l.Max(MathF.Abs); ok &= even > between * 4 && peak < 1 && level > MathF.Min(v6, blown) * 0.6f && level < MathF.Max(v6, blown) * 1.25f && Edge() > dull; text.Add($"{rpm} rpm level {level:F2} (V6 {v6:F2}, turbo {blown:F2}), edge {Edge():F2} against {dull:F2}");
        }
        // Shutting the throttle at 7500: small crackles from its one pipe, none if the player turned them off.
        (int count, float size, bool one) Lift(float pops, string engine) { var e = new EngineSound(Fs, engine) { Rpm = 7500, Throttle = 1, Load = 1, Pops = pops }; e.Fill(l, r); e.Throttle = e.Load = 0; for (int i = 0; i < 5; i++) { e.Rpm = 7500 - i * 700; e.Fill(l, r); } return (e.Fired.Count, e.Fired.Select(b => b.Size).DefaultIfEmpty().Max(), e.Fired.All(b => b.Pipe == 0)); }
        var on = Lift(0.5f, "I4 na"); var off = Lift(0, "I4 na"); var big = Lift(0.5f, "V6"); ok &= on.count > 3 && on.one && off.count == 0 && on.size < big.size * 0.75f; text.Add($"{on.count} crackles of up to {on.size:F2}, V6 {big.count} of {big.size:F2}");
        long Wild(string engine)
        {
            var rng = new Random(2); var x = new EngineSound(Fs, engine); var a = new float[512]; var c = new float[512]; x.Fill(a, c); long before = GC.GetAllocatedBytesForCurrentThread(); float worst = 0;
            for (int i = 0; i < 500; i++) { x.Rpm = rng.Next(0, 9500); x.Throttle = rng.Next(2); x.Load = rng.NextSingle(); x.Slide = rng.NextSingle(); x.Speed = rng.Next(60); x.Cabin = rng.Next(2); x.Pops = 1; x.Fill(a, c); x.Fired.Clear(); foreach (float v in a) worst = float.IsFinite(v) ? MathF.Max(worst, MathF.Abs(v)) : 9; }
            ok &= worst <= 1; return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        long small = Wild("I4 na"), old = Wild("V6"); ok &= small <= old + 5000; text.Add($"needs {small / 1000} kB of new memory for 6 s, the V6 {old / 1000}");
        return (ok, string.Join("; ", text));
    }),
    ("engine note follows the revs", () =>
    {
        // The loudest order of an even-firing V6 with one pipe per bank must be a multiple of 1.5 per turn.
        var text = new List<string>(); bool ok = true;
        foreach (int rpm in new[] { 2500, 4500, 7500 })
        {
            const int Fs = 44100, N = 32768; var e = new EngineSound(Fs) { Rpm = rpm, Throttle = 1, Load = 1 }; var l = new float[N]; var r = new float[N];
            for (int i = 0; i < 3; i++) e.Fill(l, r);
            float Power(float hz) { double a = 0, b = 0; for (int i = 0; i < N; i++) { double w = 0.5 - 0.5 * Math.Cos(Math.Tau * i / N), p = Math.Tau * hz * i / Fs; a += (l[i] + r[i]) * w * Math.Cos(p); b += (l[i] + r[i]) * w * Math.Sin(p); } return (float)(a * a + b * b); }
            var orders = Enumerable.Range(1, 48).Select(k => (order: k * 0.25f, p: Power(k * 0.25f * rpm / 60))).OrderByDescending(x => x.p).ToArray();
            float peak = l.Max(MathF.Abs), rms = MathF.Sqrt(l.Average(x => x * x));
            ok &= orders[0].order % 1.5f == 0 && peak < 1 && rms is > 0.03f and < 0.6f;
            text.Add($"{rpm} rpm: order {orders[0].order}, level {rms:F2}");
        }
        return (ok, string.Join("; ", text));
    }),
    ("rev limiter beats slowly and evenly", () =>
    {
        var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel)); r.Car.Assists.AutoGears = false; var cuts = new List<float>(); bool was = false; float top = 0;
        r.Run(6, q => { if (q.Car.IgnitionCut && !was) cuts.Add(q.Time); was = q.Car.IgnitionCut; top = MathF.Max(top, q.Car.Rpm); return Straight(q, 1); });
        // The beat may drift as the wheels hook up, but must never be fast or jump about.
        var gaps = cuts.Zip(cuts.Skip(1), (a, b) => b - a).ToArray(); float jump = gaps.Zip(gaps.Skip(1), (a, b) => MathF.Abs(b - a)).Max();
        return (gaps.Length > 8 && gaps.Min() > 0.11f && gaps.Max() < 0.45f && jump < 0.08f && top < 8900, $"{1 / gaps.Max():F1} to {1 / gaps.Min():F1} per second, biggest change between beats {jump * 1000:F0} ms, peak {top:F0} rpm");
    }),
    ("revs never pass the limiter with the clutch in", () =>
    {
        // Clutch held down, throttle flat: the lightest load the engine ever sees.
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac)); r.Car.Assists.AutoGears = r.Car.Assists.AutoClutch = false; float top = 0; var cuts = new List<float>(); bool was = false;
        r.Run(6, q => { top = MathF.Max(top, q.Car.Rpm); if (q.Car.IgnitionCut && !was) cuts.Add(q.Time); was = q.Car.IgnitionCut; return new CarInput { Throttle = 1, ClutchPedal = 1 }; });
        float limit = r.Car.Spec.LimiterRpm, fastest = 1 / cuts.Zip(cuts.Skip(1), (a, b) => b - a).Min();
        return (top < limit + 30 && fastest < 9.5f, $"peak {top:F0} rpm with the limit at {limit:F0}, {fastest:F1} beats per second");
    }),
    ("sound is cheap enough and never breaks", () =>
    {
        var e = new EngineSound(44100); var l = new float[512]; var r = new float[512]; var rng = new Random(1); bool sane = true; var sw = Stopwatch.StartNew();
        for (int i = 0; i < 860; i++)
        {
            e.Rpm = rng.Next(0, 9500); e.Throttle = rng.NextSingle(); e.Load = rng.NextSingle(); e.Slide = rng.NextSingle() * 2; e.Speed = rng.Next(0, 60);
            e.Pops = rng.NextSingle(); e.OnGravel = rng.Next(2) == 0; e.Rolling = rng.Next(5) > 0; e.Cabin = rng.Next(2); if (rng.Next(20) == 0) e.Thump(1);
            e.Fill(l, r); foreach (float x in l) sane &= float.IsFinite(x) && MathF.Abs(x) <= 1;
        }
        double ms = sw.Elapsed.TotalMilliseconds; return (sane && ms < 3000, $"10 s of sound in {ms:F0} ms");
    }),
    ("the finish counts only between its posts and forward", () => EachStage(name =>
    {
        var r = Stage(name); int g = r.FinishIndex; float post = r.Width[g] / 2 + StageRoute.GatePost; var d = r.Dir[g];
        Vector3 At(float along, float side) => new(r.Pos[g].X + d.X * along - d.Y * side, r.Pos[g].Y, r.Pos[g].Z + d.Y * along + d.X * side);
        bool inside = new[] { -post + 0.1f, 0, post - 0.1f }.All(s => r.Through(g, At(-0.1f, s), At(0.1f, s))), beside = new[] { -40, -post - 0.1f, post + 0.1f, 40 }.Any(s => r.Through(g, At(-0.1f, s), At(0.1f, s)));
        bool other = r.Through(g, At(0.1f, 0), At(-0.1f, 0)) || r.Through(g, At(-0.3f, 0), At(-0.1f, 0)) || r.Through(g, At(0.1f, 0), At(0.3f, 0));
        // Driven slowly down the middle it counts exactly once.
        int count = 0; for (int i = g - 20; i < g + 20; i++) for (int k = 0; k < 10; k++) if (r.Through(g, Vector3.Lerp(r.Pos[i], r.Pos[i + 1], k / 10f), Vector3.Lerp(r.Pos[i], r.Pos[i + 1], (k + 1) / 10f))) count++;
        return (inside && !beside && !other && count == 1, $"{2 * post:F1} m wide");
    })),
    ("every stage is a sound road", () => EachStage(name =>
    {
        var r = Stage(name); float close = 1e9f, steep = 0;
        for (int i = 0; i < r.Count; i += 2)
        {
            if (i > 0) steep = MathF.Max(steep, MathF.Abs(r.Pos[i].Y - r.Pos[i - 1].Y) / StageRoute.Step);
            for (int j = i + 40; j < r.Count; j += 2) close = MathF.Min(close, Vector2.Distance(new(r.Pos[i].X, r.Pos[i].Z), new(r.Pos[j].X, r.Pos[j].Z)));
        }
        float bend = 1 / r.Curve.Max(MathF.Abs);
        return (r.Length is > 3000 and < 9000 && close > 28 && steep < 0.13f && bend > 11 && r.Notes.Count > 15, $"{r.Length:F0} m, {r.Notes.Count} pace notes, tightest bend {bend:F0} m, steepest {steep * 100:F0}%, nearest to itself {close:F0} m");
    })),
    ("the co-driver has every word, and is done speaking before each bend", () => EachStage(name =>
    {
        var words = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "voice.json"))).RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetProperty("length").GetSingle());
        var r = Stage(name); var text = new List<string>(); bool ok = true;
        foreach (string w in Recordings(r)) if (!words.ContainsKey(w) || !File.Exists(Path.Combine(data, "..", "voice", w + ".ogg"))) { ok = false; text.Add("no recording " + w); }
        foreach (string w in words.Keys) ok &= File.Exists(Path.Combine(data, "..", "voice", w + "_b.ogg")); // the second recording of each
        // From careful to very fast: the same road, driven at a share of what the grip allows.
        foreach (float push in new[] { 0.55f, 0.8f, 1.05f })
        {
            var c = new CoDriver(r, words); float at = 0, v = 0, t = 0; const float Dt = 1 / 60f; var over = new Dictionary<int, float>(); var bend = new Dictionary<int, float>(); int seen = 0;
            float Want(float s) { float w = 45; for (int k = 0; k < 60; k += 2) { int i = r.IndexAt(s + k * 2); float corner = push * MathF.Sqrt(9 / MathF.Max(MathF.Abs(r.Curve[i]), 1e-4f)); w = MathF.Min(w, MathF.Sqrt(corner * corner + 2 * 6 * k * 2)); } return w; }
            while (at < r.Length) { c.Step(Dt, at, v); for (; seen < c.Log.Count; seen++) if (!c.Log[seen].Missed) over[c.Log[seen].Note] = t + c.Log[seen].Length; for (int k = bend.Count; k < r.Calls.Count && r.Calls[k].At <= at; k++) bend[k] = t; t += Dt; v = MathF.Max(1, v + Math.Clamp(Want(at) - v, -8 * Dt, 4.5f * Dt)); at += v * Dt; }
            var said = c.Log.Where(q => !q.Missed).ToArray(); int missed = c.Log.Count - said.Length; var spare = over.Where(o => bend.ContainsKey(o.Key)).Select(o => bend[o.Key] - o.Value).Order().ToArray(); // measured, not what it expected
            ok &= missed == 0 && c.Log.Count == r.Calls.Count && spare[0] > 0.3f && said.All(q => q.Ahead <= 2) && said.Count(q => q.Short) < said.Length / 4;
            text.Add($"{push * 100:F0}% pace: {missed} missed, over {spare[0]:F1} s before the bend at worst, {spare[spare.Length / 2]:F1} s typically, {spare[^1]:F1} s at most, {said.Count(q => q.Short)} of {said.Length} shortened");
        }
        return (ok, string.Join(", ", text));
    })),
    ("the pictures of the pace notes are what the co-driver says: nothing before he says it, nothing he leaves out, metres only where he reads them", () => EachStage(name =>
    {
        var words = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "voice.json"))).RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetProperty("length").GetSingle());
        var r = Stage(name); var text = new List<string>(); bool ok = true; var row = new List<CoDriver.Picture>();
        foreach (float push in new[] { 0.55f, 0.8f, 1.05f })
        {
            var c = new CoDriver(r, words); float at = 0, v = 0; const float Dt = 1 / 60f; var said = new List<string>(); int wrong = 0, most = 0, read = 0, could = 0, flips = 0, back = 0, gone = 0, unfilled = 0; var mine = (-1, 0); float done = 0; string first = ""; float since = 0;
            float Want(float s) { float w = 45; for (int k = 0; k < 60; k += 2) { int i = r.IndexAt(s + k * 2); float corner = push * MathF.Sqrt(9 / MathF.Max(MathF.Abs(r.Curve[i]), 1e-4f)); w = MathF.Min(w, MathF.Sqrt(corner * corner + 2 * 6 * k * 2)); } return w; }
            while (at < r.Length)
            {
                if (back == 0 && at > r.Length / 2) { back = 1; at -= 300; } // put back on the road further behind: he reads those bends again, and they show again
                if (c.Step(Dt, at, v) is { } clip) { said.Add(clip); if (clip[0] == 'd' && char.IsDigit(clip[1])) read++; }
                c.Row(at, row); most = Math.Max(most, row.Count(p => p.Call != null));
                // Spelled out, the row must be the end of what he has said so far.
                var shown = row.SelectMany(p => p.Call is { } n ? (n.Warn != "" ? new[] { n.Warn, n.Clip } : [n.Clip]) : ["d" + p.Metres]).ToList(); var tail = said.Skip(said.Count - shown.Count).ToList(); if (said.Count > 0 && said[^1] is "brake" or "caution" or "watch" && shown.Count > 0) { shown.RemoveAt(shown.Count - 1); tail = said.Skip(Math.Max(0, said.Count - 1 - shown.Count)).Take(shown.Count).ToList(); if (shown.Count > 0 && shown[^1] == said[^1]) tail = said.Skip(said.Count - shown.Count).ToList(); }
                if (said.Count < shown.Count || !shown.SequenceEqual(tail)) { wrong++; if (wrong == 1) text.Add($"at {at:F0} m he said {string.Join(" ", said.TakeLast(5))}, shown {string.Join(" ", shown)}"); }
                // It fills from nothing to all while the car drives through it, never backwards, and only then the next one follows.
                if (row.Count > 0) { var p = row[0]; var id = (p.Note, p.Metres); if (id != mine) { if (mine.Item1 >= 0 && p.Note >= mine.Item1 && done < 0.9f || p.Done > 0.1f && said.Count > 0 && r.Calls[p.Note].At > at - 5 && p.Call != null) unfilled++; mine = id; } else if (p.Done < done) unfilled++; done = p.Done; }
                // In the middle of the screen, first in the row, is the bend the car is in if he has read it, and never one that is behind it. It doesn't flicker either.
                int inside = r.Calls.FindLastIndex(n => n.At <= at && n.At + n.Length > at); if (row.Count > 0 && row[0].Call is { } mid) { if (mid.At + MathF.Max(mid.Length, CoDriver.Least) <= at) { wrong++; text.Add($"{mid.Clip} still shown at {at:F0} m"); } if (inside >= 0 && row[0].Note > inside && row.Any(p => p.Note == inside && p.Call != null)) { wrong++; text.Add($"in {r.Calls[inside].Clip} at {at:F0} m {mid.Clip} is in the middle"); } }
                if (inside >= 0 && back == 0 && !row.Any(p => p.Note == inside && p.Call != null)) gone++;
                string now = row.Count == 0 ? "" : row[0].Call?.Clip ?? "d" + row[0].Metres; if (now != first) { if (since < 0.3f && first != "") flips++; first = now; since = 0; } since += Dt;
                v = MathF.Max(1, v + Math.Clamp(Want(at) - v, -8 * Dt, 4.5f * Dt)); at += v * Dt;
            }
            could = r.Calls.Count(n => n.Gap > 0); ok &= wrong == 0 && gone == 0 && unfilled == 0 && most <= 5 && read > 0 && flips <= 2;
            text.Add($"{push * 100:F0}% pace: {wrong} frames differ, {gone} in a bend without its picture, {unfilled} not filled from left to right, at most {most} notes at a time, {read} of {could} distances read and shown, {flips} pictures shorter than 0.3 s");
        }
        return (ok, string.Join(", ", text));
    })),
    ("pace notes name every bend that needs braking, leave out the rest, and only allow cutting where the inside is free", () => EachStage(name =>
    {
        var r = Stage(name); var (limit, speed) = PaceNotes.Pace(r, PaceNotes.Line(r)); var bends = r.Calls.Where(c => c.Bend).ToArray(); var text = new List<string>(); bool ok = true; int brakes = 0;
        for (int i = r.StartIndex + 20; i < r.FinishIndex - 5; i++)
        {
            // The slowest point of a braking zone: the car had to lose 10 km/h or more for it.
            if (speed[i] < limit[i] * 0.97f || speed[i] > speed[i - 1] || speed[i] > speed[i + 1]) continue;
            float before = Enumerable.Range(Math.Max(r.StartIndex, i - 60), Math.Min(60, i - r.StartIndex)).Max(j => speed[j]); if (before - speed[i] < 10 / 3.6f) continue;
            brakes++; float at = r.At(i); if (!bends.Any(c => at > c.At - 15 && at < c.At + c.Length + 15)) { ok = false; text.Add($"nothing said about braking to {speed[i] * 3.6f:F0} km/h at {at:F0} m"); }
        }
        string Edge(float at, bool right) { int i = r.IndexAt(at); return r.Bridge[i] > 0 ? "bridge" : right ? r.Piece[i].Right : r.Piece[i].Left; }
        foreach (var c in bends)
        {
            var inside = Enumerable.Range(3, 5).Select(k => Edge(c.At + c.Length * k / 10, c.Right)).ToArray();
            if (c.Words.Contains("cut") && inside.Any(e => e != "none")) { ok = false; text.Add($"told to cut into a {inside.First(e => e != "none")} at {c.At:F0} m"); }
            if (c.Words.Contains("cut") && c.Words.Contains("dontcut") || c.Words.Length > 3) { ok = false; text.Add($"muddled at {c.At:F0} m: {c.Clip}"); }
        }
        // A tighter number may never be the faster bend.
        float Mean(int g) => bends.Where(c => c.Grade == g && !c.Words.Any(w => w.StartsWith("tightens"))).Select(c => c.Speed).DefaultIfEmpty(-1).Average(); var means = Enumerable.Range(0, 7).Select(Mean).Where(v => v > 0).ToArray();
        ok &= means.Zip(means.Skip(1)).All(p => p.First < p.Second) && bends.Length <= r.Notes.Count && brakes > 5;
        int With(string w) => r.Calls.Count(c => c.Words.Contains(w)); ok &= With("cut") + With("dontcut") < bends.Length / 2;
        text.Add($"{r.Notes.Count} bends on the map, {bends.Length} called, {r.Calls.Count - bends.Length} other notes, {brakes} braking points all covered, {With("cut")} cut, {With("dontcut")} don't cut, {With("keepin")} keep in, {r.Calls.Count(c => c.Warn != "")} warnings");
        return (ok, string.Join(", ", text));
    })),
    ("every rock where a car runs wide is in the pace notes, and so are water, gutters and each new kind of road", () => EachStage(name =>
    {
        var r = Stage(name); var bad = new List<string>(); int near = 0, wide = 0; var (_, speed) = PaceNotes.Pace(r, PaceNotes.Line(r)); var lone = new List<string>(); float last = -99;
        foreach (var o in r.Boulders)
        {
            if (o.Index <= r.StartIndex || o.Index >= r.FinishIndex || o.Out - o.Radius - r.Width[o.Index] / 2 >= 1.4f) continue; near++;
            // The bend that throws a car there: the last one within twenty metres that turns away from it.
            int from = Enumerable.Range(0, 11).Select(k => o.Index - k).FirstOrDefault(i => i > 0 && r.Curve[i] * o.Side < -1 / 70f, -1); if (from < 0 || speed[o.Index] < 9) continue; wide++;
            float at = r.At(o.Index); var said = r.Calls.LastOrDefault(c => c.Bend && c.Right != o.Side > 0 && c.At <= r.At(from) + 2);
            if (said == null || at > said.At + said.Length + 26) { if (at - last > 40) lone.Add($"{at:F0}"); last = at; continue; }                                            // a flick that needs no call
            if (at >= said.At + said.Length / 2 + 2 && at <= said.At + said.Length + 20 && !said.Words.Contains("rocksout") && !r.Calls.Any(c => c.Bend && c.At > said.At && c.At < at - 4)) bad.Add($"rock at {at:F0} m not called with {said.Clip}");
        }
        bool Near(float at, params string[] words) => r.Calls.Any(c => c.At > at - 90 && c.At < at + 55 && c.Words.Any(words.Contains));
        string Ground(int i) => r.Piece[i].Paint == "stony" ? "rock" : r.Loose[i] ? "gravel" : "asphalt"; int grounds = 0;
        for (int i = r.StartIndex + 10; i < r.FinishIndex - 15; i++) if (Ground(i) != Ground(i - 1)) { grounds++; if (!Near(r.At(i), Ground(i), "on" + Ground(i), "smooth", "onsmooth")) bad.Add($"{Ground(i)} at {r.At(i):F0} m not called"); }
        foreach (var f in r.Fords) if (!Near(r.At(f.Index), "ford", "throughford")) bad.Add($"ford at {r.At(f.Index):F0} m not called");
        // Too many warnings are none.
        int With(string w) => r.Calls.Count(c => c.Warn == w); bool rare = With("brake") + With("caution") + With("watch") < r.Calls.Count * 0.32f && With("brake") < 12;
        return (bad.Count == 0 && rare && lone.Count <= 3, $"{near} rocks close to the road, {wide} where a car runs wide, {lone.Count} places beside flicks nobody calls{(lone.Count > 0 ? " (" + string.Join(", ", lone) + ")" : "")}, {grounds} new kinds of road, {r.Fords.Count} fords; frena {With("brake")}, attenzione {With("caution")}, occhio {With("watch")} in {r.Calls.Count} calls {string.Join("; ", bad)}");
    })),
    ("the co-driver's microphone is silent when closed, follows the engine and speed, and never drowns the voice", () =>
    {
        const int Fs = 44100; const float Voice = 0.2f, Mix = 0.4f; // how loud the voice and the microphone are played
        float Level(bool open, float rpm, float speed, float breath = 0)
        {
            var e = new EngineSound(Fs) { Rpm = rpm, Throttle = 1, Load = 1 }; var l = new float[Fs / 2]; var r = new float[Fs / 2]; e.Fill(l, r); e.Fill(l, r);
            var m = new Intercom(Fs) { Open = open, Speed = speed }; for (int i = 0; i < Fs / 5; i++) m.Next(0); if (breath > 0) m.Breathe(breath);
            float p = 0; for (int i = 0; i < l.Length; i++) { float v = m.Next(rpm > 0 ? (l[i] + r[i]) / 2 : 0); if (!float.IsFinite(v)) return 9; p += v * v; } return MathF.Sqrt(p / l.Length);
        }
        float Db(float v) => 20 * MathF.Log10(v * Mix / Voice);
        float shut = Level(false, 7000, 40), still = Level(true, 1100, 0), flat = Level(true, 7000, 40), air = Level(true, 0, 40), breath = Level(true, 0, 0, 1);
        return (shut < 1e-6f && flat > still * 1.3f && Db(flat) is > -30 and < -18 && Db(breath) is > -36 and < -18, $"against the voice: idling {Db(still):F0} dB, flat out {Db(flat):F0} dB, wind alone {Db(air):F0} dB, breath {Db(breath):F0} dB");
    }),
    ("the ground never buries the road or hangs over it", () => EachStage(name =>
    {
        var land = new StageLand(Stage(name)); var r = land.Route; float over = 0, step = 0; int bad = 0;
        for (int i = 4; i < r.Count - 4; i += 3)
            foreach (float s in new[] { -1f, 1f })
            {
                float half = r.Width[i] / 2, side = s * (half + 1.5f); var p = r.Pos[i]; var d = r.Dir[i];
                float ground = land.Height(p.X - d.Y * side, p.Z + d.X * side), road = land.RoadHeight(i, s * half);
                if (r.Bridge[i] > 0) { if (ground > road - 0.2f && r.Bridge[Math.Max(0, i - 6)] > 0 && r.Bridge[Math.Min(r.Count - 1, i + 6)] > 0) bad++; continue; }
                over = MathF.Max(over, ground - road); step = MathF.Max(step, road - ground);
            }
        return (over < 0.35f && step < 0.6f && bad == 0 && land.Rivers.Count >= 1, $"verge at most {over * 100:F0} cm above and {step * 100:F0} cm below the road edge, {land.Rivers.Count} rivers");
    })),
    ("no sudden steps in the landscape", () => EachStage(name =>
    {
        // Away from cliffs and stream banks, neighbouring points 4 m apart must not differ by more than a steep hillside.
        var land = new StageLand(Stage(name)); var route = land.Route; float worst = 0; string where = ""; object key = new();
        float x0 = route.Pos.Min(p => p.X) - 170, x1 = route.Pos.Max(p => p.X) + 170, z0 = route.Pos.Min(p => p.Z) - 170, z1 = route.Pos.Max(p => p.Z) + 170;
        Parallel.For(0, (int)((z1 - z0) / 8), iz =>
        {
            float z = z0 + iz * 8;
            for (float x = x0; x < x1; x += 8)
            {
                var (i, d) = land.Nearest(x, z);
                if (d > 180 || d < 75 && Enumerable.Range(Math.Max(0, i - 12), 24).Any(q => q < route.Count && route.Piece[q].Cliff) || land.HasSea && route.Side(i, x, z) * land.SeaSign > 14 && (route.Side(i, x, z) * land.SeaSign > land.Shore(i) - 18 || land.Height(x + (x - route.Pos[i].X) / d * 50, z + (z - route.Pos[i].Z) / d * 50) < land.Sea + 2) || land.Rivers.Any(r => { var (dr, u) = r.To(x, z); return dr < 45 && (!r.Gorge || MathF.Abs(u) < 240); })) continue;
                float y = land.Height(x, z), step = MathF.Max(MathF.Abs(land.Height(x + 4, z) - y), MathF.Abs(land.Height(x, z + 4) - y));
                lock (key) if (step > worst) { worst = step; where = FormattableString.Invariant($"{x:F0},{z:F0}, {d:F0} m from the road at {route.At(i):F0} m"); }
            }
        });
        return (worst < 7.5f, $"biggest step {worst:F1} m over 4 m, at {where}");
    })),
    ("a broken road shakes the car but does not throw it about", () =>
    {
        // Same car, same speed: smooth tarmac against the roughest road in the game.
        (float shake, float worst) Ride(float rough)
        {
            var r = new Rig(G4(Surface.Tarmac), new BumpyGround(rough), 28); r.Car.RequestGear(4); float sum = 0, worst = 0; int n = 0;
            r.Run(6, q => { if (q.Time > 1) { sum += (q.Accel.Y - 9.81f) * (q.Accel.Y - 9.81f); n++; worst = MathF.Max(worst, 1 - q.Up.Y); } return Straight(q, 0.3f); });
            return (MathF.Sqrt(sum / n) / 9.81f, MathF.Acos(1 - worst) * 57.3f);
        }
        var (calm, _) = Ride(0); var (shake, tilt) = Ride(0.8f);
        return (shake > calm + 0.04f && shake < 0.6f && tilt < 4, $"vertical shaking {calm:F2} g on smooth road, {shake:F2} g on broken road, worst tilt {tilt:F1} deg");
    }),
    ("gravel holds best in the swept tracks and least along the edge, and its stones and ruts shake every car without throwing it about", () =>
    {
        var text = new List<string>(); bool ok = true;
        foreach (string name in new[] { "aetorachi", "xeropetra" })
        {
            var r = Stage(name); float track = 0, middle = 0, edge = 0, stones = 0, length = 0, rut = 0; int n = 0;
            for (int i = r.StartIndex; i < r.FinishIndex; i++)
            {
                if (!r.Loose[i] || r.Bridge[i] > 0) { ok &= r.Rut[i] == 0; continue; }
                float outer = MathF.CopySign(r.Width[i] / 2 - 0.15f, -r.Swept[i]); track += r.LooseGrip(i, r.Swept[i] + StageRoute.Track); middle += r.LooseGrip(i, r.Swept[i]); edge += r.LooseGrip(i, outer); n++; length += StageRoute.Step; rut = MathF.Max(rut, r.Rut[i]);
                ok &= MathF.Abs(r.Swept[i]) + StageRoute.Track + StageRoute.TrackWide < r.Width[i] / 2 + 0.01f; // the tracks stay on the road
            }
            var seen = new HashSet<(int, int)>(); for (int i = r.StartIndex; i < r.FinishIndex; i++) for (float side = -r.Width[i] / 2; side < r.Width[i] / 2; side += 0.5f) { var (x, z) = (r.Pos[i].X - r.Dir[i].Y * side, r.Pos[i].Z + r.Dir[i].X * side); var cell = ((int)MathF.Floor(x / StageRoute.StoneCell), (int)MathF.Floor(z / StageRoute.StoneCell)); if (seen.Add(cell) && r.Stone(cell.Item1, cell.Item2, i, out _, out _, out float high)) { stones++; ok &= high is > 0.02f and < 0.09f; } }
            track /= n; middle /= n; edge /= n; stones *= 100 / length; ok &= track > 0.97f && track - edge is > 0.10f and < 0.32f && middle < track && stones is > 5 and < 90 && rut is > 0.02f and < 0.10f;
            text.Add($"{name}: grip {track:F2} in the tracks, {middle:F2} between them, {edge:F2} at the edge, {stones:F0} stones in 100 m, ruts up to {rut * 100:F0} cm");
        }
        // Each kind of road, laid out straight, at the pace of a stage.
        var road = Stage("aetorachi"); var other = Stage("xeropetra");
        foreach (var (car, speed) in new[] { (g4, 24f), (delta, 24f), (impreza, 24f), (peugeot, 22f), (gta, 22f), (xsara, 24f) })
            foreach (var (from, paint) in new[] { (road, "earth"), (road, "pale"), (other, "red"), (road, "stony") })
            {
                int at = Enumerable.Range(from.StartIndex, from.Count - from.StartIndex - 60).Where(i => from.Loose[i] && from.Piece[i].Paint == paint && from.Bridge[i] == 0).MaxBy(i => from.Rough[i]);
                var q = new Rig(G4(Surface.Gravel, car), new LooseGround(from, at), speed); q.Car.RequestGear(3); float sum = 0, tilt = 0, air = 0; int k = 0;
                q.Run(6, s => { if (s.Time > 1) { sum += (s.Accel.Y - 9.81f) * (s.Accel.Y - 9.81f); k++; tilt = MathF.Max(tilt, MathF.Acos(Math.Clamp(s.Up.Y, -1, 1)) * 57.3f); if (s.Car.GroundedWheels < 4) air++; } return Straight(s, 0.35f); });
                float shake = MathF.Sqrt(sum / k) / 9.81f, off = MathF.Abs(q.S.Position.X); ok &= shake is > 0.05f and < 0.75f && tilt < 6 && off < 2.5f; if (car == g4) text.Add($"{paint} at 86 km/h shakes the Stratos with {shake:F2} g, {tilt:F1} deg at most, {off:F1} m off line"); else if (shake >= 0.75f || tilt >= 6 || off >= 2.5f) text.Add($"{paint}: {shake:F2} g, {tilt:F1} deg, {off:F1} m");
            }
        return (ok, string.Join("; ", text));
    }),
    ("a car that hits a wall, rail or parapet anywhere slides along it, and is neither stopped nor thrown back", () => EachStage(name =>
    {
        var r = Stage(name); var land = new StageLand(r); var walls = new Barriers(r, land.Edge, land.RoadHeight); var outline = Barriers.Outline(1.72f, 3.85f, 0.09f, -0.26f); int hits = 0, bad = 0; float least = 1, off = 0, turned = 0; string where = "";
        for (int i = r.StartIndex; i < r.FinishIndex - 30; i += 4)
            foreach (int s in new[] { -1, 1 })
            {
                if (!Enumerable.Range(i, 24).All(k => land.Edge(k, s) is "wall" or "rail" or "blocks" or "bridge" && r.Curve[k] * s < 1 / 150f)) continue;
                foreach (float angle in new[] { 0.10f, 0.25f, 0.5f })
                {
                    // Only the body, coasting without tyres: what the wall does and nothing else. The road stays level under it.
                    const float Speed = 25, Dt = 1 / 240f; var d = r.Dir[i]; float nose = 2.1f * MathF.Sin(angle) + 0.9f * MathF.Cos(angle), side = MathF.Max(r.Width[i] / 2 - nose - 0.5f, -r.Width[i] / 2 + nose); var ahead = new Vector3(d.X, 0, d.Y); var outward = new Vector3(-d.Y, 0, d.X) * s; var way = ahead * MathF.Cos(angle) + outward * MathF.Sin(angle);
                    var b = new BodyState { Position = r.Pos[i] + outward * side + new Vector3(0, 0.5f, 0), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-way.X, -way.Z)), Velocity = way * Speed }; walls.Forget(); float struck = -1, back = 0, twist = 0, last = 0; int n = i;
                    for (float t = 0; t < 1.3f && (struck < 0 || t < struck + 0.6f); t += Dt)
                    {
                        b.Position += walls.Resolve(ref b, outline, 1200, 1800, Dt); if (struck < 0 && walls.Struck > 0.2f) struck = t;
                        b.Position += b.Velocity * Dt; b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.AngularVelocity.Y * Dt) * b.Rotation); n = r.Nearest(b.Position.X, b.Position.Z, n); b.Position.Y = r.Pos[n].Y + 0.5f;
                        var along = new Vector3(r.Dir[n].X, 0, r.Dir[n].Y); var f = Vector3.Transform(-Vector3.UnitZ, b.Rotation); last = Vector3.Dot(b.Velocity, along); if (struck >= 0 && t < struck + 0.25f) back = MathF.Max(back, -Vector3.Dot(b.Velocity, new Vector3(-along.Z, 0, along.X) * s)); twist = MathF.Max(twist, MathF.Acos(Math.Clamp(Vector3.Dot(f, along), -1, 1)));
                    }
                    if (struck < 0) continue; float kept = last / (Speed * MathF.Cos(angle)), out_ = s * r.Side(n, b.Position.X, b.Position.Z) - r.Width[n] / 2; hits++; least = MathF.Min(least, kept); off = MathF.Max(off, back); turned = MathF.Max(turned, twist);
                    if (kept < 0.55f || back > 3 || twist > angle + 0.7f || out_ > 0.3f) { bad++; if (where == "") where = $", first at {r.At(i):F0} m on side {s}, {angle * 57.3f:F0} deg: keeps {kept:P0}, back {back:F1} m/s, turned {twist * 57.3f:F0} deg, {out_:F1} m out"; }
                }
            }
        return (bad == 0 && hits > 10, $"{hits} hits from 6 to 29 degrees, at least {least:P0} of the speed kept, thrown back at {off:F1} m/s at most, turned {turned * 57.3f:F0} deg at most, {bad} bad{where}");
    })),
    ("no wall simply stops: every end leads away from the road into the ground, and no car hangs over one, wherever its middle is", () => EachStage(name =>
    {
        var r = Stage(name); var land = new StageLand(r); var walls = new Barriers(r, land.Edge, land.RoadHeight); var outline = Barriers.Outline(1.72f, 3.85f, 0.09f, -0.26f); int ends = 0, blunt = 0, steps = 0, tries = 0, astride = 0; string where = "";
        foreach (int s in new[] { -1, 1 })
            for (int i = 8; i < r.Count - 9; i++)
            {
                var here = walls.At(i, s); if (here is { } h && walls.At(i + 1, s) is { } n && MathF.Abs(h.Off1 - n.Off) > 0.001f) steps++; // no step in the face
                foreach (int way in new[] { 1, -1 })
                {
                    if (here == null || walls.At(i - way, s) != null) continue; ends++; var tip = way > 0 ? (here.Value.Off, here.Value.Up) : (here.Value.Off1, here.Value.Up1); if (tip.Item1 < 2.3f || tip.Item2 > 0) { blunt++; if (where == "") where = $", first at {r.At(i):F0} m on side {s}"; }
                    // A body coasting along the road toward the tip, its middle at various places beside it: after 0.5 s all of it is on one side.
                    foreach (float off in new[] { -0.8f, -0.4f, 0, 0.4f, 0.8f })
                    {
                        const float Dt = 1 / 240f; int from = way > 0 ? i - 2 : i + 3; var d = r.Dir[from] * way; float side = s * (r.Width[from] / 2 + tip.Item1 + off); var b = new BodyState { Position = new(r.Pos[from].X - r.Dir[from].Y * side, r.Pos[from].Y + 0.5f, r.Pos[from].Z + r.Dir[from].X * side), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-d.X, -d.Y)), Velocity = new(d.X * 18, 0, d.Y * 18) }; walls.Forget(); int k = from; bool over = false;
                        for (float t = 0; t < 0.9f; t += Dt)
                        {
                            b.Position += walls.Resolve(ref b, outline, 1200, 1800, Dt); b.Position += b.Velocity * Dt; b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.AngularVelocity.Y * Dt) * b.Rotation); k = r.Nearest(b.Position.X, b.Position.Z, k); b.Position.Y = r.Pos[k].Y + 0.5f;
                            if (t < 0.7f) continue; int left = 0, right = 0; foreach (var q in outline) { var p = b.Position + Vector3.Transform(q, b.Rotation); int j = r.Nearest(p.X, p.Z, k); float ahead = (p.X - r.Pos[j].X) * r.Dir[j].X + (p.Z - r.Pos[j].Z) * r.Dir[j].Y; if (ahead < 0) j--; if (walls.At(j, s) is not { } w || w.Up < 0.3f || w.Up1 < 0.3f) continue; float beyond = s * r.Side(j, p.X, p.Z) - r.Width[j] / 2 - (w.Off + w.Off1) / 2; if (beyond < -0.2f) left++; else if (beyond > Barriers.Size(w.Kind).Thick + 0.2f) right++; }
                            over |= left > 0 && right > 0;
                        }
                        tries++; if (over) { astride++; if (where == "") where = $", first astride at {r.At(i):F0} m on side {s}, {off:F1} m beside the tip"; }
                    }
                }
            }
        return (ends > 4 && blunt == 0 && steps == 0 && astride == 0, $"{ends} ends, {blunt} blunt, {steps} steps; {tries} cars sent at them, {astride} hang over{where}");
    })),
    ("the noise of speed grows with it, leaves the engine alone in town, and can be turned off", () =>
    {
        float Level(float kmh, float wind, bool pass = false) { var e = new EngineSound(44100) { Rpm = 4500, Throttle = 0.05f, Load = 0.05f, Speed = kmh / 3.6f, Wind = wind, Rolling = true }; var l = new float[4410]; var r = new float[4410]; float sum = 0; for (int k = 0; k < 30; k++) { if (pass && k % 3 == 0) e.Pass(0.7f, 1); e.Fill(l, r); if (k > 7) foreach (float x in r) sum += x * x; } return MathF.Sqrt(sum); }
        float Db(float a, float b) => 20 * MathF.Log10(a / b); float slow = Db(Level(40, 1), Level(40, 0)), mid = Db(Level(90, 1), Level(90, 0)), fast = Db(Level(150, 1), Level(150, 0)), trees = Db(Level(110, 1, true), Level(110, 1)), off = Db(Level(110, 0, true), Level(110, 0)), usual = Db(Level(120, 0.2f, true), Level(120, 0));
        return (slow < 0.5f && mid is > 1 and < 5 && fast is > 5 and < 10 && trees is > 0.5f and < 7 && MathF.Abs(off) < 0.05f && usual < 1.5f, $"off the throttle +{slow:F1} dB at 40 km/h, +{mid:F1} at 90, +{fast:F1} at 150; trees going past +{trees:F1}, turned off +{off:F1}; as the game comes, all of it adds {usual:F1} dB at 120");
    }),
    ("braking to a stop in gear with a manual clutch does not kill the engine", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 15); r.Car.Assists.AutoGears = r.Car.Assists.AutoClutch = false; r.Car.RequestGear(2); float low = 1e9f;
        r.Run(6, q => { if (q.Time > 0.5f) low = MathF.Min(low, q.Car.Rpm); return new CarInput { Brake = 1 }; });
        float stopped = r.Speed; r.Car.RequestGear(1); r.Run(3, _ => new CarInput { Throttle = 0.8f });
        return (low > 400 && stopped < 0.3f && r.Kmh > 20, $"lowest {low:F0} rpm, stopped at {stopped * 3.6f:F1} km/h, then drives off to {r.Kmh:F0} km/h");
    }),
    ("the steering wheel in the cabin moves calmly", () =>
    {
        // Stick flicked from side to side five times a second, then held at full lock.
        var w = new HandWheel(); float swing = 0, fastest = 0, last = 0;
        for (int i = 0; i < 180; i++) { w.Update(1 / 60f, i / 6 % 2 == 0 ? 0.6f : -0.6f); if (i > 60) swing = MathF.Max(swing, MathF.Abs(w.Angle)); fastest = MathF.Max(fastest, MathF.Abs(w.Angle - last) * 60); last = w.Angle; }
        for (int i = 0; i < 90; i++) w.Update(1 / 60f, 1); float full = w.Angle;
        for (int i = 0; i < 90; i++) w.Update(1 / 60f, 0.1f); float small = w.Angle;
        return (swing < 45 && fastest < 521 && full is > 125 and < 131 && small is > 18 and < 45, $"flicking swings it {swing:F0} deg, full lock {full:F0}, slight steering {small:F0}");
    }),
    ("leaderboard keeps the ten fastest in order", () =>
    {
        string file = Path.Combine(Path.GetTempPath(), $"rally_board_{Guid.NewGuid():N}.json");
        try
        {
            var b = new Leaderboard(file); var places = new[] { 100f, 90, 110, 90 }.Select(t => b.Add(new Result { Time = t, Tyres = t == 90 ? "tarmac" : "" })).ToArray();
            bool order = places is [1, 1, 3, 2];
            for (int i = 0; i < 8; i++) b.Add(new Result { Time = 120 + i });
            bool full = b.List.Count == 10 && b.Add(new Result { Time = 500 }) == 0 && b.Add(new Result { Time = 80 }) == 1 && b.List.Count == 10;
            var again = new Leaderboard(file); bool kept = again.List.Select(r => r.Time).SequenceEqual(b.List.Select(r => r.Time)) && again.List[1].Tyres == "tarmac";
            return (order && full && kept, $"places {string.Join(" ", places)}, saved and read back {again.List.Count}, fastest {again.List[0].Time}");
        }
        finally { File.Delete(file); }
    }),
    ("leaderboard takes in the old best time once and survives a broken file", () =>
    {
        string file = Path.Combine(Path.GetTempPath(), $"rally_board_{Guid.NewGuid():N}.json");
        try
        {
            for (int i = 0; i < 3; i++) new Leaderboard(file).Adopt(new Result { Time = 171.25f });
            var b = new Leaderboard(file); bool once = b.List.Count == 1; b.Add(new Result { Time = 160 }); b.Adopt(new Result { Time = 171.25f }); once &= b.List.Count == 2;
            File.WriteAllText(file, "{ broken"); var c = new Leaderboard(file);
            return (once && c.List.Count == 0 && c.Trouble != null && File.Exists(file + ".bad"), "added once, broken file set aside");
        }
        finally { File.Delete(file); File.Delete(file + ".bad"); }
    }),
    ("a replay shows, moves and sounds the car as it was driven", () =>
    {
        var r = new Rig(G4(Surface.Tarmac), Flat(Surface.Tarmac), 10); var tape = new ReplayTape(); var truth = new List<(float t, Vector3 p, float rpm, float angle)>(); int n = 0;
        r.Run(8, q =>
        {
            if (n++ % 4 == 0) { var m = new CarMoment { Position = q.S.Position, Velocity = q.S.Velocity, Rotation = q.S.Rotation }; q.Car.Write(ref m); tape.Add(m); }
            truth.Add(((n - 1) / 240f, q.S.Position, q.Car.Rpm, q.Car.Wheels[2].Angle));
            return new CarInput { Throttle = q.Time < 5 ? 1 : 0, Brake = q.Time > 6 ? 0.8f : 0, Steer = 0.06f * MathF.Sin(q.Time * 2) };
        });
        float off = 0, rpm = 0, wheel = 0; var shown = new Vehicle(G4(Surface.Tarmac));
        foreach (var (t, p, v, a) in truth.Where(x => x.t < tape.Length))
        {
            shown.Show(tape.At(t)); off = MathF.Max(off, Vector3.Distance(tape.At(t).Position, p)); rpm = MathF.Max(rpm, MathF.Abs(shown.Rpm - v));
            float d = shown.Wheels[2].Angle - a; wheel = MathF.Max(wheel, MathF.Abs(d - MathF.Tau * MathF.Round(d / MathF.Tau)));
        }
        string file = Path.GetTempFileName(); tape.Save(file); bool same = ReplayTape.Load(file).At(3.21f).Position == tape.At(3.21f).Position; File.Delete(file);
        var jump = tape[tape.Count - 1]; jump.Position += new Vector3(30, 0, 0); tape.Add(jump);
        return (off < 0.01f && rpm < 260 && wheel < 0.3f && same && tape.Breaks.Count == 1, $"within {off * 1000:F1} mm, {rpm:F0} rpm and {wheel * 57.3f:F0} deg of wheel turn between the recorded moments; being put back on the road is noticed");
    }),
    ("cameramen keep a passing car near the middle, but not perfectly, and hold a long lens still", () =>
    {
        // Past a camera 6 m from the road at 100 km/h, from 90 m before to 60 m after.
        (float worst, float lag, float fastest, float zoom) Pass(Mount mount, int seed)
        {
            var spot = new CameraSpot(new(6, 1.6f, 0), mount, 0, 1, 0.33f, 46, mount == Mount.Tripod ? 5 : 12, seed); var man = new Cameraman(spot); Vector3 At(float t) => new(0, 0.45f, 90 - 27.8f * t); man.Begin(At(0));
            float out0 = 0, lag = 0, fast = 0, near = 0, before = man.Pose.Yaw;
            for (int i = 1; i < 324; i++)
            {
                float t = i / 60f; man.Step(At(t), new(0, 0, -27.8f), true, false); var p = man.Pose; float o = p.OffCentre(At(t));
                if (i > 20) { if (o > 1) out0 += 1 / 60f; if (MathF.Abs(At(t).Z) < 25) lag = MathF.Max(lag, o); else if (At(t).Z > 25) near = MathF.Max(near, o); }
                fast = MathF.Max(fast, MathF.Abs(p.Yaw - before) * 60); before = p.Yaw;
            }
            return (out0, lag, fast, near);
        }
        var all = Enumerable.Range(1, 20).SelectMany(s => new[] { Pass(Mount.Shoulder, s), Pass(Mount.Tripod, s) }).ToArray();
        float lost = all.Max(a => a.worst), lagged = all.Average(a => a.lag), aim = all.Max(a => a.zoom);
        // Aiming at something that stands still through a long lens.
        var still = new Cameraman(new(new(0, 1.6f, 0), Mount.Tripod, 0, 1, 0.3f, 46, 5, 3)); var there = new Vector3(0, 0.5f, -100); still.Begin(there); float shake = 0, y0 = still.Pose.Yaw; for (int i = 0; i < 600; i++) { still.Step(there, Vector3.Zero, true, false); shake = MathF.Max(shake, MathF.Abs(still.Pose.Yaw - y0) / (still.Pose.Fov * MathF.PI / 180)); y0 = still.Pose.Yaw; }
        return (lost == 0 && all.Max(a => a.lag) < 0.5f && lagged is > 0.06f and < 0.35f && aim < 0.25f && all.Max(a => a.fastest) < 7 && shake < 0.01f, $"coming closer it stays within {aim:P0} of the picture's half; going past it slips {lagged:P0} off centre on average, {all.Max(a => a.lag):P0} at worst; at rest the picture moves {shake:P2} a frame");
    }),
    ("the editor covers a whole drive without gaps or repeats", () =>
    {
        // A road with a cameraman every 25 m, alternating sides, who see 60 m each way; the car is put back once.
        var tape = new ReplayTape(); float z = 0; for (int i = 0; i < 60 * 60; i++) { z -= 20 / 60f; if (i == 1500) z += 25; tape.Add(new CarMoment { Position = new(0, 0.5f, z), Velocity = new(0, 0, -20), Rotation = Quaternion.Identity }); }
        var crew = Enumerable.Range(0, 48).Select(k => new CameraSpot(new((k % 2 * 2 - 1) * (6 + k % 5 * 3), 1.6f, -k * 25), k % 3 == 0 ? Mount.Shoulder : Mount.Tripod, k, k % 2 * 2 - 1, 0.3f, 46, 6, k)).ToArray();
        var tv = Broadcast.Make(tape, crew, (s, p) => MathF.Abs(s.Eye.Z - p.Z) < 60); var shots = tv.Shots;
        bool whole = shots[0].From == 0 && shots[^1].To > tape.Length && shots.Zip(shots.Skip(1)).All(p => p.First.To == p.Second.From && p.First.Take != p.Second.Take), cut = shots.Any(s => MathF.Abs(s.From - 25) < 0.001f);
        var a = tv.At(37.3f, out _); tv.At(12, out _); for (float t = 12; t < 37; t += 0.0173f) tv.At(t, out _); var b = tv.At(37.3f, out _);
        return (whole && cut && a == b, $"{shots.Count} shots, {shots.Average(s => MathF.Min(s.To, tape.Length) - s.From):F1} s on average, a cut exactly where the car was put back, and the same picture whether played or skipped to");
    }),
    ("the editor changes sides even where one side has the better places", () =>
    {
        // Two minutes along a hillside: on the left cameras high above the road, on the right low ones. Then nobody on the right at all.
        var tape = new ReplayTape(); for (int i = 0; i < 120 * 60; i++) tape.Add(new CarMoment { Position = new(0, 0.5f, -20 * i / 60f), Velocity = new(0, 0, -20), Rotation = Quaternion.Identity });
        var crew = Enumerable.Range(0, 194).Select(k => (k, side: k % 2 * 2 - 1)).Select(c => new CameraSpot(new(c.side * (6 + c.k % 5 * 3), c.side < 0 ? 7 : 1.6f, -c.k / 2 * 25), c.k / 2 % 3 == 0 ? Mount.Shoulder : Mount.Tripod, c.k, c.side, 0.3f, 46, 6, c.k)).ToArray();
        List<Shot> Cut(IEnumerable<CameraSpot> who) => Broadcast.Make(tape, who, (s, p) => MathF.Abs(s.Eye.Z - p.Z) < 60).Shots;
        int Row(List<Shot> shots) { int row = 0, most = 0, was = 0; foreach (var s in shots) { row = s.Take.Spot.Side == was ? row + 1 : 1; was = s.Take.Spot.Side; most = Math.Max(most, row); } return most; }
        var both = Cut(crew); var alone = Cut(crew.Where(c => c.Side < 0)); int left = both.Count(s => s.Take.Spot.Side < 0);
        bool whole = alone[0].From == 0 && alone[^1].To > tape.Length && alone.Zip(alone.Skip(1)).All(p => p.First.To == p.Second.From);
        return (Row(both) <= Editor.SameSide && whole, $"{left} shots from the hillside, {both.Count - left} from below, at most {Row(both)} in a row; with cameras on one side only, their {alone.Count} shots still cover everything");
    }),
    ("mud flaps hang, trail in the wind, swing with the car and settle again", () =>
    {
        const float D = 57.2958f; static FlapForces At(float kmh = 0, float ahead = 0, float side = 0, float weight = 1, float clear = 1) => new(ahead, side, weight, kmh / 3.6f, 0, clear);
        MudFlap New() => new(0.08f, 0.26f, 0.5f, 1, 7); string seen = "";
        // Mean angle of the lower half, how far it flutters, and its fastest swing.
        (float mean, float flutter, float side, bool sane) Hold(MudFlap m, FlapForces f, float seconds, float settle = 1.5f)
        {
            float sum = 0, lo = 9, hi = -9, sway = 0; int n = 0; bool sane = true;
            for (float t = 0; t < settle + seconds; t += 1 / 60f) { m.Step(1 / 60f, f); sane &= float.IsFinite(m.Upper + m.Lower + m.Sway + m.Twist) && MathF.Abs(m.Lower) < 1.75f && MathF.Abs(m.Lower - m.Upper) < 1.6f; if (t < settle) continue; sum += m.Lower; n++; lo = MathF.Min(lo, m.Lower); hi = MathF.Max(hi, m.Lower); sway += m.Sway; }
            return (sum / n * D, (hi - lo) * D, sway / n * D, sane);
        }
        var still = Hold(New(), At(), 2); var slow = Hold(New(), At(50), 4); var road = Hold(New(), At(100), 4); var fast = Hold(New(), At(160), 4); seen = $"at 0, 50, 100, 160 km/h {still.mean:F0}, {slow.mean:F0}, {road.mean:F0}, {fast.mean:F0} deg, fluttering {still.flutter:F1}, {slow.flutter:F0}, {road.flutter:F0}, {fast.flutter:F0}";
        var brake = Hold(New(), At(50, -0.9f), 2); var gas = Hold(New(), At(50, 0.6f), 2); var right = Hold(New(), At(50, 0, 0.9f), 2); var low = Hold(New(), At(20, clear: 0.20f), 2); seen += $"; braking {brake.mean:F0}, accelerating {gas.mean:F0}, leaning {right.side:F0} in a right-hander, {low.mean:F0} when the car sinks onto it";
        // Over a crest and down again: it floats up, then whips.
        var jump = New(); Hold(jump, At(90), 1); float ground = jump.Lower, top = -9, bottom = 9; for (float t = 0; t < 0.6f; t += 1 / 60f) { jump.Step(1 / 60f, At(90, weight: 0)); top = MathF.Max(top, jump.Lower); } for (float t = 0; t < 0.25f; t += 1 / 60f) { jump.Step(1 / 60f, At(90, weight: 3.5f)); bottom = MathF.Min(bottom, jump.Lower); } seen += $"; in the air {(top - ground) * D:F0} up, landing {(top - bottom) * D:F0} down";
        // Let go, it settles soon, and the frame rate makes no difference.
        var free = New(); Hold(free, At(120), 1); int quiet = 0; for (int i = 0; i < 300; i++) { free.Step(1 / 60f, At()); if (MathF.Abs(free.Lower - still.mean / D) > 0.03f) quiet = i; } var a = New(); var b = New(); for (int i = 0; i < 60; i++) a.Step(1 / 30f, At(80)); for (int i = 0; i < 288; i++) b.Step(1 / 144f, At(80)); seen += $"; at rest after {quiet / 60f:F1} s";
        bool ok = still is { mean: > 0 and < 9, flutter: < 1 } && slow.mean is > 8 and < 26 && road.mean is > 28 and < 55 && fast.mean is > 48 and < 80 && slow.flutter < road.flutter && road.flutter is > 4 and < 30 && brake.mean < slow.mean - 12 && gas.mean > slow.mean + 8 && right.side is < -3 and > -15 && low.mean > slow.mean && MathF.Cos(low.mean / D) * 0.26f < 0.21f && top - ground > 0.1f && top - bottom > 0.3f && quiet is > 10 and < 150 && MathF.Abs(a.Lower - b.Lower) < 0.06f && new[] { still, slow, road, fast, brake, gas, right, low }.All(x => x.sane);
        return (ok, seen);
    }),
    ("flames follow what is heard, and each engine has its own", () =>
    {
        // Two seconds flat out, then off the throttle for two while the revs fall; before that idling, and after it five quick gear changes.
        const int Fs = 44100; var l = new float[147]; var r = new float[147];
        (List<(float at, Bang b)> lift, List<(float at, Bang b)> shifts, int wrong) Drive(string engine, bool antiLag, float pops)
        {
            var e = new EngineSound(Fs, engine) { Pops = pops }; bool turbo = engine != "V6"; float time = 0; var lift = new List<(float, Bang)>(); var shifts = new List<(float, Bang)>(); int wrong = 0;
            void Run(float seconds, float gas, Func<float, float> rpm, Func<float, float> boost, List<(float, Bang)>? into)
            {
                for (float t = 0; t < seconds; t += 147f / Fs)
                {
                    e.Rpm = rpm(t); e.Throttle = e.Load = gas; e.Boost = turbo ? boost(t) : 0; e.AntiLag = antiLag && gas < 0.25f && rpm(t) > 3500 ? 1 : 0; e.Fill(l, r); time += 147f / Fs;
                    while (e.Fired.TryDequeue(out var b)) if (into == null) wrong++; else into.Add((t, b));
                }
            }
            Run(1, 0, _ => 1100, _ => 0, null); Run(2, 1, t => 4500 + 1200 * t, _ => 1, null);
            Run(2, 0, t => 6900 - 2000 * t, t => MathF.Exp(-t / (antiLag ? 2 : 0.15f)), lift); Run(1, 0, _ => 1100, _ => 0, []);
            for (int i = 0; i < 5; i++) { Run(1.2f, 1, t => 5500 + 1200 * t, _ => 1, i > 0 ? shifts : null); Run(0.16f, 0, _ => 6200, _ => 0.95f, shifts); }
            return (lift, shifts, wrong);
        }
        var v6 = Drive("V6", false, 0.4f); var i4 = Drive("I4 turbo", false, 0.4f); var b4 = Drive("B4 turbo", true, 0.4f); var off = Drive("B4 turbo", true, 0); var loud = Drive("V6", false, 1);
        static string Tell((List<(float at, Bang b)> lift, List<(float at, Bang b)> shifts, int wrong) d) => $"{d.lift.Count} on lifting ({string.Join(" ", d.lift.Take(12).Select(x => $"{x.at:F2}:{x.b.Size:F2}{(x.b.Pipe > 0 ? "R" : "")}"))}), {d.shifts.Count} in five gear changes ({string.Join(" ", d.shifts.Take(6).Select(x => $"{x.b.Size:F2}"))}), {d.wrong} at idle or under power";
        bool quiet = v6.wrong + i4.wrong + b4.wrong == 0 && off.lift.Count + off.shifts.Count == 0, shifting = new[] { v6, i4, b4 }.All(d => d.shifts.Count >= 5) && MathF.Abs(v6.lift[0].b.Size - loud.lift[0].b.Size) < 0.02f;
        bool stratos = v6.lift.Count is >= 2 and <= 8 && v6.lift.Concat(v6.shifts).Select(x => x.b.Pipe).Distinct().Count() == 2, delta1 = i4.lift[0] is { at: < 0.08f, b.Size: > 0.45f } && i4.lift.Skip(1).All(x => x.b.Size < 0.28f), volley = b4.lift.Count >= 10 && b4.lift[0] is { at: < 0.05f, b.Size: 1 } && b4.lift.Count(x => x.b.Size > 0.4f) is >= 3 and <= 9;
        return (quiet && shifting && stratos && delta1 && volley, $"V6 {Tell(v6)}; I4 {Tell(i4)}; B4 {Tell(b4)}; without pops {off.lift.Count + off.shifts.Count}; loud V6 {Tell(loud)}");
    }),
    ("beside the road the note drops as a car goes past, and a cut makes no click", () =>
    {
        // A steady 1000 Hz note at 30 m/s: 1096 Hz coming, 920 Hz going.
        const int Fs = 44100, Block = 735; var ear = new TrackSound(Fs); var l = new float[Block]; var r = new float[Block]; var heard = new List<float>(); int n = 0;
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 480; i++)
        {
            float x = -120 + 30 * i / 60f, d = MathF.Sqrt(x * x + 25);
            ear.Hear(new Surroundings { Distance = d, Leaving = 30 * x / d, Speed = 0, Shot = 0 });
            for (int k = 0; k < Block; k++) l[k] = r[k] = 0.3f * MathF.Sin(MathF.Tau * 1000 * (n++ % Fs) / Fs);
            ear.Process(l, r); heard.AddRange(l);
        }
        double load = watch.Elapsed.TotalSeconds / 8;
        float Pitch(float from) { int c = 0, a = (int)(from * Fs); float low = 0, was = 0; for (int i = a; i < a + Fs / 2; i++) { low += (heard[i] - low) * 0.5f; if (was <= 0 && low > 0) c++; was = low; } return c * 2; }
        float come = Pitch(1.5f), go = Pitch(6);
        // The same note at rest, then a camera twice as far away: no step bigger than the note itself makes.
        var two = new TrackSound(Fs); float jump = 0, usual = 0, last = 0; n = 0;
        for (int i = 0; i < 120; i++)
        {
            two.Hear(new Surroundings { Distance = i < 60 ? 10 : 23.4f, Shot = i < 60 ? 0 : 1 }); for (int k = 0; k < Block; k++) l[k] = r[k] = 0.3f * MathF.Sin(MathF.Tau * 200 * (n++ % Fs) / Fs);
            two.Process(l, r); foreach (float s in l) { if (i is > 40 and < 59) usual = MathF.Max(usual, MathF.Abs(s - last)); if (i is 60 or 61) jump = MathF.Max(jump, MathF.Abs(s - last)); last = s; }
        }
        return (MathF.Abs(come - 1096) < 14 && MathF.Abs(go - 920) < 14 && jump < usual * 1.6f && load < 0.1, $"{come:F0} Hz coming, {go:F0} Hz going; largest step at a cut {jump / usual:F1} times the usual; takes {load:P1} of one core");
    }),
    ("sun and moon rise and set as in the tables of the US Naval Observatory", () => EachStage(name =>
    {
        // Sunrise, sunset, moonrise, moonset in minutes, lit part of the moon in percent, for the date and place in the stage file.
        var (table, moon) = name switch { "passo_del_falco" => (new[] { 350, 1281, 826, 9 }, 46), "costa_dei_corvi" => ([338, 1268, 1354, 388], 98), "colle_della_ronda" => (new[] { 464, 1125, 1125, 526 }, 99), "aetorachi" => ([367, 1252, 371, 1323], 1), "xeropetra" => (new[] { 365, 1254, 1298, 360 }, 100), _ => throw new Exception("no table for this stage") };
        var sky = Daylight.Of(Stage(name).File); float?[] ours = [sky.Sunrise, sky.Sunset, sky.Moonrise, sky.Moonset]; int lit = (int)MathF.Round(sky.At(12).MoonLit * 100);
        int worst = ours.Zip(table).Max(p => (int)MathF.Round(MathF.Abs((p.First ?? 99) * 60 - p.Second)));
        return (worst <= 4 && Math.Abs(lit - moon) <= 4, $"sun {Daylight.Clock(ours[0] ?? 0)} to {Daylight.Clock(ours[1] ?? 0)}, moon {Daylight.Clock(ours[2] ?? 0)} to {Daylight.Clock(ours[3] ?? 0)}, {lit}% lit, {sky.MoonName}, at most {worst} min off");
    })),
    ("the light changes smoothly through 24 hours, and a high sun looks as it always did", () => EachStage(name =>
    {
        var sky = Daylight.Of(Stage(name).File); var last = sky.At(0); float jump = 0, turned = 0, darkest = 9, least = 9; bool real = true;
        for (int i = 1; i <= 24 * 60 * 4; i++) // every quarter of a minute
        {
            var s = sky.At(i / 240.0); float D(Vector3 a, Vector3 b) => (a - b).Length();
            jump = MathF.Max(jump, MathF.Max(MathF.Max(D(s.Zenith, last.Zenith), D(s.Haze, last.Haze)), MathF.Max(D(s.Scene, last.Scene), D(s.KeyColour * s.KeyEnergy, last.KeyColour * last.KeyEnergy))));
            if (Vector3.Dot(s.Key, last.Key) < 0.9999f) turned = MathF.Max(turned, MathF.Max(s.KeyEnergy, last.KeyEnergy)); // sun and moon change places
            darkest = MathF.Min(darkest, s.Scene.Y); least = MathF.Min(least, MathF.Min(s.Haze.X, s.AmbientEnergy)); real &= float.IsFinite(s.Scene.Length() + s.Key.Length() + s.StarX.Length()) && MathF.Abs(s.Key.Length() - 1) < 0.001f; last = s;
        }
        var noon = new Daylight(new(2027, 6, 21), 40, 9).At(13.4); bool same = noon.KeyEnergy == 1.10f && noon.AmbientEnergy == 0.650f && (noon.Haze - new Vector3(0x9c, 0xc8, 0xe8) / 255).Length() < 0.001f && (noon.Scene - Vector3.One).Length() < 0.001f;
        return (real && jump < 0.012f && turned < 0.006f && darkest > 0.002f && least > 0.01f && same, $"largest step in 15 s {jump:F4}, {turned:F4} left when the moon takes over, darkest {darkest:P1} of midday, midday unchanged: {same}");
    })),
    ("same inputs give the same result", () =>
    {
        Vector3 Go() { var r = new Rig(G4(Surface.Gravel), Flat(Surface.Gravel), 15); r.Run(6, q => new CarInput { Throttle = 0.8f, Steer = 0.2f * MathF.Sin(q.Time * 2) }); return r.S.Position; }
        return (Go() == Go(), "identical");
    }),
    ("GitHub's answer about a release is understood, and versions compare as numbers", () =>
    {
        string Answer(string tag, string digest) => $$"""{"tag_name":"{{tag}}","body":"- **Fast:** {x}\r\n- slow","assets":[{"id":5,"name":"notes.txt","size":3,"digest":null},{"id":972018608,"name":"game.zip","size":91630440,"digest":{{digest}}}]}""";
        bool Refuses(string json) { try { GameRelease.Parse(json); return false; } catch (FormatException) { return true; } }
        var r = GameRelease.Parse(Answer("v0.14.0", "\"sha256:ab\"")); bool order = GameRelease.Number("0.14.0") > GameRelease.Number("0.9.12") && GameRelease.Number("v0.13.2") == GameRelease.Number("0.13.2") && GameRelease.Number("1.0.0") > r.Version;
        bool strict = Refuses(Answer("v0.14.0", "null")) && Refuses(Answer("latest", "\"sha256:ab\"")) && Refuses("{}") && Refuses("<html>") && Refuses("""{"tag_name":"v1.0.0","body":null,"assets":[]}""");
        return (r is { Name: "0.14.0", Asset: "972018608", Size: 91630440, Sha256: "ab" } && r.News(99) == "- Fast: (x)\n- slow" && r.News(9) == "- Fast ..." && order && strict, $"{r.Name}, asset {r.Asset}; order {order}, refuses nonsense {strict}");
    }),
    ("an update replaces the game only when the download is right, and puts the old one back if it can't", () =>
    {
        string dir = Path.Combine(Path.GetTempPath(), $"ps_update_{Guid.NewGuid():N}"), exe = Path.Combine(dir, "Prova Speciale.exe"), readme = Path.Combine(dir, "README.txt"); Directory.CreateDirectory(dir);
        try
        {
            void Old(string text) { File.WriteAllText(exe, "old"); File.WriteAllText(readme, text); }
            var files = new UpdateFiles(exe);
            GameRelease Fetch(params string[] names)
            {
                files.Prepare(); using (var z = System.IO.Compression.ZipFile.Open(files.Zip, System.IO.Compression.ZipArchiveMode.Create)) foreach (string n in names) { using var w = new StreamWriter(z.CreateEntry(n).Open()); w.Write("new"); }
                byte[] b = File.ReadAllBytes(files.Zip); return new(new(9, 0, 0), "", "1", b.Length, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b)).ToLowerInvariant());
            }
            bool Fails(Action a) { try { a(); return false; } catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return File.ReadAllText(exe) == "old"; } }
            Old("Prova Speciale 1\r\n"); var good = Fetch("Prova Speciale.exe", "README.txt"); bool sum = Fails(() => files.Unpack(good with { Sha256 = new string('0', 64) })), size = Fails(() => files.Unpack(good with { Size = 5 }));
            bool empty = Fails(() => files.Unpack(Fetch("README.txt"))), outside = Fails(() => files.Unpack(Fetch("../stray.exe", "Prova Speciale.exe"))) && !File.Exists(Path.Combine(dir, "stray.exe"));
            files.Unpack(Fetch("Prova Speciale.exe", "README.txt")); files.Swap(); bool swapped = File.ReadAllText(exe) == "new" && File.ReadAllText(exe + ".old") == "old" && File.ReadAllText(readme) == "new" && files.Clean() && Directory.GetFileSystemEntries(dir).Length == 2;
            Old("my own notes"); files.Unpack(Fetch("Prova Speciale.exe", "README.txt")); files.Swap(); bool spared = File.ReadAllText(readme) == "my own notes" && files.Clean();
            Old(""); files.Unpack(Fetch("Prova Speciale.exe")); bool back; using (File.Open(Path.Combine(exe + ".update", "new", "Prova Speciale.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) back = Fails(files.Swap) && !File.Exists(exe + ".old");
            return (sum && size && empty && outside && swapped && spared && back, $"wrong checksum {sum}, wrong size {size}, no game inside {empty}, paths outside {outside}, swapped {swapped}, other texts spared {spared}, put back {back}");
        }
        finally { Directory.Delete(dir, true); }
    }),
};

var clock = Stopwatch.StartNew();
var results = new string[tests.Length]; int failed = 0;
Parallel.For(0, tests.Length, i =>
{
    bool ok; string info;
    try { (ok, info) = tests[i].run(); } catch (Exception e) { ok = false; info = e.Message; }
    if (!ok) Interlocked.Increment(ref failed);
    results[i] = $"{(ok ? "PASS" : "FAIL")}  {tests[i].name}: {info}";
});
foreach (var r in results) Console.WriteLine(r);
Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed in {clock.Elapsed.TotalSeconds:F1} s");
return failed == 0 ? 0 : 1;

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d != null && !Directory.Exists(Path.Combine(d.FullName, "game", "data"))) d = d.Parent;
    return d?.FullName ?? throw new DirectoryNotFoundException("game/data not found");
}
