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
    EngineSound _sound = null!;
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
        var l = new float[Block]; var r = new float[Block]; var frames = new Vector2[Block];
        float gain = 0;
        while (_run)
        {
            if (_out!.GetFramesAvailable() < Block) { Thread.Sleep(2); continue; }
            _sound.Fill(l, r);
            float target = _silent ? 0 : 1, ease = _started ? 0.002f : 0.00005f; // the first time it fades in over about a second
            if (gain > 0.95f) _started = true;
            for (int i = 0; i < Block; i++)
            {
                gain += (target - gain) * ease;
                frames[i] = new Vector2(l[i], r[i]) * gain;
            }
            _out.PushBuffer(frames);
            _level.Add(frames.Max(f => Mathf.Abs(f.X)));
        }
    }

    public override void _Process(double delta)
    {
        // While loading, the first pictures take long and the car is still being set down. Wait for smooth running.
        if (delta < 0.1) { _frames++; _shown += delta; }
        bool ready = _frames > 8 && _shown > 0.4;
        _silent = GetTree().Paused || !ready;
        _sound.Pops = Settings.Pops;
        VolumeDb = Settings.Volume > 0.01f ? Mathf.LinearToDb(Settings.Volume) : -80;
        Car.Sim.Feed(_sound, Car.LinearVelocity.Length(), Camera.View == 2 ? 1 : 0);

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
