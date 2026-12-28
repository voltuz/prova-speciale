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
    readonly EngineSound _sound = new(Rate);
    AudioStreamGeneratorPlayback? _out;
    Thread? _thread;
    volatile bool _run, _silent;
    float _lastLoad;
    int _airborne;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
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
            float target = _silent ? 0 : 1;
            for (int i = 0; i < Block; i++)
            {
                gain += (target - gain) * 0.002f;
                frames[i] = new Vector2(l[i], r[i]) * gain;
            }
            _out.PushBuffer(frames);
        }
    }

    public override void _Process(double delta)
    {
        _silent = GetTree().Paused;
        _sound.Pops = Settings.Pops;
        VolumeDb = Settings.Volume > 0.01f ? Mathf.LinearToDb(Settings.Volume) : -80;
        Car.Sim.Feed(_sound, Car.LinearVelocity.Length(), Camera.View == 2 ? 1 : 0);

        // A thump when the car lands or bottoms out.
        float load = 0;
        foreach (var w in Car.Sim.Wheels) load += w.Load;
        load /= Car.Mass * 9.81f;
        if (load > 2.1f && _lastLoad <= 2.1f && _airborne > 3) _sound.Thump(Mathf.Clamp((load - 1.6f) * 0.45f, 0.2f, 1));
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
