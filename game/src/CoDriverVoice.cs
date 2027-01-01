using System.Text.Json;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The co-driver in your headphones: counts down, reads the pace notes and says when it's over.</summary>
public partial class CoDriverVoice : AudioStreamPlayer
{
    sealed record Line(string Text, float Length);
    public StageRun Run = null!;
    public Settings Settings = null!;
    /// <summary>Plays what his microphone picks up. The engine itself stays as loud as it is while he speaks.</summary>
    public CarAudio Engine = null!;

    static readonly Dictionary<string, AudioStream> Loaded = [];
    readonly Dictionary<string, Line> _lines = JsonSerializer.Deserialize<Dictionary<string, Line>>(Godot.FileAccess.GetFileAsString("res://data/voice.json"), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    CoDriver _mind = null!;
    StageRun.Phase _was = StageRun.Phase.Finished;
    int _count;
    float _talk, _quiet = 9, _jolt, _slow = 1;
    readonly HashSet<string> _second = []; // calls whose other recording comes next
    /// <summary>How far bumps have moved the voice so far, as a share of its pitch. For the automatic check.</summary>
    public float Shaken { get; private set; }
    /// <summary>Breaths taken since the start line. For the automatic check.</summary>
    public int Breaths { get; private set; }
    /// <summary>Every recording started since the start line, and the calls as they were made. For the automatic check.</summary>
    public readonly List<string> Said = [];
    public IReadOnlyList<CoDriver.Spoken> Calls => _mind.Log;
    /// <summary>
    /// Seconds from a picture on screen to his voice. Started together, the picture seems late: it has to pass through the graphics card and the monitor, and
    /// the eye has to find it, while the ear has the first word at once. He plans that much earlier, so that he is heard where he always was.
    /// </summary>
    public const float PictureFirst = 0.2f;
    readonly Queue<(string clip, float at)> _soon = []; float _time;
    readonly List<CoDriver.Picture> _row = [];
    /// <summary>What he has read and still lies ahead, for the pictures on screen. Also when he is turned off.</summary>
    public List<CoDriver.Picture> Row() { if (Run.State == StageRun.Phase.Running) _mind.Row(Run.Distance, _row); else _row.Clear(); return _row; }
    /// <summary>Recordings that were asked for but don't exist.</summary>
    public readonly List<string> Missing = [];

    public override void _Ready()
    {
        if (AudioServer.GetBusEffectCount(0) == 0) AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.3f }); // voice and engine together may be too much
        _mind = new CoDriver(Run.World.Route, _lines.ToDictionary(l => l.Key, l => l.Value.Length));
        foreach (string name in _lines.Keys.SelectMany(n => new[] { n, n + "_b" })) if (!Loaded.ContainsKey(name) && GD.Load<AudioStream>($"res://voice/{name}.ogg") is { } s) Loaded[name] = s;
    }

    public override void _ExitTree() { Engine.Mic.Open = false; }

    void Say(string name)
    {
        Said.Add(name);
        string take = _second.Remove(name) ? name + "_b" : name; if (take == name) _second.Add(name); // nobody says it the same way twice
        if (!Loaded.TryGetValue(take, out var stream)) { Missing.Add(take); return; }
        _talk = _lines[name].Length + 0.12f;
        if (Settings.CoDriver < 0.01f) return;
        Stream = stream; Shape(); Play();
    }

    /// <summary>He is strapped into the same car: bumps push the air out of him, and speed makes him tense.</summary>
    void Shape()
    {
        PitchScale = 1 + 0.035f * Mathf.Min(1, Run.Car.Motion.Length() / 40) + 0.045f * _jolt;
        VolumeDb = Mathf.LinearToDb(Settings.CoDriver * 2.34375f) + 1.5f * _jolt;
    }

    void Ride(float dt)
    {
        float load = 0; foreach (var w in Run.Car.Sim.Wheels) load += w.Load;
        load /= Run.Car.Mass * 9.81f;
        _slow += (load - _slow) * Mathf.Min(1, dt * 1.5f);                                             // long dips are not a jolt
        _jolt += (Mathf.Clamp((load - _slow) * 1.6f, -1, 1) - _jolt) * Mathf.Min(1, dt * 28);
        if (_talk > 0) Shaken = Mathf.Max(Shaken, 0.045f * Mathf.Abs(_jolt));
        Engine.Mic.Speed = Run.Car.Motion.Length(); Engine.Mic.Shake = Mathf.Abs(_jolt); Engine.MicLevel = Settings.CoDriver * 0.5f; // more, and it hides the words
        if (Playing) Shape();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        // Slow frames while a stage loads must not swallow the countdown.
        if (Run.State != _was)
        {
            _soon.Clear(); if (Run.State is StageRun.Phase.Countdown or StageRun.Phase.Waiting) { Stop(); _mind.Restart(); Said.Clear(); _count = 6; }
            if (Run.State == StageRun.Phase.Running) Say("go");
            if (Run.State == StageRun.Phase.Finished && _was == StageRun.Phase.Running) Say(Run.NewBest ? "finish_best" : "finish");
            _was = Run.State;
        }
        else if (Run.State == StageRun.Phase.Countdown && Run.CountdownLeft > _count) { _soon.Clear(); Stop(); _mind.Restart(); Said.Clear(); _count = 6; } // started again during the countdown
        _mind.Lead = 1.2f + 0.5f * Settings.CallEarly + PictureFirst; _time += dt;
        if (Run.State == StageRun.Phase.Countdown && Mathf.CeilToInt(Run.CountdownLeft) is var n && n < _count && n is >= 1 and <= 5) { _count = n; Say("n" + n); }
        if (Run.State == StageRun.Phase.Running && (Run.Clock > 0.45f || _talk <= 0) && _mind.Step(dt, Run.Distance, Run.Car.Motion.Length()) is { } clip) _soon.Enqueue((clip, _time + PictureFirst));
        if (_soon.TryPeek(out var due) && _time >= due.at - dt / 2) { _soon.Dequeue(); Say(due.clip); }
        _talk -= dt; Ride(dt);
        bool speaks = _talk > 0; _quiet = speaks ? 0 : _quiet + dt;
        if (Run.State == StageRun.Phase.Running && _quiet >= 0.1f && _quiet - dt < 0.1f) { Engine.Mic.Breathe(0.6f + 0.4f * Mathf.Min(1, Run.Car.Motion.Length() / 35)); Breaths++; }
        Engine.Mic.Open = _quiet < 0.5f;
    }
}
