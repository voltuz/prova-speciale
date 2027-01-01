using System.Numerics;
using RallySim;

/// <summary>The road of a stage under the wheels: its slopes, bumps, ruts and loose stones, without hills or ditches beside it.</summary>
public sealed class RoadGround : IGround
{
    readonly StageRoute _r; readonly FuncGround _flat; int _hint;
    public RoadGround(StageRoute route) { _r = route; _flat = new(Height, (_, _) => Surface.Gravel); }
    public int Hint { set => _hint = value; }
    public float Height(float x, float z)
    {
        int i = _hint = Math.Clamp(_r.Nearest(x, z, _hint), 1, _r.Count - 2); float along = ((x - _r.Pos[i].X) * _r.Dir[i].X + (z - _r.Pos[i].Z) * _r.Dir[i].Y) / StageRoute.Step; int j = along > 0 ? i + 1 : i - 1;
        return _r.Pos[i].Y + (_r.Pos[j].Y - _r.Pos[i].Y) * Math.Min(MathF.Abs(along), 1);
    }
    public bool Raycast(Vector3 from, Vector3 dir, float length, out GroundHit hit)
    {
        if (!_flat.Raycast(from, dir, length, out hit)) return false;
        float x = hit.Point.X, z = hit.Point.Z, side = _r.Side(_hint, x, z), rough = _r.Rough[_hint]; bool on = MathF.Abs(side) < _r.Width[_hint] / 2 + 0.2f;
        if (!on) { hit.Surface = Surface.Grass; hit.Bump = 2.2f * StageRoute.Texture(x, z, 1); }
        else if (_r.Loose[_hint]) { hit.Bump = _r.LooseTexture(_hint, x, z) + _r.Worn(_hint, side); hit.GripLoss = 1 - _r.LooseGrip(_hint, side); }
        else { hit.Surface = Surface.Tarmac; hit.Bump = StageRoute.Texture(x, z, rough); hit.GripLoss = 1 - _r.Grip(_hint, side); }
        return true;
    }
}

/// <summary>
/// Drives a stage as three kinds of player would, with automatic gears, and watches the gearbox. Keys: throttle and brake all or nothing. Pad: floors it and
/// eases off when the tail comes. Calm: feeds the throttle in, as the scripted driver in the game does.
/// </summary>
public sealed class StageDrive
{
    public enum Style { Keys, Pad, Calm }
    public readonly record struct Shift(float Time, int Index, int From, int To, float Kmh, float Rpm, float Throttle, float Brake, float Slide);
    public readonly List<Shift> Shifts = [];
    public float Time, Km; public int Lost;
    /// <summary>Gear changes taken back within four seconds although the driver never braked and the speed hardly changed: hunting, as in GearWatch.</summary>
    public int Hunts;
    /// <summary>Seconds on the throttle, and how many of them another gear would have pushed a good deal harder.</summary>
    public float Pushing, Wrong;

    /// <param name="path">0 = he steers by where the nose points, and saws at the wheel in every slide; 1 = by where the car is going. People are in between.</param>
    public StageDrive(CarSpec spec, StageRoute route, Style style, float metres = 1e9f, Action<Assists>? set = null, int from = 0, float path = 0)
    {
        var ground = new RoadGround(route); int start = Math.Max(route.StartIndex, 4) + from / 2, at = start; var rig = new Rig(spec, ground); set?.Invoke(rig.Car.Assists); var filter = new SteeringFilter(); var v = rig.Car; Place(0);
        void Place(float speed)
        {
            ground.Hint = at; var d = route.Dir[at]; var p = route.Pos[at]; rig.S = new BodyState { Position = new(p.X, p.Y + spec.CgHeight + 0.05f, p.Z), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-d.X, -d.Y)), Velocity = new(d.X * speed, 0, d.Y * speed) };
            foreach (var w in v.Wheels) w.Omega = speed / spec.WheelRadius;
        }
        float gas = 0, brake = 0, held = 0, braked = -9, stuck = 0; int gear = v.Gear, end = Math.Min(route.FinishIndex, start + (int)(metres / 2));
        while (at < end && rig.Time < 900)
        {
            var p = rig.S.Position; at = Math.Clamp(route.Nearest(p.X, p.Z, at), 0, route.Count - 2); float speed = MathF.Max(v.ForwardSpeed, 0), side = route.Side(at, p.X, p.Z);
            stuck = speed < 3 && rig.Time > 5 ? stuck + Rig.Dt : 0;
            if (MathF.Abs(side) > 9 || rig.Up.Y < 0.3f || stuck > 2) { stuck = 0; Lost++; v.Reset(); Place(6); gear = v.Gear; continue; }
            var to = route.Pos[Math.Min(at + (int)((5 + speed * 0.45f) / 2), route.Count - 1)]; var f = rig.Fwd; float want = MathF.Atan2(to.X - p.X, -(to.Z - p.Z)) - MathF.Atan2(f.X, -f.Z), angle = MathF.IEEERemainder(want, MathF.Tau) - v.SlipAngle * path;
            float target = 45;
            for (int k = 1; k < 80; k++)
            {
                int j = Math.Min(at + k, route.Count - 4); float turn = MathF.Abs(route.Curve[Math.Max(j - 2, 0)] + route.Curve[j] + route.Curve[j + 2]) / 3, mu = spec.On(route.Loose[j] ? Surface.Gravel : Surface.Tarmac).Mu * (style == Style.Calm ? 0.50f : 0.62f);
                target = MathF.Min(target, MathF.Sqrt(mu * 9.81f / MathF.Max(turn, 0.001f) + 2 * mu * 0.75f * 9.81f * k * 2));
            }
            float e = target - speed, tail = MathF.Abs(v.SlipAngle) * 57.3f; held += Rig.Dt;
            if (style == Style.Calm)
            {
                float spin = MathF.Max(MathF.Max(v.Wheels[2].SlipX, v.Wheels[3].SlipX), MathF.Abs(v.SlipAngle) * 2.5f);
                gas = Math.Clamp(1.9f - spin, 0.15f, 1) * Math.Clamp(e * 0.35f + 0.15f, 0, Math.Clamp(1.4f - MathF.Abs(angle) * 1.6f, 0.25f, 1)); brake = Math.Clamp(-e * 0.25f - 0.1f, 0, 1);
            }
            else if (held > 0.12f) // nobody's fingers are faster
            {
                bool go = e > 0.5f && tail < 13, stop = e < -1.5f; float g = go ? 1 : 0, b = stop ? 1 : 0;
                if (style == Style.Pad) { g = e > 0.2f ? Math.Clamp(1.35f - tail / 26, 0.1f, 1) * Math.Clamp(0.4f + e * 0.3f, 0, 1) : 0; b = Math.Clamp(-e * 0.3f - 0.3f, 0, 1); }
                if (g != gas || b != brake) { gas = g; brake = b; held = 0; }
            }
            float steer = style == Style.Keys ? (MathF.Abs(angle - v.YawRate * 0.22f) > 0.06f ? MathF.Sign(angle - v.YawRate * 0.22f) : 0) : Math.Clamp(angle * 3.5f, -1, 1);
            float before = v.Rpm, pedal = gas; rig.Step(new CarInput { Throttle = gas, Brake = brake, Steer = filter.Update(Rig.Dt, steer, style == Style.Keys, v) });
            if (brake > 0.1f) braked = rig.Time;
            if (v.Gear != gear)
            {
                var s = new Shift(rig.Time, at, gear, v.Gear, rig.Kmh, before, gas, brake, tail); if (Shifts.Count > 0 && Shifts[^1] is var last && last.From == s.To && last.To == s.From && s.Time - last.Time < 4 && braked < last.Time - 0.2f && MathF.Abs(s.Kmh - last.Kmh) < MathF.Max(0.3f * last.Kmh, 6)) Hunts++;
                Shifts.Add(s); gear = v.Gear;
            }
            if (gas > 0.7f && v.Gear > 0 && !v.Shifting && v.GroundedWheels > 2)
            {
                Pushing += Rig.Dt; float now = Push(v, v.Gear), best = 0; for (int g = 1; g <= spec.Gears.Length; g++) best = MathF.Max(best, Push(v, g)); if (best > now * 1.2f) Wrong += Rig.Dt;
            }
        }
        Time = rig.Time; Km = (at - start) * 0.002f;
    }

    /// <summary>What reaches the road in this gear at the present speed: the engine or the grip, whichever is less.</summary>
    static float Push(Vehicle v, int gear)
    {
        var s = v.Spec; float rpm = v.ForwardSpeed / s.WheelRadius * 9.549f * s.Ratio(gear); if (rpm > s.LimiterRpm) return 0; float grip = 0;
        for (int i = s.DrivesFront ? 0 : 2; i < (s.FrontWheelDrive ? 2 : 4); i++) grip += s.On(v.Wheels[i].Surface).Mu * v.Wheels[i].Load * 0.9f;
        return MathF.Min(grip, s.TorqueAt(MathF.Max(rpm, 2500)) * s.Ratio(gear) * s.DriveEfficiency / s.WheelRadius);
    }
}
