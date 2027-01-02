using System.Numerics;

namespace RallySim;

// Axes match Godot: +X right, +Y up, -Z forward. Body origin is the centre of gravity.

public struct BodyState
{
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Velocity;
    public Vector3 AngularVelocity;
}

public struct GroundHit
{
    public float Distance;
    public Vector3 Point;
    public Vector3 Normal;
    public Surface Surface;
    /// <summary>Small bumps the collision shape is too coarse for, metres above the hit point.</summary>
    public float Bump;
    /// <summary>Share of grip lost to dirt or damp, 0 to 1.</summary>
    public float GripLoss;
}

public interface IGround
{
    bool Raycast(Vector3 from, Vector3 dir, float length, out GroundHit hit);
}

public struct CarInput
{
    public float Throttle, Brake, Handbrake;
    /// <summary>Clutch pedal, 1 = pressed. Only used when AutoClutch is off.</summary>
    public float ClutchPedal;
    /// <summary>Road wheel angle in radians, positive = right.</summary>
    public float Steer;
}

public sealed class Assists
{
    public bool AutoGears = true;
    public bool AutoClutch = true;
    public float Abs = 0.5f;
    public float Traction;
    public float Stability;
    /// <summary>Moves brake effort between the axles. -0.1 sends 10% more to the rear.</summary>
    public float BrakeShift;
}

public sealed class Wheel
{
    public bool Front, Left;
    public Vector3 Mount;          // hub position at full bump, body space
    public float Steer;
    public float Omega;            // rad/s, positive = forward
    public float Angle;            // for drawing
    public float Compression;      // 0 = full droop
    public bool Grounded;
    public float Load;
    public Surface Surface;
    public Vector3 ContactPoint, ContactNormal;
    public float SlipX, SlipY;     // normalised, 1 = grip peak
    public float SlideSpeed;       // m/s between tread and ground
    public float ForceX, ForceY;
    /// <summary>Lean against the road, rad. Negative = the top leans towards the car.</summary>
    public float Camber;
    internal float Side => Left ? -1 : 1;
    internal WheelPose Pose;
    internal float SpringForce, BrakeTorque, Lean; // lean of the top to the right, rad
    internal float Twist, Aim = float.NaN;         // how far the tread is twisted against the rim, and where the rim pointed, rad
    internal float Bump, GripLoss, Hop;
    internal float Ux, Uy;         // tyre deflection states
    internal float Vx, Vy, SlipForce, AbsGain = 1;
    internal Vector3 Fwd, Right;
    public float SlipTotal => MathF.Sqrt(SlipX * SlipX + SlipY * SlipY);
}

/// <summary>
/// Turns driver input and wheel contacts into one force and torque on the body.
/// The caller owns the rigid body, so the same code runs in Godot and in the tests.
/// </summary>
public sealed class Vehicle
{
    const int Substeps = 8;
    const float RpmPerRad = 60f / (2f * MathF.PI);
    const float Gravity = 9.81f;
    const float TyreSideStiffness = 160000; // N/m, typical of a low, wide tyre
    const float SteerDamping = 25;          // Nm for each rad/s of the front wheels
    const float HandRoom = 0.68f;           // share of the front brakes that the ABS gives up for steering while the driver turns on the handbrake [G]
    const float HandFoot = 0.55f;           // how much further the rear tyres let go on the handbrake with the foot brake pressed as well [G]
    const float TwistLimit = 0.07f;         // rad of steering until a standing tyre slides round

    public readonly CarSpec Spec;
    public readonly Assists Assists = new();
    public readonly Wheel[] Wheels = new Wheel[4]; // FL FR RL RR

    public int Gear { get; private set; } = 1;     // -1 reverse, 0 neutral
    public float EngineOmega { get; private set; }
    public float Rpm => EngineOmega * RpmPerRad;
    public float Throttle { get; private set; }
    public float ClutchGrip { get; private set; }
    public bool Shifting => _shiftTimer > 0;
    /// <summary>True while a driving help is stepping in.</summary>
    public bool AbsActing { get; private set; }
    public bool TractionActing { get; private set; }
    public bool StabilityActing { get; private set; }
    /// <summary>True while the rev limiter has cut the ignition.</summary>
    public bool IgnitionCut { get; private set; }
    /// <summary>Torque the front tyres feed back to the steering, Nm. Positive pulls to the right.</summary>
    public float SteerTorque { get; private set; }
    /// <summary>What of it reaches the driver's hands, 1 = as much as a typical force feedback wheel can give. That is about
    /// 11 Nm, a little more than the front tyres of the Stratos make at their limit.</summary>
    /// <param name="quickness">How much quicker than the real one the steering is set.</param>
    public float WheelForce(float quickness)
    {
        float ratio = Spec.SteerTurns * 180 / Spec.MaxSteerDeg / quickness;
        return SteerTorque * (1 - Spec.PowerSteering) / ratio / 11f;
    }
    /// <summary>Turbo pressure, 0 to 1 of its full boost. Always 0 without a turbo.</summary>
    public float Boost { get; private set; }
    public float ForwardSpeed { get; private set; }
    /// <summary>Angle between where the car points and where it goes, rad. Positive = moving to its right.</summary>
    public float SlipAngle { get; private set; }
    /// <summary>rad/s, positive = turning right.</summary>
    public float YawRate { get; private set; }
    public int GroundedWheels { get; private set; }

    readonly float _a, _b, _loadF, _loadR, _travel, _springBase = 1; // springs of a live axle, distance from the middle as a share of the wheels'
    float _axleTorque; // what the propeller shaft made of the engine at the rear wheels, Nm, mean of the last step
    readonly Suspension _front, _rear;
    float _steer, _steerThen = float.NaN, _steerSpeed, _kick;
    float _shiftTimer, _shiftCooldown, _reverseTimer, _overRevTimer, _roadSpeed, _limiterTimer, _tractionGain = 1, _stabilityGain = 1, _handbrake, _foot;
    int _nextGear = 1;
    // For the automatic gearbox: grip of the driven wheels in N, how steep it goes up, and the speeds below and above which it may take the last change back.
    float _grip, _climb, _floor = 99, _ceiling;
    float _onPower, _onBrake; // how far the computer has the active differentials closed, 0 to 1

    public Vehicle(CarSpec spec)
    {
        Spec = spec;
        _a = spec.Wheelbase * (1 - spec.FrontWeight);
        _b = spec.Wheelbase * spec.FrontWeight;
        _loadF = spec.Mass * Gravity * spec.FrontWeight / 2;
        _loadR = spec.Mass * Gravity * (1 - spec.FrontWeight) / 2;
        _travel = spec.BumpTravel + spec.DroopTravel;
        float hubTop = -(spec.CgHeight - spec.WheelRadius) + spec.BumpTravel;
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2, left = i % 2 == 0;
            float half = (front ? spec.TrackFront : spec.TrackRear) / 2;
            Wheels[i] = new Wheel { Front = front, Left = left, Mount = new(left ? -half : half, hubTop, front ? -_a : _b) };
        }
        _front = Suspension.Of(spec.Front!, spec.Name + ", front axle", spec.TrackFront / 2, spec.WheelRadius, spec.RideHeight, spec.DroopTravel, spec.BumpTravel, spec.MaxSteer, spec.CamberFront, spec.ToeFront, spec.HubDrop);
        _rear = Suspension.Of(spec.Rear!, spec.Name + ", rear axle", spec.TrackRear / 2, spec.WheelRadius, spec.RideHeight, spec.DroopTravel, spec.BumpTravel, 0, spec.CamberRear, spec.ToeRear, spec.HubDrop);
        if (spec.Rear!.Solid) { if (spec.DrivesFront) throw new InvalidDataException($"{spec.Name}: a live axle is only there for rear-wheel drive"); _springBase = spec.Rear.Beam[1] / (spec.TrackRear / 2); }
        Reset();
    }

    public void Reset()
    {
        EngineOmega = Spec.IdleRpm / RpmPerRad;
        Gear = _nextGear = 1;
        _shiftTimer = _shiftCooldown = _reverseTimer = _overRevTimer = _limiterTimer = 0;
        _grip = _climb = _ceiling = 0; _floor = 99;
        _tractionGain = _stabilityGain = 1;
        IgnitionCut = false;
        _onPower = _onBrake = _axleTorque = 0;
        Throttle = Boost = _steer = _steerSpeed = _kick = SteerTorque = 0; _steerThen = float.NaN;
        foreach (var w in Wheels) { w.Omega = w.Ux = w.Uy = w.ForceX = w.ForceY = w.BrakeTorque = w.Twist = 0; w.Aim = float.NaN; w.AbsGain = 1; w.Bump = w.Hop = 0; w.Compression = Spec.DroopTravel; w.Pose = PoseOf(w); }
    }

    public void ShiftUp() => RequestGear(Math.Min((Shifting ? _nextGear : Gear) + 1, Spec.Gears.Length));
    public void ShiftDown() => RequestGear(Math.Max((Shifting ? _nextGear : Gear) - 1, -1));

    public void RequestGear(int gear)
    {
        gear = Math.Clamp(gear, -1, Spec.Gears.Length);
        if (gear == _nextGear) return;
        _nextGear = gear;
        _shiftTimer = Spec.ShiftTime;
        _shiftCooldown = 0.45f;
    }

    /// <summary>Where the rods hold a wheel at its present travel and steering.</summary>
    WheelPose PoseOf(Wheel w)
    {
        if (w.Front || !Spec.Rear!.Solid) return (w.Front ? _front : _rear).At(Math.Clamp(w.Compression, 0, _travel) - Spec.DroopTravel, w.Side * _steer);
        // A live axle goes up by the mean of both wheels and tilts by their difference, about the guide in its middle.
        float own = Math.Clamp(w.Compression, 0, _travel) - Spec.DroopTravel, other = Math.Clamp(Wheels[w.Left ? 3 : 2].Compression, 0, _travel) - Spec.DroopTravel, half = Spec.TrackRear / 2;
        float mean = (own + other) / 2, d = (own - other) / 2, tilt = MathF.Asin(Math.Clamp(d / half, -0.5f, 0.5f)), arm = GuideHeight(mean); var p = _rear.At(mean);
        var shift = new Vector3(arm * tilt, d, 0); p.Foot += shift; p.Hub += shift with { X = (arm - Spec.WheelRadius) * tilt };
        p.Axle = Vector3.Normalize(p.Axle + new Vector3(0, MathF.Sin(tilt), 0)); p.Spring += d * _springBase; p.FootOut = arm / Spec.TrackRear;
        return p;
    }
    /// <summary>Height of a live axle's guide above the ground.</summary>
    float GuideHeight(float travel) => Spec.Rear!.Beam[0] + Spec.RideHeight - travel;
    /// <summary>The guiding rods of an axle, to look into.</summary>
    public Suspension Axle(bool front) => front ? _front : _rear;

    /// <summary>Middle of the wheel in body space, for drawing it.</summary>
    public Vector3 HubPosition(int i)
    {
        var w = Wheels[i]; var hub = PoseOf(w).Hub;
        return new(w.Mount.X + w.Side * hub.X, hub.Y - Spec.CgHeight, w.Mount.Z + hub.Z);
    }

    /// <summary>Direction of the wheel's axle in body space, to the right on both sides: steering, toe and camber in one.</summary>
    public Vector3 AxleDirection(int i) => AxleRight(Wheels[i], PoseOf(Wheels[i]));
    static Vector3 AxleRight(Wheel w, in WheelPose p) => new(p.Axle.X, w.Side * p.Axle.Y, w.Side * p.Axle.Z);

    public void Step(float dt, in BodyState s, CarInput input, IGround ground, out Vector3 force, out Vector3 torque)
    {
        Vector3 up = Vector3.Transform(Vector3.UnitY, s.Rotation);
        Vector3 fwd = Vector3.Transform(-Vector3.UnitZ, s.Rotation);
        Vector3 right = Vector3.Transform(Vector3.UnitX, s.Rotation);
        ForwardSpeed = Vector3.Dot(s.Velocity, fwd);
        float side = Vector3.Dot(s.Velocity, right);
        SlipAngle = MathF.Abs(ForwardSpeed) + MathF.Abs(side) < 1.5f ? 0 : MathF.Atan2(side, MathF.Abs(ForwardSpeed));
        YawRate = -Vector3.Dot(s.AngularVelocity, up);
        _roadSpeed = MathF.Sqrt(ForwardSpeed * ForwardSpeed + side * side);
        force = torque = Vector3.Zero;

        Gearbox(dt, ref input, fwd.Y);
        Springs(dt, s, input, ground, up, fwd, ref force, ref torque);
        Drivetrain(dt, input);

        // Tyre forces, averaged over the substeps, go in at each contact patch.
        float steering = 0, held = 0;
        foreach (var w in Wheels)
        {
            w.Angle = (w.Angle + w.Omega * dt) % (2 * MathF.PI);
            if (!w.Grounded) continue;
            float roll = w.Surface.Rolling() * w.Load * Math.Clamp(w.Vx / 0.5f, -1, 1);
            Add(s, w.Fwd * (w.ForceX - roll), w.ContactPoint, ref force, ref torque);
            Add(s, w.Right * w.ForceY, w.ContactPoint, ref force, ref torque);
            if (w.Front)
            {
                // What the track rods feel: every force on the wheel times how far steering moves it. Caster, the offset of the
                // tyre from the steering axis and the weight of the car are all in the pose. The tyre's own trail fades as it
                // reaches its limit, so the steering goes light.
                // It needs a rolling tyre. Sideways force also bends the tyre over, so drive and brakes pull beside the middle of the
                // wheel: under power that straightens the steering.
                float rolling = MathF.Min(1, MathF.Abs(w.Vx) / 2), trail = 0.035f * MathF.Max(0, 1 - w.SlipTotal) * rolling, outwards = w.Side * w.ForceY; ref var p = ref w.Pose;
                float bent = Math.Clamp(outwards / TyreSideStiffness, -0.03f, 0.03f);
                steering += w.Side * (outwards * (p.SteerOut - trail * p.SteerShare) - w.ForceX * (p.SteerBack + bent * p.SteerShare) + w.BrakeTorque * p.SteerTurn - w.SpringForce * p.SteerSpring);
                // A standing tyre holds on to the road: turning the wheel first twists it, then drags it round. Rolling undoes the twist.
                // Once the tyre slides, its grip is used up by that and turning it takes next to nothing. The real drag is several times
                // this, more than any steering wheel on a desk can give.
                float aim = -w.Side * p.Toe; if (float.IsNaN(w.Aim)) w.Aim = aim;
                w.Twist = Math.Clamp((w.Twist + aim - w.Aim) / (1 + MathF.Abs(w.Vx) * dt / 0.15f), -TwistLimit, TwistLimit); w.Aim = aim;
                held -= w.Twist / TwistLimit * Spec.On(w.Surface).Mu * w.Load * 0.007f / (1 + w.SlideSpeed / 0.15f);
            }
        }

        // Rack, joints and pump slow the steering down, or it would swing to and fro whenever nobody holds the wheel. Its speed is
        // smoothed, because a real steering wheel reports its angle in steps.
        if (float.IsNaN(_steerThen)) _steerThen = _steer;
        _steerSpeed += ((_steer - _steerThen) / dt - _steerSpeed) * (1 - MathF.Exp(-dt / 0.02f)); _steerThen = _steer;
        // What comes from the road arrives softened; what answers the driver's own movement is there at once, or the wheel would bounce.
        _kick += (steering - _kick) * (1 - MathF.Exp(-dt / Spec.SteerLag));
        SteerTorque = _kick + held - SteerDamping * _steerSpeed;

        // Aero
        float speed = s.Velocity.Length(), q = 0.6f * speed;
        force -= s.Velocity * (q * Spec.DragArea);
        float df = q * MathF.Max(0, ForwardSpeed);
        Add(s, -up * (df * Spec.DownforceFront), s.Position + fwd * _a, ref force, ref torque);
        Add(s, -up * (df * Spec.DownforceRear), s.Position - fwd * _b, ref force, ref torque);

        // Stability control: turns the car back when it rotates more than the steering asks for or slides too far,
        // and eases the throttle while it does.
        StabilityActing = false;
        _stabilityGain = MathF.Min(1, _stabilityGain + 2.5f * dt);
        if (Assists.Stability > 0 && GroundedWheels >= 3 && ForwardSpeed > 4)
        {
            float a = Assists.Stability, limit = Spec.On(Wheels[2].Surface).Mu * Spec.SideGrip[1] * Gravity / ForwardSpeed;
            float want = Math.Clamp(ForwardSpeed * MathF.Tan(input.Steer) / Spec.Wheelbase, -limit, limit);
            float free = 0.42f - 0.32f * a; // slide it leaves alone: about 18 degrees on low, 6 on full
            float slide = MathF.Sign(SlipAngle) * MathF.Max(0, MathF.Abs(SlipAngle) - free);
            float spin = YawRate - want;
            spin = MathF.Sign(spin) * MathF.Max(0, MathF.Abs(spin) - 0.25f * (1.2f - a));
            float m = Math.Clamp(slide * 26000 - spin * 5000, -7000, 7000) * a;
            torque -= up * m;
            if (MathF.Abs(slide) > 0.01f) _stabilityGain = MathF.Max(1 - a, _stabilityGain - 9 * dt);
            StabilityActing = MathF.Abs(slide) > 0.01f || MathF.Abs(m) > 900;
        }
    }

    /// <summary>Notes everything about this moment that a replay needs. Position, motion and input are the caller's part.</summary>
    public void Write(ref CarMoment m)
    {
        m.Rpm = Rpm; m.Throttle = Throttle; m.Boost = Boost; m.Gear = Gear; m.Shifting = Shifting; m.IgnitionCut = IgnitionCut;
        m.ForwardSpeed = ForwardSpeed; m.SlipAngle = SlipAngle; m.YawRate = YawRate; m.Abs = AbsActing; m.Traction = TractionActing; m.Stability = StabilityActing;
        for (int i = 0; i < 4; i++)
        {
            var w = Wheels[i];
            m.Wheels[i] = new WheelMoment { Compression = w.Compression, Angle = w.Angle, Omega = w.Omega, Steer = w.Steer, SlipX = w.SlipX, SlipY = w.SlipY, SlideSpeed = w.SlideSpeed, Load = w.Load, Grounded = w.Grounded, Surface = w.Surface };
        }
    }

    /// <summary>Takes on a recorded moment, for drawing, gauges and sound. Nothing is simulated; Reset before driving on.</summary>
    public void Show(in CarMoment m)
    {
        EngineOmega = m.Rpm / RpmPerRad; Throttle = m.Throttle; Boost = m.Boost; Gear = _nextGear = m.Gear; _shiftTimer = m.Shifting ? 1 : 0; IgnitionCut = m.IgnitionCut;
        ForwardSpeed = m.ForwardSpeed; SlipAngle = m.SlipAngle; YawRate = m.YawRate; AbsActing = m.Abs; TractionActing = m.Traction; StabilityActing = m.Stability;
        GroundedWheels = 0; _steer = m.Steer;
        for (int i = 0; i < 4; i++)
        {
            var w = Wheels[i]; var r = m.Wheels[i];
            w.Compression = r.Compression; w.Angle = r.Angle; w.Omega = r.Omega; w.Steer = r.Steer; w.SlipX = r.SlipX; w.SlipY = r.SlipY; w.SlideSpeed = r.SlideSpeed; w.Load = r.Load; w.Grounded = r.Grounded; w.Surface = r.Surface;
            if (r.Grounded) GroundedWheels++;
        }
    }

    /// <summary>Hands the sound everything it needs to know about this moment.</summary>
    public void Feed(EngineSound sound, float speed, float cabin)
    {
        var teeth = Spec.GearTeeth;
        sound.GearTeethPerRev = teeth[Math.Clamp(Gear, 1, teeth.Length) - 1] / Spec.DropGear;
        // The Stratos has a drop gear on the crank; a gearbox without one is followed by the pinion of the final drive.
        sound.DropTeethPerRev = Spec.DrivesFront ? Spec.DropTeeth / Spec.Gears[Math.Clamp(Gear, 1, Spec.Gears.Length) - 1] : Spec.DropTeeth;
        sound.Boost = Boost;
        sound.AntiLag = Throttle < 0.25f || Shifting ? AntiLagWork(Rpm) : 0; // worked out here, so a replay has it too
        sound.Rpm = Rpm;
        sound.Throttle = Throttle;
        sound.Load = IgnitionCut ? 0 : Throttle * FullTorque(Rpm) / Spec.PeakTorque;
        sound.Speed = speed;
        sound.Cabin = cabin;
        float slide = 0; int gravel = 0;
        foreach (var w in Wheels)
        {
            if (!w.Grounded) continue;
            slide = MathF.Max(slide, MathF.Min(w.SlipTotal * 0.55f, 1.2f) * MathF.Min(1, w.SlideSpeed / 4));
            if (w.Surface != Surface.Tarmac) gravel++;
        }
        sound.Slide = slide;
        sound.OnGravel = gravel >= 2;
        sound.Rolling = GroundedWheels > 0;
    }

    static void Add(in BodyState s, Vector3 f, Vector3 at, ref Vector3 force, ref Vector3 torque)
    {
        force += f;
        torque += Vector3.Cross(at - s.Position, f);
    }

    void Springs(float dt, in BodyState s, in CarInput input, IGround ground, Vector3 up, Vector3 fwd,
                    ref Vector3 force, ref Vector3 torque)
    {
        const float Lift = 0.35f; // start rays above the wheel so a hard landing can't miss the ground
        GroundedWheels = 0; _steer = input.Steer;
        Span<float> rate = stackalloc float[4], sway = stackalloc float[4]; bool solid = Spec.Rear!.Solid;
        for (int i = 0; i < 4; i++)
        {
            var w = Wheels[i];
            var foot = PoseOf(w).Foot; // the tyre moves sideways and lengthwise with travel and steering
            Vector3 from = s.Position + Vector3.Transform(w.Mount + new Vector3(w.Side * foot.X, 0, foot.Z), s.Rotation) + up * Lift;
            w.Grounded = ground.Raycast(from, -up, Lift + _travel + Spec.WheelRadius, out var hit)
                         && Vector3.Dot(hit.Normal, up) > 0.2f;
            if (!w.Grounded)
            {
                w.Compression = MathF.Max(0, w.Compression - 2f * dt);
                w.Load = w.ForceX = w.ForceY = w.SlipX = w.SlipY = w.Ux = w.Uy = w.SlideSpeed = w.SpringForce = w.Twist = 0; w.Pose = PoseOf(w); w.Camber = w.Pose.Camber;
                continue;
            }
            GroundedWheels++;
            // A tyre rolls over small bumps rather than following every edge, so they reach the suspension softened.
            float bump = w.Bump + (hit.Bump - w.Bump) * MathF.Min(1, _roadSpeed * dt / 0.12f + 0.02f);
            float bumpRate = Math.Clamp((bump - w.Bump) / dt, -2.5f, 2.5f);
            w.Bump = bump;
            w.GripLoss = hit.GripLoss;
            w.Compression = _travel - (hit.Distance - Lift - Spec.WheelRadius) + bump;
            w.ContactPoint = hit.Point;
            w.ContactNormal = hit.Normal;
            w.Surface = hit.Surface;

            Vector3 v = s.Velocity + Vector3.Cross(s.AngularVelocity, hit.Point - s.Position);
            rate[i] = -Vector3.Dot(v, hit.Normal) / Vector3.Dot(up, hit.Normal) + bumpRate;

            w.Pose = PoseOf(w);
            w.Steer = -w.Side * w.Pose.Toe;
            Vector3 axle = Vector3.Transform(AxleRight(w, w.Pose), s.Rotation);
            w.Lean = -MathF.Asin(Math.Clamp(Vector3.Dot(axle, hit.Normal), -1, 1)); w.Camber = w.Side * w.Lean;
            w.Fwd = Vector3.Normalize(Vector3.Cross(hit.Normal, axle));
            w.Right = Vector3.Cross(w.Fwd, hit.Normal);
            // Going up and down, the wheel also swings sideways and lengthwise on its rods.
            // The wheel is too heavy to follow short bumps, which the tyre swallows: above some 12 a second it stays where it is.
            float hop = (w.Bump - w.Hop) * (1 - MathF.Exp(-dt * 75)); w.Hop += hop;
            float swing = Math.Clamp(rate[i] - bumpRate + hop / dt, -1.5f, 1.5f);
            w.Vx = Vector3.Dot(v, w.Fwd) - w.Pose.HubBack * swing;
            w.Vy = Vector3.Dot(v, w.Right); if (w.Front || !solid) w.Vy += w.Side * w.Pose.FootOut * swing; else sway[i] = swing;
        }
        // Tilting, a live axle moves both its tyres to the same side.
        if (solid) for (int i = 2; i < 4; i++) if (Wheels[i].Grounded) Wheels[i].Vy += Wheels[i].Pose.FootOut * (sway[3] - sway[2]);

        for (int i = 0; i < 4; i++)
        {
            var w = Wheels[i];
            if (!w.Grounded) continue;
            var other = Wheels[i ^ 1];
            float spring = w.Front ? Spec.SpringFront : Spec.SpringRear;
            float damp = rate[i] > 0 ? (w.Front ? Spec.BumpFront : Spec.BumpRear) : (w.Front ? Spec.ReboundFront : Spec.ReboundRear);
            float bar = w.Front ? Spec.AntirollFront : Spec.AntirollRear;

            ref var p = ref w.Pose; float beyond = w.Compression - Math.Clamp(w.Compression, 0, _travel), travel = p.Spring + beyond, speed = rate[i] * p.SpringRise;
            bool live = solid && !w.Front; if (live) speed = (rate[i] * (1 + _springBase) + rate[i ^ 1] * (1 - _springBase)) / 2 * p.SpringRise;
            float f = (w.Front ? _loadF : _loadR) + spring * travel;
            f = MathF.Max(0, f);
            f += damp * speed / (1 + MathF.Abs(speed) / 1.5f); // blow-off on sharp hits
            f += bar * (travel - (other.Grounded ? other.Pose.Spring : -Spec.DroopTravel));
            float stop = travel - (Spec.BumpTravel - 0.03f);
            if (stop > 0) f += stop * 160000f + MathF.Max(0, speed) * 4000f;
            w.SpringForce = f; if (live) continue; // the beam shares it out first
            // The rods carry the part of the tyre's forces that would push the wheel up or down its path; the springs feel the
            // rest. Roll centre, jacking, anti-dive and anti-squat are nothing else. The forces are those of the last step.
            f = f * p.SpringRise - (w.Side * w.ForceY * p.FootOut - w.ForceX * p.HubBack + w.BrakeTorque * p.Turn);
            w.Load = Math.Clamp(f, 0, 60000f);
            Add(s, w.ContactNormal * w.Load, w.ContactPoint, ref force, ref torque);
        }
        if (solid) LiveAxle(s, ref force, ref torque);
    }

    /// <summary>
    /// The loads under a live axle, by the same virtual work as for the others, except that one wheel's way up moves half the beam: springs, brakes
    /// and drive of both wheels count for each, and the guide in the middle takes the side force of both. The housing holds the brakes and the
    /// final drive, so both turn it, and the propeller shaft tries to roll it: under power the left wheel is pressed down and the right one lifted.
    /// </summary>
    void LiveAxle(in BodyState s, ref Vector3 force, ref Vector3 torque)
    {
        Wheel l = Wheels[2], r = Wheels[3]; if (!l.Grounded && !r.Grounded) return;
        float sideways = l.ForceY + r.ForceY, along = l.ForceX + r.ForceX, turning = l.BrakeTorque + r.BrakeTorque - _axleTorque, shaft = _axleTorque / Spec.FinalDrive / Spec.TrackRear;
        foreach (var w in new ReadOnlySpan<Wheel>(Wheels, 2, 2))
        {
            if (!w.Grounded) continue;
            var other = w.Left ? r : l; ref var p = ref w.Pose; float springs = (w.SpringForce * (1 + _springBase) + (other.Grounded ? other.SpringForce : 0) * (1 - _springBase)) / 2;
            float f = springs * p.SpringRise - (w.Side * sideways * p.FootOut - along / 2 * p.HubBack + turning / 2 * p.Turn) - w.Side * shaft;
            w.Load = Math.Clamp(f, 0, 60000f); Add(s, w.ContactNormal * w.Load, w.ContactPoint, ref force, ref torque);
        }
    }

    void Gearbox(float dt, ref CarInput input, float climb)
    {
        float wheelRpm = MathF.Abs(ForwardSpeed / Spec.WheelRadius) * RpmPerRad;

        if (Assists.AutoGears)
        {
            // Hold the brake at a standstill to select reverse. In reverse the pedals swap over.
            bool still = MathF.Abs(ForwardSpeed) < 0.8f;
            float toSwap = _nextGear < 0 ? input.Throttle : input.Brake;
            _reverseTimer = still && toSwap > 0.3f && input.Handbrake < 0.5f ? _reverseTimer + dt : 0;
            if (_reverseTimer > 0.35f) { RequestGear(_nextGear < 0 ? 1 : -1); _reverseTimer = 0; }
            if (_nextGear == 0) RequestGear(1);
            if (_nextGear < 0) (input.Throttle, input.Brake) = (input.Brake, input.Throttle);

            Automatic(dt, input, climb);
        }

        if (_shiftTimer > 0)
        {
            _shiftTimer -= dt;
            if (_shiftTimer <= Spec.ShiftTime / 2) Gear = _nextGear;
        }

        float throttle = input.Throttle;
        // Traction control: closes the throttle until the driven tyres are back near their grip limit. Sideways load
        // counts too, so in a bend it steps in earlier than on a straight.
        TractionActing = false;
        if (Assists.Traction > 0 && Gear != 0)
        {
            float tyreSlip = 0;
            for (int i = Spec.DrivesFront ? 0 : 2; i < (Spec.FrontWheelDrive ? 2 : 4); i++)
            {
                var w = Wheels[i];
                if (w.Grounded && w.SlipX * Gear > 0.15f) tyreSlip = MathF.Max(tyreSlip, w.SlipTotal);
            }
            float allowed = 2.3f - 1.5f * Assists.Traction;
            float rate = tyreSlip > allowed ? -(6 + 14 * MathF.Min(tyreSlip - allowed, 1.5f)) : 2.2f;
            _tractionGain = Math.Clamp(_tractionGain + rate * dt, 0.04f, 1);
            TractionActing = _tractionGain < 0.9f && throttle > 0.1f;
        }
        else _tractionGain = 1;
        throttle *= MathF.Min(_tractionGain, _stabilityGain);
        if (_shiftTimer > 0 && Assists.AutoClutch)
        {
            // Cut on the way up, blip on the way down.
            float target = wheelRpm * MathF.Abs(Spec.Ratio(_nextGear));
            throttle = Rpm < target - 200 ? 0.8f : 0;
        }
        Throttle += (throttle - Throttle) * (1 - MathF.Exp(-dt / 0.04f));

        if (!Assists.AutoClutch)
        {
            // With the player's own clutch the engine may bog down, but the last bit of slip keeps it from dying.
            ClutchGrip = (1 - Math.Clamp(input.ClutchPedal, 0, 1)) * Math.Clamp((Rpm - 450) / 350, 0, 1);
            return;
        }
        // The handbrake locks the driven wheels of the other cars, so the clutch has to open. With front-wheel drive the engine goes on pulling
        // through a hairpin, and only a car that is held in its place needs the clutch.
        if (_shiftTimer > 0 || Gear == 0 || input.Handbrake > 0.5f && (!Spec.FrontWheelDrive || _roadSpeed < 2)) { ClutchGrip = 0; return; }
        float shaft = wheelRpm * MathF.Abs(Spec.Ratio(Gear));
        float lo = Spec.IdleRpm * 1.15f, hi = 2600 + 2600 * Throttle;
        if (Spec.Turbo)
        {
            // Setting off with a turbo, a driver lets the clutch slip until the engine is up where the boost is.
            lo += (Spec.SpoolRpm[0] + 700 - lo) * Throttle; hi = 2600 + (Spec.SpoolRpm[1] - 1000) * Throttle;
        }
        float slip = Smooth((Rpm - lo) / (hi - lo));
        ClutchGrip = MathF.Max(slip, Smooth((shaft - 1500) / 1500));
    }

    /// <summary>
    /// The automatic gearbox. Three questions, always about the speed over the ground, since wheelspin says nothing about it. Up: is this gear used up, or do the
    /// wheels only spin in it, and will the next one still push the car on, uphill as well? Down: would the lower gear push harder here? And has the speed
    /// really changed since the last change? Without that it goes back and forth.
    /// </summary>
    void Automatic(float dt, in CarInput input, float climb)
    {
        // The grip there is to push with: what the tyres carry, less what a bend uses up. Bumps and stones are smoothed out.
        float grip = 0, side = 0; int first = Spec.DrivesFront ? 0 : 2, last = Spec.FrontWheelDrive ? 2 : 4;
        for (int i = first; i < last; i++) { var w = Wheels[i]; if (w.Grounded) { grip += Spec.On(w.Surface).Mu * (1 - w.GripLoss) * w.Load; side += w.ForceY; } }
        grip = MathF.Sqrt(MathF.Max(grip * grip - side * side, 0.3f * grip * grip)); float soft = _grip == 0 ? 1 : 1 - MathF.Exp(-dt / 0.4f); _grip += (grip - _grip) * soft; _climb += (climb - _climb) * soft;

        bool braking = input.Brake > 0.2f || input.Handbrake > 0.3f, power = input.Throttle > 0.5f; if (braking) _floor = 99;
        _shiftCooldown -= dt; if (Gear <= 0 || Shifting || _shiftCooldown > 0 || GroundedWheels < 2) return;
        // In a slide the car goes sideways too. What it will do when it is straight again lies between the two speeds.
        float top = Spec.ShiftUpRpm, speed = MathF.Sqrt(_roadSpeed * Math.Clamp(MathF.Abs(ForwardSpeed), _roadSpeed * 0.3f, _roadSpeed)), road = speed / Spec.WheelRadius * RpmPerRad, hill = Spec.Mass * Gravity * _climb;
        _ceiling = MathF.Min(_ceiling, speed * 1.4f); // counted from the slowest point of the bend
        float Share(int gear) => road * Spec.Ratio(gear) / top;
        // With the clutch down, as on the start line, the engine turns freely and its revs say nothing about the wheels.
        float revs = ClutchGrip > 0.5f ? Rpm : 0; _overRevTimer = revs > top - (_overRevTimer > 0 ? 700 : 0) ? _overRevTimer + dt : 0;

        if (Gear < Spec.Gears.Length)
        {
            float next = Push(Gear + 1, road); bool pulls = next - hill > 0.3f * Spec.Mass, spent = Share(Gear) > 1;
            bool spinning = _overRevTimer > 0.3f && speed > _ceiling && Share(Gear + 1) > 0.42f && next > 0.8f * Push(Gear, road);
            if (!braking && (spent || spinning) && (pulls || !power) || Share(Gear) > 1.04f && !power) { ShiftUp(); _floor = speed * 0.75f; _ceiling = 0; _overRevTimer = 0; return; }
        }
        if (Gear == 1) return;

        // How far up the lower gear may land. On the brakes it goes by the revs alone: that engine braking is part of how the car turns in. First is for
        // hairpins and starts: there the limit follows from the revs left in second, as the step between the two differs from car to car.
        bool Better(int gear) => Share(gear - 1) < (gear == 2 ? (braking ? 0.54f : power ? 0.49f : 0.40f) * Spec.Ratio(1) / Spec.Ratio(2) : braking ? 0.78f : power ? 0.74f : 0.58f) && (braking || Share(gear) < 0.47f || Push(gear - 1, road) > 1.12f * Push(gear, road));
        bool stuck = power && Push(Gear, road) - hill < 0.3f * Spec.Mass && Share(Gear - 1) < 0.85f && Push(Gear - 1, road) > 1.1f * Push(Gear, road); // it doesn't get up here in this gear
        if (!stuck && (speed > _floor || !Better(Gear))) return;
        int to = Gear - 1; while (to > 1 && Better(to)) to--; RequestGear(to); _ceiling = speed * 1.4f; _floor = 99;
    }

    /// <summary>What reaches the road in this gear at this speed, given as the revs of a gear of 1 to 1: the engine's pull or the grip, whichever is less.</summary>
    float Push(int gear, float road)
    {
        float rpm = road * Spec.Ratio(gear); if (gear == 1) rpm = MathF.Max(rpm, 3000); // there the clutch slips until the engine is up
        float boost = Spec.Turbo ? 0.8f * Smooth((rpm - Spec.SpoolRpm[0]) / (Spec.SpoolRpm[1] - Spec.SpoolRpm[0])) : 0; // a turbo needs a moment, longer at low revs
        float engine = (Spec.Turbo ? Spec.TorqueAt(rpm, boost) : Spec.TorqueAt(rpm)) * Spec.Ratio(gear) * Spec.DriveEfficiency / Spec.WheelRadius;
        return MathF.Min(engine, _grip);
    }

    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    float FullTorque(float rpm) => Spec.Turbo ? Spec.TorqueAt(rpm, Boost) : Spec.TorqueAt(rpm);

    /// <summary>
    /// The turbo needs exhaust gas to spin up: it only builds pressure on the throttle, slowly at low revs and quickly at
    /// high ones, and loses it within moments when the driver lifts off.
    /// </summary>
    void Spool(float dt)
    {
        float from = Spec.SpoolRpm[0], full = Spec.SpoolRpm[1], rpm = Rpm;
        float want = MathF.Max(Throttle * Smooth((rpm - from) / (full - from)), Spec.AntiLag * AntiLagWork(rpm));
        float time = want > Boost ? Spec.SpoolTime * Math.Clamp(full / MathF.Max(rpm, 1000), 0.45f, 2.2f) : Spec.SpoolDown;
        Boost += (want - Boost) * (1 - MathF.Exp(-dt / time));
    }

    /// <summary>How hard the anti-lag burns with the throttle shut, 0 to 1.</summary>
    float AntiLagWork(float rpm) => Spec.AntiLag > 0 ? Smooth((rpm - Spec.AntiLagRpm) / 1000) : 0;

    /// <summary>
    /// The computer of active differentials: closed under power for traction, less on the brakes to keep the car steady, and open
    /// again the further the front wheels are turned, so the axles can roll at their own speeds.
    /// </summary>
    void Actuate(float dt, in CarInput input)
    {
        float free = 1 - Spec.ActiveSteer * Smooth(MathF.Abs(input.Steer) / 0.26f), k = 1 - MathF.Exp(-dt / Spec.ActiveLag);
        _onPower += (Throttle * free - _onPower) * k; _onBrake += (Math.Clamp(input.Brake, 0, 1) * free - _onBrake) * k;
    }
    float Pressed(float[] active) => active.Length == 2 ? active[0] * _onPower + active[1] * _onBrake : 0;

    /// <summary>Holds two wheels, or two axles, together with a limited torque impulse.</summary>
    static void Lock(ref float a, ref float b, float inertia, float cap)
    {
        float j = Math.Clamp((a - b) * inertia / 2, -cap, cap);
        a -= j / inertia; b += j / inertia;
    }

    /// <summary>
    /// Engine to four wheels: clutch, centre differential with its fixed split and coupling, then one differential per axle.
    /// The centre is an epicyclic gear, so its input turns at the axle speeds weighted by their share of the torque.
    /// With a front share of 1 that leaves the front differential alone: the rear wheels get nothing and roll freely.
    /// </summary>
    void DriveAll(float h, float ratio, in CarInput input)
    {
        float iw = Spec.WheelInertia, ie = Spec.EngineInertia, sf = Spec.FrontShare, sr = 1 - sf, carried = 0;
        Wheel fl = Wheels[0], fr = Wheels[1], rl = Wheels[2], rr = Wheels[3];
        if (ratio != 0 && ClutchGrip > 0)
        {
            float shaft = sf * (fl.Omega + fr.Omega) / 2 + sr * (rl.Omega + rr.Omega) / 2;
            float j = (EngineOmega - ratio * shaft) / (1 / ie + ratio * ratio * (sf * sf + sr * sr) / (2 * iw));
            float cap = Spec.ClutchTorque * ClutchGrip * h;
            j = Math.Clamp(j, -cap, cap);
            EngineOmega = MathF.Max(0, EngineOmega - j / ie);
            float toWheels = j * ratio * (j * ratio * shaft > 0 ? Spec.DriveEfficiency : 1);
            fl.Omega += toWheels * sf / 2 / iw; fr.Omega += toWheels * sf / 2 / iw;
            rl.Omega += toWheels * sr / 2 / iw; rr.Omega += toWheels * sr / 2 / iw;
            carried = MathF.Abs(toWheels) / h;
        }

        // Centre coupling: takes from the faster axle and gives to the slower one.
        float front = (fl.Omega + fr.Omega) / 2, rear = (rl.Omega + rr.Omega) / 2, f0 = front, r0 = rear;
        float hold = (Spec.CentrePreload + Pressed(Spec.ActiveCentre) + Spec.CentreViscous * MathF.Abs(front - rear)) * (input.Handbrake > 0.3f ? Spec.CentreHandbrake : 1);
        Lock(ref front, ref rear, 2 * iw, hold * h);
        fl.Omega += front - f0; fr.Omega += front - f0; rl.Omega += rear - r0; rr.Omega += rear - r0;

        Lock(ref fl.Omega, ref fr.Omega, iw, (Spec.FrontDiffPreload + Pressed(Spec.ActiveFront) + Spec.FrontDiffLock * carried * sf) * h);
        Lock(ref rl.Omega, ref rr.Omega, iw, (Spec.DiffPreload + Pressed(Spec.ActiveRear) + Spec.DiffLock * carried * sr) * h);
    }

    void Drivetrain(float dt, in CarInput input)
    {
        if (Spec.Turbo) Spool(dt);
        if (Spec.ActiveDiffs) Actuate(dt, input);
        float h = dt / Substeps, r = Spec.WheelRadius, iw = Spec.WheelInertia, ie = Spec.EngineInertia;
        float ratio = Spec.Ratio(Gear), eff = Spec.DriveEfficiency;
        Wheel rl = Wheels[2], rr = Wheels[3];

        AbsActing = false;
        foreach (var w in Wheels)
        {
            w.ForceX = w.ForceY = w.BrakeTorque = 0;
            // ABS assist: hold a locking wheel near its grip peak.
            float limit = 0.70f + 0.45f * (1 - Assists.Abs);
            bool locking = w.Grounded && ForwardSpeed > 3 && -w.SlipX > limit;
            w.AbsGain = Math.Clamp(w.AbsGain + (locking ? -14f : 5f) * dt, MathF.Max(0.08f, 1 - 1.20f * Assists.Abs), 1);
            AbsActing |= locking && Assists.Abs > 0 && input.Brake > 0.1f;
        }

        // The handbrake: lever, then slack, then a cable that stretches. A hydraulic one passes the pull straight on.
        float pull = Math.Clamp((input.Handbrake - Spec.HandbrakeSlack) / (1 - Spec.HandbrakeSlack), 0, 1);
        if (Spec.HandbrakeCurve != 1) pull = MathF.Pow(pull, Spec.HandbrakeCurve);
        _handbrake = Spec.HandbrakeLag > 0 ? _handbrake + (pull - _handbrake) * (1 - MathF.Exp(-dt / Spec.HandbrakeLag)) : pull;

        // Full brake and handbrake together, into a bend: braked front wheels have no grip left to turn the nose in, and the slide that the handbrake asks for would
        // not come. So the ABS, if there is any, leaves them room to steer.
        _foot = input.Brake; float room = 1 - HandRoom * Smooth(_handbrake * 2) * Smooth(MathF.Abs(input.Steer) / 0.12f) * MathF.Min(1, Assists.Abs * 2.4f);
        float brakes = Spec.BrakeFront + Spec.BrakeRear;
        float share = Math.Clamp(Spec.BrakeFront / brakes + Assists.BrakeShift, 0.2f, 0.9f);

        // Rev limiter: the moment the engine passes the limit the ignition goes off, and stays off for a fixed time and
        // until the revs have dropped. The fixed time gives the steady beat of a real one instead of a buzz.
        _limiterTimer -= dt;
        if (IgnitionCut && _limiterTimer <= 0 && (Rpm < Spec.LimiterRpm - 150 || _limiterTimer < -0.08f)) IgnitionCut = false;

        float driven = 0;
        for (int n = 0; n < Substeps; n++)
        {
            // Engine
            float rpm = Rpm;
            if (!IgnitionCut && rpm > Spec.LimiterRpm) { IgnitionCut = true; _limiterTimer = 0.080f; }
            float friction = (20 + rpm * 0.0070f) * Spec.EngineDrag, drag = friction * (1 - Throttle);
            if (Spec.AntiLag > 0) drag *= 1 - Spec.AntiLagPush * AntiLagWork(rpm);
            float te = IgnitionCut ? -friction : FullTorque(rpm) * Throttle - drag;
            if (rpm < Spec.IdleRpm) te += (Spec.IdleRpm - rpm) * 0.25f + drag;
            EngineOmega = MathF.Max(0, EngineOmega + te / ie * h);

            foreach (var w in Wheels)
            {
                if (w.Grounded) Tyre(w, h);
                w.Omega -= w.Grounded ? w.SlipForce * r / iw * h : w.Omega * 0.05f * h;
            }

            // Clutch and gears: an impulse that locks the two sides, limited by what the clutch can hold.
            float carried = 0;
            if (Spec.DrivesFront) DriveAll(h, ratio, input);
            else if (ratio != 0 && ClutchGrip > 0)
            {
                float rel = EngineOmega - ratio * (rl.Omega + rr.Omega) / 2;
                float j = rel / (1 / ie + ratio * ratio / (2 * iw));
                float cap = Spec.ClutchTorque * ClutchGrip * h;
                j = Math.Clamp(j, -cap, cap);
                EngineOmega = MathF.Max(0, EngineOmega - j / ie);
                float toWheels = j * ratio * (j * ratio * (rl.Omega + rr.Omega) > 0 ? eff : 1);
                rl.Omega += toWheels / 2 / iw;
                rr.Omega += toWheels / 2 / iw; driven += toWheels;
                carried = MathF.Abs(toWheels) / h;
            }

            // Plate-type limited-slip differential
            if (!Spec.DrivesFront)
            {
                float cap = (Spec.DiffPreload + Spec.DiffLock * carried) * h;
                float j = Math.Clamp((rl.Omega - rr.Omega) * iw / 2, -cap, cap);
                rl.Omega -= j / iw;
                rr.Omega += j / iw;
            }

            foreach (var w in Wheels)
            {
                float tb = input.Brake * brakes * (w.Front ? share * room : 1 - share) * w.AbsGain;
                if (!w.Front) tb += _handbrake * Spec.Handbrake;
                float dw = tb / iw * h, before = w.Omega;
                w.Omega = MathF.Abs(w.Omega) <= dw ? 0 : w.Omega - MathF.Sign(w.Omega) * dw;
                w.BrakeTorque += (before - w.Omega) * iw / h;
            }
        }
        _axleTorque = driven / dt;
        foreach (var w in Wheels) { w.ForceX /= Substeps; w.ForceY /= Substeps; w.BrakeTorque /= Substeps; }
    }

    /// <summary>Combined-slip tyre with relaxation, so it behaves like a spring at a standstill.</summary>
    void Tyre(Wheel w, float h)
    {
        var p = Spec.On(w.Surface);
        float r = Spec.WheelRadius, RelaxX = Spec.RelaxX, RelaxY = Spec.RelaxY;
        float vr = w.Omega * r, sx = vr - w.Vx, sy = -w.Vy;
        float vref = MathF.Max(MathF.Abs(w.Vx), MathF.Abs(vr));
        w.Ux = (w.Ux + sx * h) / (1 + vref * h / RelaxX);
        w.Uy = (w.Uy + sy * h) / (1 + vref * h / RelaxY);

        // The figures in the car file hold for a front tyre with the car standing still. A tyre with more load on each centimetre of
        // its width grips a little less for its load and needs more slip angle for it, so a wider tyre can carry more. On loose
        // ground pressure also makes it dig in, which is why gravel tyres are narrow, and little of that loss is left.
        float firm = w.Surface == Surface.Tarmac ? 1 : 0.3f;
        float pressed = w.Load / (_loadF * (w.Front ? 1 : Spec.WidthRear / Spec.WidthFront));
        float anglePeak = p.AnglePeak * MathF.Pow(Math.Clamp(pressed, 0.2f, 4), 0.25f * firm) / (w.Front ? 1 : Spec.StiffRear);
        float x = w.Ux / RelaxX / p.SlipPeak, y = w.Uy / RelaxY / anglePeak;
        float len = MathF.Sqrt(x * x + y * y);
        if (len > 4) { float k = 4 / len; x *= k; y *= k; w.Ux *= k; w.Uy *= k; }

        // Extra damping near standstill stops the car rocking on its tyres.
        float calm = 0.08f * Math.Clamp(1 - vref / 4, 0, 1);
        x += calm * sx / p.SlipPeak * 0.5f;
        y += calm * sy / anglePeak;
        // A leaning tyre pulls to the side it leans to. On loose ground it digs its own bed and cares much less.
        y += Spec.CamberThrust * firm * w.Lean / anglePeak * MathF.Min(1, vref / 3);
        len = MathF.Sqrt(x * x + y * y);

        float mu = p.Mu * (1 - w.GripLoss) * (w.Front ? Spec.GripFront : Spec.GripRear)
                   * Math.Clamp(1 - 0.09f * firm * (pressed - 1), 0.72f, 1.06f);
        // Leaning a little into the bend keeps the whole tread on the road; braking and accelerating want the wheel upright.
        float sideways = len > 1e-4f ? y * y / (len * len) : 0, best = Spec.CamberBest * MathF.PI / 180, off = w.Lean * MathF.Sign(y) - best;
        mu *= 1 - MathF.Min(0.3f, Spec.CamberLoss * 32.8f * firm * (sideways * off * off + (1 - sideways) * 0.5f * w.Lean * w.Lean));
        mu *= 1 + (Spec.SideGrip[w.Front ? 0 : 1] - 1) * sideways;
        // curve(len)/len, with curve(1) = 1 at the peak, then easing down to the sliding share
        float bell = 2 / (1 + len * len);
        float g = len <= 1 ? bell : (p.Slide + (1 - p.Slide) * bell * len) / len;
        float f = mu * w.Load * g;
        w.SlipForce = f * x;
        w.ForceX += f * x;
        // Strictly, a wheel that spins or locks holds next to nothing sideways, and the tail whips round. Here that loss ends at a certain slip under power and on the
        // handbrake (not on the foot brake, whose balance would mean nothing then), and sliding sideways the rear tyres hold on a little more, as they do where they
        // dig into gravel. With the foot brake on top of the handbrake they let go a little further. So slides come gently and wait for the driver. See SlideGrip.
        float along = MathF.Min(MathF.Abs(x), x * w.Vx > 0 ? Spec.SlideGrip[0] : !w.Front && _handbrake > 0.05f ? MathF.Max(Spec.SlideGrip[1], MathF.Min(Spec.SlideGrip[1] + HandFoot * _foot, 1 + 0.38f * (1 - firm))) : 99), away = MathF.Sqrt(along * along + y * y), rest = p.Slide + (w.Front ? 0 : Spec.SlideGrip[2]), hill = 2 / (1 + away * away);
        w.ForceY += mu * w.Load * (away <= 1 ? hill : (rest + (1 - rest) * hill * away) / away) * y;
        w.SlipX = x;
        w.SlipY = y;
        w.SlideSpeed = MathF.Sqrt(sx * sx + sy * sy);
    }
}
