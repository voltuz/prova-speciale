using Godot;
using RallySim;
using System.Collections.Concurrent;
using N = System.Numerics;

namespace RallyGame;

/// <summary>
/// Brings the car on the turntable of the showroom to life: its engine runs in the same simulation as on a stage, with the clutch
/// down, so revs, limiter, boost, bangs and flames are the real ones. Also its lamps and, once somebody sits down in it, its cabin.
/// </summary>
public partial class ShowCar : Node3D
{
    public enum Run { Off, Cranking, Running, Dying }

    /// <summary>The floor of the garage, flat, at the height the wheels stand on.</summary>
    sealed class Floor(float y) : IGround
    {
        public bool Raycast(N.Vector3 from, N.Vector3 dir, float length, out GroundHit hit)
        {
            float d = dir.Y < -0.01f ? (y - from.Y) / dir.Y : -1; hit = new GroundHit { Distance = d, Point = from + dir * d, Normal = N.Vector3.UnitY, Surface = Surface.Tarmac }; return d >= 0 && d <= length;
        }
    }

    public readonly CarInfo Info; public readonly Vehicle Sim;
    public Run State { get; private set; }
    /// <summary>How far the throttle is down, 0 to 1.</summary>
    public float Throttle;
    public float Rpm { get; private set; }
    public bool Inside { get; private set; }
    public Cockpit? Cabin { get; private set; }
    public readonly ExhaustFire Fire; public readonly CarLights Lights;
    readonly CarModel _model; readonly CarSpec _spec; readonly Floor _floor; readonly ShowSound _sound; readonly Vector3 _stands;
    double _left; float _age, _gas, _roll, _rollSpeed, _before;

    public ShowCar(CarInfo info, string setup, CarModel model, Settings settings)
    {
        Info = info; _model = model; _spec = CarSpec.Parse(info.Data, setup); Sim = new Vehicle(_spec); Sim.Assists.AutoClutch = Sim.Assists.AutoGears = false; Sim.Reset();
        _floor = new(Sim.HubPosition(0).Y - _spec.WheelRadius); _stands = model.Position;
        AddChild(Lights = new CarLights(info, _spec, model)); foreach (var beam in Lights.GetChildren().OfType<SpotLight3D>()) beam.LightEnergy *= 0.035f; // the wall is a few metres away, not a hundred
        AddChild(Fire = new ExhaustFire(info, _spec)); AddChild(_sound = new ShowSound(_spec, settings)); CarLights.Claim(model);
    }

    /// <summary>The key: starts the engine, or stops it.</summary>
    public void Key()
    {
        _age = 0;
        if (State is Run.Off or Run.Dying) { State = Run.Cranking; Sim.Reset(); } else State = Run.Dying;
    }

    public void SitDown(bool inside)
    {
        Inside = inside; if (inside && Cabin == null) { AddChild(Cabin = new Cockpit(Info, _spec)); CarLights.Claim(Cabin); }
        if (Cabin != null) Cabin.Visible = inside;
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.05f); _age += dt; bool runs = State == Run.Running;
        _gas = Mathf.MoveToward(_gas, runs ? _age < 0.22f ? 0.45f : Throttle : 0, dt / (Throttle > _gas ? 0.05f : 0.07f)); // it catches with a little throttle
        if (State == Run.Cranking && _age > 0.85f) { State = Run.Running; _age = 0; }
        if (runs)
        {
            _left += dt; var body = new BodyState { Rotation = N.Quaternion.Identity }; var input = new CarInput { Throttle = _gas, ClutchPedal = 1, Handbrake = 1, Brake = 1 };
            for (; _left > 1 / 240.0; _left -= 1 / 240.0) Sim.Step(1 / 240f, body, input, _floor, out _, out _);
            Rpm = Sim.Rpm;
        }
        else
        {
            Rpm = State switch { Run.Cranking => 235 + 35 * Mathf.Sin(_age * 38), Run.Dying => Mathf.Max(0, Rpm - dt * (900 + Rpm * 2.2f)), _ => 0 };
            if (State == Run.Dying && Rpm <= 0) State = Run.Off;
            var m = new CarMoment(); Sim.Write(ref m); m.Rpm = Rpm; m.Throttle = m.Boost = 0; Sim.Show(m); // for the gauges
        }
        // A blip twists the car on its springs, along the way its crankshaft lies: across in the Lancias, lengthways in the Subaru.
        float push = Mathf.Clamp((Rpm - _before) / Mathf.Max(dt, 0.001f) / 12000, -1, 1); _before = Rpm; _rollSpeed += (push * 1.3f - _roll * 160 - _rollSpeed * 11) * dt; _roll += _rollSpeed * dt;
        _model.Position = _stands; _model.Rotation = Info.Id == "impreza" ? new(0, 0, _roll) : new(-_roll * 0.7f, 0, 0);

        _sound.Listen(Sim, Rpm, State, Inside);
        while (_sound.NextBang(out var bang)) Fire.Fire(bang.Pipe, bang.Size);
        Lights.Update(0.55f, false, Lamps); Fire.Update(dt, 0, 0.6f); Cabin?.Lamps(Lights.On); if (Inside) Cabin!.Update(dt, Sim, 0, 0);
    }
    /// <summary>Headlights: 0 off, 1 dipped, 2 full beam.</summary>
    public int Lamps;

    /// <summary>For the automatic check: the loudest sample since it was last asked.</summary>
    public float Loudest() => _sound.Loudest();
    public override void _ExitTree() { if (IsInstanceValid(_model)) { _model.Position = _stands; _model.Rotation = Vector3.Zero; _model.Lamps(0, 0, false); } }
}

/// <summary>The sound of that engine in a garage: the synthesiser of the game, a starter motor, and the echo of bare walls.</summary>
public partial class ShowSound(CarSpec spec, Settings settings) : AudioStreamPlayer
{
    const int Rate = 44100, Block = 256; const string Garage = "Garage";
    readonly EngineSound _engine = new(Rate, spec.Engine); readonly ConcurrentQueue<Bang> _bangs = new();
    AudioStreamGeneratorPlayback? _out; Thread? _thread; volatile bool _run; volatile float _want, _crank, _peak; float _gain, _starter, _whine, _turn; uint _seed = 7;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (AudioServer.GetBusIndex(Garage) < 0)
        {
            int bus = AudioServer.BusCount; AudioServer.AddBus(); AudioServer.SetBusName(bus, Garage); AudioServer.SetBusSend(bus, "Master"); // and so under the master slider
            AudioServer.AddBusEffect(bus, new AudioEffectReverb { RoomSize = 0.42f, Damping = 0.55f, Spread = 0.8f, Wet = 0.16f, Dry = 1, Hipass = 0.1f }); AudioServer.AddBusEffect(bus, new AudioEffectHardLimiter { CeilingDb = -0.5f });
        }
        Bus = Garage; Stream = new AudioStreamGenerator { MixRate = Rate, BufferLength = 0.045f }; Play(); _out = GetStreamPlayback() as AudioStreamGeneratorPlayback; if (_out == null) return;
        _run = true; _thread = new Thread(Loop) { IsBackground = true, Name = "ShowSound", Priority = System.Threading.ThreadPriority.AboveNormal }; _thread.Start();
    }
    public override void _ExitTree() { _run = false; _thread?.Join(500); Stop(); }

    public void Listen(Vehicle sim, float rpm, ShowCar.Run state, bool inside)
    {
        _engine.Pops = settings.Pops; sim.Feed(_engine, 0, inside ? 1 : 0); _engine.Rpm = Mathf.Max(rpm, 200); _engine.Slide = 0;
        if (state == ShowCar.Run.Cranking) { _engine.Throttle = 0.1f; _engine.Load = 0.05f; } else if (state != ShowCar.Run.Running) _engine.Throttle = _engine.Load = 0;
        _crank = state == ShowCar.Run.Cranking ? 1 : 0; _want = state switch { ShowCar.Run.Running => 1, ShowCar.Run.Cranking => 0.5f, ShowCar.Run.Dying => Mathf.Clamp(rpm / 700, 0, 1), _ => 0 };
    }
    public bool NextBang(out Bang bang) => _bangs.TryDequeue(out bang);
    public float Loudest() { float p = _peak; _peak = 0; return p; }

    void Loop()
    {
        var l = new float[Block]; var r = new float[Block]; var frames = new Vector2[Block];
        while (_run)
        {
            if (_out!.GetFramesAvailable() < Block) { Thread.Sleep(2); continue; }
            _engine.Fill(l, r); while (_engine.Fired.TryDequeue(out var bang)) if (_want >= 1 && _bangs.Count < 32) _bangs.Enqueue(bang);
            float peak = 0;
            for (int i = 0; i < Block; i++)
            {
                _gain += (_want - _gain) * 0.0012f; _starter += (_crank - _starter) * 0.004f; float s = 0;
                if (_starter > 0.001f)
                {
                    // The starter motor whines, and labours each time a cylinder comes up against its compression.
                    _turn += 13.5f / Rate; if (_turn >= 1) _turn--; float labour = 0.62f + 0.38f * Mathf.Cos(_turn * Mathf.Tau); _whine += 410 * (0.86f + 0.20f * labour) / Rate; if (_whine >= 1) _whine--;
                    _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; float hiss = _seed / 2147483648f - 1; s = ((_whine * 2 - 1) * 0.055f + Mathf.Sin(_whine * Mathf.Tau * 3) * 0.03f + hiss * 0.018f) * labour * _starter;
                }
                frames[i] = new(l[i] * _gain + s, r[i] * _gain + s); peak = Mathf.Max(peak, Mathf.Abs(frames[i].X));
            }
            _out.PushBuffer(frames); if (peak > _peak) _peak = peak;
        }
    }
}
