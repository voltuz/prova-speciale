using System.Numerics;
using RallySim;

/// <summary>Ground described by a height function, for tests.</summary>
public sealed class FuncGround(Func<float, float, float> height, Func<float, float, Surface> surface) : IGround
{
    public static FuncGround Flat(Surface s) => new((_, _) => 0, (_, _) => s);

    public bool Raycast(Vector3 from, Vector3 dir, float length, out GroundHit hit)
    {
        hit = default;
        float t = 0;
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = from + dir * t;
            float gap = p.Y - height(p.X, p.Z);
            if (dir.Y > -0.05f) return false;
            t += gap / -dir.Y;
            if (t > length * 2 || t < -2) return false;
        }
        if (t > length || t < 0) return false;
        Vector3 q = from + dir * t;
        const float e = 0.05f;
        var n = new Vector3(height(q.X - e, q.Z) - height(q.X + e, q.Z), 2 * e, height(q.X, q.Z - e) - height(q.X, q.Z + e));
        hit = new GroundHit { Distance = t, Point = q, Normal = Vector3.Normalize(n), Surface = surface(q.X, q.Z) };
        return true;
    }
}

/// <summary>Flat tarmac with the small bumps of an old road.</summary>
public sealed class BumpyGround(float rough, FuncGround? under = null) : IGround
{
    readonly FuncGround _flat = under ?? FuncGround.Flat(Surface.Tarmac);
    public bool Raycast(Vector3 from, Vector3 dir, float length, out GroundHit hit)
    {
        if (!_flat.Raycast(from, dir, length, out hit)) return false;
        hit.Bump = StageRoute.Texture(hit.Point.X, hit.Point.Z, rough);
        return true;
    }
}

/// <summary>The gravel of a stage at one place, as the wheels feel it, on a straight and level road.</summary>
public sealed class LooseGround(StageRoute route, int at) : IGround
{
    readonly FuncGround _flat = FuncGround.Flat(Surface.Gravel);
    public bool Raycast(Vector3 from, Vector3 dir, float length, out GroundHit hit)
    {
        if (!_flat.Raycast(from, dir, length, out hit)) return false;
        float side = hit.Point.X, along = -hit.Point.Z; var p = route.Pos[at]; var d = route.Dir[at];
        hit.Bump = route.LooseTexture(at, p.X - d.Y * side + d.X * along, p.Z + d.X * side + d.Y * along) + route.Worn(at, side); hit.GripLoss = 1 - route.LooseGrip(at, side);
        return true;
    }
}

/// <summary>A car on a simple rigid body, stepped at the same rate as the game.</summary>
public sealed class Rig
{
    public const float Dt = 1f / 240;
    public readonly Vehicle Car;
    public readonly IGround Ground;
    public BodyState S;
    public float Time;
    public Vector3 Accel;

    public Rig(CarSpec spec, IGround ground, float speed = 0, float height = 0)
    {
        Car = new Vehicle(spec);
        Ground = ground;
        S = new BodyState { Position = new(0, spec.CgHeight + height, 0), Rotation = Quaternion.Identity, Velocity = new(0, 0, -speed) };
        foreach (var w in Car.Wheels) w.Omega = speed / spec.WheelRadius;
    }

    public void Step(CarInput input)
    {
        Car.Step(Dt, S, input, Ground, out var f, out var t);
        var spec = Car.Spec;
        Accel = f / spec.Mass;
        S.Velocity += (Accel + new Vector3(0, -9.81f, 0)) * Dt;
        S.Position += S.Velocity * Dt;
        var inv = Quaternion.Conjugate(S.Rotation);
        Vector3 local = Vector3.Transform(t, inv) / new Vector3(spec.InertiaPitch, spec.InertiaYaw, spec.InertiaRoll);
        S.AngularVelocity += Vector3.Transform(local, S.Rotation) * Dt;
        var w = S.AngularVelocity;
        S.Rotation = Quaternion.Normalize(S.Rotation + new Quaternion(w * (Dt / 2), 0) * S.Rotation);
        Time += Dt;
        if (!float.IsFinite(S.Position.LengthSquared() + w.LengthSquared())) throw new Exception($"state blew up at t={Time:F2}");
    }

    public void Run(float seconds, Func<Rig, CarInput> driver)
    {
        for (float end = Time + seconds; Time < end;) Step(driver(this));
    }

    public float Speed => S.Velocity.Length();
    public float Kmh => Speed * 3.6f;
    public Vector3 Up => Vector3.Transform(Vector3.UnitY, S.Rotation);
    public Vector3 Fwd => Vector3.Transform(-Vector3.UnitZ, S.Rotation);
    public float YawRate => -Vector3.Dot(S.AngularVelocity, Up);
}
