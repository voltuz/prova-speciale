using Godot;
using RallySim;
using N = System.Numerics;

namespace RallyGame;

/// <summary>The car in the world: Godot owns the rigid body and collisions, RallySim supplies the forces.</summary>
public partial class PlayerCar : RigidBody3D, IGround
{
    public Vehicle Sim { get; private set; } = null!;
    /// <summary>Which car this is. Set before it enters the scene.</summary>
    public CarInfo Info = Cars.All[0];
    public CarInput LastInput { get; private set; }
    /// <summary>How far throttle, brake and clutch pedal are down, for the bars on screen. The automatic clutch presses its pedal as a driver would.</summary>
    public N.Vector3 Pedals { get; private set; }
    public Controls Controls = null!;
    public ForceFeedback Ffb = null!;
    public Settings Settings = null!;
    public CarModel Model { get; private set; } = null!;
    public Cockpit Cockpit { get; private set; } = null!;
    public World World = null!;

    readonly Node3D[] _hubs = new Node3D[4], _spin = new Node3D[4];
    PhysicsDirectSpaceState3D _space = null!;
    PhysicsRayQueryParameters3D _ray = null!;
    readonly HandWheel _handWheel = new();
    float _pull, _grip = 1; // force on the real steering wheel, and how much of it is passed on
    Transform3D? _teleport;
    string _json = "";
    public string[] Setups { get; private set; } = [];
    public string Setup { get; private set; } = "gravel";
    /// <summary>Smoothed acceleration in g: X = to the right, Y = forward. Cameras use it to show weight moving.</summary>
    public Vector2 Push { get; private set; }
    float _teleportSpeed;
    public CarLights Lights { get; private set; } = null!;
    public ExhaustFire Fire { get; private set; } = null!;
    public SideMirrors Mirrors { get; private set; } = null!;
    public Dust Dust { get; private set; } = null!;
    N.Vector3[] _outline = [];
    /// <summary>Speed that a wall has just taken from the car, m/s.</summary>
    public float Struck => World.Walls?.Struck ?? 0;
    /// <summary>The hardest knock of the last tenths of a second, in m/s, for the sound. Recorded for replays.</summary>
    public float Knocked { get; private set; }
    readonly Vector3[] _feet = new Vector3[4]; // where the wheels touch the ground
    int _lampsThen;
    /// <summary>A recorded moment is shown instead of driving.</summary>
    public bool Replaying { get; private set; }
    Vector3 _motion;
    /// <summary>Velocity of the car as it is seen, in a drive and in a replay.</summary>
    public Vector3 Motion => Replaying ? _motion : LinearVelocity;
    /// <summary>Angle of the steering wheel in the cabin, radians.</summary>
    float _hands;

    static N.Vector3 V(Vector3 v) => new(v.X, v.Y, v.Z);
    static Vector3 V(N.Vector3 v) => new(v.X, v.Y, v.Z);

    public override void _Ready()
    {
        _json = Info.Data;
        Setups = CarSpec.SetupNames(_json);
        var spec = CarSpec.Parse(_json, Setup);
        Sim = new Vehicle(spec);
        Mass = spec.Mass;
        Inertia = new Vector3(spec.InertiaPitch, spec.InertiaYaw, spec.InertiaRoll);
        CenterOfMassMode = CenterOfMassModeEnum.Custom;
        CustomIntegrator = true;
        CanSleep = false;
        PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.20f, Bounce = 0 }; // houses, trees and rocks: nothing springs back

        // Boxes for body and cabin. The body's origin is the centre of gravity.
        float ground = -(spec.CgHeight - spec.RideHeight);
        foreach (var (size, up, back) in Info.Boxes) AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = new(0, ground + up, back) });

        _ray = new PhysicsRayQueryParameters3D { Exclude = [GetRid()], CollisionMask = uint.MaxValue & ~World.WallLayer }; // wheels never climb a wall
        var low = Info.Boxes[0]; _outline = Barriers.Outline(low.size.X, low.size.Z, low.back, ground + low.up - low.size.Y / 2);
        Model = new CarModel(Info, spec);
        AddChild(Model);
        Cockpit = new Cockpit(Info, spec) { Visible = false };
        AddChild(Cockpit);
        AddChild(Lights = new CarLights(Info, spec, Model)); AddChild(Fire = new ExhaustFire(Info, spec)); AddChild(Mirrors = new SideMirrors(Info, spec, Model)); AddChild(Dust = new Dust());
        CarLights.Claim(Model); CarLights.Claim(Cockpit);
        for (int i = 0; i < 4; i++)
        {
            _hubs[i] = new Node3D { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
            AddChild(_hubs[i]);
        }
        FitWheels();
    }

    void FitWheels()
    {
        for (int i = 0; i < 4; i++)
        {
            _spin[i]?.QueueFree();
            _spin[i] = CarModel.Wheel(Info, Sim.Spec, i < 2, i % 2 == 0);
            _hubs[i].AddChild(_spin[i]); CarLights.Claim(_spin[i]);
        }
    }

    /// <summary>Fits another setup: tyres, springs, ride height and brakes. Follow with Teleport to set the car down again.</summary>
    public void Fit(string setup)
    {
        Setup = setup;
        Sim = new Vehicle(CarSpec.Parse(_json, setup));
        FitWheels();
    }

    public void Teleport(Transform3D to, float speed = 0) { _teleport = to; _teleportSpeed = speed; }

    // Made once: a new text for every reading would have to be converted and cleaned up again, thousands of times a second.
    static readonly Variant HitPosition = "position", HitNormal = "normal", HitBody = "rid";

    public bool Raycast(N.Vector3 from, N.Vector3 dir, float length, out GroundHit hit)
    {
        hit = default;
        _ray.From = V(from);
        _ray.To = V(from + dir * length);
        using var r = _space.IntersectRay(_ray); // four a tick: left to the garbage collector, a whole thread is busy with them
        if (r.Count == 0) return false;
        var point = V((Vector3)r[HitPosition]);
        hit = new GroundHit
        {
            Point = point, Normal = V((Vector3)r[HitNormal]), Distance = N.Vector3.Distance(from, point),
            Surface = World.Surfaces.GetValueOrDefault((Rid)r[HitBody], Surface.Grass),
        };
        World.Refine(ref hit);
        return true;
    }

    /// <summary>This moment, for a replay.</summary>
    public CarMoment Moment(float clock)
    {
        var q = GlobalBasis.GetRotationQuaternion(); var i = LastInput;
        var m = new CarMoment { Position = V(GlobalPosition), Rotation = new(q.X, q.Y, q.Z, q.W), Velocity = V(LinearVelocity), Push = new(Push.X, Push.Y), Clock = clock, Brake = i.Brake, Handbrake = i.Handbrake, Steer = i.Steer, Hands = _hands, Pedals = Pedals, Lamps = Lights.Mode, Knock = Knocked };
        Sim.Write(ref m); return m;
    }

    /// <summary>Puts the car into a recorded moment. It stays there until the next one, or until DriveOn.</summary>
    public void Show(in CarMoment m)
    {
        if (!Replaying) { Replaying = true; Freeze = true; PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; }
        GlobalTransform = new Transform3D(new Basis(new Quaternion(m.Rotation.X, m.Rotation.Y, m.Rotation.Z, m.Rotation.W).Normalized()), V(m.Position));
        _motion = V(m.Velocity); Push = new(m.Push.X, m.Push.Y); _hands = m.Hands; Pedals = m.Pedals; Knocked = m.Knock; LastInput = new CarInput { Brake = m.Brake, Handbrake = m.Handbrake, Steer = m.Steer, Throttle = m.Throttle };
        Sim.Show(m); _lampsThen = m.Lamps;
    }

    /// <summary>Ends a replay: the car stands where the recording ended.</summary>
    public void DriveOn(in CarMoment last)
    {
        Show(last); Replaying = false; PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Inherit; Freeze = false; Push = Vector2.Zero;
        Teleport(GlobalTransform);
    }

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        if (Replaying) return;
        if (_teleport is { } to)
        {
            state.Transform = to;
            state.LinearVelocity = -to.Basis.Z * _teleportSpeed;
            state.AngularVelocity = Vector3.Zero;
            Sim.Reset(); World.Walls?.Forget();
            foreach (var w in Sim.Wheels) w.Omega = _teleportSpeed / Sim.Spec.WheelRadius;
            Controls.ResetSteering();
            _teleport = null;
            CallDeferred(Node.MethodName.ResetPhysicsInterpolation);
            return;
        }

        float dt = state.Step;
        _space = state.GetSpaceState();
        var q = state.Transform.Basis.GetRotationQuaternion();
        var body = new BodyState
        {
            Position = V(state.Transform.Origin), Rotation = new(q.X, q.Y, q.Z, q.W),
            Velocity = V(state.LinearVelocity), AngularVelocity = V(state.AngularVelocity),
        };
        var input = Controls.Read(dt, Sim);
        LastInput = input;
        Sim.Step(dt, body, input, this, out var force, out var torque);
        Pedals = Controls.Pedals; if (Sim.Assists.AutoClutch) Pedals = Pedals with { Z = Mathf.Max(Pedals.Z, 1 - Sim.ClutchGrip) };

        var flat = state.Transform.Basis.Inverse() * V(force) / Mass / 9.81f;
        Push = Push.Lerp(new Vector2(flat.X, -flat.Z), 1 - Mathf.Exp(-dt / 0.09f));

        state.LinearVelocity += (V(force) / Mass + Vector3.Down * 9.81f) * dt;
        Vector3 local = state.Transform.Basis.Inverse() * V(torque) / Inertia;
        state.AngularVelocity += state.Transform.Basis * local * dt;
        if (World.Walls is { } walls)
        {
            body.Velocity = V(state.LinearVelocity); body.AngularVelocity = V(state.AngularVelocity);
            var aside = walls.Resolve(ref body, _outline, Mass, Inertia.Y, dt);
            Knocked = Mathf.Max(Knocked - dt * 60, walls.Struck);
            if (walls.Struck > 0) { state.LinearVelocity = V(body.Velocity); state.AngularVelocity = V(body.AngularVelocity); if (aside != N.Vector3.Zero) state.Transform = state.Transform.Translated(V(aside)); }
        }

        // While the car drives itself after the finish, its tyres answer to a steering that isn't the player's, and would throw the
        // real wheel about. So the last force dies away, and comes back softly once the player steers again.
        bool own = Controls.Takeover == null; _grip = Mathf.MoveToward(_grip, own ? 1 : 0, dt / (own ? 0.6f : 0.25f));
        if (own) _pull = Sim.WheelForce(Settings.WheelQuickness) * Settings.ForceFeedback;
        float pull = _pull * _grip;
        Ffb.Force = GetTree().Paused ? 0 : Settings.InvertForce ? -pull : pull;
    }

    public override void _Process(double delta)
    {
        // Not after the finish: there the same button moves the selection on the results.
        if (Controls.Pressed("Headlights") && !Replaying && Controls.Takeover == null) Lights.Switch();
        Lights.Update(World.Dark, LastInput.Brake > 0.05f, Replaying ? _lampsThen : null); Cockpit.Lamps(Lights.On); Fire.Update((float)delta, Motion.Length(), World.Dark);
        Model.Flaps.Update((float)delta, Sim, GlobalBasis.Inverse() * Motion, Push, CarModel.Origin(Sim.Spec).Y);
        // The wheel in the cabin: exact with a real steering wheel, calm hands with a gamepad or keyboard.
        if (!Replaying)
        {
            _handWheel.Update((float)delta, LastInput.Steer / Sim.Spec.MaxSteer);
            _hands = Controls.RealWheel ? LastInput.Steer * Sim.Spec.SteerTurns * 180 / Sim.Spec.MaxSteerDeg / Settings.WheelQuickness : Mathf.DegToRad(_handWheel.Angle);
        }
        if (Cockpit.Visible) Cockpit.Update((float)delta, Sim, Motion.Length(), _hands);
        for (int i = 0; i < 4; i++)
        {
            var w = Sim.Wheels[i];
            _hubs[i].Transform = CarModel.Stand(Sim, i);
            _spin[i].Rotation = new Vector3(-w.Angle, 0, 0);
        }
        for (int i = 0; i < 4; i++) _feet[i] = _hubs[i].GlobalPosition + Vector3.Down * Sim.Spec.WheelRadius;
        Dust.Update((float)delta, Sim, _feet, Motion, World);
    }
}
