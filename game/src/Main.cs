using System.Globalization;
using Godot;
using RallySim;

namespace RallyGame;

public partial class Main : Node3D
{
    Settings _settings = null!;
    Controls _controls = null!;
    readonly ForceFeedback _ffb = new();
    World _world = null!;
    static string? _next; // where to go after the scene reloads, for the checks, which don't save settings
    public PlayerCar Car => _car;
    public bool IsStage => _run != null;
    public CarCamera Camera => _camera;
    StageRun? _run;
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
        bool switching = args.Contains("--check-switch");
        bool pad = args.Contains("--check-pad");
        bool ghost = args.Contains("--check-ghost"); lap |= ghost;
        _checking = lap || keys || switching || pad || args.Contains("--tour"); // checks never read or change the player's settings
        if (Array.IndexOf(args, "--check-remember") is var file and >= 0) { Settings.FileOverride = args[file + 1]; AddChild(new RememberCheck(this)); }
        _settings = _checking ? DefaultSettings() : Settings.Load();
        if (_checking) { _settings.Volume = 0; _settings.Track = _next ?? (Array.IndexOf(args, "--track") is var t and >= 0 ? args[t + 1] : "test"); } // checks stay silent
        _controls = new Controls(_settings);
        Prompts.Settings = _settings;
        AddChild(new Prompts());

        var sky = new Color("9cc8e8");
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("b8c8e0"), AmbientLightEnergy = 0.65f,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth, FogLightColor = sky, FogDepthBegin = 60,
        };
        AddChild(new WorldEnvironment { Environment = _env });
        AddChild(new DirectionalLight3D { RotationDegrees = new(-48, 35, 0), LightEnergy = 1.1f, LightColor = new Color("fff2d8"), ShadowEnabled = true, DirectionalShadowMaxDistance = 95 });

        var world = new Node3D { ProcessMode = ProcessModeEnum.Pausable };
        AddChild(world);
        _world = _settings.Track == "test" || !Godot.FileAccess.FileExists($"res://data/stages/{_settings.Track}.json") ? new TestArea() : new StageWorld(_settings.Track) { Crowd = _settings.Crowd, OnRoad = _settings.CrowdOnRoad };
        world.AddChild(_world);
        _car = new PlayerCar { Controls = _controls, Ffb = _ffb, Settings = _settings, World = _world };
        world.AddChild(_car);
        _car.Fit(_world.BestSetup);
        _car.GlobalTransform = _world.StartPose;
        if (_settings.Maximized && GetWindow().Mode == Window.ModeEnum.Windowed) GetWindow().Mode = Window.ModeEnum.Maximized;
        _camera = new CarCamera { Car = _car, Controls = _controls, View = Math.Clamp(_settings.View, 0, 2), ViewChanged = v => { _settings.View = v; if (!_checking) _settings.Save(); } };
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
        _menu = new Menu { Settings = _settings, Ffb = _ffb, Changed = Apply, Resume = () => Pause(false), Fit = Fit, Setups = _car.Setups, Go = Go, Visible = false };
        ui.AddChild(_menu);

        if (_world is StageWorld stage)
        {
            stage.CarNow = () => { var t = _car.GetGlobalTransformInterpolated(); return (t.Origin, t.Basis.Orthonormalized(), _car.LinearVelocity); };
            _run = new StageRun { Car = _car, World = stage, Controls = _controls, Hud = _hud, Saving = !_checking };
            world.AddChild(_run);
            _hud.Run = _run;
        }

        Apply();
        if (_run == null) _hud.Say("{Throttle} {Brake} {Steer} drive   {Handbrake} handbrake   {Camera} camera\n{Change tyres} change tyres   {Next surface} next surface   {Reset car} reset   {Menu} menu", 9);
        if (Array.IndexOf(args, "--tour") is var q and >= 0 && _world is StageWorld sw) AddChild(new StageTour(sw, _camera, _car, _hud, args[q + 1]));
        if (switching)
        {
            if (SwitchCheck.Current == null) GetTree().Root.CallDeferred(Node.MethodName.AddChild, new SwitchCheck());
            SwitchCheck.Current = this;
        }
        if (ghost && _run != null) AddChild(new GhostCheck(_run, _car, _camera));
        if (lap) AddChild(new CheckRun(_car, _world, _controls, _camera, _hud, _menu, _run));
        if (pad) AddChild(new PadCheck(_menu, _settings, _hud));
        if (keys) AddChild(new InputCheck(_car, _camera, _menu, _settings, _ffb, (TestArea)_world));
    }

    static Settings DefaultSettings() => new() { Bindings = Controls.Defaults() };

    void Apply()
    {
        RenderingServer.GlobalShaderParameterSet("ps1_wobble", _settings.Wobble);
        RenderingServer.GlobalShaderParameterSet("ps1_warp", _settings.Warp);
        _post.SetShaderParameter("strength", _settings.Dither);
        _env.FogDepthEnd = Mathf.Lerp(900, 170, _settings.Fog) * _world.FogScale;
        _env.FogDepthBegin = _env.FogDepthEnd * 0.3f;
        if (_world is StageWorld place && (place.Crowd != _settings.Crowd || place.OnRoad != _settings.CrowdOnRoad)) { place.OnRoad = _settings.CrowdOnRoad; place.BuildCrowd(_settings.Crowd); }
        _ffb.Use(_settings.ForceFeedback > 0 ? _controls.WheelDevice : null);
    }

    void Pause(bool on)
    {
        GetTree().Paused = on;
        _menu.Visible = on;
        if (on) { _ffb.Force = 0; return; }
        _controls.Settle();
        if (!_checking) _settings.Save();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventJoypadButton && !Prompts.IsGamepad(e.Device)) return;
        bool menu = e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }
                    or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start };
        if (menu && !_menu.Capturing) Pause(!GetTree().Paused);
    }

    public override void _Process(double delta)
    {
        // Remember a maximized window. A minimized one says nothing about how it will come back.
        var mode = GetWindow().Mode;
        if (!_checking && (mode is Window.ModeEnum.Windowed or Window.ModeEnum.Maximized) && _settings.Maximized != (mode == Window.ModeEnum.Maximized))
        {
            _settings.Maximized = !_settings.Maximized;
            _settings.Save();
        }
        if (GetTree().Paused) return;
        if (_controls.Pressed("Telemetry")) _hud.Telemetry = !_hud.Telemetry;
        if (_controls.Pressed("Reset car") || _car.GlobalPosition.Y < -60) ResetToRoad();
        if (_controls.Pressed("Change tyres"))
            Fit(_car.Setups[(Array.IndexOf(_car.Setups, _car.Setup) + 1) % _car.Setups.Length]);
        if (_controls.Pressed("Next surface") && _world is TestArea area)
        {
            // Jump to the next stretch of the loop with the right tyres for it.
            var p = _car.GlobalPosition;
            var next = (Surface)(((int)area.SurfaceAt(area.Road.Nearest(new(p.X, p.Z)).index) + 1) % 2);
            Fit(next.ToString().ToLowerInvariant(), area.PoseAt(area.SectionStart(next)));
        }
    }

    /// <summary>Loads another stage, or the test area.</summary>
    public void Go(string track)
    {
        _settings.Track = _next = track;
        if (!_checking) _settings.Save();
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    void Fit(string setup)
    {
        // New tyres mean a new start on a stage.
        if (_run != null) { _car.Fit(setup); _run.Restart(); _camera.CallDeferred(CarCamera.MethodName.Snap); _hud.Say($"{setup.Capitalize()} tyres fitted"); }
        else Fit(setup, _world.ResetPose(_car.GlobalPosition));
    }

    void Fit(string setup, Transform3D pose)
    {
        _car.Fit(setup);
        _car.Teleport(pose);
        _camera.CallDeferred(CarCamera.MethodName.Snap);
        _hud.Say($"{setup.Capitalize()} tyres fitted");
    }

    void ResetToRoad()
    {
        if (_run is { State: not StageRun.Phase.Running }) _run.Restart(); // at the finish, R starts again
        else _car.Teleport(_world.ResetPose(_car.GlobalPosition));
        _camera.CallDeferred(CarCamera.MethodName.Snap);
    }

    public override void _Notification(int what)
    {
        // Closing the window with the menu open must not lose changes.
        if (what == NotificationWMCloseRequest && !_checking) _settings?.Save();
    }

    public override void _ExitTree() => _ffb.Dispose();
}
