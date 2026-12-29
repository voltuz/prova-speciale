using Godot;
using RallySim;

namespace RallyGame;

public partial class CarCamera : Camera3D
{
    public PlayerCar Car = null!;
    public Controls Controls = null!;
    public int View; // 0 near chase, 1 far chase, 2 driver's eye, 3 television, only in a replay
    /// <summary>In a replay: the picture of the TV camera that is on air. Adds the fourth view.</summary>
    public Func<CameraPose>? Tv;
    public Action<int> ViewChanged = _ => { };
    Vector3 _dir = Vector3.Forward;
    float _height;
    Vector2 _push, _look, _mouse;
    bool _onAir;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Near = 0.08f;
        Far = 5000;
        Snap();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (View == 2 && e is InputEventMouseMotion m && m.ButtonMask.HasFlag(MouseButtonMask.Right))
            _mouse = new(Mathf.Clamp(_mouse.X + m.Relative.X * 0.006f, -2.6f, 2.6f), Mathf.Clamp(_mouse.Y + m.Relative.Y * 0.006f, -0.7f, 0.9f));
    }

    public void Snap()
    {
        _dir = -Car.GlobalBasis.Z;
        _height = Car.GlobalPosition.Y;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Controls.Pressed("Camera")) ViewChanged(View = (View + 1) % (Tv != null ? 4 : 3));
        bool back = Controls.Value("Look back") > 0.5f;
        var t = Car.GetGlobalTransformInterpolated();
        float speed = Car.Motion.Length();
        if (_onAir && View != 3) { _onAir = false; Fov = 60; }
        // From the driver's seat the picture never zooms: under braking that felt like being pushed into the dashboard.
        Fov = Mathf.Lerp(Fov, View == 2 ? 61 : 64 + Mathf.Min(speed * 0.11f, 6), 1 - Mathf.Exp(-4 * dt));

        // Follow a mix of where the car points and where it is going, so slides stay in view.
        // Keep following in every view, so switching back never starts from an old position.
        Vector3 fwd = -t.Basis.Z, vel = Car.Motion;
        fwd.Y = vel.Y = 0;
        Vector3 want = fwd.Normalized();
        if (vel.Length() > 4 && Car.Sim.ForwardSpeed > 0) want = (want * 0.45f + vel.Normalized() * 0.55f).Normalized();
        _dir = _dir.Lerp(want, 1 - Mathf.Exp(-6 * dt));
        _dir = _dir.LengthSquared() > 0.01f ? _dir.Normalized() : want;
        _height = Mathf.Lerp(_height, t.Origin.Y, 1 - Mathf.Exp(-12 * dt));

        _push = _push.Lerp(Car.Push, 1 - Mathf.Exp(-10 * dt));
        Car.Cockpit.Visible = View == 2;
        if (View == 3 && Tv != null)
        {
            var p = Tv(); _onAir = true; Fov = p.Fov;
            GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(p.Pitch, p.Yaw, p.Roll)), new(p.Eye.X, p.Eye.Y, p.Eye.Z));
            return;
        }
        if (!Input.IsMouseButtonPressed(MouseButton.Right)) _mouse = Vector2.Zero;
        if (View == 2)
        {
            // The driver's head leans outward in bends and gives just a touch when the car accelerates or brakes: the player
            // found 7 cm and 3 degrees far too much, and none at all too stiff.
            var eye = t * (Car.Cockpit.Eye + new Vector3(-_push.X * 0.045f, 0, _push.Y * 0.007f));
            // Look around with the right stick, or the mouse while its right button is held. The view swings back by itself.
            var stick = new Vector2(Controls.Value("Look right") - Controls.Value("Look left"), Controls.Value("Look down") - Controls.Value("Look up"));
            Vector2 wantLook = back ? new(Mathf.Pi, 0) : _mouse != Vector2.Zero ? _mouse : new(stick.X * 1.9f, stick.Y * 0.6f);
            _look = _look.Lerp(wantLook, 1 - Mathf.Exp(-14 * dt));
            var b = t.Basis * Basis.FromEuler(new Vector3(-0.115f + _push.Y * 0.012f - _look.Y, -_look.X, 0));
            GlobalTransform = new Transform3D(b.Orthonormalized(), eye);
            return;
        }

        float dist = (View == 0 ? 4.6f : 7.2f) + Mathf.Clamp(_push.Y, -1.2f, 0.8f) * 0.15f, up = View == 0 ? 1.35f : 2.3f;
        Vector3 d = back ? -_dir : _dir;
        var target = new Vector3(t.Origin.X, _height + 0.45f, t.Origin.Z);
        LookAtFromPosition(target - d * dist + Vector3.Up * up, target + d * 2, Vector3.Up);
    }
}
