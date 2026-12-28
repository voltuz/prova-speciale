using System.Text.Json;

namespace RallySim;

/// <summary>Everything that describes a car. Loaded from game/data/*.json, SI units unless named otherwise.</summary>
public sealed class CarSpec
{
    public string Name { get; set; } = "";
    public float Mass { get; set; }
    public float FrontWeight { get; set; }
    public float CgHeight { get; set; }
    public float InertiaPitch { get; set; }
    public float InertiaYaw { get; set; }
    public float InertiaRoll { get; set; }
    public float Wheelbase { get; set; }
    public float TrackFront { get; set; }
    public float TrackRear { get; set; }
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
    public float RollCentreFront { get; set; }
    public float RollCentreRear { get; set; }
    public float GripFront { get; set; }
    public float GripRear { get; set; }
    /// <summary>Rear cornering stiffness relative to the front. Above 1 keeps the car stable at speed.</summary>
    public float StiffRear { get; set; }
    public float MaxSteerDeg { get; set; }
    public float SteerTurns { get; set; }
    public float BrakeFront { get; set; }
    public float BrakeRear { get; set; }
    public float Handbrake { get; set; }
    public float[][] Torque { get; set; } = [];
    public float IdleRpm { get; set; }
    public float LimiterRpm { get; set; }
    public float ShiftUpRpm { get; set; }
    public float EngineInertia { get; set; }
    public float ClutchTorque { get; set; }
    public float[] Gears { get; set; } = [];
    public float Reverse { get; set; }
    public float DropGear { get; set; }
    public float FinalDrive { get; set; }
    public float DriveEfficiency { get; set; }
    public float DiffPreload { get; set; }
    public float DiffLock { get; set; }
    public float DragArea { get; set; }
    public float DownforceFront { get; set; }
    public float DownforceRear { get; set; }

    public float MaxSteer => MaxSteerDeg * MathF.PI / 180f;

    /// <summary>Total reduction from engine to wheel. Negative in reverse, zero in neutral.</summary>
    public float Ratio(int gear) =>
        gear == 0 ? 0 : (gear < 0 ? -Reverse : Gears[gear - 1]) * DropGear * FinalDrive;

    public float TorqueAt(float rpm)
    {
        var t = Torque;
        if (rpm <= t[0][0]) return t[0][1];
        for (int i = 1; i < t.Length; i++)
            if (rpm <= t[i][0])
                return t[i - 1][1] + (t[i][1] - t[i - 1][1]) * (rpm - t[i - 1][0]) / (t[i][0] - t[i - 1][0]);
        return t[^1][1];
    }

    public static CarSpec Parse(string json)
    {
        // UnmappedMemberHandling catches typos in the data file instead of silently ignoring them.
        var spec = JsonSerializer.Deserialize<CarSpec>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        }) ?? throw new InvalidDataException("Empty car file");
        if (spec.Mass <= 0 || spec.Wheelbase <= 0 || spec.WheelRadius <= 0 || spec.Gears.Length == 0 || spec.Torque.Length < 2)
            throw new InvalidDataException($"Car file '{spec.Name}' is missing required values");
        return spec;
    }
}
