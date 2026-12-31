namespace RallySim;

/// <summary>Fuel going off in an exhaust: in which pipe, and how hard, 0 to 1.</summary>
public readonly record struct Bang(int Pipe, float Size);

/// <summary>
/// Synthesises the car's sound from what is physically happening, sample by sample.
/// Exhaust and intake are pressure waves travelling back and forth in pipes (digital waveguides), so the note, rasp and
/// resonances change with revs and load by themselves instead of being cross-faded recordings.
/// </summary>
public sealed class EngineSound
{
    // Even-firing 65 degree V6: one cylinder every 120 crank degrees, alternating banks, each bank with its own open pipe.
    static readonly float[] V6 = [0, 240, 480, 120, 360, 600];
    // Straight four firing 1-3-4-2: one cylinder every 180 degrees, all into one turbine and one long pipe. Without a turbo four equal pipes
    // meet in one, and nothing takes the edge off the pulses.
    static readonly float[] I4 = [0, 540, 180, 360];
    // Flat four firing 1-3-2-4: just as even, but two from the right bank, then two from the left. The left pair has much the longer way
    // to the turbo, so its beats come late and weaker: the rumble of a boxer with unequal pipes. Cylinders 1 to 4.
    static readonly float[] B4 = [0, 360, 540, 180];

    // Set from the game thread; smoothed here.
    public volatile float Rpm = 1100, Throttle, Load, Speed, Slide, Cabin, GearTeethPerRev = 24, DropTeethPerRev = 30;
    public volatile bool OnGravel, Rolling;
    /// <summary>Turbo pressure, 0 to 1.</summary>
    public volatile float Boost;
    /// <summary>How hard an anti-lag burns fuel in the exhaust right now, 0 to 1.</summary>
    public volatile float AntiLag;
    /// <summary>Strength of overrun burble and pops, 0 to 1.</summary>
    public volatile float Pops = 0.5f;
    /// <summary>Heard from the roadside, 0 to 1: tyres instead of the wind around your own ears. Behind: -1 in front of the car, 1 behind its exhausts.</summary>
    public volatile float Away, Behind;
    /// <summary>The bangs since they were last taken from here, for the flames. Filled by Fill, so both belong to the same thread.</summary>
    public readonly Queue<Bang> Fired = new();
    void Tell(int pipe, float size) { if (Fired.Count < 32) Fired.Enqueue(new(pipe, Math.Clamp(size, 0, 1))); }
    /// <summary>How loud wind and passing things are, 0 to 1. 0 leaves only the little wind there always was.</summary>
    public volatile float Wind = 1;
    /// <summary>Something solid runs beside the car and throws its noise back, 0 to 1 on each side.</summary>
    public volatile float WallL, WallR;
    readonly System.Collections.Concurrent.ConcurrentQueue<(float size, float pan)> _passing = new();
    /// <summary>The car goes past something: how large, 0 to 1, and on which side, -1 left to 1 right.</summary>
    public void Pass(float size, float pan) { if (_passing.Count < 8) _passing.Enqueue((size, pan)); }
    // Noise of its own: the engine's bangs are drawn from the other one and must not change with what stands beside the road.
    uint _seed2 = 991; float Hiss() { _seed2 ^= _seed2 << 13; _seed2 ^= _seed2 >> 17; _seed2 ^= _seed2 << 5; return _seed2 / 2147483648f - 1; }
    readonly float[] _swishAge = [9, 9, 9, 9], _swishSize = new float[4], _swishPan = new float[4]; int _swish; float _rush1, _rush2, _gust, _gustTo, _gustWait, _wallL, _wallR, _sw1, _sw2;
    volatile float _thump;
    /// <summary>A landing or knock, 0 to 1.</summary>
    public void Thump(float strength) => _thump = MathF.Max(_thump, strength);

    readonly float _fs;
    readonly Bank[] _banks;
    readonly bool _turbo, _boxer, _small, _twin;
    readonly int _n;
    readonly Intake[] _intakes;
    readonly float[] _cycle, _gain, _weak;
    uint _seed = 12345;
    float _rpm = 1100, _throttle, _load, _speed, _slide, _cabin, _lift, _whineA, _whineB, _away, _behind;
    float _mech1, _mech2, _wind, _road, _stone, _stoneV, _thumpAge = 1, _thumpAmp, _squeal, _sq1, _sq2;
    float _lpL, _lpR, _dcL, _dcR, _hiss, _popWait, _popAge = 1, _popSize, _popRise = 0.001f;
    int _popSide;

    // Boxer: the bangs of the anti-lag
    float _burn, _burnt, _bangWait, _bangAge = 1, _bangSize, _bangPitch = 80, _crack; bool _burning;

    // Turbo: smoothed pressure, wheel position, muffled exhaust, whistle, and the sigh after lifting off
    float _boost, _spin, _turbine, _plenum, _side, _sighAge = 9, _sighSize, _sigh1, _sigh2, _hot, _air1, _air2;

    /// <param name="engine">"V6" with open pipes and carburettors, "I4 na" for a small four without a turbo, "I4 twin cam" for one with a carburettor throat to each cylinder, "I4 turbo" or "B4 turbo".</param>
    public EngineSound(float sampleRate, string engine = "V6")
    {
        _fs = sampleRate;
        _boxer = engine == "B4 turbo"; _turbo = _boxer || engine == "I4 turbo"; _small = engine == "I4 na"; _twin = engine == "I4 twin cam";
        if (!_turbo && !_small && !_twin && engine != "V6") throw new ArgumentException($"No sound for an engine called '{engine}'");
        var fire = _boxer ? B4 : _turbo || _small || _twin ? I4 : V6; _n = fire.Length;
        _intakes = new Intake[_n]; _cycle = new float[_n]; _weak = new float[_n]; _gain = new float[_n]; Array.Fill(_gain, 1);
        if (_turbo)
        {
            _banks = [_boxer ? new Bank(sampleRate, [0.42f, 1.25f, 0.52f, 1.40f], 2.60f) : new Bank(sampleRate, [0.38f, 0.43f, 0.41f, 0.36f], 2.35f)];
            for (int i = 0; i < _n; i++) { _intakes[i] = new Intake(sampleRate, 0.30f + 0.008f * i); _cycle[i] = fire[i]; }
            return;
        }
        if (_small)
        {
            // The pipe goes on to the back of the car, but the waves turn round where it opens into the silencer.
            _banks = [new Bank(sampleRate, [0.54f, 0.56f, 0.57f, 0.55f], 1.10f)];
            for (int i = 0; i < _n; i++) { _intakes[i] = new Intake(sampleRate, 0.36f + 0.004f * i); _cycle[i] = fire[i]; }
            return;
        }
        if (_twin)
        {
            // Long separate pipes into one that ends under the door, and four open trumpets.
            _banks = [new Bank(sampleRate, [0.78f, 0.81f, 0.80f, 0.77f], 1.32f)];
            for (int i = 0; i < _n; i++) { _intakes[i] = new Intake(sampleRate, 0.285f + 0.004f * i); _cycle[i] = fire[i]; }
            return;
        }
        _banks = [new Bank(sampleRate, [0.70f, 0.74f, 0.79f], 1.05f), new Bank(sampleRate, [0.72f, 0.76f, 0.80f], 1.12f)];
        for (int i = 0; i < 6; i++) { _intakes[i] = new Intake(sampleRate, 0.34f + 0.006f * i); _cycle[i] = fire[i]; }
    }

    float Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648f - 1; }

    public void Fill(Span<float> left, Span<float> right)
    {
        float k = 1 - MathF.Exp(-1 / (0.012f * _fs)), slow = 1 - MathF.Exp(-1 / (0.05f * _fs));
        Span<float> flow = stackalloc float[_n];
        for (int n = 0; n < left.Length; n++)
        {
            _rpm += (Rpm - _rpm) * k; _throttle += (Throttle - _throttle) * k; _load += (Load - _load) * k;
            _speed += (Speed - _speed) * slow; _slide += (Slide - _slide) * slow; _cabin += (Cabin - _cabin) * slow;
            _away += (Away - _away) * slow; _behind += (Behind * Away - _behind) * slow;
            float rpm = MathF.Max(_rpm, 200), step = rpm * 6 / _fs, revs = rpm / 8000;
            float power = 0.24f + 0.76f * _load;
            float late = 0.30f + 0.32f * Math.Clamp((rpm - 1000) / 2500, 0, 1); // boxer: what arrives of the pulses with the long way, least at idle, where it throbs

            // Lifting off leaves a rich mixture. Some cycles still fire weakly, which is the burble, and now and then
            // a pocket of fuel lights in the pipe: one round thud, not a hiss. Both fade within about two seconds.
            _lift = _throttle > 0.3f ? 1 : _lift * (1 - 0.9f / _fs);
            float overrun = _throttle < 0.08f && _load < 0.1f ? _lift * Math.Clamp((rpm - 2500) / 2500, 0, 1) * Pops : 0;
            _popWait -= 1 / _fs;
            if (overrun > 0.08f && _popWait <= 0)
            {
                _popWait = 0.16f + 0.55f * (Noise() * 0.5f + 0.5f) / (0.4f + overrun);
                _popAge = 0; _popSide = Noise() > 0 ? 0 : 1; _popSize = overrun * (0.9f + 1.1f * (Noise() * 0.5f + 0.5f)); _popRise = 0.0006f + 0.0007f * (Noise() * 0.5f + 0.5f);
                if (_small) { _popSide = 0; _popWait *= 0.55f; _popSize *= 0.50f; _popRise *= 0.45f; } // injection, and little cylinders: small dry crackles
                if (_twin) { _popSide = 0; _popWait *= 0.80f; _popSize *= 0.72f; _popRise *= 0.62f; } // carburettors and one open pipe: fewer but fuller than from the small one
                // What burns is the fuel, however loud the player wants it. Behind a turbo it takes the pressure of a moment ago to fill the pipe with it.
                float fuel = _popSize / Pops * 0.5f; if (!_boxer) Tell(_popSide, _turbo ? fuel * (0.30f + 0.85f * _hot) : fuel); else if (!_burning) Tell(0, fuel * 0.5f);
            }
            _popAge += 1 / _fs;
            float px = _popAge / _popRise, pop = px < 14 ? _popSize * px * MathF.Exp(1 - px) : 0;

            _hiss += (Noise() - _hiss) * 0.35f; // turbulence in the escaping gas
            for (int c = 0; c < _n; c++)
            {
                _cycle[c] += step;
                if (_cycle[c] >= 720)
                {
                    _cycle[c] -= 720;
                    // No two combustions are alike, least of all at idle on race cams.
                    float rough = 0.05f + 0.22f * Math.Clamp(1 - (rpm - 900) / 1800, 0, 1);
                    _gain[c] = 1 + Noise() * rough;
                    _weak[c] = Noise() * 0.5f + 0.5f < overrun * 0.55f ? 0.12f + 0.30f * (Noise() * 0.5f + 0.5f) : 0;
                }
                float a = _cycle[c];
                // Exhaust valve open for 260 degrees: a sharp blow-down, then the piston pushes the rest out.
                float rise = 7 + rpm * 6 * 0.00030f, q = 0;
                if (a < 260)
                {
                    float x = a / rise;
                    q = x * MathF.Exp(1 - x) * (power * _gain[c] + _weak[c]) + 0.16f * MathF.Sin(MathF.PI * a / 260) * (0.3f + power);
                    q *= 1 + 0.22f * _hiss;
                }
                flow[c] = _boxer && c % 2 == 1 ? q * late : q;
                // The intake stroke starts about a third of the way through the exhaust window.
                float s = a - 210;
                _intakes[c].Tick(s is > 0 and < 270 ? -MathF.Sin(MathF.PI * s / 270) * MathF.Sin(MathF.PI * s / 270) : 0, s is > 0 and < 270, 0.12f + 0.88f * _throttle);
            }

            float exL, exR, airL, airR, blower = 0;
            if (_turbo) TurboEngine(flow, pop, slow, out exL, out exR, out airL, out airR, out blower);
            else if (_small) SmallFour(flow, pop, out exL, out exR, out airL, out airR);
            else if (_twin) TwinCam(flow, pop, out exL, out exR, out airL, out airR);
            else
            {
                exL = _banks[0].Tick(flow[..3], _cycle, 0, _popSide == 0 ? pop : 0); exR = _banks[1].Tick(flow[3..], _cycle, 3, _popSide == 1 ? pop : 0);
                airL = _intakes[0].Out + _intakes[1].Out + _intakes[2].Out; airR = _intakes[3].Out + _intakes[4].Out + _intakes[5].Out;
                airL *= 0.25f + 0.75f * _throttle; airR *= 0.25f + 0.75f * _throttle;
            }

            // Chains, valves and gears
            float white = Noise();
            _mech1 += (white - _mech1) * 0.42f; _mech2 += (_mech1 - _mech2) * 0.12f;
            float tick = 0.6f + 0.4f * MathF.Sin(_cycle[0] * MathF.PI / 60);
            float mech = (_mech1 - _mech2) * tick * (0.010f + 0.050f * revs * revs);
            _whineA = (_whineA + rpm / 60 * DropTeethPerRev / _fs) % 1;        // drop gear or final drive
            _whineB = (_whineB + rpm / 60 * GearTeethPerRev / _fs) % 1;        // engaged pair
            float whine = (MathF.Sin(MathF.Tau * _whineA) * 0.6f + MathF.Sin(MathF.Tau * _whineB)) * (0.004f + 0.016f * _load) * MathF.Min(1, _speed / 8);
            if (_turbo || _small) whine *= 1.7f; // straight-cut six-speed box

            // Wind and road
            float v = _speed / 40;
            _wind += (white - _wind) * (0.02f + 0.05f * v);
            float wind = _wind * v * v * 0.40f;
            _road += (white - _road) * (OnGravel ? 0.09f : 0.035f);
            float road = Rolling ? _road * MathF.Min(1, v * 1.6f) * (OnGravel ? 0.17f : 0.12f) * (1 + 0.8f * _slide) : 0;
            float tyre = 0;
            if (Rolling && OnGravel)
            {
                // Stones hitting the floor and arches: random ringing knocks.
                if (Noise() * 0.5f + 0.5f < (0.0006f + 0.0035f * _slide) * MathF.Min(1, v * 2)) _stoneV += Noise() * 0.55f;
                _stoneV -= _stone * 0.055f + _stoneV * 0.035f; _stone += _stoneV;
                tyre = _stone * 0.035f;
            }
            else
            {
                _stone *= 0.99f; _stoneV *= 0.99f;
                // Tarmac squeal: noise through a narrow resonance that rises with sliding speed.
                float want = Rolling ? Math.Clamp((_slide - 0.45f) * 1.6f, 0, 1) * MathF.Min(1, v * 3) : 0;
                _squeal += (want - _squeal) * slow;
                float w = 2 * MathF.Sin(MathF.PI * (720 + 260 * _slide) / _fs);
                _sq1 += w * _sq2; _sq2 += w * (white * 0.35f - _sq1 - 0.045f * _sq2);
                tyre = _sq2 * _squeal * 0.11f;
            }
            if (_thump > 0) { _thumpAmp = _thump; _thump = 0; _thumpAge = 0; }
            _thumpAge += 1 / _fs;
            float bang = _thumpAge < 0.4f ? _thumpAmp * MathF.Exp(-_thumpAge * 16) * (MathF.Sin(MathF.Tau * 62 * _thumpAge) * 0.7f + _wind * 0.9f) : 0;

            // The noise of speed: air that tears at the mirrors and pillars in gusts, the wheels' roar coming back from walls, and a swish for
            // whatever stands beside the road. It grows faster than the speed itself, as it does in a car.
            float hiss = Hiss(); _rush1 += (hiss - _rush1) * MathF.Min(0.5f, 0.05f + 0.16f * v); _rush2 += (_rush1 - _rush2) * 0.02f;
            if ((_gustWait -= 1 / _fs) <= 0) { _gustWait = 0.05f + 0.11f * MathF.Abs(Hiss()); _gustTo = 0.78f + 0.36f * Hiss(); } _gust += (_gustTo - _gust) * 0.0006f;
            _wallL += (WallL - _wallL) * 0.0009f; _wallR += (WallR - _wallR) * 0.0009f;
            float force = Wind * MathF.Min(1.5f, v * v) * (1 - _away), air0 = (_rush1 - _rush2) * force * 0.95f * _gust * (1 - 0.25f * _cabin), rushL = air0 * (1 + 0.5f * _wallL), rushR = air0 * (1 + 0.5f * _wallR);
            while (_passing.TryDequeue(out var p)) { _swishAge[_swish] = 0; _swishSize[_swish] = p.size; _swishPan[_swish] = p.pan; _swish = (_swish + 1) % 4; }
            for (int q = 0; q < 4; q++)
            {
                if (_swishAge[q] >= 1) continue;
                _swishAge[q] += 1 / (_fs * (0.10f + 0.10f * _swishSize[q]) / MathF.Max(0.5f, v)); float t = MathF.Min(1, _swishAge[q]), swell = MathF.Sin(MathF.PI * MathF.Pow(t, 0.6f));
                _sw1 += (hiss - _sw1) * (0.30f - 0.20f * t); _sw2 += (_sw1 - _sw2) * 0.035f; float heard = (_sw1 - _sw2) * swell * swell * _swishSize[q] * force * 1.15f; // brighter as it comes than as it goes
                rushL += heard * (1 - MathF.Max(0, _swishPan[q]) * 0.8f); rushR += heard * (1 + MathF.Min(0, _swishPan[q]) * 0.8f);
            }

            // Outside you hear the pipes; inside, the carburettors and gears behind your head, with the pipes muffled.
            float cut = 0.62f - 0.40f * _cabin, ex = 5.2f - 2.3f * _cabin, air = 2.8f + 3.4f * _cabin, near = 0.45f + 1.3f * _cabin;
            ex *= 1 + 0.35f * _behind; air *= 1 - 0.45f * _behind; // you hear a car's carburettors come and its exhausts go
            float common = (mech + whine) * near + blower * (0.60f + 0.50f * _cabin) + wind * (1 - 0.3f * _cabin) * (1 - 0.85f * _away) + (road + tyre) * (1 + 1.1f * _away) + bang;
            _lpL += (exL - _lpL) * cut; _lpR += (exR - _lpR) * cut;
            float l = (_lpL * 0.78f + _lpR * 0.42f) * ex + (airL * 0.7f + airR * 0.4f) * air + common + rushL;
            float r = (_lpR * 0.78f + _lpL * 0.42f) * ex + (airR * 0.7f + airL * 0.4f) * air + common + rushR;
            _dcL += (l - _dcL) * 0.004f; _dcR += (r - _dcR) * 0.004f;
            left[n] = MathF.Tanh((l - _dcL) * 0.85f);
            right[n] = MathF.Tanh((r - _dcR) * 0.85f);
        }
    }

    /// <summary>
    /// A small engine without a turbo: every pulse comes out of the one pipe as it is, dry and hard. All four cylinders draw through one
    /// throttle from one box, whose hollow roar grows with the throttle and is most of what the crew hears.
    /// </summary>
    void SmallFour(Span<float> flow, float pop, out float exL, out float exR, out float airL, out float airR)
    {
        float raw = _banks[0].Tick(flow, _cycle, 0, pop);
        exL = raw * 0.95f; _side += (exL - _side) * 0.45f; exR = _side * 0.72f + exL * 0.24f;                // the pipe ends on one side
        float draw = 0; foreach (var i in _intakes) draw += i.Out;
        _plenum += (draw - _plenum) * 0.40f; float w = 2 * MathF.Sin(MathF.PI * 330 / _fs);                    // the box rings at a pitch of its own
        _box1 += w * _box2; _box2 += w * (_plenum - _box1 - 0.55f * _box2);
        airL = airR = (_plenum * 0.45f + _box2 * 0.55f) * (0.12f + 0.88f * _throttle);
    }
    float _box1, _box2;

    /// <summary>
    /// A racing four with twin camshafts: the exhaust comes out on the left under the door, hard and hollow; on the right each cylinder gulps
    /// through a throat of its own, and nothing is between them and the ear. Wide open that howl is louder than the exhaust.
    /// </summary>
    void TwinCam(Span<float> flow, float pop, out float exL, out float exR, out float airL, out float airR)
    {
        float raw = _banks[0].Tick(flow, _cycle, 0, pop); exL = raw * 0.74f; _side += (exL - _side) * 0.40f; exR = _side * 0.70f + exL * 0.20f;
        float draw = 0; foreach (var i in _intakes) draw += i.Out;
        _plenum += (draw - _plenum) * 0.62f; airR = _plenum * (0.16f + 0.84f * _throttle) * 0.72f; airL = airR * 0.72f;
    }

    /// <summary>
    /// What a turbo changes: the turbine takes the edge off the exhaust pulses, the more it is working the more; the intake
    /// breathes from a closed plenum; the compressor whistles; and when the throttle shuts on full pressure, the air
    /// that is left escapes with a soft sigh.
    /// </summary>
    void TurboEngine(Span<float> flow, float pop, float slow, out float exL, out float exR, out float airL, out float airR, out float blower)
    {
        _boost += (Boost - _boost) * slow;
        float raw = _banks[0].Tick(flow, _cycle, 0, pop * 1.15f);
        _turbine += (raw - _turbine) * (0.34f - 0.14f * _boost);
        exL = (_turbine * 0.80f + raw * 0.20f) * 1.30f;
        if (_boxer) exL += Bangs(slow);
        _side += (exL - _side) * 0.45f; exR = _side * 0.72f + exL * 0.24f; // the pipe ends on one side

        float draw = 0; foreach (var i in _intakes) draw += i.Out;
        _plenum += (draw - _plenum) * 0.16f;
        airL = airR = _plenum * (0.30f + 0.70f * _throttle) * 0.85f;

        // Remember how much pressure there was a moment ago; it is gone from the pipes sooner than from the ear.
        _hot = MathF.Max(_boost, _hot - 2.5f / _fs);
        if (_throttle > 0.45f) _sighSize = 0;
        else if (_sighSize == 0 && _throttle < 0.25f && _hot > 0.35f) { _sighSize = _hot; _sighAge = 0; }
        _sighAge += 1 / _fs;
        float air = Noise();
        _air1 += (air - _air1) * 0.30f; _air2 += (_air1 - _air2) * 0.06f; float hiss = _air1 - _air2;
        float sigh = 0;
        if (_sighSize > 0 && _sighAge < 0.9f)
        {
            // One breath: swells rather than bursts, and sinks in pitch as the pressure runs out. No beating, that is tiring.
            float p = 2 * MathF.Sin(MathF.PI * (450 + 1100 * MathF.Exp(-_sighAge * 5)) / _fs), swell = MathF.Min(1, _sighAge / 0.05f);
            _sigh1 += p * _sigh2; _sigh2 += p * (air - _sigh1 - 0.9f * _sigh2);
            sigh = _sigh2 * swell * swell * _sighSize * MathF.Exp(-_sighAge * 6) * 0.22f;
        }
        float target = 0.25f + 0.75f * _boost; _spin += (target - _spin) * slow * 0.6f;
        // The compressor is a breath of air with a pitch, not a pure tone: a clean high note is hard on the ears. It is heard
        // while the wheel speeds up and sinks into the engine's own noise once the pressure is there.
        float rising = Math.Clamp((target - _spin) * 4, 0, 1);
        float w = 2 * MathF.Sin(MathF.PI * (900 + 1700 * _spin) / _fs);
        _breath1 += w * _breath2; _breath2 += w * (air * 0.5f - _breath1 - 0.14f * _breath2);
        float whistle = _breath2 * _boost * (0.022f + 0.066f * rising) * (0.35f + 0.65f * _throttle);
        blower = whistle + hiss * _boost * _throttle * 0.10f + sigh;
    }
    /// <summary>
    /// Anti-lag: fuel goes off in the hot manifold. One heavy bang the moment the throttle shuts or a gear is changed, then an uneven
    /// volley of cracks for as long as the throttle stays shut, soon weaker as the manifold cools. Each is a sharp crack with a thud below it.
    /// </summary>
    float Bangs(float slow)
    {
        _burn += (AntiLag - _burn) * slow * 4;
        bool on = _burning ? _burn > 0.15f : _burn > 0.3f;
        _bangWait -= 1 / _fs; _bangAge += 1 / _fs;
        bool first = on && !_burning; _burning = on; _burnt = first ? 0 : _burnt + 1 / _fs;
        if (first || on && _bangWait <= 0)
        {
            float luck = Noise() * 0.5f + 0.5f;
            _bangSize = first ? 1 : _burn * (0.35f + 0.6f * luck * luck) * (0.35f + 0.65f * MathF.Exp(-_burnt / 0.6f)); _bangAge = 0; _bangPitch = 62 + 34 * (Noise() * 0.5f + 0.5f);
            _bangWait = first ? 0.09f : 0.055f + 0.13f * (Noise() * 0.5f + 0.5f); if (Pops > 0) Tell(0, _bangSize);
        }
        if (_bangAge > 0.35f || Pops <= 0) return 0;
        _crack += (Noise() - _crack) * 0.55f;
        float loud = _bangSize * MathF.Min(1.3f, 0.3f + 1.1f * Pops) * MathF.Min(1, Pops * 5), t = _bangAge, rise = MathF.Min(1, t / 0.0005f);
        return loud * rise * (_crack * 0.95f * MathF.Exp(-t * 95) + 0.42f * MathF.Sin(MathF.Tau * _bangPitch * t * (1 - 0.8f * t)) * MathF.Exp(-t * 24));
    }
    float _breath1, _breath2; // the resonance that gives the whistle its pitch

    /// <summary>A two-way delay line: one array carries the wave out, the other back.</summary>
    sealed class Pipe(int length)
    {
        readonly float[] _out = new float[length], _back = new float[length];
        int _i;
        float _lossOut, _lossBack;
        public float AtFarEnd => _out[_i];
        public float AtNearEnd => _back[_i];
        /// <summary>Reads a little early when pressure is high: loud waves travel faster and sharpen, which is the rasp.</summary>
        public float FarEndSteepened(float amount)
        {
            float shift = Math.Clamp(_out[_i] * amount, 0, _out.Length - 2);
            int a = (int)shift; float t = shift - a;
            int i = (_i + a) % _out.Length, j = (i + 1) % _out.Length;
            return _out[i] + (_out[j] - _out[i]) * t;
        }
        public void Push(float near, float far)
        {
            _lossOut += (near - _lossOut) * 0.80f; _lossBack += (far - _lossBack) * 0.80f;
            _out[_i] = _lossOut * 0.975f; _back[_i] = _lossBack * 0.975f;
            _i = (_i + 1) % _out.Length;
        }
    }

    /// <summary>Three or four primaries into one collector with an open end.</summary>
    sealed class Bank
    {
        const float SoundSpeed = 560, Primary = 1, Collector = 1.9f; // hot gas; pipe areas
        readonly Pipe[] _p; readonly Pipe _tail;
        float _reflect, _last;
        public Bank(float fs, float[] primaries, float tail)
        {
            _p = primaries.Select(l => new Pipe((int)(l / SoundSpeed * fs))).ToArray();
            _tail = new Pipe((int)(tail / SoundSpeed * fs));
        }

        public float Tick(ReadOnlySpan<float> flow, float[] cycle, int first, float pop)
        {
            float sum = Collector * _tail.AtNearEnd;
            for (int i = 0; i < _p.Length; i++) sum += Primary * _p[i].AtFarEnd;
            float joint = 2 * sum / (_p.Length * Primary + Collector);
            float arriving = _tail.FarEndSteepened(9);
            // Low notes reflect at the open end, high ones escape.
            _reflect += (arriving - _reflect) * 0.38f;
            float back = -0.82f * _reflect, outside = arriving - back; // gas flowing out, which is what radiates
            float tailIn = joint - _tail.AtNearEnd + pop; // fuel lights where the pipes meet
            for (int i = 0; i < _p.Length; i++)
            {
                bool open = cycle[first + i] < 260;
                float into = flow[i] + _p[i].AtNearEnd * (open ? 0.45f : 0.93f);
                _p[i].Push(into, joint - _p[i].AtFarEnd);
            }
            _tail.Push(tailIn, back);
            float heard = outside * 0.10f + (outside - _last) * 2.6f;
            _last = outside;
            return heard;
        }
    }

    /// <summary>One carburettor throat: closed at the valve, open at the trumpet.</summary>
    sealed class Intake
    {
        readonly Pipe _pipe; float _reflect, _last;
        public float Out;
        public Intake(float fs, float length) => _pipe = new Pipe((int)(length / 345 * fs));
        public void Tick(float suck, bool open, float throttle)
        {
            float arriving = _pipe.AtFarEnd;
            _reflect += (arriving - _reflect) * 0.30f;
            float back = -0.80f * _reflect * (0.4f + 0.6f * throttle), outside = arriving - back;
            _pipe.Push(suck * throttle * 0.35f + _pipe.AtNearEnd * (open ? 0.5f : 0.92f), back);
            Out = outside * 0.06f + (outside - _last) * 1.6f;
            _last = outside;
        }
    }
}
