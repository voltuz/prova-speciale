using System.Globalization;
using Godot;
using RallySim;

namespace RallyGame;

public partial class Main : Node3D
{
    Settings _settings = null!;
    Controls _controls = null!;
    readonly ForceFeedback _ffb = ForceFeedback.Shared;
    World _world = null!;
    static Session? _next;    // what to load when the scene comes up again; null is the main menu
    static Rally? _rally;     // the rally under way, if any
    static bool _started;     // false only until the first scene of this program run is up
    Session? _session;        // what is being driven now; null in the main menu
    FrontEnd? _front;
    FinishPanel? _finish;
    Replay? _replay;
    SkyLight _sky = null!;
    /// <summary>Clock and light of the place being driven.</summary>
    public SkyLight Sky => _sky;
    CarAudio _audio = null!;
    bool _leaving;
    public FrontEnd? Front => _front;
    public Menu Menu => _menu;
    public PauseMenu Pausing => _pause;
    public FinishPanel? Finish => _finish;
    public Replay? Replaying => _replay;
    public FpsMeter Fps { get; private set; } = null!;
    public StageRun? Run => _run;
    public Session? Driving => _session;
    public Rally? Rallying => _rally;
    public PlayerCar Car => _car;
    public bool IsStage => _run != null;
    public CarCamera Camera => _camera;
    CoDriverVoice? _voice;
    /// <summary>The co-driver of the stage being driven. For the automatic check.</summary>
    public CoDriverVoice? Voice => _voice;
    StageRun? _run;
    PlayerCar _car = null!;
    CarCamera _camera = null!;
    Hud _hud = null!;
    Menu _menu = null!; FullScreen _full = null!; PauseMenu _pause = null!; CanvasLayer _ui = null!;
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
        _checking = lap || keys || switching || pad || args.Contains("--check-walls") || args.Contains("--check-gears") || args.Contains("--tour") || args.Contains("--photo") || args.Contains("--photo-cars") || args.Contains("--check-update"); // checks never read or change the player's settings
        if (Array.IndexOf(args, "--check-remember") is var file and >= 0) { Settings.FileOverride = args[file + 1]; AddChild(new RememberCheck(this)); }
        int folder = Array.IndexOf(args, "--check-menu"); bool menus = folder >= 0;
        if (menus) Settings.FolderOverride = args[folder + 1]; // plays like a person, but with its own saved files
        _settings = _checking ? DefaultSettings() : Settings.Load();
        if (_checking || menus) _settings.Volume = _settings.CoDriver = 0; // checks stay silent
        if (!_started)
        {
            // The game starts in the main menu; the checks and "--track" go straight to a place.
            string? track = Array.IndexOf(args, "--track") is var t and >= 0 ? args[t + 1] : _checking && !args.Contains("--photo-cars") && !args.Contains("--check-update") ? Stages.Test : Settings.FileOverride != null ? _settings.Track : null;
            if (track != null) _next = new(track == Stages.Test || args.Contains("--check-walls") || args.Contains("--check-gears") ? Mode.Free : Mode.Trial, track, null, Array.IndexOf(args, "--car") is var c and >= 0 ? args[c + 1] : _checking ? Cars.First.Id : _settings.Car, Array.IndexOf(args, "--hour") is var o and >= 0 ? float.Parse(args[o + 1]) : _settings.StartHour);
            _started = true;
        }
        if (Updater.Shared == null)
        {
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Updater());
            if (Updater.Shared!.Exe != null && !_checking && !menus && Settings.FileOverride == null) Updater.Shared.Look(); // once per start, in the background
        }
        _session = _next;
        _controls = new Controls(_settings);
        Prompts.Settings = _settings;
        AddChild(new Prompts());
        AddChild(new MenuSound());
        if (menus && MenuCheck.Current == null) GetTree().Root.CallDeferred(Node.MethodName.AddChild, new MenuCheck());
        if (menus) MenuCheck.Current = this;
        _full = new FullScreen(_settings) { Switched = () => { _menu.Renew(); if (!_checking) _settings.Save(); } }; AddChild(_full, false, InternalMode.Back); _full.Fit();
        if (_settings.Maximized && GetWindow().Mode == Window.ModeEnum.Windowed) GetWindow().Mode = Window.ModeEnum.Maximized;
        var ui = new CanvasLayer { Layer = 1 };
        AddChild(ui); _ui = ui;
        _post = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/post.gdshader") };
        var rect = new ColorRect { Material = _post, MouseFilter = Control.MouseFilterEnum.Ignore };
        ui.AddChild(rect);
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(new Picture(_post));
        AddChild(Fps = new FpsMeter { Settings = _settings });
        AddChild(new Pointer { Driving = () => _session != null && !_leaving && !GetTree().Paused && _finish is not { Visible: true } });
        if (_session == null) { BuildMenu(ui); return; }

        var world = new Node3D { ProcessMode = ProcessModeEnum.Pausable };
        AddChild(world);
        _world = !Godot.FileAccess.FileExists($"res://data/stages/{_session.Track}.json") ? new TestArea() : new StageWorld(_session.Track) { Crowd = _settings.Crowd, OnRoad = _settings.InTheRoad };
        world.AddChild(_world);
        _car = new PlayerCar { Info = Cars.Find(_session.Car), Controls = _controls, Ffb = _ffb, Settings = _settings, World = _world };
        world.AddChild(_car);
        _car.Fit(_session.Tyres is { } tyres && _car.Setups.Contains(tyres) ? tyres : _world.BestSetup);
        _car.GlobalTransform = _world.StartPose;
        AddChild(_sky = new SkyLight { Day = Stages.Find(_session.Track).Sky, Hour = _session.Hour, World = _world, Here = () => _car.GlobalPosition });
        _env = _sky.Env;
        _camera = new CarCamera { Car = _car, Controls = _controls, View = CarCamera.Usable(_settings.View), ViewChanged = v => { if (_replay != null) _settings.ReplayView = v; else _settings.View = v; if (!_checking) _settings.Save(); } };
        world.AddChild(_camera);
        _camera.MakeCurrent();
        AddChild(_audio = new CarAudio { Car = _car, Camera = _camera, Settings = _settings, Name = "CarAudio" }); _car.Fire.Sound = _audio;

        _hud = new Hud { Car = _car, Camera = _camera, Settings = _settings };
        ui.AddChild(_hud);
        if (_world is StageWorld stage)
        {
            stage.CarNow = () => { var t = _car.GetGlobalTransformInterpolated(); return (t.Origin, t.Basis.Orthonormalized(), _car.Motion); };
            if (_session.Mode != Mode.Free)
            {
                _run = new StageRun { Car = _car, World = stage, Controls = _controls, Hud = _hud, Settings = _settings, Sky = _sky, Hour = _session.Hour, Saving = !_checking, Done = Finished };
                world.AddChild(_run);
                world.AddChild(_voice = new CoDriverVoice { Run = _run, Settings = _settings, Engine = _audio });
                _hud.Run = _run; _hud.Voice = _voice;
            }
        }

        _menu = new Menu { Settings = _settings, Ffb = _ffb, Changed = Apply, Resume = () => { _menu.Visible = false; _pause.Visible = true; }, Drive = () => Pause(false), Visible = false };
        _pause = new PauseMenu { Resume = () => Pause(false), Place = Whereabouts, Visible = false };
        ui.AddChild(_pause);
        ui.AddChild(_menu);

        Apply();
        if (Array.IndexOf(args, "--tour") is var q and >= 0 && _world is StageWorld sw) AddChild(new StageTour(sw, _camera, _car, _hud, _sky, args[q + 1]));
        if (Array.IndexOf(args, "--photo") is var ph and >= 0) AddChild(new StagePhoto(_world, _camera, _car, _hud, _sky, args[ph + 1]));
        if (switching)
        {
            if (SwitchCheck.Current == null) GetTree().Root.CallDeferred(Node.MethodName.AddChild, new SwitchCheck());
            SwitchCheck.Current = this;
        }
        if (args.Contains("--check-walls") && _world is StageWorld walled) AddChild(new WallCheck(walled, _car, _controls));
        if (args.Contains("--check-gears") && _world is StageWorld driven) AddChild(new GearCheck(driven, _car, _controls));
        if (ghost && _run != null) AddChild(new GhostCheck(_run, _car, _camera));
        if (lap) AddChild(new CheckRun(this, _car, _world, _controls, _camera, _hud, _menu, _run));
        if (pad) AddChild(new PadCheck(this, _menu, _settings, _hud));
        if (keys) AddChild(new InputCheck(_car, _camera, _menu, _settings, _ffb, (TestArea)_world));
    }

    /// <summary>The main menu, with the car in its garage. No stage is loaded.</summary>
    void BuildMenu(CanvasLayer ui)
    {
        GetTree().Paused = false;
        _rally = null;
        var dark = new Color("0c0d10");
        _env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = dark, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8a94a8"), AmbientLightEnergy = 0.42f };
        AddChild(new WorldEnvironment { Environment = _env });
        AddChild(new DirectionalLight3D { RotationDegrees = new(-62, 28, 0), LightEnergy = 0.55f, LightColor = new Color("fff0d8"), ShadowEnabled = true, DirectionalShadowMaxDistance = 20 });
        var room = new Showroom(); AddChild(room);
        _menu = new Menu { Settings = _settings, Ffb = _ffb, Changed = Apply, Visible = false };
        _front = new FrontEnd
        {
            Settings = _settings, Room = room, Go = Drive, OpenSettings = () => { _front!.Visible = false; _menu.Visible = true; },
            Quit = AskQuit, OpenUpdates = () => { _menu.Tab = _menu.Tabs - 1; _menu.Inside = true; _front!.OpenSettings(); },
        };
        _menu.Resume = () => { _menu.Visible = false; _front.Visible = true; _settings.Save(); };
        ui.AddChild(_front); ui.AddChild(_menu);
        var args = OS.GetCmdlineUserArgs(); if (Array.IndexOf(args, "--photo-cars") is var p and >= 0) AddChild(new CarPhoto(args[p + 1]));
        if (Array.IndexOf(args, "--check-update") is var u and >= 0) AddChild(new UpdateCheck(this, args[u + 1]));
        Apply();
    }

    /// <summary>For the pause menu: the place, how far along, the clock and what is being driven.</summary>
    void Whereabouts(CanvasItem c, Rect2 r)
    {
        var s = Stages.Find(_session!.Track); var art = StageArt.Of(s); float x = r.Position.X + 16, w = r.Size.X - 32, y = r.Position.Y + 16; var p = _car.GlobalPosition;
        float? done = _world is StageWorld stage ? Mathf.Clamp(stage.Route.At(stage.Route.Nearest(p.X, p.Z)) / stage.Route.Length, 0, 1) : null;
        Look.Sign(c, new Rect2(x, y, 60, 38), s.Number); Look.Title(c, x + 72, y + 19, s.Name, Look.Fit(Look.Head, s.Name, 23, w - 74), Look.White); Look.Text(c, x + 72, y + 36, _rally != null ? $"Rally, stage {Array.IndexOf(_rally.Route, s) + 1} of {_rally.Route.Length}" : _session.Mode == Mode.Free ? "Free drive" : "Time trial", 12, Look.Gold);
        float side = Mathf.Clamp(w * 0.42f, 170, 230), wide = w - side - 18; bool hills = !art.Loop; art.Map(c, new Rect2(x + 6, y + 56, wide - 12, hills ? 164 : 224), 2.8f, done); if (hills) art.Profile(c, new Rect2(x, y + 234, wide, 44), done);
        float fx = x + wide + 18, f = y + 68; void Fact(string icon, string value, string name) { Look.Fact(c, fx, f, icon, value, name, 22); f += 37; }
        Fact("length", done is { } d ? $"{d * art.Length:F1} of {art.Length:F1} km" : $"{art.Length:F1} km", done != null ? "driven" : "loop");
        if (_run != null) { Fact("trial", StageRun.Format(_run.Clock), "on the clock"); Fact("best", _run.Best is { } b ? StageRun.Format(b.Time) : "no time yet", "to beat"); }
        Fact("car", _car.Info.Name, "car"); Fact(_car.Setup, _car.Setup.Capitalize(), "tyres"); Fact(SkyRow.Light(s.Sky, (float)_sky.Hour % 24).icon, Daylight.Clock((float)_sky.Hour), "local time");
    }

    static Settings DefaultSettings() { var a = OS.GetCmdlineUserArgs(); return new() { Bindings = Controls.Defaults(), Temporary = true, Crowd = Array.IndexOf(a, "--crowd") is var c and >= 0 ? int.Parse(a[c + 1]) : new Settings().Crowd }; }

    void Apply()
    {
        RenderingServer.GlobalShaderParameterSet("ps1_wobble", _settings.Wobble);
        RenderingServer.GlobalShaderParameterSet("ps1_warp", _settings.Warp);
        _post.SetShaderParameter("strength", _settings.Dither);
        _full.Fit();
        AudioServer.SetBusMute(0, _settings.Volume < 0.01f); AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Mathf.Max(_settings.Volume, 0.001f))); // the master: everything goes through this bus
        _ffb.Use(_settings.ForceFeedback > 0 ? _controls.WheelDevice : null);
        if (_session == null) return; // the rest is about the place being driven
        _camera.Rush = _settings.Rush;
        _env.FogDepthEnd = Mathf.Lerp(900, 170, _settings.Fog) * _world.FogScale;
        _env.FogDepthBegin = _env.FogDepthEnd * 0.3f;
        if (_world is StageWorld place && (place.Crowd != _settings.Crowd || place.OnRoad != _settings.InTheRoad)) { place.OnRoad = _settings.InTheRoad; place.BuildCrowd(_settings.Crowd); }
    }

    void Pause(bool on)
    {
        GetTree().Paused = on;
        if (_finish != null) _finish.Visible = !on;
        _menu.Visible = false; if (on) FillPause(); _pause.Visible = on; _hud.Visible = !on && _finish == null;
        if (on) { _ffb.Force = 0; return; }
        _controls.Settle();
        if (!_checking) _settings.Save();
    }

    /// <summary>The lines of the pause menu for this moment: a rally can't be started again, and one that is over can't be abandoned.</summary>
    void FillPause()
    {
        bool rally = Rallying is { Next: not null }, stage = _run != null; var rows = new List<TileRow> { new("Continue", "drive", () => Pause(false), "Back to the car") };
        if (_rally == null) rows.Add(stage ? new("Restart the stage", "restart", AskRestart, "From the start line, with a new countdown") : new("Back to the start", "restart", () => { Pause(false); Restart(); }, "The car goes back to where it began"));
        rows.Add(new("Settings", "settings", () => { _pause.Visible = false; _menu.Visible = true; }, "Driving helps, controls, picture and sound"));
        rows.Add(rally ? new("Abandon the rally", "home", AskLeave, "Back to the main menu") : new("Main menu", "home", AskLeave, stage ? "Leave the stage" : "Leave the free drive"));
        _pause.Fill(rally ? "{Reset car} puts you back on the road; the clock keeps running. Stages can't be restarted during a rally." : stage ? "{Reset car} puts you back on the road; the clock keeps running. Your best run is saved and can drive along as a blue ghost." : "No clock here. {Reset car} puts you back on the road.", [.. rows]);
    }

    // --- Questions before something is lost ---

    void Ask(string title, string text, string yes, string icon, Action act) => _ui.AddChild(new Dialog(title, text, yes, icon, act));

    /// <summary>What leaving now would cost.</summary>
    string Lost => _rally is { Next: not null } ? "The rally ends here, without a total time. Finished stages stay on their leaderboards."
        : _run is { State: StageRun.Phase.Running } ? "This run is not finished, so it will not be saved." : _run is { State: StageRun.Phase.Finished } ? "Your time is saved." : "";

    void AskRestart() => Ask("RESTART THE STAGE?", _run is { State: StageRun.Phase.Running } ? "The clock goes back to zero. " + Lost : "You go back to the start line. " + Lost, "Restart", "restart", () => { Pause(false); Restart(); });
    void AskLeave()
    {
        bool rally = Rallying is { Next: not null };
        Ask(rally ? "ABANDON THE RALLY?" : _run != null ? "LEAVE THE STAGE?" : "LEAVE THE FREE DRIVE?", (rally ? "" : "You go back to the main menu. ") + Lost, rally ? "Abandon" : "Leave", "home", Home);
    }
    /// <summary>Only from the main menu: the player wants no way straight from a stage to the desktop.</summary>
    void AskQuit() => Ask("QUIT THE GAME?", "Your settings and best times are saved.", "Quit", "quit", () => { if (!_checking) _settings.Save(); if (Quitting != null) Quitting(); else GetTree().Quit(); });
    /// <summary>What happens instead of quitting. For the automatic check.</summary>
    public static Action? Quitting;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventJoypadButton && !Prompts.IsGamepad(e.Device)) return;
        bool menu = e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }
                    or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start };
        if (menu && _session != null && _replay == null && !_leaving && !_menu.Capturing) Pause(!GetTree().Paused);
    }

    public override void _Process(double delta)
    {
        // Remember a maximized window. A minimized one says nothing about how it will come back.
        var mode = GetWindow().Mode;
        if (!_checking && !_settings.Fullscreen && (mode is Window.ModeEnum.Windowed or Window.ModeEnum.Maximized) && _settings.Maximized != (mode == Window.ModeEnum.Maximized))
        {
            _settings.Maximized = !_settings.Maximized;
            _settings.Save();
        }
        if (_finish is { Visible: true } && _world is StageWorld place) place.FindCrew(_car.GetRid(), 4); // cameramen for a replay
        if (GetTree().Paused || _session == null || _replay != null || _leaving) return;
        if (_controls.Pressed("Telemetry")) _hud.Telemetry = !_hud.Telemetry;
        if (_controls.Pressed("Reset car") || _car.GlobalPosition.Y < -60) ResetToRoad();
        if (_controls.Pressed("Next surface") && _world is TestArea area)
        {
            // Jump to the next stretch of the loop. The tyres stay as chosen before the start.
            var p = _car.GlobalPosition;
            var next = (Surface)(((int)area.SurfaceAt(area.Road.Nearest(new(p.X, p.Z)).index) + 1) % 2);
            _car.Teleport(area.PoseAt(area.SectionStart(next))); _camera.CallDeferred(CarCamera.MethodName.Snap);
        }
    }

    // --- From one place to the next ---

    /// <summary>Loads a place directly, without the menus: a time trial, or a free drive in the test area.</summary>
    public void Go(string track) => Load(new(track == Stages.Test ? Mode.Free : Mode.Trial, track, null, _session?.Car ?? Cars.First.Id, _session?.Hour ?? _settings.StartHour));

    /// <summary>Starts what the player chose in the main menu and remembers it for next time.</summary>
    void Drive(Session choice)
    {
        string key = choice.Mode == Mode.Rally ? "rally" : choice.Track;
        _settings.Mode = choice.Mode; _settings.Car = choice.Car;
        if (choice.Mode == Mode.Trial) _settings.Track = choice.Track; else if (choice.Mode == Mode.Free) _settings.FreeTrack = choice.Track;
        if (choice.Tyres != null) _settings.Tyres[key] = choice.Tyres;
        _rally = choice.Mode == Mode.Rally ? new Rally(choice.Hour) : null;
        Load(_rally != null ? choice with { Track = _rally.Route[0].Id } : choice);
    }

    void Home() { _rally = null; Load(null); }

    /// <summary>Builds the scene anew. The picture stands still while a stage loads, so it says what is coming first.</summary>
    /// <summary>
    /// Clears memory now, at the start line, where nobody notices, and then lets 200 MB pile up before doing it again: enough for a whole stage. Left alone, it
    /// does so every few seconds and the picture stands still for 20 to 30 ms each time.
    /// </summary>
    public static void TidyUp()
    {
        try { if (System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.NoGCRegion) GC.EndNoGCRegion(); } catch (InvalidOperationException) { } // it ended by itself
        try { GC.TryStartNoGCRegion(200L << 20); } catch (Exception e) when (e is InvalidOperationException or ArgumentOutOfRangeException) { }                     // then it goes on as usual
    }

    async void Load(Session? next)
    {
        if (_leaving) return;
        _leaving = true; _next = next; _ffb.Force = 0;
        if (!_checking) _settings.Save();
        GetTree().Paused = true;
        _menu.Visible = false; if (_session != null) _pause.Visible = false; if (_front != null) _front.Visible = false; if (_finish != null) _finish.Visible = false;
        var cover = new CanvasLayer { Layer = 2 }; AddChild(cover);
        if (next != null) cover.AddChild(new LoadingCard(next, _rally));
        else { var dark = new ColorRect { Color = Look.Ink }; cover.AddChild(dark); dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); }
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>The car crossed the finish line. Everything is counted at once; the panel follows a moment later.</summary>
    async void Finished()
    {
        var run = _run!; var rally = _rally; int place = 0; Leaderboard? board = null;
        rally?.Done.Add(run.Last!);
        if (rally is { Next: null }) { board = _checking ? new Leaderboard(null) : Boards.Rally(); place = board.Add(rally.Sum()); if (board.Trouble is { } t) GD.PushWarning($"Rally leaderboard {t}"); }
        await ToSignal(GetTree().CreateTimer(1.1, false), SceneTreeTimer.SignalName.Timeout);
        if (_leaving || run.State != StageRun.Phase.Finished || _finish != null) return; // already driving again
        _finish = new FinishPanel
        {
            Run = run, Rally = rally, RallyPlace = place, RallyBoard = board, Setups = _car.Setups, Home = () => { if (rally is { Next: not null }) AskLeave(); else Home(); }, Pause = () => Pause(true), Watch = Watch,
            Again = () => { if (rally != null) { _rally = new Rally(rally.Start); Load(_session! with { Track = _rally.Route[0].Id, Tyres = rally.Done[0].Tyres, Hour = _rally.Hour }); } else Restart(); },
            Next = tyres => Load(new(Mode.Rally, rally!.Next!.Id, tyres, _car.Info.Id, rally.Hour)),
        };
        _hud.Visible = false; // the panel says it all
        _hud.GetParent().AddChild(_finish);
        _hud.GetParent().MoveChild(_finish, _hud.GetIndex() + 1); // under the pause menu
    }

    /// <summary>Shows the run just finished. The results wait behind it.</summary>
    void Watch()
    {
        if (_replay != null || _leaving || _run is not { Tape.Count: > 30 } run || _finish == null) return;
        _finish.Visible = false; _ffb.Force = 0; int view = _camera.View; _camera.View = _settings.ReplayView == Replay.TvView ? Replay.TvView : CarCamera.Usable(_settings.ReplayView);
        run.ProcessMode = ProcessModeEnum.Disabled; _hud.Replaying = _hud.Visible = true; TidyUp();
        _replay = new Replay { Run = run, Car = _car, World = run.World, Camera = _camera, Audio = _audio, Sky = _sky, Close = End };
        _hud.GetParent().AddChild(_replay); _hud.GetParent().MoveChild(_replay, _hud.GetIndex() + 1);
        if (_replay.Tv == null && _camera.View == Replay.TvView) _camera.View = 1;

        void End()
        {
            var old = _replay; _replay = null; old!.End(); old.GetParent().RemoveChild(old); old.QueueFree();
            run.ProcessMode = ProcessModeEnum.Inherit; _hud.Replaying = _hud.Visible = false; _camera.View = view; _camera.CallDeferred(CarCamera.MethodName.Snap);
            _controls.Settle(); _finish!.Visible = true; _finish.Pick("Watch");
        }
    }

    /// <summary>Back to the start line: a new run on a stage, or simply the start of a free drive.</summary>
    void Restart()
    {
        _finish?.QueueFree(); _finish = null; _hud.Visible = true;
        if (_run != null) _run.Restart(); else _car.Teleport(_world.StartPose);
        _controls.Settle();
        _camera.CallDeferred(CarCamera.MethodName.Snap);
    }

    void ResetToRoad()
    {
        if (_run is { State: not StageRun.Phase.Running }) { if (_rally == null) Restart(); return; } // at the finish, R starts again
        _car.Teleport(_run?.ResetPose ?? _world.ResetPose(_car.GlobalPosition));
        _camera.CallDeferred(CarCamera.MethodName.Snap);
    }

    public override void _Notification(int what)
    {
        // Closing the window with the menu open must not lose changes.
        if (what == NotificationWMCloseRequest && !_checking) _settings?.Save();
    }

    public override void _ExitTree()
    {
        _ffb.Force = 0;
        if (!_leaving) _ffb.Quit(); // otherwise the next scene goes on using it
    }
}
