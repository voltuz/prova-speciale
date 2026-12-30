using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The garage behind the main menu. Every car has its own bay with a slow turntable; the camera glides to the chosen one and
/// the lamps over the others go dim. Nothing here is simulated.
/// </summary>
public partial class Showroom : Node3D
{
    /// <summary>Home shows the car between the panels, Car a little closer, Far stands back for screens that cover it, Show is the showroom: see Look.</summary>
    public enum Shot { Home, Car, Far, Show }
    public Shot View = Shot.Home;

    const float Bay = 7.2f, Wall = -5.2f;
    readonly Node3D[] _tables = new Node3D[Cars.All.Length]; readonly Node3D?[] _models = new Node3D?[Cars.All.Length]; readonly string[] _setups = new string[Cars.All.Length];
    readonly OmniLight3D[] _lamps = new OmniLight3D[Cars.All.Length];
    readonly Camera3D _camera = new() { Fov = 34, Near = 0.1f, Far = 80 };
    float _x, _back = 9.4f, _aim = 0.42f; bool _placed;
    // --- The showroom: one car alive, seen from where the player likes ---
    public sealed record Spot(string Name, float Turn, float Back, float Lift, Vector3 At);
    /// <summary>Places to look from: degrees the car is turned to (180 = nose towards you), metres away, degrees from above, and the spot on the car, from the middle between its wheels.</summary>
    public static readonly Spot[] Spots = [new("Whole car", 145, 8.0f, 9, new(0, 0.50f, 0)), new("Front", 164, 4.7f, 7, new(0, 0.50f, -1.0f)), new("Wheel", 103, 3.1f, 8, new(-0.75f, 0.36f, -1.15f)), new("Tail", 24, 4.6f, 9, new(0, 0.52f, 1.2f)), new("Inside", 14, 0, 0, Vector3.Zero)];
    public ShowCar? Alive { get; private set; }
    public int Look { get; private set; }
    public bool Inside => Alive != null && Look == Spots.Length - 1;
    /// <summary>Share of the screen's width that a panel on the left covers: the car stands in the middle of the rest.</summary>
    public float Aside;
    float _turn, _turned = 145, _lift, _lifted = 9, _near = 8, _zoom = 1, _aside, _swing, _nod; Vector3 _spot = new(0, 0.5f, 0);

    /// <summary>Wakes up the chosen car, or lets all of them sleep.</summary>
    public void Wake(Settings? settings)
    {
        int lamps = Alive?.Lamps ?? 0; bool ran = settings != null && Alive is { State: ShowCar.Run.Running or ShowCar.Run.Cranking } old && old.Info == Car; if (Alive != null) { Alive.GetParent()?.RemoveChild(Alive); Alive.QueueFree(); Alive = null; }
        if (settings == null || Car == null) { Look = 0; return; }
        int at = Array.IndexOf(Cars.All, Car); var model = (CarModel)_models[at]!; model.AddChild(Alive = new ShowCar(Car, Setup, model, settings) { Lamps = lamps }); Alive.SitDown(Inside); if (ran) Alive.Key(); // other tyres: the engine starts again
        if (!Inside) _turned = Mathf.RadToDeg(_tables[at].Rotation.Y);
    }
    public void LookFrom(int spot) { Look = Mathf.PosMod(spot, Spots.Length); (_turn, _lift, _zoom, _swing, _nod) = (Spots[Look].Turn, Spots[Look].Lift, 1, 0, 0); Alive?.SitDown(Inside); }
    /// <summary>The player turns the car, or the head when sitting in it. In degrees.</summary>
    public void Turn(float across, float up)
    {
        if (Inside) { _swing = Mathf.Clamp(_swing + across * 0.8f, -125, 125); _nod = Mathf.Clamp(_nod + up * 0.6f, -38, 30); return; }
        _turn += across; _lift = Mathf.Clamp(_lift + up, 1.5f, 55);
    }
    public void Zoom(float by) => _zoom = Mathf.Clamp(_zoom * by, 0.6f, 1.35f);

    void AimShow(float k, float dt)
    {
        int at = Math.Max(0, Array.IndexOf(Cars.All, Car)); var spot = Spots[Look]; if (Look == 0) _turn += dt * 9; // the turntable goes on by itself
        _turned = Mathf.Lerp(_turned, _turned + Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(_turned), Mathf.DegToRad(_turn))), k); _tables[at].RotationDegrees = new(0, _turned, 0);
        _aside = Mathf.Lerp(_aside, Inside ? 0 : Aside, k); for (int i = 0; i < _lamps.Length; i++) _lamps[i].LightEnergy = Mathf.Lerp(_lamps[i].LightEnergy, i == at ? 2.7f : 0.12f, k);
        if (Inside && Alive!.Cabin is { } cabin)
        {
            var car = Alive.GlobalTransform; _camera.HOffset = 0; _camera.Near = 0.05f; _camera.Fov = 61; _camera.GlobalTransform = new Transform3D((car.Basis.Orthonormalized() * Basis.FromEuler(new(Mathf.DegToRad(-10.5f - _nod), Mathf.DegToRad(-_swing), 0))).Orthonormalized(), car * cabin.Eye); _x = at * Bay; return;
        }
        _x = Mathf.Lerp(_x, at * Bay, k); _spot = _spot.Lerp(spot.At, k); _near = Mathf.Lerp(_near, Mathf.Max(spot.Back, 3) * _zoom, k); _lifted = Mathf.Lerp(_lifted, _lift, k);
        var aim = new Vector3(_x, 0.02f, 0) + new Vector3(_spot.X, _spot.Y, _spot.Z).Rotated(Vector3.Up, Mathf.DegToRad(_turned)); float up = Mathf.DegToRad(_lifted); var size = GetViewport().GetVisibleRect().Size;
        _camera.Near = 0.1f; _camera.Fov = 34; _camera.HOffset = -_aside * Mathf.Tan(Mathf.DegToRad(17)) * size.X / size.Y * _near; _camera.LookAtFromPosition(aim + new Vector3(0, Mathf.Sin(up), Mathf.Cos(up)) * _near, aim, Vector3.Up);
    }

    public string Setup { get; private set; } = "";
    public CarInfo? Car { get; private set; }

    public override void _Ready()
    {
        float x0 = -13, x1 = (Cars.All.Length - 1) * Bay + 13;
        var b = new MeshBuffer(); Color far = new("0e0f12");
        // Floor of concrete slabs, lit where the cars stand.
        const float Slab = 0.8f;
        for (float x = x0; x < x1; x += Slab)
            for (float z = Wall; z < 9; z += Slab)
            {
                float d = Enumerable.Range(0, Cars.All.Length).Min(i => new Vector2(x + Slab / 2 - i * Bay, z + Slab / 2).Length()); int k = Mathf.RoundToInt(x / Slab) * 7 + Mathf.RoundToInt(z / Slab) * 13;
                b.Quad(new(x, 0, z), new(x + Slab, 0, z), new(x, 0, z + Slab), new(x + Slab, 0, z + Slab), new Color("44474e").Lerp(far, Mathf.Clamp((d - 2.6f) / 5.5f, 0, 1)).Lightened(Mathf.PosMod(k, 5) * 0.004f), Vector3.Up);
            }
        for (int i = 0; i < Cars.All.Length; i++)
            for (int s = 0; s < 48; s++)
            {
                Vector3 P(float d, int k, float up) => new(i * Bay + Mathf.Cos(Mathf.Tau * k / 48) * d, up, Mathf.Sin(Mathf.Tau * k / 48) * d);
                b.Quad(P(2.72f, s, 0.02f), P(2.72f, s + 1, 0.02f), P(2.88f, s, 0.02f), P(2.88f, s + 1, 0.02f), new Color("b8962c"), Vector3.Up);
                for (int r = 0; r < 2; r++) b.Quad(P(r * 1.36f, s, 0.015f), P(r * 1.36f, s + 1, 0.015f), P(r * 1.36f + 1.36f, s, 0.015f), P(r * 1.36f + 1.36f, s + 1, 0.015f), new Color(s % 2 == 0 ? "50535b" : "4d5058"), Vector3.Up);
            }
        // The wall, with the three stripes along it.
        for (float x = x0; x < x1; x += 1.2f)
        {
            float d = Enumerable.Range(0, Cars.All.Length).Min(i => Mathf.Abs(x + 0.6f - i * Bay)); Color Shade(Color c) => c.Darkened(Mathf.Clamp((d - 1.5f) * 0.1f, 0, 0.6f));
            void Band(float y0, float y1, Color c, float z = 0) => b.Quad(new(x, y0, Wall + z), new(x + 1.2f, y0, Wall + z), new(x, y1, Wall + z), new(x + 1.2f, y1, Wall + z), Shade(c), Vector3.Back);
            Band(0, 1.1f, new("2b2e35")); Band(1.1f, 6, new("3a3d45")); Band(1.10f, 1.24f, new("cf2027"), 0.012f); Band(1.26f, 1.30f, new("e8e6de"), 0.012f); Band(1.32f, 1.46f, new("00703f"), 0.012f);
        }
        // One bay after the other: a roller door, and between them benches, cans and tyres.
        for (int n = 0; n < Cars.All.Length; n++)
        {
            float at = n * Bay;
            for (int i = 0; i < 12; i++) b.Box(new Transform3D(Basis.Identity, new(at + 0.2f, 0.13f + i * 0.25f, Wall + 0.06f)), new(3.6f, 0.21f, 0.08f), i % 2 == 0 ? new Color("565b66") : new Color("4b505a"));
            foreach (float x in new[] { -1.7f, 2.1f }) b.Box(new Transform3D(Basis.Identity, new(at + x, 1.55f, Wall + 0.08f)), new(0.14f, 3.1f, 0.16f), new Color("8c2f22"));
        }
        void Bench(float at)
        {
            b.Box(new Transform3D(Basis.Identity, new(at, 0.9f, Wall + 0.5f)), new(2.3f, 0.08f, 0.8f), new Color("6b4c30"));
            foreach (float x in new[] { -1.05f, 1.05f }) b.Box(new Transform3D(Basis.Identity, new(at + x, 0.43f, Wall + 0.5f)), new(0.1f, 0.86f, 0.7f), new Color("3d3f45"));
            b.Box(new Transform3D(Basis.Identity, new(at + 0.35f, 1.12f, Wall + 0.5f)), new(0.7f, 0.36f, 0.4f), new Color("a32a20"));
            foreach (var (x, c) in new[] { (-0.85f, "1f7a4a"), (-0.6f, "d8d4c4"), (0.95f, "c79a22") }) b.Cone(new Transform3D(Basis.Identity, new(at + x, 0.94f, Wall + 0.45f)), 0, 0.26f, 0.09f, 0.09f, 8, new Color(c).Darkened(0.2f), new Color(c));
        }
        void Tyres(float at, int n)
        {
            for (int i = 0; i < n; i++) { b.Cone(new Transform3D(Basis.Identity, new(at, i * 0.27f, Wall + 0.75f)), 0.02f, 0.25f, 0.36f, 0.36f, 12, new Color("1a1a1d"), new Color("26262a")); b.Cone(new Transform3D(Basis.Identity, new(at, i * 0.27f, Wall + 0.75f)), 0.25f, 0.26f, 0.36f, 0.18f, 12, new Color("222226"), new Color("2c2c31")); }
        }
        for (int n = 0; n <= Cars.All.Length; n++) { float mid = (n - 0.5f) * Bay; if (n % 2 == 0) { Bench(mid - 0.2f); Tyres(mid - 1.9f, 3); } else { Tyres(mid - 0.55f, 4); Tyres(mid + 0.35f, 3); Bench(mid + (n == Cars.All.Length ? 2.6f : 30)); } }
        AddChild(new MeshInstance3D { Mesh = b.Mesh(Textures.Plain) });

        for (int i = 0; i < Cars.All.Length; i++)
        {
            AddChild(_tables[i] = new Node3D { Position = new(i * Bay, 0.02f, 0), RotationDegrees = new(0, 145, 0) }); // starts with the nose towards you
            AddChild(_lamps[i] = new OmniLight3D { Position = new(i * Bay + 1.5f, 4.2f, 2.8f), OmniRange = 12, LightEnergy = 0.3f, LightColor = new Color("ffeccc") });
            AddChild(new OmniLight3D { Position = new(i * Bay - 3.6f, 2.8f, -2.5f), OmniRange = 7, LightEnergy = 0.75f, LightColor = new Color("8fb4ff") });
        }
        AddChild(_camera); _camera.MakeCurrent(); Aim(1);
    }

    /// <summary>Chooses the car, with these tyres and ride height. The others keep what they stand on.</summary>
    public void Fit(CarInfo info, string setup)
    {
        Setup = setup; Car = info;
        for (int i = 0; i < Cars.All.Length; i++) { var c = Cars.All[i]; string want = c == info ? setup : _setups[i] ?? c.Setups[0]; if (want != _setups[i]) { _setups[i] = want; _models[i]?.QueueFree(); _tables[i].AddChild(_models[i] = Model(c, want)); } }
    }

    /// <summary>A car on its wheels that turns about its middle.</summary>
    public static CarModel Model(CarInfo info, string setup)
    {
        var spec = CarSpec.Parse(info.Data, setup); var sim = new Vehicle(spec); sim.Reset(); var car = new CarModel(info, spec);
        for (int i = 0; i < 4; i++) { var wheel = CarModel.Wheel(info, spec, i < 2, i % 2 == 0); wheel.Transform = CarModel.Stand(sim, i); car.AddChild(wheel); }
        car.Position = new(0, spec.WheelRadius - sim.HubPosition(0).Y, info.Boxes[0].back * -1);
        return car;
    }

    void Aim(float k)
    {
        int at = Math.Max(0, Array.IndexOf(Cars.All, Car)); var (back, aim) = View switch { Shot.Car => (8.8f, 0.36f), Shot.Home => (10.2f, -0.12f), _ => (11.5f, 0.9f) };
        _x = Mathf.Lerp(_x, at * Bay, k); _back = Mathf.Lerp(_back, back, k); _aim = Mathf.Lerp(_aim, aim, k);
        _camera.LookAtFromPosition(new(_x, 1.6f, _back), new(_x, _aim, 0), Vector3.Up);
        for (int i = 0; i < _lamps.Length; i++) _lamps[i].LightEnergy = Mathf.Lerp(_lamps[i].LightEnergy, i == at ? 2.7f : 0.12f, k);
    }

    public override void _Process(double delta)
    {
        if (View == Shot.Show) { AimShow(1 - Mathf.Exp((float)delta * -6), (float)delta); return; }
        _camera.HOffset = 0; _camera.Fov = 34; _camera.Near = 0.1f; _aside = 0;
        if (!_placed) { _placed = true; Aim(1); } else Aim(1 - Mathf.Exp((float)delta * -5));
        foreach (var t in _tables) t.RotateY((float)delta * 0.22f);
    }
}

/// <summary>Started with "-- --photo-cars folder". Takes the picture of each car alone that the menus and leaderboards show. Needs a window.</summary>
public partial class CarPhoto(string folder) : Node
{
    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; const int W = 440, H = 200, K = 4;
        foreach (var car in Cars.All)
        {
            var view = new SubViewport { Size = new(W * K, H * K), TransparentBg = true, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; AddChild(view);
            view.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Transparent, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("a8b2c4"), AmbientLightEnergy = 0.62f } });
            view.AddChild(new DirectionalLight3D { RotationDegrees = new(-52, -32, 0), LightEnergy = 0.95f, LightColor = new Color("fff3dd"), ShadowEnabled = true, DirectionalShadowMaxDistance = 20 });
            var model = Showroom.Model(car, "tarmac"); var table = new Node3D { RotationDegrees = new(0, 118, 0) }; table.AddChild(model); view.AddChild(table);
            var eye = new Camera3D { Fov = 11 }; view.AddChild(eye); eye.LookAtFromPosition(new(0, 2.6f, 14), new(0, 0.62f, 0), Vector3.Up); eye.MakeCurrent();
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = view.GetTexture().GetImage(); image.Convert(Image.Format.Rgba8); var used = image.GetUsedRect();
            // The same part for every car, so they keep their sizes, with the car in its middle.
            var part = new Vector2I(W, H) * 30 / 10; image = image.GetRegion(new Rect2I(used.GetCenter() - part / 2, part)); GD.Print($"PHOTO {car.Id}: {used.Size} of {part}"); image.Resize(W, H, Image.Interpolation.Lanczos); image.SavePng($"{folder}/car_{car.Id}.png"); view.QueueFree();
        }
        GetTree().Quit();
    }
}
