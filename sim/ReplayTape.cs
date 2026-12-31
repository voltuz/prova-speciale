using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RallySim;

public struct WheelMoment
{
    public float Compression, Angle, Omega, Steer, SlipX, SlipY, SlideSpeed, Load;
    public bool Grounded;
    public Surface Surface;
}

[InlineArray(4)]
public struct WheelMoments { WheelMoment _first; }

/// <summary>Everything about the car at one moment that can be seen, heard or read from a gauge.</summary>
public struct CarMoment
{
    public Vector3 Position, Velocity;
    public Quaternion Rotation;
    /// <summary>Smoothed acceleration in g, as the cameras use it.</summary>
    public Vector2 Push;
    /// <summary>Stage time, 0 before the start.</summary>
    public float Clock;
    public float Rpm, Throttle, Boost, Brake, Handbrake, Steer;
    /// <summary>Steering wheel angle in the cabin, radians.</summary>
    public float Hands;
    /// <summary>How far throttle, brake and clutch pedal are pressed. Throttle and Brake above are what the car makes of them.</summary>
    public Vector3 Pedals;
    public float ForwardSpeed, SlipAngle, YawRate;
    /// <summary>How hard a wall was hit just now, m/s.</summary>
    public float Knock;
    public int Gear;
    public bool Shifting, IgnitionCut, Abs, Traction, Stability;
    /// <summary>Headlights: 0 off, 1 dipped, 2 full beam.</summary>
    public int Lamps;
    public WheelMoments Wheels;
}

/// <summary>A recorded drive: moments at an even rate, played back smoothly at any time in between.</summary>
public sealed class ReplayTape
{
    public const int Rate = 60;
    readonly List<CarMoment> _all = [];
    readonly SortedSet<int> _breaks = [];

    public int Count => _all.Count;
    public float Length => Math.Max(0, Count - 1) / (float)Rate;
    /// <summary>Tape time at which the stage clock started.</summary>
    public float StartsAt { get; private set; }
    public CarMoment this[int i] => _all[i];
    /// <summary>Moments at which the car stands somewhere else than it was heading: it was put back on the road.</summary>
    public IReadOnlySet<int> Breaks => _breaks;

    public void Clear() { _all.Clear(); _breaks.Clear(); StartsAt = 0; }

    public void Add(in CarMoment m)
    {
        if (Count > 0)
        {
            var last = _all[^1]; float fastest = MathF.Max(last.Velocity.Length(), m.Velocity.Length());
            if (Vector3.Distance(last.Position, m.Position) > fastest * 1.5f / Rate + 0.4f) _breaks.Add(Count);
        }
        _all.Add(m);
    }

    /// <summary>The clock starts now. Of the wait before it, only the last seconds are kept.</summary>
    public void Start(float keep)
    {
        int drop = Math.Max(0, Count - (int)(keep * Rate));
        _all.RemoveRange(0, drop); StartsAt = Count / (float)Rate;
        var left = _breaks.Where(b => b > drop).Select(b => b - drop).ToArray(); _breaks.Clear(); _breaks.UnionWith(left);
    }

    /// <summary>Keeps a drive in a file, for the automatic check. The format is the memory itself: it only fits the version that wrote it.</summary>
    public void Save(string file)
    {
        using var w = new BinaryWriter(File.Create(file)); w.Write(Count); w.Write(StartsAt);
        w.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_all)));
    }

    public static ReplayTape Load(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file)); var all = new CarMoment[r.ReadInt32()]; float start = r.ReadSingle();
        r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(all.AsSpan()));
        var t = new ReplayTape(); foreach (var m in all) t.Add(m); t.StartsAt = start; return t;
    }

    public CarMoment At(float time)
    {
        float at = Math.Clamp(time * Rate, 0, Count - 1); int i = Math.Min((int)at, Count - 1); float t = at - i;
        var a = _all[i];
        if (i + 1 >= Count || t < 1e-4f || _breaks.Contains(i + 1)) return a;
        var b = _all[i + 1]; var m = t < 0.5f ? a : b; // gears, surfaces and lamps switch halfway
        float L(float x, float y) => x + (y - x) * t;

        // A curve through both places that also has the right speed at each, so nothing jerks sixty times a second.
        const float h = 1f / Rate; float t2 = t * t, t3 = t2 * t;
        m.Position = a.Position * (2 * t3 - 3 * t2 + 1) + a.Velocity * (h * (t3 - 2 * t2 + t)) + b.Position * (3 * t2 - 2 * t3) + b.Velocity * (h * (t3 - t2));
        m.Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, t);
        m.Velocity = Vector3.Lerp(a.Velocity, b.Velocity, t); m.Push = Vector2.Lerp(a.Push, b.Push, t);
        m.Clock = L(a.Clock, b.Clock); m.Rpm = L(a.Rpm, b.Rpm); m.Throttle = L(a.Throttle, b.Throttle); m.Boost = L(a.Boost, b.Boost);
        m.Brake = L(a.Brake, b.Brake); m.Handbrake = L(a.Handbrake, b.Handbrake); m.Steer = L(a.Steer, b.Steer); m.Hands = L(a.Hands, b.Hands); m.Pedals = Vector3.Lerp(a.Pedals, b.Pedals, t);
        m.ForwardSpeed = L(a.ForwardSpeed, b.ForwardSpeed); m.SlipAngle = L(a.SlipAngle, b.SlipAngle); m.YawRate = L(a.YawRate, b.YawRate);
        for (int k = 0; k < 4; k++)
        {
            WheelMoment p = a.Wheels[k], q = b.Wheels[k], w = m.Wheels[k];
            w.Compression = L(p.Compression, q.Compression); w.Steer = L(p.Steer, q.Steer); w.Omega = L(p.Omega, q.Omega); w.Load = L(p.Load, q.Load);
            w.SlipX = L(p.SlipX, q.SlipX); w.SlipY = L(p.SlipY, q.SlipY); w.SlideSpeed = L(p.SlideSpeed, q.SlideSpeed);
            // At speed a wheel turns further than half a turn between two moments, so its spin says which way round it went.
            float turned = (p.Omega + q.Omega) / 2 * h, to = q.Angle + MathF.Tau * MathF.Round((p.Angle + turned - q.Angle) / MathF.Tau);
            w.Angle = L(p.Angle, to) % MathF.Tau;
            m.Wheels[k] = w;
        }
        return m;
    }
}
