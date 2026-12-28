using Godot;
using RallySim;
using N = System.Numerics;

namespace RallyGame;

/// <summary>The car in the world: Godot owns the rigid body and collisions, RallySim supplies the forces.</summary>
public partial class PlayerCar : RigidBody3D, IGround
{
    public Vehicle Sim { get; private set; } = null!;
    public CarInput LastInput { get; private set; }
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
    Transform3D? _teleport;
    string _json = "";
    /// <summary>The numbers of the car, as text for CarSpec.</summary>
    public static string Data => Godot.FileAccess.GetFileAsString("res://data/stratos_gr4.json");
    public string[] Setups { get; private set; } = [];
    public string Setup { get; private set; } = "gravel";
    /// <summary>Smoothed acceleration in g: X = to the right, Y = forward. Cameras use it to show weight moving.</summary>
    public Vector2 Push { get; private set; }
    float _teleportSpeed;

    static N.Vector3 V(Vector3 v) => new(v.X, v.Y, v.Z);
    static Vector3 V(N.Vector3 v) => new(v.X, v.Y, v.Z);

    public override void _Ready()
    {
        _json = Data;
        Setups = CarSpec.SetupNames(_json);
        var spec = CarSpec.Parse(_json, Setup);
        Sim = new Vehicle(spec);
        Mass = spec.Mass;
        Inertia = new Vector3(spec.InertiaPitch, spec.InertiaYaw, spec.InertiaRoll);
        CenterOfMassMode = CenterOfMassModeEnum.Custom;
        CustomIntegrator = true;
        CanSleep = false;
        PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.35f, Bounce = 0.05f };

        // Two boxes: the low wedge body and the cabin. Body origin is the centre of gravity.
        float ground = -(spec.CgHeight - spec.RideHeight);
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(1.70f, 0.46f, 3.6f) }, Position = new(0, ground + 0.46f, 0.0f) });
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(1.15f, 0.42f, 1.4f) }, Position = new(0, ground + 0.88f, 0.05f) });

        _ray = new PhysicsRayQueryParameters3D { Exclude = [GetRid()] };
        Model = new CarModel(spec);
        AddChild(Model);
        Cockpit = new Cockpit(spec) { Visible = false };
        AddChild(Cockpit);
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
            _spin[i] = CarModel.Wheel(Sim.Spec, i < 2, i % 2 == 0);
            _hubs[i].AddChild(_spin[i]);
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

    public bool Raycast(N.Vector3 from, N.Vector3 dir, float length, out GroundHit hit)
    {
        hit = default;
        _ray.From = V(from);
        _ray.To = V(from + dir * length);
        var r = _space.IntersectRay(_ray);
        if (r.Count == 0) return false;
        var point = V((Vector3)r["position"]);
        hit = new GroundHit
        {
            Point = point, Normal = V((Vector3)r["normal"]), Distance = N.Vector3.Distance(from, point),
            Surface = World.Surfaces.GetValueOrDefault((Rid)r["rid"], Surface.Grass),
        };
        World.Refine(ref hit);
        return true;
    }

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        if (_teleport is { } to)
        {
            state.Transform = to;
            state.LinearVelocity = -to.Basis.Z * _teleportSpeed;
            state.AngularVelocity = Vector3.Zero;
            Sim.Reset();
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

        var flat = state.Transform.Basis.Inverse() * V(force) / Mass / 9.81f;
        Push = Push.Lerp(new Vector2(flat.X, -flat.Z), 1 - Mathf.Exp(-dt / 0.09f));

        state.LinearVelocity += (V(force) / Mass + Vector3.Down * 9.81f) * dt;
        Vector3 local = state.Transform.Basis.Inverse() * V(torque) / Inertia;
        state.AngularVelocity += state.Transform.Basis * local * dt;

        // About 11 Nm at the front tyres' limit feels like full strength on a typical wheel.
        float ratio = Sim.Spec.SteerTurns * 180 / Sim.Spec.MaxSteerDeg / Settings.WheelQuickness;
        float pull = Sim.SteerTorque / ratio / 11f * Settings.ForceFeedback;
        Ffb.Force = GetTree().Paused ? 0 : Settings.InvertForce ? -pull : pull;
    }

    public override void _Process(double delta)
    {
        Model.BrakeLights(LastInput.Brake > 0.05f);
        // The wheel in the cabin: exact with a real steering wheel, calm hands with a gamepad or keyboard.
        _handWheel.Update((float)delta, LastInput.Steer / Sim.Spec.MaxSteer);
        float hands = Controls.RealWheel ? LastInput.Steer * Sim.Spec.SteerTurns * 180 / Sim.Spec.MaxSteerDeg / Settings.WheelQuickness : Mathf.DegToRad(_handWheel.Angle);
        if (Cockpit.Visible) Cockpit.Update((float)delta, Sim, LinearVelocity.Length(), hands);
        for (int i = 0; i < 4; i++)
        {
            var w = Sim.Wheels[i];
            _hubs[i].Position = V(Sim.HubPosition(i));
            _hubs[i].Rotation = new Vector3(0, -w.Steer, 0);
            _spin[i].Rotation = new Vector3(-w.Angle, 0, 0);
        }
    }
}
