using Godot;

namespace RallyGame;

public partial class CarCamera : Camera3D
{
    public PlayerCar Car = null!;
    public Controls Controls = null!;
    public int View; // 0 near chase, 1 far chase, 2 driver's eye
    Vector3 _dir = Vector3.Forward;
    float _height;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Near = 0.08f;
        Far = 700;
        Snap();
    }

    public void Snap()
    {
        _dir = -Car.GlobalBasis.Z;
        _height = Car.GlobalPosition.Y;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Controls.Pressed("Camera")) View = (View + 1) % 3;
        bool back = Controls.Value("Look back") > 0.5f;
        var t = Car.GetGlobalTransformInterpolated();
        float speed = Car.LinearVelocity.Length();
        Fov = Mathf.Lerp(Fov, (View == 2 ? 68 : 62) + Mathf.Min(speed * 0.22f, 12), 1 - Mathf.Exp(-4 * dt));

        // Follow a mix of where the car points and where it is going, so slides stay in view.
        // Keep following in every view, so switching back never starts from an old position.
        Vector3 fwd = -t.Basis.Z, vel = Car.LinearVelocity;
        fwd.Y = vel.Y = 0;
        Vector3 want = fwd.Normalized();
        if (vel.Length() > 4 && Car.Sim.ForwardSpeed > 0) want = (want * 0.45f + vel.Normalized() * 0.55f).Normalized();
        _dir = _dir.Lerp(want, 1 - Mathf.Exp(-6 * dt));
        _dir = _dir.LengthSquared() > 0.01f ? _dir.Normalized() : want;
        _height = Mathf.Lerp(_height, t.Origin.Y, 1 - Mathf.Exp(-12 * dt));

        Car.Cabin.Visible = View != 2;
        if (View == 2)
        {
            // Left-hand drive seat. The real cabin arrives in step 4.
            var eye = t * new Vector3(-0.34f, 0.50f, -0.16f);
            var look = back ? t.Basis.Z : -t.Basis.Z;
            LookAtFromPosition(eye, eye + look + t.Basis.Y * -0.05f, t.Basis.Y);
            return;
        }

        float dist = View == 0 ? 4.6f : 7.2f, up = View == 0 ? 1.35f : 2.3f;
        Vector3 d = back ? -_dir : _dir;
        var target = new Vector3(t.Origin.X, _height + 0.45f, t.Origin.Z);
        LookAtFromPosition(target - d * dist + Vector3.Up * up, target + d * 2, Vector3.Up);
    }
}
