using System.Numerics;
using RallySim;

/// <summary>
/// How easy a slide is with a gamepad: how willingly the tail comes out, how exact the thumb has to be to hold it, and how it ends. The driver is clumsy on
/// purpose: he sees everything a fifth of a second late, knows only a few positions of the stick, and is never exact.
/// </summary>
public static class SlideBench
{
    public enum Way { Power, Lift, Brake, Handbrake, Flick }
    public readonly record struct Held(float Share, float Mean, bool Spun, int Snaps);
    static float Deg(float rad) => rad * 57.3f;
    /// <summary>The stick as Controls shapes it.</summary>
    static float Shaped(float x) => MathF.Sign(x) * MathF.Pow(MathF.Abs(x), 1.5f);
    static Rig Start(CarSpec spec, Surface s, float speed, float help)
    {
        var r = new Rig(spec, FuncGround.Flat(s), speed); r.Car.Assists.Abs = 2 / 3f; r.Car.RequestGear(speed < 16 ? 2 : speed < 27 ? 3 : 4); r.Run(0.5f, _ => new CarInput { Throttle = 0.25f }); return r;
    }
    /// <summary>What the player does to bring the tail out, t seconds after he begins: turn in to the right, then the trick.</summary>
    static (float stick, float gas, float brake, float hand) Trick(Way way, float t) => way switch
    {
        Way.Power => (1, t < 0.4f ? 0.3f : 1, 0, 0),
        Way.Lift => (1, t < 0.5f ? 0.6f : 0, 0, 0),
        Way.Brake => (1, t is > 0.25f and < 0.85f ? 0 : 0.5f, t is > 0.25f and < 0.85f ? 0.45f : 0, 0),
        Way.Handbrake => (1, 0.3f, 0, t is > 0.3f and < 0.7f ? 1 : 0),
        _ => (t < 0.55f ? -1 : 1, t < 0.9f ? 0 : 0.7f, 0, 0),
    };
    const float TrickTime = 1.3f;

    /// <summary>Greatest slide within two seconds of beginning, degrees, tail out on the outside of the bend.</summary>
    public static float Begin(CarSpec spec, Surface s, float speed, Way way, float help = 0.3f)
    {
        var r = Start(spec, s, speed, help); var f = new SteeringFilter { Help = help }; float from = r.Time, most = 0;
        r.Run(2, q => { var (stick, gas, brake, hand) = Trick(way, q.Time - from); if (q.Speed > 4) most = MathF.Max(most, -Deg(q.Car.SlipAngle)); return new CarInput { Throttle = gas, Brake = brake, Handbrake = hand, Steer = f.Update(Rig.Dt, Shaped(stick), false, q.Car) }; });
        return most;
    }

    /// <summary>After the trick stick and throttle just stay where they are. Counts in how many of 9 x 4 positions the car slides on for two seconds, and in how many it spins.</summary>
    public static (float slides, float spins) Window(CarSpec spec, Surface s, float speed, Way way, float help = 0.3f)
    {
        int n = 0, good = 0, spun = 0;
        for (int i = -3; i <= 5; i++) foreach (float gas in new[] { 0.4f, 0.6f, 0.8f, 1 })
        {
            var r = Start(spec, s, speed, help); var f = new SteeringFilter { Help = help }; float from = r.Time, least = 99, most = 0, stick = i * 0.2f;
            r.Run(TrickTime + 2.2f, q =>
            {
                float t = q.Time - from, slide = -Deg(q.Car.SlipAngle); if (t > TrickTime + 0.2f) { least = MathF.Min(least, slide); } if (q.Speed > 3) most = MathF.Max(most, MathF.Abs(slide));
                if (t < TrickTime) { var (a, b, c, d) = Trick(way, t); return new CarInput { Throttle = b, Brake = c, Handbrake = d, Steer = f.Update(Rig.Dt, Shaped(a), false, q.Car) }; }
                return new CarInput { Throttle = gas, Steer = f.Update(Rig.Dt, Shaped(stick), false, q.Car) };
            });
            n++; if (most > 75) spun++; else if (least > 9 && r.Speed > 4) good++;
        }
        return ((float)good / n, (float)spun / n);
    }

    /// <summary>A driver who steers against the slide himself, as people do, wants about 25 degrees for five seconds. He sees and feels everything a sixth of a second late, sets the
    /// stick in coarse steps and is never exact. Share of the time between 12 and 50 degrees, and how often the car gripped again in between although he didn't want it to.</summary>
    public static Held Hold(CarSpec spec, Surface s, float speed, int seed, float help = 0.3f, bool trace = false)
    {
        var r = Start(spec, s, speed, help); var f = new SteeringFilter { Help = help }; var dice = new Random(seed); float from = r.Time, next = 0, stick = 1, gas = 0.6f, sum = 0, before = 0; int n = 0, good = 0, snaps = 0; bool spun = false, out_ = false; var seen = new Queue<(float, float)>(new (float, float)[40]);
        r.Run(TrickTime + 5, q =>
        {
            float t = q.Time - from, slide = -Deg(q.Car.SlipAngle); seen.Enqueue((slide, (slide - before) / Rig.Dt)); before = slide; var (late, rate) = seen.Dequeue(); if (q.Speed > 3) spun |= MathF.Abs(slide) > 75;
            if (t < TrickTime) { var (a, b, c, d) = Trick(Way.Handbrake, t); return new CarInput { Throttle = b, Brake = c, Handbrake = d, Steer = f.Update(Rig.Dt, Shaped(a), false, q.Car) }; }
            n++; if (slide is > 12 and < 50 && !spun) good++; sum += slide; if (slide > 14) out_ = true; else if (slide < 5 && out_) { out_ = false; snaps++; }
            if (t > next) { next = t + 0.14f + 0.1f * dice.NextSingle(); stick = Math.Clamp(MathF.Round(((25 - late - 0.12f * rate) / 25 + 0.1f + (dice.NextSingle() - 0.5f) * 0.5f) * 4) / 4, -1, 1); gas = late > 38 ? 0.3f : q.Speed < speed * 0.9f ? 1 : 0.6f; }
            if (trace && (int)(t * 5) != (int)((t - Rig.Dt) * 5)) Console.WriteLine(FormattableString.Invariant($"{t:F1} v{q.Kmh:F0} slide {slide:F0} yaw {q.YawRate:F2} stick {stick:F2} gas {gas:F1} steer {Deg(q.Car.Wheels[0].Steer):F0} front {q.Car.Wheels[0].SlipY:F1} {q.Car.Wheels[1].SlipY:F1} rear {q.Car.Wheels[2].SlipY:F1} {q.Car.Wheels[3].SlipY:F1} / {q.Car.Wheels[2].SlipX:F1} {q.Car.Wheels[3].SlipX:F1} gear {q.Car.Gear}"));
            return new CarInput { Throttle = gas, Steer = f.Update(Rig.Dt, Shaped(stick), false, q.Car) };
        });
        return new((float)good / n, sum / n, spun, snaps);
    }

    /// <summary>Stick full to one side, then the handbrake for 0.7 s, with the foot brake as far down as given. The greatest slide, degrees, tail out.</summary>
    public static float Hand(CarSpec spec, Surface s, float kmh, float brake, float abs, int side = 1, float help = 0.3f)
    {
        var r = new Rig(spec, FuncGround.Flat(s), kmh / 3.6f); r.Car.Assists.Abs = abs; r.Car.RequestGear(kmh < 60 ? 2 : 3); r.Run(0.4f, _ => new CarInput { Throttle = 0.25f }); var f = new SteeringFilter { Help = help }; float from = r.Time, most = 0;
        r.Run(1.5f, q => { float t = q.Time - from; bool on = t is > 0.25f and < 0.95f; if (q.Speed > 3) most = MathF.Max(most, -Deg(q.Car.SlipAngle) * side); return new CarInput { Throttle = on ? 0 : 0.3f, Brake = on ? brake : 0, Handbrake = on ? 1 : 0, Steer = f.Update(Rig.Dt, side, false, q.Car) }; });
        return most;
    }

    public enum Turn { Steady, Lift, Brake, Power, Flick }
    /// <summary>Turning in at speed: how far the tail comes out with the stick held for 1.2 s, and whether a driver who then steers against it, a sixth of a second late, still catches it.</summary>
    public static (float most, bool lost) Fast(CarSpec spec, Surface s, float speed, float stick, Turn how, float help = 0.3f)
    {
        var r = new Rig(spec, FuncGround.Flat(s), speed); r.Car.Assists.Abs = 2 / 3f; r.Car.RequestGear(Math.Min(speed < 25 ? 3 : speed < 34 ? 4 : 5, spec.Gears.Length)); r.Run(0.6f, _ => new CarInput { Throttle = 0.4f });
        var f = new SteeringFilter { Help = help }; float from = r.Time, most = 0, before = 0; bool lost = false, caught = false; var seen = new Queue<(float, float)>(new (float, float)[40]);
        r.Run(4, q =>
        {
            float t = q.Time - from, slide = -Deg(q.Car.SlipAngle); seen.Enqueue((slide, (slide - before) / Rig.Dt)); before = slide; var (late, rate) = seen.Dequeue(); most = MathF.Max(most, MathF.Abs(slide)); lost |= MathF.Abs(slide) > 60;
            caught |= t > 1.2f || late > 8; // he had wanted to go round the bend, not to slide
            float want = caught ? Math.Clamp(MathF.Round(-(late + 0.12f * rate) / 20 * 4) / 4, -1, 1) : how == Turn.Flick && t < 0.4f ? -stick : stick;
            return new CarInput { Throttle = how switch { Turn.Power => 1, Turn.Steady => 0.4f, _ => 0 }, Brake = how == Turn.Brake && !caught ? 0.4f : 0, Steer = f.Update(Rig.Dt, Shaped(want), false, q.Car) };
        });
        return (most, lost);
    }
    /// <summary>All of that at four speeds: the mean of the greatest slides, and how many of the 20 tries at each speed are lost.</summary>
    public static string Speeds(CarSpec spec, Surface s, float help = 0.3f) => string.Join("  ", new[] { 80, 110, 140, 170 }.Select(k =>
    {
        var all = (from st in new[] { 0.3f, 0.5f, 0.75f, 1 } from how in Enum.GetValues<Turn>() select Fast(spec, s, k / 3.6f, st, how, help)).ToArray();
        return FormattableString.Invariant($"{k}: {all.Average(a => a.most),2:F0}/{all.Max(a => a.most),2:F0} deg {all.Count(a => a.lost),2} lost");
    }));

    /// <summary>From a slide the player lets go of the stick: seconds until it is over, and how far the tail swings to the other side.</summary>
    public static (float from, float time, float over) End(CarSpec spec, Surface s, float speed, float stick = 0, float help = 0.3f)
    {
        var r = Start(spec, s, speed, help); var f = new SteeringFilter { Help = help }; float from = r.Time, over = 0, last = 0, began = 0;
        r.Run(TrickTime + 3, q =>
        {
            float t = q.Time - from, slide = -Deg(q.Car.SlipAngle);
            if (t < TrickTime) { var (a, b, c, d) = Trick(Way.Handbrake, t); began = slide; return new CarInput { Throttle = b, Brake = c, Handbrake = d, Steer = f.Update(Rig.Dt, Shaped(a), false, q.Car) }; }
            if (q.Speed > 3) { over = MathF.Max(over, -slide); if (MathF.Abs(slide) > 6) last = t - TrickTime; }
            return new CarInput { Throttle = 0.4f, Steer = f.Update(Rig.Dt, slide > 8 ? Shaped(stick) : 0, false, q.Car) };
        });
        return (began, last, over);
    }

    /// <summary>The same in three numbers: share of the tricks that bring the tail out by more than 15 degrees, of stick positions that hold, of the time the thumb holds.</summary>
    public static (float begin, float window, float thumb, int spins, float snaps) Sums(string json, float help = 0.3f)
    {
        var jobs = (from s in new[] { Surface.Tarmac, Surface.Gravel } from v in new[] { 13f, 20, 28 } select (s, v)).ToArray(); var ways = Enum.GetValues<Way>();
        var all = jobs.Select(j => { var spec = CarSpec.Parse(json, j.s.ToString().ToLowerInvariant()); var holds = Enumerable.Range(1, 8).Select(k => Hold(spec, j.s, j.v, k, help)).ToArray();
            return (begin: ways.Average(w => Begin(spec, j.s, j.v, w, help) > 15 ? 1f : 0), window: Window(spec, j.s, j.v, Way.Handbrake, help).slides, thumb: holds.Average(h => h.Share), spins: holds.Count(h => h.Spun), snaps: (float)holds.Average(h => h.Snaps)); }).ToArray();
        return (all.Average(a => a.begin), all.Average(a => a.window), all.Average(a => a.thumb), all.Sum(a => a.spins), all.Average(a => a.snaps));
    }

    public static string Sheet(string name, string json, float help)
    {
        var text = new List<string>();
        foreach (var s in new[] { Surface.Tarmac, Surface.Gravel })
        {
            var spec = CarSpec.Parse(json, s.ToString().ToLowerInvariant()); var ways = Enum.GetValues<Way>(); float[] speeds = [13, 20, 28];
            string begin = string.Join("  ", ways.Select(w => $"{w} {string.Join("/", speeds.Select(v => $"{Begin(spec, s, v, w, help):F0}"))}"));
            var windows = (from v in speeds from w in ways select Window(spec, s, v, w, help)).ToArray();
            var holds = (from v in speeds from seed in Enumerable.Range(1, 12) select Hold(spec, s, v, seed, help)).ToArray();
            string end = string.Join(" ", from v in speeds from st in new[] { 0f, -1f } select End(spec, s, v, st, help) is var e ? FormattableString.Invariant($"{e.from:F0}:{e.time:F1}s/{e.over:F0}") : "");
            text.Add(FormattableString.Invariant($"{name,-8}{s,-7}| tail out {begin} | any position holds {100 * windows.Average(w => w.slides):F0}%, spins {100 * windows.Average(w => w.spins):F0}% | thumb holds {100 * holds.Average(h => h.Share):F0}%, mean {holds.Average(h => h.Mean):F0} deg, spins {holds.Count(h => h.Spun)} of {holds.Length}, grips again {holds.Average(h => h.Snaps):F1} times | let go / countersteer {end}"));
        }
        return string.Join("\n", text);
    }
}
