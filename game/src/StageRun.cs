using System.Text.Json;
using Godot;

namespace RallyGame;

/// <summary>Runs a timed stage: countdown, splits, finish, best times and the ghost of your best run.</summary>
public partial class StageRun : Node
{
    public enum Phase { Countdown, Running, Finished }
    public sealed class Record { public float Time { get; set; } public float[] Splits { get; set; } = []; public float[] Ghost { get; set; } = []; }

    public PlayerCar Car = null!;
    public StageWorld World = null!;
    public Controls Controls = null!;
    public Hud Hud = null!;
    public bool Saving = true;

    public Phase State { get; private set; }
    public float Clock { get; private set; }
    public float CountdownLeft { get; private set; }
    public float Distance { get; private set; }
    public readonly List<float> Splits = [];
    public Record? Best { get; private set; }
    public bool NewBest { get; private set; }

    const float GhostStep = 0.1f;
    readonly List<float> _track = [];
    Node3D? _ghost;
    ShaderMaterial? _ghostLook;
    float _ghostStrength;
    /// <summary>How solid the ghost is drawn and how far away it is. For the automatic check.</summary>
    public float GhostShown => _ghostStrength;
    public float GhostGap { get; private set; }
    int _index;

    string File => ProjectSettings.GlobalizePath($"user://best_{World.Id}.json");

    public override void _Ready()
    {
        try { if (Saving && System.IO.File.Exists(File)) Best = JsonSerializer.Deserialize<Record>(System.IO.File.ReadAllText(File)); }
        catch (Exception e) when (e is JsonException or IOException) { GD.PushWarning($"Best time could not be read: {e.Message}"); }
        Restart();
    }

    public void Restart()
    {
        State = Phase.Countdown;
        CountdownLeft = 5;
        Clock = 0;
        NewBest = false;
        Splits.Clear();
        _track.Clear();
        _index = World.Route.StartIndex;
        Car.Teleport(World.StartPose);
        World.Daring?.Restart();
        Controls.Held = true;
        _ghost?.QueueFree();
        _ghost = null;
        if (Best is { Ghost.Length: > 14 })
        {
            _ghost = new CarModel(Car.Sim.Spec) { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off, Visible = false };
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
        Best = new Record { Time = 999, Ghost = [.. _track.Skip((int)(ahead / GhostStep) * 7)] };
        Restart();
    }

    /// <summary>Time gained or lost against the best run at the last split, if there is one.</summary>
    public float? LastSplitGap => Splits.Count > 0 && Best is { } b && b.Splits.Length >= Splits.Count ? Splits[^1] - b.Splits[Splits.Count - 1] : null;

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (State == Phase.Countdown)
        {
            CountdownLeft -= dt;
            if (CountdownLeft <= 0) { State = Phase.Running; Controls.Held = false; }
            return;
        }
        var p = Car.GlobalPosition;
        _index = World.Route.Nearest(p.X, p.Z, _index);
        Distance = World.Route.At(_index);
        if (State == Phase.Finished) return;

        Clock += dt;
        if (Clock >= _track.Count / 7 * GhostStep)
        {
            var q = Car.GlobalBasis.GetRotationQuaternion();
            _track.AddRange([p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W]);
        }
        var marks = World.Route.File.Splits;
        if (Splits.Count < marks.Length && Distance >= marks[Splits.Count])
        {
            Splits.Add(Clock);
            string gap = LastSplitGap is { } g ? $"   {g:+0.00;-0.00}" : "";
            Hud.Say($"Split {Splits.Count}   {Format(Clock)}{gap}", 4);
        }
        if (Splits.Count == marks.Length && _index >= World.Route.FinishIndex) Finish();
    }

    void Finish()
    {
        State = Phase.Finished;
        NewBest = Best == null || Clock < Best.Time;
        PreviousBest = Best?.Time;
        if (!NewBest) return;
        Best = new Record { Time = Clock, Splits = [.. Splits], Ghost = [.. _track] };
        if (!Saving) return;
        try { System.IO.File.WriteAllText(File, JsonSerializer.Serialize(Best)); }
        catch (IOException e) { GD.PushWarning($"Best time could not be saved: {e.Message}"); }
    }
    public float? PreviousBest { get; private set; }

    public override void _Process(double delta)
    {
        if (_ghost == null || Best == null) return;
        // Draw it for the same moment as the car, which is shown between two physics ticks. Otherwise the two shake against each other.
        float tick = 1f / Engine.PhysicsTicksPerSecond, now = Mathf.Max(0, Clock - tick * (1 - (float)Engine.GetPhysicsInterpolationFraction()));
        int n = Best.Ghost.Length / 7; float at = now / GhostStep; int i = (int)at;
        if (State != Phase.Running || i + 1 >= n) { _ghost.Visible = false; _ghostStrength = 0; return; }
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
