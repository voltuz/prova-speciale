using Godot;
using RallySim;

namespace RallyGame;

public partial class CarCamera : Camera3D
{
    public PlayerCar Car = null!;
    public Controls Controls = null!;
    public int View; // 0 near chase, 1 far chase, 2 driver's eye, 3 television, only in a replay, 4 close to the instruments
    public const int Driver = 2, Tv0 = 3, Close = 4;
    /// <summary>The order in which the camera button goes through them. Numbers are saved, so a new view gets a new one.</summary>
    static readonly int[] Order = [0, 1, Driver, Close, Tv0];
    /// <summary>Whether a saved view can be used while driving.</summary>
    public static int Usable(int view) => view != Tv0 && Order.Contains(view) ? view : 0;
    /// <summary>Seen from a seat in the cabin.</summary>
    public bool Inside => View is Driver or Close;
    /// <summary>In a replay: the picture of the TV camera that is on air. Adds one more view.</summary>
    public Func<CameraPose>? Tv;
    public Action<int> ViewChanged = _ => { };
    Vector3 _dir = Vector3.Forward;
    float _height;
    Vector2 _push, _look, _mouse;
    /// <summary>How much of the sense of speed the player wants, 0 to 1.</summary>
    public float Rush = 1;
    /// <summary>Degrees up and down: from the seats, and from outside at full speed. On very wide monitors less, or the edges are drawn out.</summary>
    const float Seat = 61, Widest = 82;
    static float WideOn(float aspect) => Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(63)) / aspect));
    float _fast; bool _seated;
    bool _onAir; PhysicsRayQueryParameters3D? _ray;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Near = 0.08f;
        Far = 5000;
        Snap();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (View != Tv0 && e is InputEventMouseMotion m && m.ButtonMask.HasFlag(MouseButtonMask.Right))
            _mouse = new(Mathf.Clamp(_mouse.X + m.Relative.X * 0.006f, -3.1f, 3.1f), Mathf.Clamp(_mouse.Y + m.Relative.Y * 0.006f, -0.7f, 0.9f));
    }

    public void Snap()
    {
        _dir = -Car.GlobalBasis.Z;
        _height = Car.GlobalPosition.Y;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Controls.Pressed("Camera"))
        {
            bool was = Inside; int n = Tv != null ? Order.Length : Order.Length - 1; ViewChanged(View = Order[(Array.IndexOf(Order, View) + 1) % n]);
            if (was != Inside) _look = Vector2.Zero;
        }
        bool back = Controls.Value("Look back") > 0.5f;
        var t = Car.GetGlobalTransformInterpolated();
        float speed = Car.Motion.Length();
        if (_onAir && View != 3) { _onAir = false; Fov = 62; }
        if (_seated != Inside) { _seated = Inside; Fov = Inside ? Seat : 62 + 12 * _fast; } // no zoom while changing seats
        // From the driver's seat the picture never zooms: under braking that felt like being pushed into the dashboard.
        // Outside the view opens with speed, the strongest sign of speed there is, and slowly, so that it never pumps. The camera moves up as it
        // does: the car hardly gets smaller, but the edges of the road rush by.
        float fast = Mathf.SmoothStep(5, 38, speed) * Rush, wide = Inside ? Seat : 62 + (Mathf.Min(Widest, WideOn(GetViewport().GetVisibleRect().Size.Aspect())) - 62) * fast;
        Fov = _onAir ? wide : Mathf.Lerp(Fov, wide, 1 - Mathf.Exp((Mathf.Abs(Fov - wide) > 25 ? -9 : -1.8f) * dt)); _fast = Mathf.Lerp(_fast, fast, 1 - Mathf.Exp(-1.8f * dt));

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
        Car.Cockpit.Visible = Inside; Car.Cockpit.WheelOff = View == Close;
        if (!Inside) Car.Mirrors.Update(this, t, null);
        if (View == 3 && Tv != null)
        {
            var p = Tv(); _onAir = true; Fov = p.Fov;
            GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(p.Pitch, p.Yaw, p.Roll)), new(p.Eye.X, p.Eye.Y, p.Eye.Z));
            return;
        }
        if (!Input.IsMouseButtonPressed(MouseButton.Right)) _mouse = Vector2.Zero;
        // Look around with the right stick, or the mouse while its right button is held. The view swings back by itself.
        var stick = new Vector2(Controls.Value("Look right") - Controls.Value("Look left"), Controls.Value("Look down") - Controls.Value("Look up"));
        if (Inside)
        {
            // The driver's head leans outward in bends and gives just a touch when the car accelerates or brakes: the player
            // found 7 cm and 3 degrees far too much, and none at all too stiff.
            var seat = View == Close ? Car.Cockpit.Close : Car.Cockpit.Eye; float give = View == Close ? 0.4f : 1;
            var eye = t * (seat + new Vector3(-_push.X * 0.045f, 0, _push.Y * 0.007f) * give);
            Vector2 wantLook = back ? new(Mathf.Pi, 0) : _mouse != Vector2.Zero ? _mouse : new(stick.X * 1.9f, stick.Y * 0.6f);
            _look = _look.Lerp(wantLook, 1 - Mathf.Exp(-14 * dt));
            var b = t.Basis * Basis.FromEuler(new Vector3((View == Close ? -0.10f : -0.115f) + _push.Y * 0.012f * give - _look.Y, -_look.X, 0));
            GlobalTransform = new Transform3D(b.Orthonormalized(), eye);
            Car.Mirrors.Update(this, t, seat);
            return;
        }

        float dist = (View == 0 ? 4.6f : 7.2f) * (1 - 0.17f * _fast) + Mathf.Clamp(_push.Y, -1.2f, 0.8f) * 0.15f, up = View == 0 ? 1.35f : 2.3f;
        Vector3 d = back ? -_dir : _dir;
        var target = new Vector3(t.Origin.X, _height + 0.45f, t.Origin.Z);
        // Looking around from outside, the camera goes round the car: right shows what is to the right, up goes down to the road.
        _look = _look.Lerp(back ? Vector2.Zero : _mouse != Vector2.Zero ? _mouse : new(stick.X * 2.6f, stick.Y * 0.75f), 1 - Mathf.Exp(-9 * dt));
        if (_look.Length() < 0.004f) { LookAtFromPosition(target - d * dist + Vector3.Up * up, target + d * 2, Vector3.Up); return; }
        d = d.Rotated(Vector3.Up, -_look.X); float far = new Vector2(dist, up).Length(), high = Mathf.Clamp(Mathf.Atan2(up, dist) + _look.Y, -0.03f, 1.2f);
        var from = target - d * (far * Mathf.Cos(high)) + Vector3.Up * (far * Mathf.Sin(high));
        // Never inside a wall, a house or the hillside.
        _ray ??= new PhysicsRayQueryParameters3D { Exclude = [Car.GetRid()] }; _ray.From = target; _ray.To = from + (from - target).Normalized() * 0.35f;
        using (var hit = GetWorld3D().DirectSpaceState.IntersectRay(_ray)) if (hit.Count > 0) { var at = (Vector3)hit["position"]; from = at - (from - target).Normalized() * Mathf.Min(0.35f, at.DistanceTo(target) * 0.5f); }
        LookAtFromPosition(from, target + d * 2 * Mathf.Cos(high), Vector3.Up);
    }
}
