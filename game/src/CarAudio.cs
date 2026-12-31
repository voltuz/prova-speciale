using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Plays the synthesised car sound. A separate thread keeps the buffer full, so slow frames don't crackle.</summary>
public partial class CarAudio : AudioStreamPlayer
{
    const int Rate = 44100, Block = 256;
    public PlayerCar Car = null!;
    public CarCamera Camera = null!;
    public Settings Settings = null!;
    /// <summary>In a TV replay: what the microphone of the camera on air hears. Null while the sound comes from beside the car.</summary>
    public Surroundings? Roadside;
    /// <summary>-1 with the car pointing at that microphone, 1 with its exhausts toward it.</summary>
    public float Behind;
    public bool Mute;
    /// <summary>The co-driver's microphone, and how loud the player wants it.</summary>
    public Intercom Mic { get; } = new(Rate);
    public volatile float MicLevel;
    Vector3 _before; float _knocked;
    EngineSound _sound = null!;
    TrackSound _track = null!;
    volatile bool _away;
    AudioStreamGeneratorPlayback? _out;
    Thread? _thread;
    volatile bool _run, _silent = true; // quiet until the game is really on screen
    int _frames;
    double _shown;
    volatile bool _started;
    float _lastLoad;
    readonly List<float> _level = [];
    /// <summary>Loudest sample in each 50 ms since the start, 0 to 1. For the automatic check.</summary>
    public float[] Levels => [.. _level.ToArray().Chunk(9).Select(c => c.Max())];
    int _airborne;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _sound = new EngineSound(Rate, Car.Sim.Spec.Engine);
        _track = new TrackSound(Rate);
        Stream = new AudioStreamGenerator { MixRate = Rate, BufferLength = 0.045f };
        Play();
        _out = GetStreamPlayback() as AudioStreamGeneratorPlayback;
        if (_out == null) return;
        _run = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "CarAudio", Priority = System.Threading.ThreadPriority.AboveNormal };
        _thread.Start();
    }

    void Loop()
    {
        var frames = new Vector2[Block];
        while (_run)
        {
            if (_out!.GetFramesAvailable() < Block) { Thread.Sleep(2); continue; }
            Render(frames);
            _out.PushBuffer(frames);
            _level.Add(frames.Max(f => Mathf.Abs(f.X)));
        }
    }

    readonly System.Collections.Concurrent.ConcurrentQueue<Bang> _bangs = new();
    /// <summary>The next bang from the exhausts, for the flames.</summary>
    public bool NextBang(out Bang bang) => _bangs.TryDequeue(out bang);

    float _gain, _mix; float[] _l = [], _r = [], _tl = [], _tr = [];

    /// <summary>The check takes the sound from here at its own pace instead of from the loudspeaker.</summary>
    public void ByHand() { _run = false; _thread?.Join(500); _thread = null; }

    public void Render(Vector2[] frames)
    {
        int n = frames.Length; if (_l.Length != n) { _l = new float[n]; _r = new float[n]; _tl = new float[n]; _tr = new float[n]; }
        _sound.Fill(_l, _r);
        while (_sound.Fired.TryDequeue(out var bang)) if (!_silent && _bangs.Count < 32) _bangs.Enqueue(bang);
        bool track = _away || _mix > 0.001f;
        if (track) { _l.CopyTo(_tl, 0); _r.CopyTo(_tr, 0); _track.Process(_tl, _tr); }
        float target = _silent ? 0 : 1, ease = _started ? 0.002f : 0.00005f; // the first time it fades in over about a second
        if (_gain > 0.95f) _started = true;
        for (int i = 0; i < n; i++)
        {
            _gain += (target - _gain) * ease;
            _mix += ((_away ? 1 : 0) - _mix) * 0.002f;
            frames[i] = (track ? new Vector2(Mathf.Lerp(_l[i], _tl[i], _mix), Mathf.Lerp(_r[i], _tr[i], _mix)) : new Vector2(_l[i], _r[i])) * _gain;
            float mic = Mic.Next((_l[i] + _r[i]) * 0.5f) * MicLevel * _gain; frames[i] += new Vector2(mic * 0.85f, mic);
        }
    }

    public override void _Process(double delta)
    {
        // While loading, the first pictures take long and the car is still being set down. Wait for smooth running.
        if (delta < 0.1) { _frames++; _shown += delta; }
        bool ready = _frames > 8 && _shown > 0.4;
        _silent = GetTree().Paused || Mute || !ready;
        _sound.Pops = Settings.Pops;
        if (Roadside != null) _track.Hear(Roadside);
        _away = Roadside != null; _sound.Away = _away ? 1 : 0; _sound.Behind = Behind;
        Car.Sim.Feed(_sound, Car.Motion.Length(), Camera.Inside ? 1 : 0);

        // What the car goes past, worked out from where it is, so a replay has it too.
        _sound.Wind = Settings.Wind; var here = Car.GlobalPosition; Vector3 right = Car.GlobalBasis.X; float moved = here.DistanceTo(_before);
        if (ready && !_silent && moved is > 0.02f and < 8) Car.World.Passing(_before, here, (size, side) => _sound.Pass(size, side)); _before = here;
        var (wallL, wallR) = Car.World.WallsBeside(here); if (Car.Motion.Dot(-Car.GlobalBasis.Z) < 0) (wallL, wallR) = (wallR, wallL); _sound.WallL = wallL; _sound.WallR = wallR;
        // A knock when the body meets a wall.
        float knock = Car.Knocked; if (ready && knock > 1 && knock > _knocked + 0.5f) _sound.Thump(Mathf.Clamp(knock * 0.09f, 0.15f, 0.9f)); _knocked = knock;

        // A thump when the car lands or bottoms out.
        float load = 0;
        foreach (var w in Car.Sim.Wheels) load += w.Load;
        load /= Car.Mass * 9.81f;
        if (ready && load > 2.1f && _lastLoad <= 2.1f && _airborne > 3) _sound.Thump(Mathf.Clamp((load - 1.6f) * 0.45f, 0.2f, 1));
        _airborne = Car.Sim.GroundedWheels < 2 ? _airborne + 5 : Math.Max(_airborne - 1, 0);
        _lastLoad = load;
    }

    public override void _ExitTree()
    {
        _run = false;
        _thread?.Join(500);
        Stop();
    }

    /// <summary>How often the buffer ran dry. For the automatic check.</summary>
    public int Gaps => _out?.GetSkips() ?? 0;
    public bool Running => _run && _thread is { IsAlive: true };
}
