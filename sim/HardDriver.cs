using System.Numerics;

namespace RallySim;

/// <summary>
/// Drives like a player who is trying to be fast, for the tests of the automatic gearbox: brakes late and hard, floors it as soon as the bend opens, slides,
/// pulls the handbrake in hairpins, misjudges a bend now and then, and fights his way back to the road with his foot down. He never touches the gears.
/// </summary>
public sealed class HardDriver(StageRoute route, int seed, bool keys = false)
{
    readonly SteeringFilter _filter = new(); int _hint = -1, _hand = -1; float _time, _gas, _brake, _held, _still, _reverse, _pull, _off, _idle, _on = 9; int _far = -1;
    public int Index => Math.Max(_hint, 0);
    /// <summary>Beside the road, or pointing the wrong way.</summary>
    public bool Away { get; private set; }
    /// <summary>He has given up and would press the reset button.</summary>
    public bool Lost => _off > 12 || _idle > 20;
    public int Trips, Reversed;
    float Dice(int bend, int k) { uint h = (uint)(bend * 374761393 + k * 668265263 + seed * 69069); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
    public void Placed() { _off = _still = _reverse = _pull = _idle = 0; _hint = -1; _filter.Reset(); }

    public CarInput Drive(float dt, Vehicle car, Vector3 at, Vector3 nose)
    {
        _time += dt; int i = _hint = Math.Clamp(route.Nearest(at.X, at.Z, _hint), 0, route.Count - 3); float speed = MathF.Max(car.ForwardSpeed, 0), side = route.Side(i, at.X, at.Z), half = route.Width[i] / 2, slip = car.SlipAngle;
        float To(Vector3 p) => MathF.IEEERemainder(MathF.Atan2(p.X - at.X, -(p.Z - at.Z)) - MathF.Atan2(nose.X, -nose.Z), MathF.Tau);
        Vector3 Spot(int j, float off) { j = Math.Clamp(j, 0, route.Count - 1); var d = route.Dir[j]; return route.Pos[j] + new Vector3(-d.Y, 0, d.X) * off; }
        float along = MathF.Abs(MathF.IEEERemainder(MathF.Atan2(route.Dir[i].X, -route.Dir[i].Y) - MathF.Atan2(nose.X, -nose.Z), MathF.Tau));
        bool away = MathF.Abs(side) > half + 1.3f || along > 1.9f; if (away && !Away && _on > 1) Trips++; Away = away; _on = away ? 0 : _on + dt; if (i > _far + 3) { _far = i; _idle = 0; } else _idle += dt; _off = away || speed < 1 ? _off + dt : 0;
        _still = car.ForwardSpeed < 1 && _time > 3 && _reverse <= 0 ? _still + dt : 0; if (_still > 2.2f) { _reverse = 2.4f; _still = 0; Reversed++; }

        float gas, brake = 0, hand = 0, steer;
        if (_reverse > 0) { _reverse -= dt; return new CarInput { Brake = 1, Steer = _filter.Update(dt, -MathF.Sign(To(Spot(i + 5, 0))), keys, car) }; } // at a standstill the brake is reverse
        if (away)
        {
            // Back to the road, foot down.
            float angle = To(Spot(i + 4 + (int)(speed * 0.3f), 0)); steer = Math.Clamp(angle * 2.6f, -1, 1); gas = MathF.Abs(slip) > 0.6f ? 0.4f : 1;
            if (speed > 17) { brake = 0.7f; gas = 0; }
        }
        else
        {
            float Bend(int j) { j = Math.Clamp(j, 2, route.Count - 3); return (route.Curve[j - 2] + route.Curve[j] + route.Curve[j + 2]) / 3; }
            int look = i + (int)((4.5f + speed * 0.42f) / StageRoute.Step); float room = MathF.Max(route.Width[Math.Min(look, route.Count - 1)] / 2 - 1.0f, 0.2f);
            float line = Math.Clamp(Bend(look) * 40 - Bend(look + 9) * 28 * (MathF.Abs(Bend(look)) < 0.01f ? 1 : 0), -1, 1) * room, angle = To(Spot(look, line)); // out, in, out
            float target = 60;
            for (int k = 1; k < 95; k++)
            {
                int j = Math.Min(i + k, route.Count - 4), bend = route.Notes.Count == 0 ? 0 : (int)(route.At(j) / 70);
                float mu = car.Spec.On(route.Loose[j] ? Surface.Gravel : Surface.Tarmac).Mu * 9.81f, nerve = 0.52f + 0.12f * Dice(bend, 1) + (Dice(bend, 2) < 0.06f ? 0.3f : 0); // now and then he is far too fast
                target = MathF.Min(target, MathF.Sqrt(mu * nerve / MathF.Max(MathF.Abs(Bend(j)) * 0.86f, 0.001f) + 2 * 0.65f * mu * MathF.Max(k * StageRoute.Step - 3, 0)));
            }
            float e = target - speed; gas = _gas; brake = _brake; _held += dt;
            if (_held > 0.11f) // no foot is faster
            {
                bool tail = !car.Spec.DrivesFront; float g = e > 0 ? MathF.Abs(slip) > (tail ? 0.42f : 0.62f) ? 0.15f : MathF.Abs(slip) > (tail ? 0.26f : 0.42f) ? 0.55f : 1 : 0, b = e < -2.2f ? 1 : e < -0.8f ? 0.45f : 0;
                if (keys) { g = g > 0.5f ? 1 : 0; b = b > 0 ? 1 : 0; }
                if (g != gas || b != brake) { gas = g; brake = b; _held = 0; }
            }
            _gas = gas; _brake = brake;
            // Into a hairpin with the handbrake, if the car won't turn by itself.
            float tight = 0; for (int k = 0; k < 5; k++) if (MathF.Abs(Bend(i + k)) > MathF.Abs(tight)) tight = Bend(i + k); int here = (int)(route.At(i) / 70);
            if (MathF.Abs(tight) > 1 / 24f && speed is > 7 and < 18 && _hand != here && MathF.Abs(slip) < 0.3f && car.YawRate * MathF.Sign(tight) < speed * MathF.Abs(tight) * 0.9f) { _hand = here; _pull = 0.3f + 0.3f * Dice(here, 3); }
            if (_pull > 0) { _pull -= dt; hand = 1; gas = 0; brake = 0; }
            steer = keys ? MathF.Abs(angle - car.YawRate * 0.16f) > 0.05f ? MathF.Sign(angle - car.YawRate * 0.16f) : 0 : Math.Clamp(angle * 3.4f, -1, 1);
        }
        if (away) { _gas = gas; _brake = brake; }
        return new CarInput { Throttle = gas, Brake = brake, Handbrake = hand, Steer = _filter.Update(dt, steer, keys, car) };
    }
}

/// <summary>Judges an automatic gearbox by what annoys a player: changes that are taken back, no power because the gear is too high, and howling at the limiter in a gear that is too low.</summary>
public sealed class GearWatch
{
    public readonly record struct Change(float Time, float At, int From, int To, float Kmh, float Rpm, float Gas, float Brake, float Slide, bool Away);
    public readonly List<Change> Changes = [];
    /// <summary>Changes taken back within four seconds although the driver never braked in between and the speed hardly changed.</summary>
    public readonly List<Change> Hunted = [];
    /// <summary>Every time the driver was flat out for more than 0.7 s with less than half the revs, while the next lower gear would have fitted.</summary>
    public readonly List<(float at, int gear, float kmh, float seconds, bool away)> Bogged = [];
    /// <summary>The same with the engine against its limiter while the next gear would have pulled.</summary>
    public readonly List<(float at, int gear, float kmh, float seconds, bool away)> Howled = [];
    public float Time, Flat, Weak, Loud;
    /// <summary>Gears held for less than two and a half seconds before the change was taken back, on the brakes or not.</summary>
    public int Short;
    int _gear = 1; float _braked = -9, _weak, _loud, _atW, _atL, _kmhW, _kmhL; int _gW, _gL;

    public void Placed(Vehicle car) { _gear = car.Gear; _weak = _loud = 0; _braked = Time; }
    public void Step(float dt, Vehicle car, in CarInput input, float speed, float at, bool away)
    {
        Time += dt; if (input.Brake > 0.15f || input.Handbrake > 0.3f) _braked = Time; float kmh = speed * 3.6f;
        if (car.Gear != _gear)
        {
            var c = new Change(Time, at, _gear, car.Gear, kmh, car.Rpm, input.Throttle, input.Brake, car.SlipAngle * 57.3f, away);
            if (_gear > 0 && car.Gear > 0 && Changes.Count > 0 && Changes[^1] is var last && last.From == c.To && last.To == c.From && Time - last.Time < 4 && _braked < last.Time - 0.2f && MathF.Abs(kmh - last.Kmh) < MathF.Max(0.3f * last.Kmh, 6)) Hunted.Add(c);
            if (_gear > 0 && car.Gear > 0 && Changes.Count > 0 && Changes[^1] is var l && l.From == c.To && l.To == c.From && Time - l.Time < 2.5f) Short++;
            Changes.Add(c); _gear = car.Gear;
        }
        float Share(int gear) => MathF.Abs(car.ForwardSpeed) / car.Spec.WheelRadius * 9.549f * car.Spec.Ratio(gear) / car.Spec.ShiftUpRpm;
        bool flat = input.Throttle > 0.7f && input.Brake < 0.1f && input.Handbrake < 0.3f && car.Gear > 0; if (flat) Flat += dt;
        bool weak = flat && car.Gear > 1 && Share(car.Gear) < 0.5f && car.Rpm < car.Spec.ShiftUpRpm * 0.62f && Share(car.Gear - 1) < 0.76f, loud = flat && !car.Shifting && car.Gear < car.Spec.Gears.Length && car.Rpm > car.Spec.LimiterRpm * 0.95f && Share(car.Gear + 1) > 0.46f;
        if (weak) { if (_weak == 0) (_atW, _gW, _kmhW) = (at, car.Gear, kmh); _weak += dt; Weak += dt; } else { if (_weak > 0.7f) Bogged.Add((_atW, _gW, _kmhW, _weak, away)); _weak = 0; }
        if (loud) { if (_loud == 0) (_atL, _gL, _kmhL) = (at, car.Gear, kmh); _loud += dt; Loud += dt; } else { if (_loud > 0.7f) Howled.Add((_atL, _gL, _kmhL, _loud, away)); _loud = 0; }
    }
}
