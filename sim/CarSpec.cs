using System.Text.Json;
using System.Text.Json.Nodes;

namespace RallySim;

/// <summary>Everything that describes a car. Loaded from game/data/*.json, SI units unless named otherwise.</summary>
public sealed class CarSpec
{
    public string Name { get; set; } = "";
    public float Mass { get; set; }
    public float FrontWeight { get; set; }
    /// <summary>Centre of gravity above the ground, including the setup's ride height.</summary>
    public float CgHeight { get; set; }
    public float RideHeight { get; set; }
    public float InertiaPitch { get; set; }
    public float InertiaYaw { get; set; }
    public float InertiaRoll { get; set; }
    public float Wheelbase { get; set; }
    public float TrackFront { get; set; }
    public float TrackRear { get; set; }
    public string Tyre { get; set; } = "";
    public float WidthFront { get; set; }
    public float WidthRear { get; set; }
    public float RelaxX { get; set; }
    public float RelaxY { get; set; }
    public Dictionary<string, float[]> Grip { get; set; } = [];
    public float WheelRadius { get; set; }
    public float WheelInertia { get; set; }
    public float BumpTravel { get; set; }
    public float DroopTravel { get; set; }
    public float SpringFront { get; set; }
    public float SpringRear { get; set; }
    public float BumpFront { get; set; }
    public float BumpRear { get; set; }
    public float ReboundFront { get; set; }
    public float ReboundRear { get; set; }
    public float AntirollFront { get; set; }
    public float AntirollRear { get; set; }
    /// <summary>Where the rods of each axle are fixed. See AxleSpec.</summary>
    public AxleSpec? Front { get; set; }
    public AxleSpec? Rear { get; set; }
    /// <summary>Wheel alignment at rest, degrees. Camber is negative with the top leaning in, toe positive with the front pointing
    /// in, for each wheel.</summary>
    public float CamberFront { get; set; }
    public float CamberRear { get; set; }
    public float ToeFront { get; set; }
    public float ToeRear { get; set; }
    /// <summary>How much lower the hubs sit on their carriers with this setup, m.</summary>
    public float HubDrop { get; set; }
    /// <summary>What leaning does to the tyre: sideways pull as a share of what the same slip angle gives, the lean into the
    /// bend with the most grip in degrees, and the share of grip lost ten degrees away from it.</summary>
    public float CamberThrust { get; set; }
    public float CamberBest { get; set; }
    public float CamberLoss { get; set; }
    public float GripFront { get; set; }
    public float GripRear { get; set; }
    /// <summary>How much harder the front and the rear tyres hold sideways than lengthwise. 1 and 1 is what the rest of the file stands for; more is not
    /// realistic but wanted: the car follows the steering more willingly, and pushes on less if the front has a little more of it than the rear. Brakes,
    /// their balance and the pull of driven wheels stay as they are.</summary>
    public float[] SideGrip { get; set; } = [1, 1];
    /// <summary>What makes slides easy, not realistic but wanted. The first two: wheels under power, and the rear ones on the handbrake, lose sideways grip only up to this much slip lengthwise,
    /// 1 being where their grip peaks; lower is gentler, and the tail comes out less under power or on the handbrake. The third: share of their grip that the rear
    /// tyres keep in a slide on top of what "grip" says. Without the entry a tyre behaves as the books say.</summary>
    public float[] SlideGrip { get; set; } = [99, 99, 0];
    /// <summary>How much stiffer sideways the rear axle is than the front one apart from the width and load of its tyres, which are worked
    /// out and must not be counted here again: mostly the give in rack, column and joints, which only the front has.</summary>
    public float StiffRear { get; set; }
    public float MaxSteerDeg { get; set; }
    public float SteerTurns { get; set; }
    /// <summary>Share of the steering effort that a power steering pump takes off the driver's hands, 0 to 1.</summary>
    public float PowerSteering { get; set; }
    /// <summary>Time in which a blow to the wheels reaches the driver's hands, s: rack, column and rim give and have weight, and the oil
    /// of a power steering swallows most of it.</summary>
    public float SteerLag { get; set; } = 0.012f;
    public float BrakeFront { get; set; }
    public float BrakeRear { get; set; }
    public float Handbrake { get; set; }
    /// <summary>Share of the lever's travel that only takes up the slack of a cable. 0 for a hydraulic one.</summary>
    public float HandbrakeSlack { get; set; }
    /// <summary>How the force grows over the rest of the travel. 1 = evenly, higher = most of it comes at the end.</summary>
    public float HandbrakeCurve { get; set; } = 1;
    /// <summary>Time a cable needs to stretch and pass the pull on, s.</summary>
    public float HandbrakeLag { get; set; }
    public float[][] Torque { get; set; } = [];
    public float IdleRpm { get; set; }
    public float LimiterRpm { get; set; }
    public float ShiftUpRpm { get; set; }
    public float EngineInertia { get; set; }
    /// <summary>Friction and pumping of the engine against those of one with two to two and a half litres. A smaller one holds the car back less.</summary>
    public float EngineDrag { get; set; } = 1;
    public float ClutchTorque { get; set; }
    public float[] Gears { get; set; } = [];
    public float Reverse { get; set; }
    /// <summary>Time one change of gear takes, s: half of it until the new gear is in.</summary>
    public float ShiftTime { get; set; } = 0.16f;
    public float DropGear { get; set; }
    public float FinalDrive { get; set; }
    public float DriveEfficiency { get; set; }
    /// <summary>Rear differential. For rear-wheel drive the only one.</summary>
    public float DiffPreload { get; set; }
    public float DiffLock { get; set; }

    /// <summary>Share of the torque that goes to the front: 0 is rear-wheel drive, 1 front-wheel drive, between them a centre differential.</summary>
    public float FrontShare { get; set; }
    public float FrontDiffPreload { get; set; }
    public float FrontDiffLock { get; set; }
    /// <summary>What holds the centre differential together: a constant torque, and one that grows with the difference in
    /// speed between the axles, Nm per rad/s, as in a viscous coupling.</summary>
    public float CentrePreload { get; set; }
    public float CentreViscous { get; set; }
    /// <summary>Share of that left while the handbrake is pulled, so the rear wheels can lock.</summary>
    public float CentreHandbrake { get; set; } = 1;
    public bool AllWheelDrive => FrontShare is > 0 and < 1;
    public bool FrontWheelDrive => FrontShare >= 1;
    /// <summary>The engine turns the front wheels, alone or together with the rear ones.</summary>
    public bool DrivesFront => FrontShare > 0;
    /// <summary>Differentials that a computer presses together with oil: Nm added at full throttle, and at full braking. Empty = none.</summary>
    public float[] ActiveCentre { get; set; } = [];
    public float[] ActiveFront { get; set; } = [];
    public float[] ActiveRear { get; set; } = [];
    /// <summary>Share of that which it lets go when the front wheels are turned far, so the car follows them.</summary>
    public float ActiveSteer { get; set; }
    /// <summary>Time the oil needs to follow the pedals, s.</summary>
    public float ActiveLag { get; set; }
    public bool ActiveDiffs => ActiveCentre.Length + ActiveFront.Length + ActiveRear.Length > 0;

    /// <summary>Torque without boost. When given, the engine has a turbo and "torque" is what it makes at full boost.</summary>
    public float[][] TorqueOffBoost { get; set; } = [];
    /// <summary>The turbo starts to push at the first engine speed and gives full boost from the second.</summary>
    public float[] SpoolRpm { get; set; } = [];
    /// <summary>Seconds to build most of the boost at the second of those speeds. Longer below, shorter above.</summary>
    public float SpoolTime { get; set; }
    public float SpoolDown { get; set; }
    /// <summary>Full boost in bar, for the gauge.</summary>
    public float BoostBar { get; set; }
    public bool Turbo => TorqueOffBoost.Length > 0;
    /// <summary>Anti-lag: fuel burns in the exhaust while the throttle is shut and keeps the turbo spinning. The share of boost it holds,
    /// 0 = none; the engine speed from which it works; and the share of engine braking it takes away.</summary>
    public float AntiLag { get; set; }
    public float AntiLagRpm { get; set; }
    public float AntiLagPush { get; set; }

    /// <summary>Which engine to synthesise: "V6", "I4 na", "I4 twin cam", "I4 kit", "I4 turbo" or "B4 turbo".</summary>
    public string Engine { get; set; } = "V6";
    /// <summary>Teeth of the driving gear for each speed, for the gear whine. The second is the pair behind them.</summary>
    public int[] GearTeeth { get; set; } = [];
    public int DropTeeth { get; set; }
    public float DragArea { get; set; }
    public float DownforceFront { get; set; }
    public float DownforceRear { get; set; }

    public float MaxSteer => MaxSteerDeg * MathF.PI / 180f;

    TyreGrip[] _grip = [];
    /// <summary>What the fitted tyres can do on a surface.</summary>
    public TyreGrip On(Surface s) => _grip[(int)s];

    /// <summary>Total reduction from engine to wheel. Negative in reverse, zero in neutral.</summary>
    public float Ratio(int gear) =>
        gear == 0 ? 0 : (gear < 0 ? -Reverse : Gears[gear - 1]) * DropGear * FinalDrive;

    public float PeakTorque { get; private set; }
    public float TorqueAt(float rpm) => Along(Torque, rpm);
    /// <summary>Torque at full throttle with this much boost, 0 to 1.</summary>
    public float TorqueAt(float rpm, float boost) { float low = Along(TorqueOffBoost, rpm); return low + (Along(Torque, rpm) - low) * boost; }

    static float Along(float[][] t, float rpm)
    {
        if (rpm <= t[0][0]) return t[0][1];
        for (int i = 1; i < t.Length; i++)
            if (rpm <= t[i][0])
                return t[i - 1][1] + (t[i][1] - t[i - 1][1]) * (rpm - t[i - 1][0]) / (t[i][0] - t[i - 1][0]);
        return t[^1][1];
    }

    static readonly JsonDocumentOptions Relaxed = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static string[] SetupNames(string json) =>
        JsonNode.Parse(json, null, Relaxed)?["setups"]?.AsObject().Select(p => p.Key).ToArray() ?? [];

    /// <param name="setup">Name of an entry under "setups", whose values are laid over the base car.</param>
    public static CarSpec Parse(string json, string? setup = null)
    {
        var root = JsonNode.Parse(json, null, Relaxed)?.AsObject() ?? throw new InvalidDataException("Empty car file");
        var setups = root["setups"]?.AsObject();
        root.Remove("setups");
        if (setup != null)
        {
            var chosen = setups?[setup]?.AsObject() ?? throw new InvalidDataException($"No setup called '{setup}'");
            foreach (var (key, value) in chosen) root[key] = value?.DeepClone();
        }
        // UnmappedMemberHandling catches typos in the data file instead of silently ignoring them.
        var spec = JsonSerializer.Deserialize<CarSpec>(root, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        }) ?? throw new InvalidDataException("Empty car file");
        if (spec.Mass <= 0 || spec.Wheelbase <= 0 || spec.WheelRadius <= 0 || spec.Gears.Length == 0 || spec.Torque.Length < 2)
            throw new InvalidDataException($"Car file '{spec.Name}' is missing required values");
        if (spec.Turbo && (spec.TorqueOffBoost.Length < 2 || spec.SpoolRpm.Length != 2 || spec.SpoolTime <= 0 || spec.SpoolDown <= 0))
            throw new InvalidDataException($"Car file '{spec.Name}' has a turbo but not all of its values");
        if (new[] { spec.ActiveCentre, spec.ActiveFront, spec.ActiveRear }.Any(a => a.Length is not (0 or 2)) || spec.ActiveDiffs && (spec.ActiveLag <= 0 || !spec.AllWheelDrive))
            throw new InvalidDataException($"Car file '{spec.Name}': active differentials need four-wheel drive, two values each and activeLag");
        if (spec.FrontShare is < 0 or > 1 || spec.FrontWheelDrive && spec.CentrePreload + spec.CentreViscous + spec.DiffPreload + spec.DiffLock > 0)
            throw new InvalidDataException($"Car file '{spec.Name}': with front-wheel drive nothing may hold the rear wheels together or to the front ones");
        if (spec.AntiLag > 0 && (!spec.Turbo || spec.AntiLagRpm <= 0)) throw new InvalidDataException($"Car file '{spec.Name}': anti-lag needs a turbo and antiLagRpm");
        if (spec.SideGrip.Length != 2) throw new InvalidDataException($"Car file '{spec.Name}': sideGrip needs two values, front and rear");
        if (spec.SlideGrip.Length != 3 || spec.SlideGrip[0] <= 0 || spec.SlideGrip[1] <= 0) throw new InvalidDataException($"Car file '{spec.Name}': slideGrip needs three values, under power, on the handbrake, and what the rear keeps");
        if (spec.GearTeeth.Length != spec.Gears.Length) throw new InvalidDataException($"Car file '{spec.Name}' needs one gearTeeth value per gear");
        if (spec.Front == null || spec.Rear == null) throw new InvalidDataException($"Car file '{spec.Name}' needs the pivots of both axles, front and rear");
        spec.PeakTorque = spec.Torque.Max(t => t[1]);
        spec._grip = Enum.GetValues<Surface>().Select(s =>
            spec.Grip.TryGetValue(s.ToString().ToLowerInvariant(), out var g) && g.Length == 4
                ? new TyreGrip(g[0], g[1], g[2], g[3])
                : throw new InvalidDataException($"Car file '{spec.Name}' has no valid grip values for {s}")).ToArray();
        spec.CgHeight += spec.RideHeight;
        return spec;
    }
}
