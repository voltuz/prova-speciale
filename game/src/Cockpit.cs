using System.Text.Json;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The cabin seen from the driver's seat, with working gauges, steering wheel and gear lever.</summary>
public partial class Cockpit : Node3D
{
    sealed record Gauge(string Name, float[] At, float Length, float Start, float End, float Min, float Max);
    sealed record Layout(float[] Eye, float[] Wheel, float WheelTilt, float[] Lever, Gauge[] Gauges);

    readonly Layout _layout;
    readonly CarInfo _car;
    readonly Dictionary<string, (Gauge gauge, Node3D needle)> _needles = [];
    readonly Node3D _wheel = new(), _lever;
    readonly Vector3 _origin;
    float _water = 62, _oil = 55, _rpm;

    /// <summary>The driver's eye, relative to the car's centre of gravity.</summary>
    public Vector3 Eye => _origin + V(_layout.Eye);
    static Vector3 V(float[] a) => new(a[0], a[1], a[2]);

    public Cockpit(CarInfo car, CarSpec spec)
    {
        _car = car;
        _layout = JsonSerializer.Deserialize<Layout>(Godot.FileAccess.GetFileAsString($"res://data/{car.Cabin}.json"), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        _origin = CarModel.Origin(spec);
        var dial = Textures.SmoothMaterial($"res://models/{car.Dials}.png");
        Node3D Load(string name) => CarModel.Load(car, name, new() { ["dial"] = dial });

        var cabin = Load(car.Cockpit);
        cabin.Position = _origin;
        AddChild(cabin);

        var column = new Node3D { Position = _origin + V(_layout.Wheel), RotationDegrees = new(_layout.WheelTilt, 0, 0) };
        _wheel.AddChild(Load(car.SteeringWheel));
        column.AddChild(_wheel);
        AddChild(column);

        _lever = Load(car.GearLever);
        _lever.Position = _origin + V(_layout.Lever);
        AddChild(_lever);

        var red = Textures.Material(new Color("ff4a26"));
        var white = Textures.Material(new Color("f4f0e0"));
        foreach (var g in _layout.Gauges)
        {
            float width = g.Name == "rev" ? 0.0042f : 0.0032f;
            var needle = new Node3D { Position = _origin + V(g.At) };
            needle.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(g.Length * 1.15f, width, 0.001f), Material = g.Name == "rev" ? red : white }, Position = new(g.Length * 0.42f, 0, 0) });
            needle.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(width * 2.6f, width * 2.6f, 0.003f), Material = Textures.Material(new Color("202024")) } });
            AddChild(needle);
            _needles[g.Name] = (g, needle);
        }
    }

    void Set(string name, float value)
    {
        if (!_needles.TryGetValue(name, out var gauge)) return; // not every dashboard has every gauge
        var (g, needle) = gauge;
        float t = Mathf.Clamp((value - g.Min) / (g.Max - g.Min), -0.02f, 1.02f);
        needle.RotationDegrees = new(0, 0, Mathf.Lerp(g.Start, g.End, t));
    }

    /// <summary>What the rev counter shows, read back from its needle. For the automatic check.</summary>
    public float ShownRpm { get { var (g, n) = _needles["rev"]; return Mathf.Lerp(g.Min, g.Max, (n.RotationDegrees.Z - g.Start) / (g.End - g.Start)); } }
    public float WheelTurn => -Mathf.RadToDeg(_wheel.Rotation.Z);

    /// <param name="handAngle">Steering wheel angle in radians, positive = right.</param>
    public void Update(float dt, Vehicle car, float speed, float handAngle)
    {
        // Real needles lag a little and settle.
        _rpm += (car.Rpm - _rpm) * (1 - Mathf.Exp(-dt / 0.035f));
        _water = Mathf.MoveToward(_water, 88 + 8 * car.Throttle, dt * 0.5f);
        _oil = Mathf.MoveToward(_oil, 92 + 14 * car.Throttle, dt * 0.35f);
        Set("rev", _rpm);
        Set("speed", speed * 3.6f);
        Set("water", _water);
        Set("oiltemp", _oil);
        Set("oil", 12 + Mathf.Min(_rpm / 5500, 1) * 62 - (_oil - 90) * 0.15f);
        Set("fuel", 0.7f);
        Set("boost", car.Boost * car.Spec.BoostBar);

        _wheel.Rotation = new(0, 0, -handAngle);

        var (x, z) = car.Shifting ? (0, 0) : _car.Gate.GetValueOrDefault(car.Gear);
        var want = new Vector3(z * 0.20f, 0, -x * 0.16f);
        _lever.Rotation = _lever.Rotation.Lerp(want, 1 - Mathf.Exp(-dt / 0.035f));
    }
}
