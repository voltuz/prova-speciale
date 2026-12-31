using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The lamps of a car: two beams on the road, glowing glass, glare for whoever looks into them, and the red ones at the back.
/// Off, dipped (anabbaglianti) or full beam (abbaglianti). When it gets dark they go to full beam by themselves, until the driver decides otherwise.
/// </summary>
public partial class CarLights : Node3D
{
    /// <summary>Everything that belongs to the car is on this layer, which its own lamps leave out.</summary>
    const uint Own = 2;
    readonly CarInfo _car; readonly CarModel _model;
    readonly SpotLight3D _near, _far; readonly OmniLight3D _back;
    readonly ShaderMaterial _glare, _outer, _red;
    int? _byHand; bool _dark;
    public const int Off = 0, Dipped = 1, Full = 2;
    public int Mode { get; private set; }
    public bool On => Mode != Off;

    public CarLights(CarInfo car, CarSpec spec, CarModel model)
    {
        _car = car; _model = model; Position = CarModel.Origin(spec);
        var middle = car.Lamps.Aggregate(Vector3.Zero, (s, l) => s + l) / car.Lamps.Length;
        // Wide and near for the verges and the next bend, narrow and far for the straight.
        _near = Beam(middle, 40, 75, 26, -4.5f, Pattern(0.95f, 0.62f)); _far = Beam(middle, 15, 210, 80, -1.0f, Pattern(0.85f, 0.75f));
        AddChild(_back = new OmniLight3D { Position = car.TailLamp with { X = 0, Z = car.TailLamp.Z + 0.5f }, OmniRange = 9, OmniAttenuation = 1.2f, LightColor = new Color("ff2a14"), LightCullMask = ~Own, Visible = false });
        _glare = Halo(new Color("fff0d0"), 6); _outer = Halo(new Color("fff0d0"), 6); _red = Halo(new Color("ff2010"), 2);
        foreach (var l in car.Lamps) foreach (int s in l.X > 0.01f ? new[] { -1, 1 } : [1]) Glare(l.X >= car.Dipped ? _outer : _glare, new(l.X * s, l.Y, l.Z), 0.55f, false);
        foreach (var l in car.Spots) foreach (int s in new[] { -1, 1 }) Glare(_glare, l with { X = l.X * s }, 0.55f, false);
        foreach (int s in new[] { -1, 1 }) Glare(_red, car.TailLamp with { X = car.TailLamp.X * s }, 0.32f, true);
    }

    SpotLight3D Beam(Vector3 at, float angle, float range, float energy, float dip, Texture2D pattern)
    {
        var light = new SpotLight3D
        {
            Position = at + Vector3.Forward * 0.12f, RotationDegrees = new(dip, 0, 0), SpotAngle = angle, SpotRange = range, SpotAttenuation = 1.0f, SpotAngleAttenuation = 0.6f, LightEnergy = energy, LightColor = new Color("fff1d6"),
            ShadowEnabled = true, ShadowBias = 0.25f, LightCullMask = ~Own, ShadowCasterMask = ~Own, LightProjector = pattern, Visible = false,
        };
        AddChild(light); return light;
    }

    /// <summary>What the glass in front of the bulb makes of the light: a flat, wide spot with a bright middle and uneven edges.</summary>
    static ImageTexture Pattern(float wide, float high)
    {
        const int N = 128; var img = Image.CreateEmpty(N, N, false, Image.Format.Rgb8);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(u * u / (wide * wide) + v * v / (high * high));
                float l = 0.55f * Mathf.SmoothStep(1, 0.35f, r) + 0.45f * Mathf.Exp(-r * r * 7); l *= 0.93f + 0.07f * Mathf.Sin(u * 38); // ribs in the glass
                l = Mathf.Pow(Mathf.Clamp(l, 0, 1), 1 / 2.2f); img.SetPixel(x, y, new Color(l, l * 0.99f, l * 0.96f));
            }
        return ImageTexture.CreateFromImage(img);
    }

    static ShaderMaterial Halo(Color colour, float beam)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/halo.gdshader") }; m.SetShaderParameter("colour", colour); m.SetShaderParameter("beam", beam); m.SetShaderParameter("strength", 0f); return m;
    }

    void Glare(Material mat, Vector3 at, float size, bool back) => AddChild(new MeshInstance3D
    {
        Mesh = new QuadMesh { Size = Vector2.One, Material = mat }, Position = at, Scale = Vector3.One * size, RotationDegrees = new(0, back ? 180 : 0, 0), Layers = Own, ExtraCullMargin = 4,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    });

    /// <summary>Marks parts as the car's own, so its headlights don't shine on them from inside.</summary>
    public static void Claim(Node part)
    {
        if (part is VisualInstance3D v and not Light3D) v.Layers = Own;
        foreach (var n in part.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) if (n is not Light3D) n.Layers = Own;
    }

    /// <summary>The driver's switch: off, dipped, full beam and round again. From then on the lamps stay as they are, whatever the hour.</summary>
    public void Switch() => _byHand = (Mode + 1) % 3;
    /// <summary>Back to coming on by themselves.</summary>
    public void Auto() => _byHand = null;

    /// <param name="dark">How dark it is outside, 0 to 1.</param>
    /// <param name="recorded">In a replay: how they were.</param>
    public void Update(float dark, bool brake, int? recorded = null)
    {
        _dark = dark > (_dark ? 0.25f : 0.35f); Mode = recorded ?? _byHand ?? (_dark ? Full : Off);
        _near.Visible = On; _far.Visible = Mode == Full;
        // Dipped lamps point lower and end after some fifty metres: enough for a village, too little for a fast bend.
        _near.SpotRange = Mode == Full ? 75 : 52; _near.RotationDegrees = new(Mode == Full ? -4.5f : -6.5f, 0, 0); _back.Visible = On || brake && dark > 0.05f; _back.LightEnergy = brake ? 0.20f : 0.04f;
        float shine = 0.35f + 0.65f * dark; _glare.SetShaderParameter("strength", Mode == Full ? shine : 0); _outer.SetShaderParameter("strength", Mode == Full ? shine : On ? shine * 0.45f : 0); _red.SetShaderParameter("strength", (brake ? 1 : On ? 0.35f : 0) * Mathf.Max(dark, 0.15f));
        _model.Lamps(Mode, _car.Dipped, brake);
    }
}
