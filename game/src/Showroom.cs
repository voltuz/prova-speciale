using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The dim garage behind the main menu, with the car on a slow turntable. Nothing here is simulated.</summary>
public partial class Showroom : Node3D
{
    readonly Node3D _table = new();
    readonly Camera3D _camera = new() { Fov = 34, Near = 0.1f, Far = 60 };
    Node3D? _car;
    public string Setup { get; private set; } = "";
    public CarInfo? Car { get; private set; }

    public override void _Ready()
    {
        AddChild(new OmniLight3D { Position = new(1.5f, 4.2f, 2.5f), OmniRange = 13, LightEnergy = 2.2f, LightColor = new Color("ffeccc") });
        AddChild(new OmniLight3D { Position = new(-4.5f, 2.6f, -2.5f), OmniRange = 9, LightEnergy = 1.0f, LightColor = new Color("8fb4ff") });
        var b = new MeshBuffer(); Color far = new("101114");

        // Floor in rings: the light falls off towards the walls. Painted, because light is only worked out at the corners.
        float[] rings = [0, 1.2f, 2.75f, 2.9f, 3.6f, 4.6f, 6, 8, 11];
        for (int r = 0; r + 1 < rings.Length; r++)
            for (int s = 0; s < 40; s++)
            {
                Vector3 P(float d, int k) => new(Mathf.Cos(Mathf.Tau * k / 40) * d, 0, Mathf.Sin(Mathf.Tau * k / 40) * d);
                Color c = r < 2 ? new Color("4b4e55") : r == 2 ? new Color("b8962c") : new Color("3a3c42").Lerp(far, Mathf.Clamp((rings[r] - 2.9f) / 5, 0, 1));
                if (r is not 2 && s % 2 == 0) c = c.Lightened(0.015f);
                b.Quad(P(rings[r], s), P(rings[r], s + 1), P(rings[r + 1], s), P(rings[r + 1], s + 1), c, Vector3.Up);
            }

        // Back wall with a roller door, a bench, tyres and a few cans.
        const float Wall = -5.2f;
        for (int i = -7; i < 7; i++) b.Quad(new(i * 1.2f, 0, Wall), new(i * 1.2f + 1.2f, 0, Wall), new(i * 1.2f, 4.5f, Wall), new(i * 1.2f + 1.2f, 4.5f, Wall), new Color("33363d").Darkened(Mathf.Abs(i + 0.5f) * 0.05f), Vector3.Back);
        for (int i = 0; i < 12; i++) b.Box(new Transform3D(Basis.Identity, new(1.6f, 0.13f + i * 0.25f, Wall + 0.06f)), new(3.6f, 0.21f, 0.08f), i % 2 == 0 ? new Color("50555f") : new Color("484d56"));
        foreach (float x in new[] { -0.3f, 3.5f }) b.Box(new Transform3D(Basis.Identity, new(x, 1.55f, Wall + 0.08f)), new(0.14f, 3.1f, 0.16f), new Color("8c2f22"));
        b.Box(new Transform3D(Basis.Identity, new(-3.4f, 0.9f, Wall + 0.5f)), new(3.0f, 0.08f, 0.8f), new Color("6b4c30"));
        foreach (float x in new[] { -4.8f, -2.0f }) b.Box(new Transform3D(Basis.Identity, new(x, 0.43f, Wall + 0.5f)), new(0.1f, 0.86f, 0.7f), new Color("3d3f45"));
        b.Box(new Transform3D(Basis.Identity, new(-3.0f, 1.12f, Wall + 0.5f)), new(0.7f, 0.36f, 0.4f), new Color("a32a20"));
        foreach (var (x, c) in new[] { (-4.3f, "1f7a4a"), (-4.05f, "d8d4c4"), (-2.2f, "c79a22") }) b.Cone(new Transform3D(Basis.Identity, new(x, 0.94f, Wall + 0.45f)), 0, 0.26f, 0.09f, 0.09f, 8, new Color(c).Darkened(0.2f), new Color(c));
        foreach (var (x, n) in new[] { (4.5f, 4), (5.3f, 3) })
            for (int i = 0; i < n; i++) { b.Cone(new Transform3D(Basis.Identity, new(x, i * 0.27f, Wall + 0.75f)), 0.02f, 0.25f, 0.36f, 0.36f, 12, new Color("1a1a1d"), new Color("26262a")); b.Cone(new Transform3D(Basis.Identity, new(x, i * 0.27f, Wall + 0.75f)), 0.25f, 0.26f, 0.36f, 0.18f, 12, new Color("222226"), new Color("2c2c31")); }
        AddChild(new MeshInstance3D { Mesh = b.Mesh(Textures.Plain) });

        AddChild(_table);
        _table.RotationDegrees = new(0, 145, 0); // starts with the nose towards you
        AddChild(_camera);
        _camera.LookAtFromPosition(new(0, 1.55f, 8.2f), new(0, 0.75f, 0), Vector3.Up);
        _camera.HOffset = -1.15f; // leaves room for the menu on the left
        _camera.MakeCurrent();
    }

    /// <summary>Puts the car on the turntable with these tyres and ride height.</summary>
    public void Fit(CarInfo info, string setup)
    {
        if (setup == Setup && info == Car) return;
        Setup = setup; Car = info; _car?.QueueFree();
        var spec = CarSpec.Parse(info.Data, setup); var sim = new Vehicle(spec); sim.Reset();
        _car = new CarModel(info, spec);
        for (int i = 0; i < 4; i++) { var wheel = CarModel.Wheel(info, spec, i < 2, i % 2 == 0); var h = sim.HubPosition(i); wheel.Position = new(h.X, h.Y, h.Z); _car.AddChild(wheel); }
        _car.Position = new(0, spec.WheelRadius - sim.HubPosition(0).Y, info.Boxes[0].back * -1); // turns about its middle
        _table.AddChild(_car);
    }

    public override void _Process(double delta) => _table.RotateY((float)delta * 0.22f);
}
