using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Plays back a finished run. The recorded moments go through the real car, so wheels, gauges, brake lights and sound all
/// work as they did. Besides the driving cameras there is the TV broadcast: cameramen along the stage, cut together live.
/// </summary>
public partial class Replay : Control
{
    public const int TvView = 3;
    static readonly string[] Views = ["Near camera", "Far camera", "Driver's seat", "TV cameras", "Cockpit"];

    public StageRun Run = null!;
    public PlayerCar Car = null!;
    public StageWorld World = null!;
    public CarCamera Camera = null!;
    public CarAudio Audio = null!;
    public SkyLight Sky = null!;
    DirectionalLight3D Sun => Sky.Light;
    public Action Close = () => { };

    ReplayTape Tape => Run.Tape;
    /// <summary>Null if there is too little on the tape to cut anything together.</summary>
    public Broadcast? Tv { get; private set; }
    public float Time { get; private set; }
    public bool Paused { get; private set; }
    public int Shot { get; private set; }
    /// <summary>For the automatic check: how long the programme took to put together.</summary>
    public double Prepared { get; private set; }
    CameraPose _pose; int _ears; Surroundings _around = new(); int _aroundShot = -1; bool _wasTv;
    double _hints = 7; float _shadows; bool _ended;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore;
        ProcessPriority = -10; // the car first, then the cameras and the sound that follow it
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Tv = Broadcast.Make(Tape, World.Crew(Car.GetRid()), World.Sees); if (Tv.Shots.Count == 0) Tv = null;
        Prepared = watch.Elapsed.TotalMilliseconds;
        Sky.Waiting = true; _shadows = Sun.DirectionalShadowMaxDistance; World.Daring?.SetProcess(false);
        Camera.Tv = Tv == null ? null : () => _pose;
        Jump(0);
    }

    /// <summary>Back to the place where the recording ended, and everything as it was. Called before it is removed.</summary>
    public void End()
    {
        Car.DriveOn(Tape[Tape.Count - 1]); World.Daring?.SetProcess(true);
        Sky.Set(Run.HourAt(Tape.Length)); Sky.Waiting = Sky.Television = false; Camera.Tv = null; Sun.DirectionalShadowMaxDistance = _shadows; Audio.Roadside = null; Audio.Mute = false;
    }

    /// <summary>Goes to a time on the tape. The people in the road live through the last half minute before it.</summary>
    public void Jump(float to)
    {
        Time = Mathf.Clamp(to, 0, Tape.Length); _ended = false; _ears++;
        if (World.Daring is { } daring)
        {
            daring.Restart();
            for (int i = Math.Max(0, (int)((Time - 30) * ReplayTape.Rate)); i < (int)(Time * ReplayTape.Rate); i += 2) People(daring, 2f / ReplayTape.Rate, Tape[i]);
        }
        Show(0); Camera.Snap();
    }

    static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    static void People(RoadCrowd daring, float dt, in CarMoment m) => daring.Step(dt, V(m.Position), new Basis(new Quaternion(m.Rotation.X, m.Rotation.Y, m.Rotation.Z, m.Rotation.W).Normalized()), V(m.Velocity));

    public override void _Process(double delta)
    {
        _hints -= delta; Repeat(delta);
        float dt = Paused ? 0 : (float)delta;
        if (dt > 0) { Time += dt; if (Time >= Tape.Length) { Time = Tape.Length; Paused = _ended = true; _hints = 99; } }
        Show(dt);
        QueueRedraw();
    }

    void Show(float dt)
    {
        var m = Tape.At(Time); Car.Show(m); Sky.Hour = Run.HourAt(Time);
        if (dt > 0 && World.Daring is { } daring) People(daring, Mathf.Min(dt, 0.05f), m);
        bool tv = Tv != null && Camera.View == TvView;
        Sun.DirectionalShadowMaxDistance = tv ? 190 : _shadows; Sky.Television = tv; // long lenses look further
        Audio.Mute = Paused; Audio.Roadside = null;
        if (Tv == null) return;
        _pose = Tv.At(Time, out int shot); if (tv != _wasTv) { _wasTv = tv; _ears++; }
        Shot = shot;
        if (tv) Audio.Roadside = Listen(m, shot);
    }

    Surroundings Listen(in CarMoment m, int shot)
    {
        var take = Tv!.Shots[shot].Take; if (_aroundShot != shot) { _around = World.Sounds(take.Spot); _aroundShot = shot; }
        var to = m.Position - _pose.Eye; float d = Mathf.Max(to.Length(), 0.5f); var way = to / d; var ahead = System.Numerics.Vector3.Transform(-System.Numerics.Vector3.UnitZ, m.Rotation);
        Audio.Behind = System.Numerics.Vector3.Dot(way, ahead); // looking at its tail when it points away from us
        float right = way.X * Mathf.Cos(_pose.Yaw) - way.Z * Mathf.Sin(_pose.Yaw);
        float closing = System.Numerics.Vector3.Dot(m.Velocity, way);
        return _around with
        {
            Distance = d, Leaving = closing, Pan = Mathf.Clamp(right * 1.3f, -1, 1), Speed = m.Velocity.Length(), Shot = _ears * 1000 + shot,
            Blocked = take.Seen((int)(Time / Editor.Beat)) || d < 12 ? 0 : 1, Cheer = Mathf.Clamp((closing < 0 ? 1.15f - d / 75 : 1.25f - d / 60) * m.Velocity.Length() / 12, 0.12f, 1),
        };
    }

    // --- Controls: the menu buttons, and whatever changes the camera while driving ---

    int _held; double _repeat;
    void Skip(int by) { Paused &= !_ended; Jump(Time + by * 5); _hints = Math.Max(_hints, 3); }
    void Repeat(double delta) { if (_held != 0 && (_repeat -= delta) <= 0) { _repeat = 0.25; Skip(_held); } }
    public void PlayPause() { if (_ended) { Jump(0); Paused = false; } else Paused = !Paused; _hints = Paused ? 99 : 3; }

    public override void _Input(InputEvent e)
    {
        int turn = 0; bool pressed = e.IsPressed(), used = true, pad = e is InputEventJoypadButton && Prompts.IsGamepad(e.Device);
        if (e is InputEventJoypadButton && !pad || e is not (InputEventKey or InputEventJoypadButton)) return;
        if (e is InputEventKey { Echo: true }) { GetViewport().SetInputAsHandled(); return; }
        switch (e)
        {
            case InputEventKey { PhysicalKeycode: Key.Left } or InputEventJoypadButton { ButtonIndex: JoyButton.DpadLeft }: turn = -1; break;
            case InputEventKey { PhysicalKeycode: Key.Right } or InputEventJoypadButton { ButtonIndex: JoyButton.DpadRight }: turn = 1; break;
            case InputEventKey { PhysicalKeycode: Key.Enter or Key.KpEnter or Key.Space } or InputEventJoypadButton { ButtonIndex: JoyButton.A }: if (pressed) PlayPause(); break;
            case InputEventKey { PhysicalKeycode: Key.Escape } or InputEventJoypadButton { ButtonIndex: JoyButton.B or JoyButton.Start }: if (pressed) { GetViewport().SetInputAsHandled(); MenuSound.Play(MenuSound.Kind.Back); Close(); } break; // or the results would take it too
            default: used = false; if (pressed) _hints = Math.Max(_hints, 4); break;
        }
        if (turn != 0) { if (pressed) { _held = turn; _repeat = 0.5; Skip(turn); } else if (_held == turn) _held = 0; }
        if (used && IsInsideTree()) { Prompts.Notice(e); GetViewport().SetInputAsHandled(); }
    }

    // --- On screen ---

    void Write(Vector2 at, string s, int size, Color c, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1)
    {
        DrawString(ThemeDB.FallbackFont, at + Vector2.One, s, align, width, size, new Color(0, 0, 0, 0.7f)); DrawString(ThemeDB.FallbackFont, at, s, align, width, size, c);
    }

    public override void _Draw()
    {
        var size = Size; float clock = Time < Tape.StartsAt ? 0 : Mathf.Min(Time - Tape.StartsAt, Run.Clock); Color dark = new(0.05f, 0.06f, 0.09f, 0.72f), gold = new("ffd54a");
        // Caption as on television: what, who, and the running time.
        DrawRect(new Rect2(24, 22, 58, 17), new Color("c42a22")); Write(new(24, 35), "REPLAY", 12, Colors.White, HorizontalAlignment.Center, 58);
        DrawRect(new Rect2(24, 41, 212, 40), dark); DrawRect(new Rect2(24, 41, 3, 40), gold);
        Write(new(34, 57), Stages.Find(World.Id).Title, 13, Colors.White); Write(new(34, 74), Car.Info.Name, 12, new Color(1, 1, 1, 0.75f)); Write(new(130, 75), StageRun.Format(clock), 18, gold, HorizontalAlignment.Right, 98);
        for (int k = 0; k < Run.Splits.Count; k++) if (clock >= Run.Splits[k] && clock < Run.Splits[k] + 5) { DrawRect(new Rect2(24, 83, 212, 20), dark); Write(new(34, 98), $"Split {k + 1}", 12, Colors.White); Write(new(130, 98), StageRun.Format(Run.Splits[k]), 13, Colors.White, HorizontalAlignment.Right, 98); }

        float show = Mathf.Clamp((float)_hints, 0, 1); if (show <= 0) return;
        float y = size.Y - 62, w = size.X - (Camera.View == TvView ? 48 : Hud.ReadoutWide + 48); DrawRect(new Rect2(0, y - 12, w + 48, 74), new Color(0, 0, 0, 0.5f * show));
        DrawRect(new Rect2(24, y, w, 4), new Color(1, 1, 1, 0.25f * show)); DrawRect(new Rect2(24, y, w * Time / Mathf.Max(Tape.Length, 0.1f), 4), gold with { A = show });
        foreach (float s in Run.Splits.Append(Run.Clock)) DrawRect(new Rect2(24 + w * (Tape.StartsAt + s) / Mathf.Max(Tape.Length, 0.1f), y - 2, 2, 8), new Color(1, 1, 1, show));
        string play = _ended ? "from the start" : Paused ? "play" : "pause";
        Prompts.Text(this, new(24, y + 14), $"{{Accept}} {play}   {{Change}} 5 seconds   {{Camera}} {Views[Camera.View]}   {{Back}} results", 13, new Color(1, 1, 1, show), w, true);
    }
}
