using System.Text.Json;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The cabin seen from the driver's seat, with working gauges, steering wheel and gear lever.</summary>
public partial class Cockpit : Node3D
{
    sealed record Gauge(string Name, float[] At, float Length, float Start, float End, float Min, float Max);
    sealed record Layout(float[] Eye, float[] Wheel, float WheelTilt, float[] Lever, Gauge[] Gauges, Display? Display = null, float BarsAt = 0, float[]? BarsLean = null, Bar[]? Bars = null);
    /// <summary>A row of fields on a screen that light up one after the other between two values. Each has its corners as x and y: top left, top right, bottom left, bottom right.</summary>
    sealed record Bar(string Name, float From, float To, float[][] Quads, string? Colour = null);
    /// <summary>A digital display: an arc that fills with the revs, and the speed, given by its lower right corner.</summary>
    sealed record Display(float[] Centre, float Rx, float Ry, float Inner, float Start, float End, float Max, float[] Speed, float Digit);

    readonly Layout _layout;
    readonly CarInfo _car;
    readonly Dictionary<string, (Gauge gauge, Node3D needle)> _needles = [];
    readonly Node3D _wheel = new(), _lever;
    readonly Vector3 _origin;
    readonly ShaderMaterial[] _dash; // glows with the headlights
    readonly OmniLight3D _glow;
    float _water = 62, _oil = 55, _rpm, _pulled;
    int _gear, _pull;

    /// <summary>The driver's eye, relative to the car's centre of gravity.</summary>
    public Vector3 Eye => _origin + V(_layout.Eye);
    /// <summary>The eye of the view close to the instruments.</summary>
    public Vector3 Close => _origin + _car.CloseEye;
    /// <summary>That view has no steering wheel, or there would be nothing but the wheel to see.</summary>
    public bool WheelOff { set => _wheel.Visible = !value; }
    public bool WheelShown => _wheel.Visible;
    static Vector3 V(float[] a) => new(a[0], a[1], a[2]);

    public Cockpit(CarInfo car, CarSpec spec)
    {
        _car = car;
        _layout = JsonSerializer.Deserialize<Layout>(Godot.FileAccess.GetFileAsString($"res://data/{car.Cabin}.json"), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        _origin = CarModel.Origin(spec);
        var dial = Textures.SmoothMaterial($"res://models/{car.Dials}.png");
        var still = Textures.SmoothMaterial($"res://models/{car.Dials}.png"); // the same picture where it doesn't glow, such as carbon fibre
        Node3D Load(string name) => CarModel.Load(car, name, new() { ["dial"] = dial, ["weave"] = still });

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
        if (_layout.Display is { } display) BuildDisplay(display);
        foreach (var bar in _layout.Bars ?? []) BuildBar(bar);
        _dash = [dial, red, white];
        // A little of the light from the dials falls on the wheel and the driver's side.
        AddChild(_glow = new OmniLight3D { Position = _origin + V(_layout.Wheel) + new Vector3(0, 0.16f, 0.02f), OmniRange = 0.9f, LightEnergy = 0.025f, LightColor = new Color("ffc98a"), LightCullMask = 2, Visible = false });
        VisibilityChanged += () => _refresh = 0; // nothing left over from the last time the driver's view was open
    }

    /// <summary>Lights behind the dials, together with the headlights.</summary>
    public void Lamps(bool on)
    {
        if (on == _glow.Visible) return;
        _glow.Visible = on; foreach (var m in _dash) m.SetShaderParameter("shine", on ? 0.55f : 0);
    }

    // --- Digital display ---

    const int Steps = 45; // 200 rpm each on a scale to 9000
    MeshInstance3D[] _arc = [], _speed = [];
    int _lit = -1;
    double _refresh;

    // Glows by itself, and without the wobble of everything else: bars of one or two pixels would come and go.
    static StandardMaterial3D Glow(string colour) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(colour), DisableFog = true };
    MeshInstance3D Lamp(Vector3[] q, Material mat)
    {
        var b = new MeshBuffer(); b.Quad(q[0], q[1], q[2], q[3], Colors.White, Vector3.Back);
        var n = new MeshInstance3D { Mesh = b.Mesh(mat), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(n); return n;
    }

    // --- A screen of bars ---

    readonly Dictionary<string, (Bar bar, MeshInstance3D[] lamps)> _bars = [];
    void BuildBar(Bar bar)
    {
        // A screen that leans back: the height where it stands at BarsAt, and how far it goes back per metre.
        var mat = Glow(bar.Colour ?? (bar.Name == "shift" ? "ff5a3a" : "35c4bb")); Vector3 At(float x, float y) => _origin + new Vector3(x, y, _layout.BarsAt - (_layout.BarsLean is { } lean ? (y - lean[0]) * lean[1] : 0));
        _bars[bar.Name] = (bar, [.. bar.Quads.Select(q => Lamp([At(q[0], q[1]), At(q[2], q[3]), At(q[4], q[5]), At(q[6], q[7])], mat))]);
    }

    void BuildDisplay(Display d)
    {
        var amber = Glow("ffb63c"); var red = Glow("ff4a2a"); var c = _origin + V(d.Centre);
        Vector3 On(float share, float r) { float a = Mathf.DegToRad(Mathf.Lerp(d.Start, d.End, share)); return c + new Vector3(d.Rx * r * Mathf.Cos(a), d.Ry * r * Mathf.Sin(a), 0); }
        _arc = [.. Enumerable.Range(0, Steps).Select(i => { float a = (float)i / Steps, b = (i + 1f) / Steps; return Lamp([On(a, 0.985f), On(b, 0.985f), On(a, d.Inner + 0.015f), On(b, d.Inner + 0.015f)], i * d.Max / Steps >= 6990 ? red : amber); })];
        // Seven bars per figure: top, upper left, upper right, middle, lower left, lower right, bottom.
        MeshInstance3D[] Number(float[] corner)
        {
            float h = d.Digit, w = h * 0.55f, t = h * 0.15f; var list = new List<MeshInstance3D>();
            for (int k = 0; k < 3; k++)
            {
                var o = _origin + V(corner) + new Vector3(-(3 - k) * w * 1.38f + w * 0.38f, 0, 0);
                void Bar(float x0, float y0, float x1, float y1) => list.Add(Lamp([o + new Vector3(x0, y0, 0), o + new Vector3(x1, y0, 0), o + new Vector3(x0, y1, 0), o + new Vector3(x1, y1, 0)], amber));
                Bar(t, h - t, w - t, h); Bar(0, h / 2, t, h - t / 2); Bar(w - t, h / 2, w, h - t / 2); Bar(t, h / 2 - t / 2, w - t, h / 2 + t / 2); Bar(0, t / 2, t, h / 2); Bar(w - t, t / 2, w, h / 2); Bar(t, 0, w - t, t);
            }
            return [.. list];
        }
        _speed = Number(d.Speed);
    }

    static readonly byte[] Figures = [0b1110111, 0b0100100, 0b1011101, 0b1101101, 0b0101110, 0b1101011, 0b1111011, 0b0100101, 0b1111111, 0b1101111]; // lowest bit is the top bar
    static void Write(MeshInstance3D[] bars, int value)
    {
        value = Math.Clamp(value, 0, 999);
        for (int k = 0; k < 3; k++)
        {
            int place = k == 0 ? 100 : k == 1 ? 10 : 1; int bits = value < place && place > 1 ? 0 : Figures[value / place % 10];
            for (int b = 0; b < 7; b++) bars[k * 7 + b].Visible = (bits >> b & 1) == 1;
        }
    }

    void Light(float dt, float speed)
    {
        if (_layout.Display is not { } d) return;
        int lit = Mathf.Clamp(Mathf.RoundToInt(_rpm / d.Max * Steps), 0, Steps);
        if (lit != _lit) { for (int i = 0; i < Steps; i++) _arc[i].Visible = i < lit; _lit = lit; }
        if ((_refresh -= dt) > 0) return; // figures that change every frame can't be read
        _refresh = 0.12; ShownSpeed = Mathf.RoundToInt(speed * 3.6f); Write(_speed, ShownSpeed);
    }

    void Set(string name, float value)
    {
        if (_bars.TryGetValue(name, out var row)) { int lit = Mathf.Clamp(Mathf.RoundToInt((value - row.bar.From) / (row.bar.To - row.bar.From) * row.lamps.Length), 0, row.lamps.Length); for (int i = 0; i < row.lamps.Length; i++) row.lamps[i].Visible = i < lit; return; }
        if (!_needles.TryGetValue(name, out var gauge)) return; // not every dashboard has every gauge
        var (g, needle) = gauge;
        float t = Mathf.Clamp((value - g.Min) / (g.Max - g.Min), -0.02f, 1.02f);
        needle.RotationDegrees = new(0, 0, Mathf.Lerp(g.Start, g.End, t));
    }

    /// <summary>What the rev counter shows, read back from its needle or its lit segments. For the automatic check. Below the
    /// start of a screen's scale nothing is lit, which is right.</summary>
    public float ShownRpm { get { if (_bars.TryGetValue("rev", out var row)) { int lit = row.lamps.Count(l => l.Visible); return lit == 0 ? Math.Min(_rpm, row.bar.From) : Mathf.Lerp(row.bar.From, row.bar.To, (float)lit / row.lamps.Length); } if (_layout.Display is { } d) return Math.Max(_lit, 0) * d.Max / Steps; var (g, n) = _needles["rev"]; return Mathf.Lerp(g.Min, g.Max, (n.RotationDegrees.Z - g.Start) / (g.End - g.Start)); } }
    /// <summary>Speed on the digital display, or -1 without one.</summary>
    public int ShownSpeed { get; private set; } = -1;
    public float WheelTurn => -Mathf.RadToDeg(_wheel.Rotation.Z);

    /// <param name="handAngle">Steering wheel angle in radians, positive = right.</param>
    public void Update(float dt, Vehicle car, float speed, float handAngle)
    {
        // Real needles lag a little and settle.
        _rpm += (car.Rpm - _rpm) * (1 - Mathf.Exp(-dt / 0.035f));
        _water = Mathf.MoveToward(_water, 88 + 8 * car.Throttle, dt * 0.5f);
        _oil = Mathf.MoveToward(_oil, 92 + 14 * car.Throttle, dt * 0.35f);
        Set("rev", _rpm); Set("shift", _rpm);
        Set("speed", speed * 3.6f);
        Set("water", _water);
        Set("oiltemp", _oil);
        Set("oil", 12 + Mathf.Min(_rpm / 5500, 1) * 62 - (_oil - 90) * 0.15f);
        Set("fuel", 0.7f);
        Set("boost", car.Boost * car.Spec.BoostBar);
        Light(dt, speed);

        _wheel.Rotation = new(0, 0, -handAngle);

        var (x, z) = car.Shifting ? (0, 0) : _car.Gate.GetValueOrDefault(car.Gear);
        var want = new Vector3(z * 0.20f, 0, -x * 0.16f);
        if (_car.Sequential)
        {
            // One lever, one way for each direction: pulled for the next gear, pushed for the one below, and back in the middle at once.
            if (car.Gear != _gear) { _pull = car.Gear > _gear ? 1 : -1; _pulled = 0.11f; _gear = car.Gear; }
            want = new Vector3(_pulled > 0 ? _pull * 0.11f : 0, 0, 0); _pulled -= dt;
        }
        _lever.Rotation = _lever.Rotation.Lerp(want, 1 - Mathf.Exp(-dt / 0.035f));
    }
}
