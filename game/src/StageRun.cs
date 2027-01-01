using System.Text.Json;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Runs a timed stage: countdown, splits, finish, best times and the ghost of your best run.</summary>
public partial class StageRun : Node
{
    /// <summary>Waiting: on the start line until handbrake and clutch are held, then the countdown.</summary>
    public enum Phase { Waiting, Countdown, Running, Finished }
    public sealed class Record { public float Time { get; set; } public float[] Splits { get; set; } = []; public float[] Ghost { get; set; } = []; }

    public PlayerCar Car = null!;
    public StageWorld World = null!;
    public Controls Controls = null!;
    public Hud Hud = null!;
    public bool Saving = true;
    public Settings Settings = null!;
    public SkyLight Sky = null!;
    /// <summary>Local time at which this stage is started, every time anew.</summary>
    public float Hour;
    double _filmedAt;
    /// <summary>Local time at a moment of the tape.</summary>
    public double HourAt(float tape) => _filmedAt + tape / 3600.0;

    public Phase State { get; private set; }
    public float Clock { get; private set; }
    public float CountdownLeft { get; private set; }
    public float Distance { get; private set; }
    public readonly List<float> Splits = [];
    /// <summary>The run to beat, driven by the ghost and used for split gaps, and the car it was driven with.</summary>
    public Record? Best { get; private set; }
    public CarInfo BestCar { get; private set; } = Cars.First;
    /// <summary>The finished run is the fastest with this car. It may still be slower than another car's.</summary>
    public bool NewBest { get; private set; }
    readonly Dictionary<CarInfo, Record> _records = [];
    bool _staged; // a check chose the ghost

    const float GhostStep = 0.1f;
    readonly List<float> _track = [];
    Node3D? _ghost;
    ShaderMaterial? _ghostLook;
    float _ghostStrength;
    /// <summary>How solid the ghost is drawn and how far away it is. For the automatic check.</summary>
    public float GhostShown => _ghostStrength;
    public float GhostGap { get; private set; }
    int _index;
    /// <summary>The whole drive, for the replay.</summary>
    public ReplayTape Tape { get; private set; } = new();
    /// <summary>Tape time at which the finish was crossed.</summary>
    public float FinishedAt { get; private set; }
    int _tick; float _stood;
    Vector3? _nose, _tail; // where the two ends of the car were a tick ago

    /// <summary>Records from before the start until the car has stopped after the finish.</summary>
    void Film(float dt)
    {
        if (_stood > 1.5f || Tape.Length > 1800) return;
        if (State == Phase.Finished) _stood = Car.LinearVelocity.Length() < 0.3f ? _stood + dt : 0;
        if (_tick++ % (Engine.PhysicsTicksPerSecond / ReplayTape.Rate) == 0) Tape.Add(Car.Moment(Clock));
    }

    /// <summary>The leaderboard of this stage, the run just finished and its place there, 0 when it was too slow.</summary>
    public Leaderboard Board { get; private set; } = null!;
    public Result? Last { get; private set; }
    public int Place { get; private set; }
    /// <summary>Called once at the finish, after everything is saved.</summary>
    public Action Done = () => { };
    public const string HandbrakeName = "Handbrake", ClutchName = "Clutch";
    float _ready;
    float _abs, _traction, _stability; bool _auto; // the strongest help at any moment of the run

    public static Record? LoadBest(string stage, CarInfo car)
    {
        string file = Boards.BestFile(stage, car);
        try { return File.Exists(file) ? JsonSerializer.Deserialize<Record>(File.ReadAllText(file)) : null; }
        catch (Exception e) when (e is JsonException or IOException) { GD.PushWarning($"Best time could not be read: {e.Message}"); return null; }
    }

    public override void _Ready()
    {
        if (Saving) foreach (var car in Cars.All) if (LoadBest(World.Id, car) is { } r) _records[car] = r;
        Board = Saving ? Boards.Stage(World.Id) : new Leaderboard(null);
        Restart();
    }

    /// <summary>Picks the ghost by the player's setting: the fastest run with this car, or with any.</summary>
    void PickGhost()
    {
        if (_staged) return;
        var pick = _records.Where(r => Settings.GhostEver || r.Key == Car.Info).OrderBy(r => r.Value.Time).ToArray();
        Best = pick.Length > 0 ? pick[0].Value : null; BestCar = pick.Length > 0 ? pick[0].Key : Car.Info;
    }

    public void Restart()
    {
        PickGhost();
        State = Phase.Waiting; _ready = 0; Main.TidyUp();
        CountdownLeft = 5;
        Clock = 0;
        NewBest = false;
        Splits.Clear();
        _track.Clear(); Tape.Clear(); _tick = 0; _stood = 0; _filmedAt = Hour; Sky.Set(Hour);
        _index = World.Route.StartIndex; _nose = _tail = null;
        Car.Teleport(World.StartPose);
        World.Daring?.Restart();
        _abs = _traction = _stability = 0; _auto = false;
        Controls.Held = true;
        Controls.Takeover = null;
        _ghost?.QueueFree();
        _ghost = null;
        if (Best is { Ghost.Length: > 14 })
        {
            _ghost = new CarModel(BestCar, BestCar == Car.Info ? Car.Sim.Spec : CarSpec.Parse(BestCar.Data, BestCar.Setups[0])) { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off, Visible = false };
            _ghostLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ghost.gdshader") };
            foreach (var n in _ghost.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                for (int i = 0; i < n.Mesh.GetSurfaceCount(); i++) n.SetSurfaceOverrideMaterial(i, _ghostLook);
                n.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
            World.AddChild(_ghost);
        }
    }

    /// <summary>Starts again with the current drive as the ghost, a little ahead in time. For the automatic check.</summary>
    public void RaceThisRun(float ahead)
    {
        _staged = true; BestCar = Car.Info;
        Best = new Record { Time = 999, Ghost = [.. _track.Skip((int)(ahead / GhostStep) * 7)] };
        Restart();
    }

    /// <summary>Goes straight to the finish of a drive recorded before. For the automatic check.</summary>
    public void Finished(ReplayTape tape)
    {
        Tape = tape; _stood = 9; Clock = tape[tape.Count - 1].Clock; Controls.Held = false; State = Phase.Running;
        foreach (float s in World.Route.File.Splits) for (int i = 0; i < tape.Count; i++) if (World.Route.At(World.Route.Nearest(tape[i].Position.X, tape[i].Position.Z)) >= s) { Splits.Add(tape[i].Clock); break; }
        Car.DriveOn(tape[tape.Count - 1]); Finish();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (State == Phase.Waiting)
        {
            // Held for a moment, so that the button that chose "Drive it again" doesn't count. Letting go later stops nothing.
            _ready = Controls.AtTheStart(HandbrakeName) && Controls.AtTheStart(ClutchName) ? _ready + dt : 0;
            if (_ready < 0.5f && Controls.AutoDriver == null) return;
            State = Phase.Countdown; _filmedAt = Sky.Hour;
        }
        Film(dt);
        if (State == Phase.Countdown)
        {
            CountdownLeft -= dt;
            if (CountdownLeft <= 0) { State = Phase.Running; Controls.Held = false; float before = Tape.Length; Tape.Start(3.5f); _filmedAt += Math.Max(0, before - Tape.Length) / 3600.0; }
            return;
        }
        var p = Car.GlobalPosition;
        _index = World.Route.Nearest(p.X, p.Z, _index);
        Distance = World.Route.At(_index);
        if (State == Phase.Finished) return;

        Clock += dt;
        var help = Car.Sim.Assists; _abs = Mathf.Max(_abs, help.Abs); _traction = Mathf.Max(_traction, help.Traction); _stability = Mathf.Max(_stability, help.Stability); _auto |= help.AutoGears;
        if (Clock >= _track.Count / 7 * GhostStep)
        {
            var q = Car.GlobalBasis.GetRotationQuaternion();
            _track.AddRange([p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W]);
        }
        var marks = World.Route.File.Splits;
        if (Splits.Count < marks.Length && Distance >= marks[Splits.Count])
            Splits.Add(Clock); // shown in the results only: the player finds times on screen distracting while driving
        // Only the line itself counts, between the posts and forward, with whichever end of the car gets there first.
        var body = Car.Info.Boxes[0]; var basis = Car.GlobalBasis; bool nose = Through(ref _nose, p + basis.Z * (body.back - body.size.Z / 2)), tail = Through(ref _tail, p + basis.Z * (body.back + body.size.Z / 2));
        if (Splits.Count == marks.Length && (nose || tail)) Finish();
        else if (Missed) Hud.Say("You drove past the finish line, not across it. Go back, or press {Reset car}.", 0.3);
    }

    bool Through(ref Vector3? was, Vector3 now)
    {
        var from = was ?? now; was = now;
        return from.DistanceSquaredTo(now) < 9 && World.Route.Through(World.Route.FinishIndex, new(from.X, from.Y, from.Z), new(now.X, now.Y, now.Z)); // further is a jump to another place, not driving
    }

    /// <summary>The car is beyond the finish, but came there beside the line. The clock runs on.</summary>
    public bool Missed => State == Phase.Running && _index > World.Route.FinishIndex + 1;

    /// <summary>Where the car is put back on the road. Never beyond the finish line, which still has to be crossed.</summary>
    public Transform3D ResetPose => World.PoseAt(Math.Min(World.Route.Nearest(Car.GlobalPosition.X, Car.GlobalPosition.Z), World.Route.FinishIndex - 10));

    void Finish()
    {
        State = Phase.Finished; FinishedAt = Tape.Length;
        NewBest = !_records.TryGetValue(Car.Info, out var own) || Clock < own.Time;
        PreviousBest = Best?.Time; PreviousSplits = Best?.Splits ?? [];
        Last = new Result { Time = Clock, Splits = [.. Splits], Date = DateTime.Now, Car = Car.Sim.Spec.Name, Tyres = Car.Setup, Abs = _abs, Traction = _traction, Stability = _stability, AutoGears = _auto, Hour = Hour };
        Place = Board.Add(Last);
        if (Board.Trouble is { } t) GD.PushWarning($"Leaderboard {t}");
        if (NewBest)
        {
            // It becomes the ghost at the next start.
            var record = _records[Car.Info] = new Record { Time = Clock, Splits = [.. Splits], Ghost = [.. _track] };
            try { if (Saving) File.WriteAllText(Boards.BestFile(World.Id, Car.Info), JsonSerializer.Serialize(record)); }
            catch (IOException e) { GD.PushWarning($"Best time could not be saved: {e.Message}"); }
        }
        Controls.Takeover = RollOut;
        Done();
    }

    /// <summary>Follows the road past the finish and stops well before it ends.</summary>
    CarInput RollOut(Vehicle v)
    {
        float speed = v.ForwardSpeed; var p = Car.GlobalPosition;
        if (speed < 1) return new CarInput { Brake = 1, Handbrake = 1, ClutchPedal = 1 };
        var to = World.Point(Math.Min(_index + (int)((6 + speed * 0.5f) / StageRoute.Step), World.Count - 1)) - new Vector2(p.X, p.Z);
        float angle = new Vector2(-Car.GlobalBasis.Z.X, -Car.GlobalBasis.Z.Z).AngleTo(to), left = Mathf.Max((World.Count - 1 - _index) * StageRoute.Step - 35, 4);
        return new CarInput { Brake = Mathf.Clamp(speed * speed / (2 * left) / 9, 0.12f, 1), Steer = Mathf.Clamp(angle * 1.2f, -v.Spec.MaxSteer, v.Spec.MaxSteer) };
    }
    public float? PreviousBest { get; private set; }
    public float[] PreviousSplits { get; private set; } = [];

    public override void _Process(double delta)
    {
        if (_ghost == null || Best == null) return;
        // Draw it for the same moment as the car, which is shown between two physics ticks. Otherwise the two shake against each other.
        float tick = 1f / Engine.PhysicsTicksPerSecond, now = Mathf.Max(0, Clock - tick * (1 - (float)Engine.GetPhysicsInterpolationFraction()));
        int n = Best.Ghost.Length / 7; float at = now / GhostStep; int i = (int)at;
        if (State != Phase.Running || i + 1 >= n || Settings.GhostOff) { _ghost.Visible = false; _ghostStrength = 0; return; }
        float t = at - i; var where = Pos(i).Lerp(Pos(i + 1), t);
        _ghost.GlobalTransform = new Transform3D(new Basis(Rot(i).Normalized().Slerp(Rot(i + 1).Normalized(), t)), where);
        // Fades away smoothly as you drive through it, instead of switching on and off at one distance.
        GhostGap = Car.GetGlobalTransformInterpolated().Origin.DistanceTo(where);
        float want = 0.55f * Mathf.SmoothStep(2.5f, 11, GhostGap);
        _ghostStrength = Mathf.MoveToward(_ghostStrength, want, (float)delta * 0.9f);
        _ghost.Visible = _ghostStrength > 0.031f; // the pattern leaves out every pixel below that
        _ghostLook!.SetShaderParameter("strength", _ghostStrength);
        Vector3 Pos(int k) => new(Best.Ghost[k * 7], Best.Ghost[k * 7 + 1], Best.Ghost[k * 7 + 2]);
        Quaternion Rot(int k) => new(Best.Ghost[k * 7 + 3], Best.Ghost[k * 7 + 4], Best.Ghost[k * 7 + 5], Best.Ghost[k * 7 + 6]);
    }

    public static string Format(float t) => $"{(int)(t / 60)}:{t % 60:00.00}";
}
