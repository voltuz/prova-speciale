namespace RallySim;

/// <summary>
/// Synthesises the car's sound from what is physically happening, sample by sample.
/// Exhaust and intake are pressure waves travelling back and forth in pipes (digital waveguides), so the note, rasp and
/// resonances change with revs and load by themselves instead of being cross-faded recordings.
/// </summary>
public sealed class EngineSound
{
    // Even-firing 65 degree V6: one cylinder every 120 crank degrees, alternating banks, each bank with its own open pipe.
    static readonly float[] FireAngle = [0, 240, 480, 120, 360, 600];

    // Set from the game thread; smoothed here.
    public volatile float Rpm = 1100, Throttle, Load, Speed, Slide, Cabin, GearTeethPerRev = 24;
    public volatile bool Limiter, OnGravel, Rolling;
    volatile float _thump;
    /// <summary>A landing or knock, 0 to 1.</summary>
    public void Thump(float strength) => _thump = MathF.Max(_thump, strength);

    readonly float _fs;
    readonly Bank[] _banks;
    readonly Intake[] _intakes = new Intake[6];
    readonly float[] _cycle = new float[6], _gain = [1, 1, 1, 1, 1, 1], _hot = new float[6];
    uint _seed = 12345;
    float _rpm = 1100, _throttle, _load, _speed, _slide, _cabin, _lift, _whineA, _whineB;
    float _mech1, _mech2, _wind, _road, _stone, _stoneV, _thumpAge = 1, _thumpAmp, _squeal, _sq1, _sq2;
    float _lpL, _lpR, _dcL, _dcR, _hiss;

    public EngineSound(float sampleRate)
    {
        _fs = sampleRate;
        _banks = [new Bank(sampleRate, [0.70f, 0.74f, 0.79f], 1.05f), new Bank(sampleRate, [0.72f, 0.76f, 0.80f], 1.12f)];
        for (int i = 0; i < 6; i++) { _intakes[i] = new Intake(sampleRate, 0.34f + 0.006f * i); _cycle[i] = FireAngle[i]; }
    }

    float Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648f - 1; }

    public void Fill(Span<float> left, Span<float> right)
    {
        float k = 1 - MathF.Exp(-1 / (0.012f * _fs)), slow = 1 - MathF.Exp(-1 / (0.05f * _fs));
        Span<float> flow = stackalloc float[6];
        for (int n = 0; n < left.Length; n++)
        {
            _rpm += (Rpm - _rpm) * k; _throttle += (Throttle - _throttle) * k; _load += (Load - _load) * k;
            _speed += (Speed - _speed) * slow; _slide += (Slide - _slide) * slow; _cabin += (Cabin - _cabin) * slow;
            float rpm = MathF.Max(_rpm, 200), step = rpm * 6 / _fs, revs = rpm / 8000;
            float power = 0.24f + 0.76f * _load;

            // Unburnt fuel left in the pipes after lifting off burns with a crackle for a second or so.
            _lift = _throttle > 0.3f ? 1 : _lift * (1 - 0.7f / _fs);
            float crackle = (_throttle < 0.06f && rpm > 3000 ? _lift * revs * 0.30f : 0) + (Limiter ? 0.10f : 0);

            _hiss += (Noise() - _hiss) * 0.35f; // turbulence in the escaping gas
            for (int c = 0; c < 6; c++)
            {
                _cycle[c] += step;
                if (_cycle[c] >= 720)
                {
                    _cycle[c] -= 720;
                    // No two combustions are alike, least of all at idle on race cams.
                    float rough = 0.05f + 0.22f * Math.Clamp(1 - (rpm - 900) / 1800, 0, 1);
                    _gain[c] = 1 + Noise() * rough;
                    if (Limiter && Noise() > -0.2f) _gain[c] *= 0.1f;
                    _hot[c] = Noise() * 0.5f + 0.5f < crackle ? 0.7f + 0.9f * (Noise() * 0.5f + 0.5f) : 0;
                }
                float a = _cycle[c];
                // Exhaust valve open for 260 degrees: a sharp blow-down, then the piston pushes the rest out.
                float rise = 7 + rpm * 6 * 0.00030f, q = 0;
                if (a < 260)
                {
                    float x = a / rise;
                    q = x * MathF.Exp(1 - x) * power * _gain[c] + 0.16f * MathF.Sin(MathF.PI * a / 260) * (0.3f + power);
                    q *= 1 + 0.22f * _hiss;
                }
                if (_hot[c] > 0 && a > 90 && a < 330) q += _hot[c] * Noise() * MathF.Exp(-(a - 90) / (20 + 60 * revs)) * 1.5f;
                flow[c] = q;
                // The intake stroke starts about a third of the way through the exhaust window.
                float s = a - 210;
                _intakes[c].Tick(s is > 0 and < 270 ? -MathF.Sin(MathF.PI * s / 270) * MathF.Sin(MathF.PI * s / 270) : 0, s is > 0 and < 270, 0.12f + 0.88f * _throttle);
            }

            float exL = _banks[0].Tick(flow[..3], _cycle, 0), exR = _banks[1].Tick(flow[3..], _cycle, 3);
            float airL = _intakes[0].Out + _intakes[1].Out + _intakes[2].Out, airR = _intakes[3].Out + _intakes[4].Out + _intakes[5].Out;
            airL *= 0.25f + 0.75f * _throttle; airR *= 0.25f + 0.75f * _throttle;

            // Chains, valves and gears
            float white = Noise();
            _mech1 += (white - _mech1) * 0.42f; _mech2 += (_mech1 - _mech2) * 0.12f;
            float tick = 0.6f + 0.4f * MathF.Sin(_cycle[0] * MathF.PI / 60);
            float mech = (_mech1 - _mech2) * tick * (0.010f + 0.050f * revs * revs);
            _whineA = (_whineA + rpm / 60 * 30 / _fs) % 1;                     // 30-tooth drop gear, on the crank
            _whineB = (_whineB + rpm / 60 * GearTeethPerRev / _fs) % 1;        // engaged pair
            float whine = (MathF.Sin(MathF.Tau * _whineA) * 0.6f + MathF.Sin(MathF.Tau * _whineB)) * (0.004f + 0.016f * _load) * MathF.Min(1, _speed / 8);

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

            // Outside you hear the pipes; inside, the carburettors and gears behind your head, with the pipes muffled.
            float cut = 0.62f - 0.40f * _cabin, ex = 5.2f - 2.3f * _cabin, air = 2.8f + 3.4f * _cabin, near = 0.45f + 1.3f * _cabin;
            float common = (mech + whine) * near + wind * (1 - 0.3f * _cabin) + road + tyre + bang;
            _lpL += (exL - _lpL) * cut; _lpR += (exR - _lpR) * cut;
            float l = (_lpL * 0.78f + _lpR * 0.42f) * ex + (airL * 0.7f + airR * 0.4f) * air + common;
            float r = (_lpR * 0.78f + _lpL * 0.42f) * ex + (airR * 0.7f + airL * 0.4f) * air + common;
            _dcL += (l - _dcL) * 0.004f; _dcR += (r - _dcR) * 0.004f;
            left[n] = MathF.Tanh((l - _dcL) * 0.85f);
            right[n] = MathF.Tanh((r - _dcR) * 0.85f);
        }
    }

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

    /// <summary>Three primaries into one collector with an open end.</summary>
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

        public float Tick(ReadOnlySpan<float> flow, float[] cycle, int first)
        {
            float sum = Collector * _tail.AtNearEnd;
            for (int i = 0; i < 3; i++) sum += Primary * _p[i].AtFarEnd;
            float joint = 2 * sum / (3 * Primary + Collector);
            float arriving = _tail.FarEndSteepened(9);
            // Low notes reflect at the open end, high ones escape.
            _reflect += (arriving - _reflect) * 0.38f;
            float back = -0.82f * _reflect, outside = arriving - back; // gas flowing out, which is what radiates
            float tailIn = joint - _tail.AtNearEnd;
            for (int i = 0; i < 3; i++)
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
