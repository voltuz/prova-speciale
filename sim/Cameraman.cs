using System.Numerics;

namespace RallySim;

/// <summary>Shoulder: a person holding the camera. Tripod: a long lens on a fluid head. Ground: left beside the road, nobody turns it.</summary>
public enum Mount { Shoulder, Tripod, Ground }

/// <summary>Where a cameraman stands and how they like to film.</summary>
/// <param name="Index">Nearest sample of the route. Side: -1 left of the road, 1 right.</param>
/// <param name="Fill">Share of the picture's width they want the car to take up.</param>
/// <param name="Widest">Ends of the zoom as vertical field of view in degrees.</param>
public sealed record CameraSpot(Vector3 Eye, Mount Mount, int Index, int Side, float Fill, float Widest, float Longest, int Seed)
{
    /// <summary>What a camera on the ground points at.</summary>
    public Vector3 Rest { get; init; }
}

/// <summary>One picture: angles in radians as Godot counts them (yaw to the left, pitch up), vertical field of view in degrees.</summary>
public readonly record struct CameraPose(Vector3 Eye, float Yaw, float Pitch, float Roll, float Fov)
{
    public static CameraPose Blend(CameraPose a, CameraPose b, float t) => new(Vector3.Lerp(a.Eye, b.Eye, t), a.Yaw + (b.Yaw - a.Yaw) * t, a.Pitch + (b.Pitch - a.Pitch) * t, a.Roll + (b.Roll - a.Roll) * t, a.Fov + (b.Fov - a.Fov) * t);

    /// <summary>How far from the middle of the picture something is: 1 is the edge. Behind the camera it is 9.</summary>
    public float OffCentre(Vector3 p)
    {
        var d = p - Eye; float s = MathF.Sin(Yaw), c = MathF.Cos(Yaw), sp = MathF.Sin(Pitch), cp = MathF.Cos(Pitch);
        float x = d.X * c - d.Z * s, flat = -d.X * s - d.Z * c, z = flat * cp + d.Y * sp, y = d.Y * cp - flat * sp;
        if (z < 0.1f) return 9;
        float half = MathF.Tan(Fov * MathF.PI / 360);
        return MathF.Max(MathF.Abs(x / z) / (half * Cameraman.Aspect), MathF.Abs(y / z) / half);
    }
}

/// <summary>
/// A person working a camera. They see the car a moment late, guess where it goes, turn the camera with the weight it has,
/// leave room in front of the car, and work the zoom in separate moves instead of all the time. When the car shoots past
/// they fall behind and catch up. Hands shake, tripods don't, and a car close by shakes everything.
/// </summary>
public sealed class Cameraman
{
    public const float Aspect = 16f / 9, Dt = 1f / 60, CarLength = 4.2f;
    readonly record struct Look(float Yaw, float Pitch, float YawRate, float PitchRate, float Distance, float Closing);

    readonly CameraSpot _spot;
    readonly (Vector3 Car, Vector3 Velocity)[] _seen;          // what reaches the cameraman's hands is a few frames old
    readonly float _reaction, _guess, _strength, _tilt;
    int _at; bool _met;
    float _time, _yaw, _pitch, _vy, _vp, _zoom, _vz, _lead, _blast, _goneFor; bool _zooming;

    public CameraPose Pose { get; private set; }

    public Cameraman(CameraSpot spot)
    {
        _spot = spot; var rng = new Random(spot.Seed); float R() => (float)rng.NextDouble();
        bool hand = spot.Mount == Mount.Shoulder;
        _seen = new (Vector3, Vector3)[6 + rng.Next(4)]; _reaction = _seen.Length * Dt; _guess = 0.92f + 0.10f * R();
        _strength = hand ? 9 + 1.5f * R() : 8 + 1.5f * R(); _tilt = (R() - 0.5f) * (hand ? 0.018f : 0.010f); _time = R() * 500;
    }

    static float Turn(float a) => a - MathF.Tau * MathF.Round(a / MathF.Tau);
    static float Rad(float deg) => deg * MathF.PI / 180;
    /// <summary>Smooth wandering between -1 and 1.</summary>
    float Drift(float hertz, int kind) => (StageLand.Noise(_time * hertz, _spot.Seed % 997 + kind * 13.7f) - 0.5f) * 2;

    Look See(Vector3 car, Vector3 v)
    {
        var d = car + new Vector3(0, 0.15f, 0) - _spot.Eye; float flat2 = MathF.Max(d.X * d.X + d.Z * d.Z, 0.04f), flat = MathF.Sqrt(flat2), dist = d.Length();
        float along = (d.X * v.X + d.Z * v.Z) / flat;
        return new(MathF.Atan2(-d.X, -d.Z), MathF.Atan2(d.Y, flat), (d.Z * v.X - d.X * v.Z) / flat2, (v.Y * flat - d.Y * along) / MathF.Max(dist * dist, 0.04f), dist, Vector3.Dot(d, v) / dist);
    }

    float WantedZoom(float distance)
    {
        float width = 2 * MathF.Atan(CarLength / _spot.Fill / 2 / MathF.Max(distance, 1));
        float high = 2 * MathF.Atan(MathF.Tan(MathF.Min(width, 2.6f) / 2) / Aspect) * 180 / MathF.PI;
        return MathF.Log(Math.Clamp(high, _spot.Longest, _spot.Widest));
    }

    /// <summary>Gets ready: the camera already points at the place where the car will come into view.</summary>
    public void Begin(Vector3 there)
    {
        if (_spot.Mount == Mount.Ground) there = _spot.Rest; var look = See(there, Vector3.Zero); Array.Fill(_seen, (there, Vector3.Zero));
        _yaw = look.Yaw; _pitch = look.Pitch; _vy = _vp = _vz = _lead = _blast = _goneFor = 0; _met = _zooming = false; _at = 0;
        _zoom = _spot.Mount == Mount.Ground ? MathF.Log(_spot.Widest) : WantedZoom(look.Distance) + 0.12f;
        Pose = Picture();
    }

    /// <summary>One sixtieth of a second.</summary>
    /// <param name="seen">Nothing stands between camera and car.</param>
    /// <param name="gone">It won't come back into view: the cameraman lets it go.</param>
    public void Step(Vector3 car, Vector3 velocity, bool seen, bool gone)
    {
        _time += Dt;
        var now = See(car, velocity);
        // Wind and thunder of a car going past close by.
        float hit = MathF.Max(0, 1 - now.Distance / 10) * MathF.Min(velocity.Length() / 35, 1.2f);
        _blast = MathF.Max(_blast * MathF.Exp(-4.5f * Dt), hit * hit * 1.4f);
        if (_spot.Mount == Mount.Ground) { Pose = Picture(); return; }

        _met |= seen;
        // What they saw a moment ago, carried on along the line and at the speed the car had: they know what a rally car does next.
        var old = _seen[_at]; if (_met) _seen[_at] = (car, velocity); var late = See(old.Car + old.Velocity * (_reaction * _guess), old.Velocity); _at = (_at + 1) % _seen.Length;

        float high = MathF.Exp(_zoom), half = Rad(high) * Aspect / 2;
        float strength = _strength * (_met ? seen ? 1 : 0.6f : 0.5f);
        _goneFor = gone && _met ? _goneFor + Dt : 0;
        if (_goneFor > 0.25f)
        {
            // Nothing left to follow: the camera comes to rest on the empty road.
            _vy *= MathF.Exp(-3.2f * Dt); _vp *= MathF.Exp(-3.2f * Dt);
        }
        else
        {
            float room = Math.Clamp(late.YawRate / 0.25f, -1, 1) * 0.07f * half; _lead += (room - _lead) * (1 - MathF.Exp(-Dt / 0.45f));
            float loose = _spot.Mount == Mount.Shoulder ? 0.05f : 0.03f;
            float ey = Turn(late.Yaw + _lead + Drift(0.45f, 1) * loose * half - _yaw);
            float ep = late.Pitch + Drift(0.4f, 2) * loose * half * 0.6f - _pitch;
            // Close to losing it, they pull harder.
            float urge = strength * (1 + 1.3f * StageLand.Ease(0.40f, 0.95f, MathF.Abs(ey) / half)), most = _spot.Mount == Mount.Shoulder ? 46 : 34;
            _vy += Math.Clamp(urge * urge * ey + 1.75f * urge * (late.YawRate * 0.98f - _vy), -most, most) * Dt;
            _vp += Math.Clamp(strength * strength * ep + 1.75f * strength * (late.PitchRate * 0.98f - _vp), -most, most) * Dt;
        }
        _vy = Math.Clamp(_vy, -5.6f, 5.6f); // nobody turns faster than that
        _yaw += _vy * Dt; _pitch = Math.Clamp(_pitch + _vp * Dt, -1.3f, 1.3f);

        // The zoom: a thumb on a rocker switch. It stays put until the car is clearly too big or too small, then one smooth move.
        float off = WantedZoom(late.Distance + late.Closing * 0.25f) - _zoom;
        if (_goneFor > 0) _zooming = false; else if (MathF.Abs(off) > 0.24f) _zooming = true; else if (MathF.Abs(off) < 0.04f) _zooming = false;
        float speed = _zooming ? Math.Clamp(off * 2.6f, -1.1f, 1.9f) : 0;
        _vz += (speed - _vz) * (1 - MathF.Exp(-Dt / 0.13f)); _zoom = Math.Clamp(_zoom + _vz * Dt, MathF.Log(_spot.Longest), MathF.Log(_spot.Widest));
        Pose = Picture();
    }

    CameraPose Picture()
    {
        float high = MathF.Exp(_zoom), yaw = _yaw, pitch = _pitch, roll = _tilt; var eye = _spot.Eye;
        // Breathing and swaying, the tremor of tired arms, and the blast of the car. Long lenses show all of it more.
        var (sway, tremor, knock) = _spot.Mount switch { Mount.Shoulder => (0.0045f, 0.0006f, 0.009f), Mount.Tripod => (0.0002f, 0.00006f, 0.0025f), _ => (0, 0, 0.016f) };
        float calm = MathF.Min(1, high / 26); // they hold their breath on a long lens
        yaw += Drift(0.7f, 3) * sway * calm + Drift(7.5f, 4) * tremor * calm + Drift(13, 5) * knock * _blast;
        pitch += Drift(0.9f, 6) * sway * 0.8f * calm + Drift(8.3f, 7) * tremor * calm + Drift(15, 8) * knock * _blast;
        roll += Drift(11, 9) * knock * 0.7f * _blast;
        if (_spot.Mount == Mount.Shoulder)
        {
            roll += Drift(0.35f, 10) * 0.013f + Math.Clamp(_vy * 0.012f, -0.03f, 0.03f);
            eye += new Vector3(Drift(0.4f, 11) * 0.035f, Drift(0.6f, 12) * 0.02f, Drift(0.37f, 13) * 0.035f);
        }
        return new(eye, yaw, pitch, roll, high);
    }
}
