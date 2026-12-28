using System.Globalization;
using Godot;
using RallySim;

namespace RallyGame;

public partial class Main : Node3D
{
    Settings _settings = null!;
    Controls _controls = null!;
    readonly ForceFeedback _ffb = new();
    TestArea _area = null!;
    PlayerCar _car = null!;
    CarCamera _camera = null!;
    Hud _hud = null!;
    Menu _menu = null!;
    Godot.Environment _env = null!;
    ShaderMaterial _post = null!;
    bool _checking;

    public override void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        ProcessMode = ProcessModeEnum.Always;
        var args = OS.GetCmdlineUserArgs();
        bool lap = args.Contains("--check"), keys = args.Contains("--check-input");
        _checking = lap || keys; // checks never read or change the player's settings
        _settings = _checking ? DefaultSettings() : Settings.Load();
        if (_checking) _settings.Volume = 0; // checks stay silent
        _controls = new Controls(_settings);

        var sky = new Color("9cc8e8");
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("b8c8e0"), AmbientLightEnergy = 0.65f,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth, FogLightColor = sky, FogDepthBegin = 60,
        };
        AddChild(new WorldEnvironment { Environment = _env });
        AddChild(new DirectionalLight3D { RotationDegrees = new(-48, 35, 0), LightEnergy = 1.1f, LightColor = new Color("fff2d8"), ShadowEnabled = true, DirectionalShadowMaxDistance = 70 });

        var world = new Node3D { ProcessMode = ProcessModeEnum.Pausable };
        AddChild(world);
        _area = new TestArea();
        world.AddChild(_area);
        _car = new PlayerCar { Controls = _controls, Ffb = _ffb, Settings = _settings, Surfaces = _area.Surfaces };
        world.AddChild(_car);
        _car.GlobalTransform = _area.StartPose(4);
        _camera = new CarCamera { Car = _car, Controls = _controls };
        world.AddChild(_camera);
        _camera.MakeCurrent();
        AddChild(new CarAudio { Car = _car, Camera = _camera, Settings = _settings, Name = "CarAudio" });

        var ui = new CanvasLayer { Layer = 1 };
        AddChild(ui);
        _post = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/post.gdshader") };
        var rect = new ColorRect { Material = _post, MouseFilter = Control.MouseFilterEnum.Ignore };
        ui.AddChild(rect);
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hud = new Hud { Car = _car, Camera = _camera, Settings = _settings };
        ui.AddChild(_hud);
        _menu = new Menu { Settings = _settings, Ffb = _ffb, Changed = Apply, Resume = () => Pause(false), Fit = Fit, Setups = _car.Setups, Visible = false };
        ui.AddChild(_menu);

        Apply();
        _hud.Say("Arrows or WASD drive, Space handbrake\nF change tyres, N next surface, C camera, R reset\nT telemetry, Esc menu", 8);
        if (lap) AddChild(new CheckRun(_car, _area, _controls, _camera, _hud, _menu));
        if (keys) AddChild(new InputCheck(_car, _camera, _menu, _settings, _ffb, _area));
    }

    static Settings DefaultSettings() => new() { Bindings = Controls.Defaults() };

    void Apply()
    {
        RenderingServer.GlobalShaderParameterSet("ps1_wobble", _settings.Wobble);
        RenderingServer.GlobalShaderParameterSet("ps1_warp", _settings.Warp);
        _post.SetShaderParameter("strength", _settings.Dither);
        _env.FogDepthEnd = Mathf.Lerp(900, 170, _settings.Fog);
        _env.FogDepthBegin = _env.FogDepthEnd * 0.3f;
        _ffb.Use(_settings.ForceFeedback > 0 ? _controls.WheelDevice : null);
    }

    void Pause(bool on)
    {
        GetTree().Paused = on;
        _menu.Visible = on;
        if (on) _ffb.Force = 0;
        else if (!_checking) _settings.Save();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        bool menu = e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }
                    or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start };
        if (menu && !_menu.Capturing) Pause(!GetTree().Paused);
    }

    public override void _Process(double delta)
    {
        if (GetTree().Paused) return;
        if (_controls.Pressed("Telemetry")) _hud.Telemetry = !_hud.Telemetry;
        if (_controls.Pressed("Reset car") || _car.GlobalPosition.Y < -40) ResetToRoad();
        if (_controls.Pressed("Change tyres"))
            Fit(_car.Setups[(Array.IndexOf(_car.Setups, _car.Setup) + 1) % _car.Setups.Length]);
        if (_controls.Pressed("Next surface"))
        {
            // Jump to the next stretch of the loop with the right tyres for it.
            var p = _car.GlobalPosition;
            var next = (Surface)(((int)_area.SurfaceAt(_area.Road.Nearest(new(p.X, p.Z)).index) + 1) % 2);
            Fit(next.ToString().ToLowerInvariant(), _area.SectionStart(next));
        }
    }

    void Fit(string setup) { var p = _car.GlobalPosition; Fit(setup, _area.Road.Nearest(new(p.X, p.Z)).index); }

    void Fit(string setup, int roadIndex)
    {
        _car.Fit(setup);
        _car.Teleport(_area.StartPose(roadIndex));
        _camera.CallDeferred(CarCamera.MethodName.Snap);
        _hud.Say($"{setup.Capitalize()} tyres fitted");
    }

    void ResetToRoad()
    {
        var p = _car.GlobalPosition;
        _car.Teleport(_area.StartPose(_area.Road.Nearest(new(p.X, p.Z)).index));
        _camera.CallDeferred(CarCamera.MethodName.Snap);
    }

    public override void _Notification(int what)
    {
        // Closing the window with the menu open must not lose changes.
        if (what == NotificationWMCloseRequest && !_checking) _settings?.Save();
    }

    public override void _ExitTree() => _ffb.Dispose();
}
