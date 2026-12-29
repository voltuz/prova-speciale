namespace RallySim;

/// <summary>What the microphone on a camera beside the road can hear at this moment.</summary>
public sealed record Surroundings
{
    /// <summary>Metres to the car, and how fast that grows, m/s.</summary>
    public float Distance { get; init; } = 10;
    public float Leaving { get; init; }
    /// <summary>Where the car is, -1 left to 1 right.</summary>
    public float Pan { get; init; }
    public float Height { get; init; } = 1.6f;
    public float Speed { get; init; }
    /// <summary>A hill or a house stands between: 0 to 1.</summary>
    public float Blocked { get; init; }
    /// <summary>Changes when the picture cuts to another camera.</summary>
    public int Shot { get; init; }
    /// <summary>Rock faces and valley sides that answer, walls close by that ring.</summary>
    public float Echo { get; init; }
    public float Walls { get; init; }
    // What there is to hear without a car, each 0 to 1
    public float Birds { get; init; }
    public float Cicadas { get; init; }
    public float Crickets { get; init; }
    public float Owl { get; init; }
    public float Sea { get; init; }
    public float River { get; init; }
    public float Bells { get; init; }
    /// <summary>How many people stand near the microphone, 0 to 1, and how excited they are.</summary>
    public float Crowd { get; init; }
    public float Cheer { get; init; }
}

/// <summary>
/// Turns the car's sound as heard beside it into what a camera at the roadside records. The sound travels through a delay
/// line at 343 m/s, so the note drops as the car goes past by itself; distance takes the edge off it, the road reflects it,
/// hills answer. Around it: birds, cicadas, water and people, and a microphone that turns itself down when it gets loud.
/// </summary>
public sealed class TrackSound
{
    const float SoundSpeed = 343, Farthest = 380;
    const int Size = 1 << 17, Mask = Size - 1;

    /// <summary>One microphone. After a cut the old one fades out while the new one fades in.</summary>
    struct Ear { public double At; public float V, Low1, Low2, LowB, Gain, Cut, Pan, Bounce, Shut, EchoL, EchoR; }

    volatile Surroundings _next = new();
    Surroundings _now = new() { Shot = int.MinValue }; int _age; // unlike anything that can come, so the first one counts as new
    readonly float _fs; readonly float[] _line = new float[Size]; int _w;
    Ear _a, _b; float _fade = 1; bool _begun;
    readonly float[][] _room; readonly int[] _roomAt = new int[4]; readonly float[] _damp = new float[4];
    float _agc = 1, _loud;
    uint _seed = 987654321;

    // Ambience: everything glides, so nothing clicks at a cut
    float _birds, _cicadas, _crickets, _owl, _sea, _river, _bells, _crowd, _cheer, _echo, _walls, _buffet;
    float _t, _n1, _n2, _sea1, _sea2, _riv1, _riv2, _buf1, _buf2;
    readonly Bird[] _flock = new Bird[3]; readonly Insect[] _insects = new Insect[5]; readonly Bell[] _herd = new Bell[3]; readonly Voice[] _people = new Voice[12];
    readonly Cricket[] _grass = new Cricket[6]; float _hootAt = 3, _hootPhase;
    struct Cricket { public float At, Every, Pitch, Phase, Loud, Pan; }
    float _whistle, _whistleAt, _whistleFor, _whistlePitch, _whistlePan, _horn1, _horn2, _hornAt = 9, _hornFor, _hornLow, _hornPan, _clap1, _clap2, _clapLoud;

    struct Bird { public float Wait, At, For, From, To, Phase, Loud, Pan; public int Left; }
    struct Insect { public float Phase, Rate, S1, S2, F, Pan, Loud; }
    struct Bell { public float Wait, Age, Pitch, Loud, Pan, P1, P2, P3; public int Left; }
    struct Voice { public float Wait, At, For, Pitch, Bend, Phase, A1, A2, B1, B2, F1, F2, Loud, Pan; }

    public TrackSound(float sampleRate)
    {
        _fs = sampleRate; _room = [.. new[] { 0.0251f, 0.0327f, 0.0411f, 0.0523f }.Select(s => new float[(int)(s * _fs)])];
        for (int i = 0; i < _insects.Length; i++) _insects[i] = new Insect { Rate = 5.1f + 1.9f * U(), F = 4300 + 1100 * U(), Pan = -0.9f + 1.8f * i / (_insects.Length - 1), Loud = 0.4f + 0.6f * U(), Phase = U() };
        for (int i = 0; i < _flock.Length; i++) _flock[i].Wait = 0.5f + 3 * U();
        for (int i = 0; i < _herd.Length; i++) _herd[i] = new Bell { Wait = 1 + 3 * U(), Pitch = 620 + 420 * U(), Pan = -0.8f + 0.8f * i, Age = 9 };
        for (int i = 0; i < _people.Length; i++) _people[i].Wait = U();
    }

    public void Hear(Surroundings s) => _next = s;

    float Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648f - 1; }
    float U() => Noise() * 0.5f + 0.5f;

    float Tap(double back)
    {
        double at = _w - Math.Clamp(back, 2, Size - 4); int i = (int)Math.Floor(at); float t = (float)(at - i);
        // Four points: two would swallow the high notes whenever the car moves.
        float p = _line[(i - 1) & Mask], q = _line[i & Mask], r = _line[(i + 1) & Mask], s = _line[(i + 2) & Mask];
        return q + 0.5f * t * (r - p + t * (2 * p - 5 * q + 4 * r - s + t * (3 * (q - r) + s - p)));
    }

    /// <summary>Takes the sound beside the car and gives back what the microphone records, in place.</summary>
    public void Process(Span<float> left, Span<float> right)
    {
        var s = _next;
        if (s != _now)
        {
            if (!_begun || s.Shot != _now.Shot) { _b = _a; _a = new Ear { At = s.Distance, V = s.Leaving, Pan = s.Pan, Shut = s.Blocked }; _fade = _begun ? 0 : 1; _begun = true; _cutAge = 0; }
            _now = s; _age = 0;
        }
        float glide = 1 - MathF.Exp(-1 / (0.09f * _fs));
        Aim(ref _a, s); if (_fade < 1) Aim(ref _b, s, true);
        for (int n = 0; n < left.Length; n++)
        {
            _line[_w & Mask] = (left[n] + right[n]) * 0.5f;
            _birds += (s.Birds - _birds) * glide; _cicadas += (s.Cicadas - _cicadas) * glide; _crickets += (s.Crickets - _crickets) * glide; _owl += (s.Owl - _owl) * glide; _sea += (s.Sea - _sea) * glide; _river += (s.River - _river) * glide; _bells += (s.Bells - _bells) * glide;
            _crowd += (s.Crowd - _crowd) * glide; _cheer += (s.Cheer - _cheer) * glide; _echo += (s.Echo - _echo) * glide; _walls += (s.Walls - _walls) * glide;

            Listen(ref _a, s, out float l, out float r);
            if (_fade < 1)
            {
                _fade = MathF.Min(1, _fade + 1 / (0.03f * _fs)); Listen(ref _b, s, out float ol, out float or, true);
                float i = MathF.Sin(_fade * MathF.PI / 2), o = MathF.Cos(_fade * MathF.PI / 2); l = l * i + ol * o; r = r * i + or * o;
            }
            Room((l + r) * 0.5f, ref l, ref r);
            Around(ref l, ref r);

            // The recording level sets itself: quick to turn down, slow to turn up again. A camera just switched to has long settled.
            _cutAge += 1 / _fs; float loud = MathF.Max(MathF.Abs(l), MathF.Abs(r)); _loud = MathF.Max(loud, _loud * (1 - 3.5f / _fs));
            float want = Math.Clamp(0.42f / MathF.Max(_loud, 0.02f), 0.55f, 2.6f);
            _agc += (want - _agc) * (want < _agc ? 1 / (0.015f * _fs) : 1 / ((_cutAge < 0.12f ? 0.05f : 1.6f) * _fs));
            left[n] = MathF.Tanh(l * _agc); right[n] = MathF.Tanh(r * _agc);
            _w++; _age++;
        }
        if (_w > 1 << 24) _w -= 1 << 24; // the same place in the line
    }
    float _cutAge;

    /// <summary>What changes slowly enough to be worked out once for a block.</summary>
    void Aim(ref Ear e, Surroundings s, bool old = false)
    {
        float open = 1 - e.Shut, at = (float)e.At, hz = MathF.Min(17000 / (1 + at / 42) * (0.14f + 0.86f * open * open), _fs * 0.4f);
        e.Cut = 1 - MathF.Exp(-MathF.Tau * hz / _fs);
        e.Gain = 1.45f * 7 / (6 + at) * (0.40f + 0.60f * open);
        if (!old) e.Bounce = 2 * 0.45f * s.Height / MathF.Max(at, 1.2f) / SoundSpeed * _fs; // detour of the sound that comes off the road
    }

    void Listen(ref Ear e, Surroundings s, out float l, out float r, bool old = false)
    {
        // Between two pictures the car keeps moving, so the distance is carried on with its speed. Steps would be heard as a buzz.
        if (!old)
        {
            float target = s.Distance + s.Leaving * MathF.Min(_age / _fs, 0.1f);
            e.V += (s.Leaving - e.V) * 1 / (0.03f * _fs); e.At += (e.V + (target - e.At) / 0.12) / _fs;
            e.Pan += (s.Pan - e.Pan) / (0.04f * _fs); e.Shut += (s.Blocked - e.Shut) / (0.16f * _fs);
        }
        double back = Math.Clamp(e.At, 0.5, Farthest) / SoundSpeed * _fs + 2; float apart = e.Pan * 0.00022f * _fs;
        float dl = Tap(back + apart), dr = Tap(back - apart), road = Tap(back + e.Bounce);
        e.LowB += (road - e.LowB) * 0.45f; float bounce = e.LowB * 0.5f * (1 - e.Shut);
        e.Low1 += (dl + bounce - e.Low1) * e.Cut; e.Low2 += (dr + bounce - e.Low2) * e.Cut;
        float side = e.Pan * 0.55f, gl = MathF.Sqrt(0.5f * (1 - side)) * 1.414f, gr = MathF.Sqrt(0.5f * (1 + side)) * 1.414f;
        l = e.Low1 * e.Gain * gl; r = e.Low2 * e.Gain * gr;
        if (_echo > 0.01f)
        {
            // Far hillsides: later, duller, from the sides, and hardly quieter when the car itself is far away.
            float g = _echo * 0.62f * 14 / (30 + (float)e.At), k = _fs;
            e.EchoL += (Tap(back + 0.21f * k) * 0.9f + Tap(back + 0.47f * k) * 0.55f + Tap(back + 0.93f * k) * 0.3f - e.EchoL) * 0.16f;
            e.EchoR += (Tap(back + 0.29f * k) * 0.8f + Tap(back + 0.62f * k) * 0.48f + Tap(back + 1.17f * k) * 0.24f - e.EchoR) * 0.16f;
            l += e.EchoL * g; r += e.EchoR * g;
        }
    }

    /// <summary>Walls and trees nearby: four delays that feed each other.</summary>
    void Room(float x, ref float l, ref float r)
    {
        float a = _room[0][_roomAt[0]], b = _room[1][_roomAt[1]], c = _room[2][_roomAt[2]], d = _room[3][_roomAt[3]], sum = (a + b + c + d) * 0.5f;
        Span<float> o = [a, b, c, d];
        for (int i = 0; i < 4; i++) { _damp[i] += (o[i] - sum - _damp[i]) * 0.42f; _room[i][_roomAt[i]] = x * 0.5f + _damp[i] * 0.80f; _roomAt[i] = (_roomAt[i] + 1) % _room[i].Length; }
        l += (a - c) * 0.55f * _walls; r += (b - d) * 0.55f * _walls;
    }

    static float Bump(float t) => t is <= 0 or >= 1 ? 0 : MathF.Sin(MathF.PI * t);

    void Around(ref float l, ref float r)
    {
        float dt = 1 / _fs, white = Noise(), white2 = Noise(); _t += dt; if (_t > 3600) _t -= 3600;
        void Put(ref float l, ref float r, float x, float pan) { l += x * (1 - 0.7f * pan); r += x * (1 + 0.7f * pan); }

        // Air moving, always
        _n1 += (white - _n1) * 0.03f; _n2 += (white2 - _n2) * 0.03f; float gust = 0.6f + 0.4f * MathF.Sin(_t * 0.43f) * MathF.Sin(_t * 0.17f + 1);
        l += _n1 * 0.030f * gust; r += _n2 * 0.030f * gust;
        // The wall of air a car pushes past the microphone
        float near = MathF.Max(0, 1 - (float)_a.At / 9); near = near * near * MathF.Min(_now.Speed / 32, 1.3f); _buffet += (near - _buffet) * (near > _buffet ? 0.002f : 0.00012f);
        _buf1 += (white - _buf1) * 0.018f; _buf2 += (_buf1 - _buf2) * 0.05f; l += (_buf2 * 5 + _n1 * 0.8f) * _buffet * 0.55f; r += (_buf2 * 5 + _n2 * 0.8f) * _buffet * 0.55f;

        if (_sea > 0.005f)
        {
            float swell = MathF.Pow(0.5f + 0.5f * MathF.Sin(_t * 0.78f + 0.9f * MathF.Sin(_t * 0.21f)), 2);
            _sea1 += (white - _sea1) * 0.07f; _sea2 += (white2 - _sea2) * 0.07f; float g = _sea * (0.020f + 0.055f * swell);
            l += (_sea1 + white * 0.05f * swell) * g; r += (_sea2 + white2 * 0.05f * swell) * g;
        }
        if (_river > 0.005f) { _riv1 += (white - _riv1) * 0.22f; _riv2 += (_riv1 - _riv2) * 0.05f; float x = (_riv1 - _riv2) * _river * 0.045f * (1 + 0.3f * MathF.Sin(_t * 7.1f) * MathF.Sin(_t * 4.3f)); l += x; r += x * 0.9f + _n2 * 0.02f * _river; }
        if (_cicadas > 0.005f)
            for (int i = 0; i < _insects.Length; i++)
            {
                ref var c = ref _insects[i]; c.Phase = (c.Phase + c.Rate * dt) % 1;
                float env = c.Phase < 0.62f ? MathF.Min(1, c.Phase * 14) * (0.75f + 0.25f * MathF.Sin(c.Phase * 620)) : 0.10f; // short rasps, five or six a second
                float w = 2 * MathF.Sin(MathF.PI * c.F / _fs); c.S1 += w * c.S2; c.S2 += w * (white * 0.5f - c.S1 - 0.10f * c.S2);
                Put(ref l, ref r, c.S2 * env * c.Loud * _cicadas * 0.0055f, c.Pan);
            }
        if (_crickets > 0.005f)
            for (int i = 0; i < _grass.Length; i++)
            {
                // Three quick, pure pulses, then a rest; every one has its own beat.
                ref var c = ref _grass[i]; if (c.Every == 0) c = new Cricket { Every = 0.42f + 0.25f * U(), Pitch = 3900 + 900 * U(), Loud = 0.3f + 0.7f * U(), Pan = -0.9f + 1.8f * i / (_grass.Length - 1), At = U() * 0.4f };
                c.At += dt; if (c.At > c.Every) c.At -= c.Every; c.Phase = (c.Phase + c.Pitch * dt) % 1; float k = c.At / 0.034f;
                if (k < 3) Put(ref l, ref r, MathF.Sin(MathF.Tau * c.Phase) * Bump(k % 1 / 0.62f) * c.Loud * _crickets * 0.0085f, c.Pan);
            }
        if (_owl > 0.005f)
        {
            // Hoo ... hu, hoo-hoo
            _hootAt -= dt; if (_hootAt < -3.4f) _hootAt = 9 + 16 * U(); float t = -_hootAt, x = Bump(t / 0.7f) + 0.5f * Bump((t - 1.9f) / 0.16f) + Bump((t - 2.2f) / 1.0f) * (0.8f + 0.2f * MathF.Sin(t * 44));
            if (x > 0) { _hootPhase = (_hootPhase + (385 - 20 * Bump(t / 3.4f)) * dt) % 1; Put(ref l, ref r, MathF.Sin(MathF.Tau * _hootPhase) * x * _owl * 0.020f, -0.55f); }
        }
        if (_birds > 0.005f)
            for (int i = 0; i < _flock.Length; i++)
            {
                ref var b = ref _flock[i];
                if ((b.Wait -= dt) <= 0 && b.At >= b.For)
                {
                    if (b.Left <= 0) { b.Left = 2 + (int)(6 * U()); b.From = 2700 + 2300 * U(); b.To = b.From * (0.75f + 0.6f * U()); b.For = 0.05f + 0.09f * U(); b.Loud = 0.010f + 0.022f * U(); b.Pan = Noise() * 0.9f; b.Wait = 0; }
                    b.At = 0; if (--b.Left <= 0) b.Wait = 1.5f + 10 * U() * U(); else b.Wait = b.For + 0.03f + 0.07f * U();
                }
                if (b.At < b.For) { float t = b.At / b.For; b.At += dt; b.Phase = (b.Phase + (b.From + (b.To - b.From) * t) * dt) % 1; Put(ref l, ref r, MathF.Sin(MathF.Tau * b.Phase) * Bump(t) * b.Loud * _birds, b.Pan); }
            }
        if (_bells > 0.005f)
            for (int i = 0; i < _herd.Length; i++)
            {
                ref var b = ref _herd[i];
                if ((b.Wait -= dt) <= 0) { b.Age = 0; b.Loud = 0.5f + 0.5f * U(); if (--b.Left <= 0) { b.Left = 3 + (int)(5 * U()); b.Wait = 0.8f + 2.5f * U(); } else b.Wait = 0.28f + 0.35f * U(); }
                b.Age += dt; if (b.Age > 1) continue;
                b.P1 = (b.P1 + b.Pitch * dt) % 1; b.P2 = (b.P2 + b.Pitch * 2.31f * dt) % 1; b.P3 = (b.P3 + b.Pitch * 3.87f * dt) % 1;
                float x = MathF.Sin(MathF.Tau * b.P1) * MathF.Exp(-b.Age * 9) + 0.6f * MathF.Sin(MathF.Tau * b.P2) * MathF.Exp(-b.Age * 14) + 0.35f * MathF.Sin(MathF.Tau * b.P3) * MathF.Exp(-b.Age * 24);
                Put(ref l, ref r, x * MathF.Min(1, b.Age * 900) * b.Loud * _bells * 0.020f, b.Pan);
            }
        if (_crowd > 0.01f) People(dt, white, ref l, ref r);
    }

    /// <summary>Talk while they wait; shouts, whistles, clapping and an air horn when the car comes.</summary>
    void People(float dt, float white, ref float l, ref float r)
    {
        float hot = _cheer * _cheer; int many = 3 + (int)(9 * _crowd);
        for (int i = 0; i < many; i++)
        {
            ref var v = ref _people[i];
            if (v.At >= v.For)
            {
                if ((v.Wait -= dt * (0.35f + 3.2f * hot)) > 0) continue;
                bool shout = U() < 0.15f + 0.85f * _cheer; float sex = i % 3 == 0 ? 1.75f : 1;
                v.At = 0; v.For = shout ? 0.35f + 0.75f * U() : 0.10f + 0.16f * U(); v.Wait = (shout ? 0.5f : 0.12f) + 0.9f * U(); v.Pitch = sex * (shout ? 190 + 130 * U() : 95 + 45 * U()); v.Bend = shout ? 0.25f * U() : 0.1f * Noise();
                // One of three vowels: ah, oh, eh
                (v.F1, v.F2) = (int)(3 * U()) switch { 0 => (760, 1200), 1 => (480, 860), _ => (560, 1750) }; v.F1 *= 0.9f + 0.2f * U(); v.Loud = shout ? 0.55f + 0.45f * U() : 0.16f; v.Pan = -0.9f + 1.8f * U();
            }
            float t = v.At / v.For; v.At += dt; v.Phase += v.Pitch * (1 + v.Bend * MathF.Sin(MathF.PI * t) + 0.012f * MathF.Sin(v.At * 34)) * dt; if (v.Phase >= 1) v.Phase -= 1;
            float glottis = (v.Phase < 0.6f ? v.Phase * v.Phase * (0.6f - v.Phase) * 11 : 0) - 0.24f + white * 0.05f;
            float w1 = MathF.Tau * v.F1 / _fs, w2 = MathF.Tau * v.F2 / _fs; v.A1 += w1 * v.A2; v.A2 += w1 * (glottis - v.A1 - 0.16f * v.A2); v.B1 += w2 * v.B2; v.B2 += w2 * (glottis - v.B1 - 0.12f * v.B2);
            float shape = MathF.Min(1, t * 9) * MathF.Min(1, (1 - t) * 4), x = (v.A2 * 0.6f + v.B2 * 0.45f) * shape * v.Loud * _crowd * 0.030f;
            l += x * (1 - 0.7f * v.Pan); r += x * (1 + 0.7f * v.Pan);
        }
        // Clapping: many small bursts, each a little different
        if (U() < 26 * hot * _crowd * dt) _clapLoud = 0.4f + 0.6f * U();
        _clapLoud *= 1 - 95 * dt; float wc = 0.20f; _clap1 += wc * _clap2; _clap2 += wc * (white * _clapLoud - _clap1 - 0.5f * _clap2); l += _clap2 * _crowd * 0.050f; r += _clap2 * _crowd * 0.042f;
        // Somebody whistles through their fingers
        if (_whistleAt >= _whistleFor) { if (U() < 0.9f * hot * _crowd * dt) { _whistleAt = 0; _whistleFor = 0.25f + 0.35f * U(); _whistlePitch = 1900 + 700 * U(); _whistlePan = Noise() * 0.8f; } }
        else
        {
            float t = _whistleAt / _whistleFor; _whistleAt += dt; _whistle = (_whistle + _whistlePitch * (1 + 0.28f * MathF.Sin(MathF.PI * MathF.Min(1, t * 1.6f))) * dt) % 1; float x = (MathF.Sin(MathF.Tau * _whistle) + white * 0.12f) * Bump(t) * _crowd * 0.028f;
            l += x * (1 - 0.7f * _whistlePan); r += x * (1 + 0.7f * _whistlePan);
        }
        // An air horn: two reeds a third apart
        if (_hornAt >= _hornFor) { if (_crowd > 0.35f && U() < 0.22f * hot * _crowd * dt) { _hornAt = 0; _hornFor = 0.5f + 0.9f * U(); _hornPan = Noise() * 0.8f; } }
        else
        {
            _hornAt += dt; _horn1 = (_horn1 + 415 * dt) % 1; _horn2 = (_horn2 + 523 * dt) % 1; float x = (_horn1 < 0.3f ? 0.7f : -0.3f) + (_horn2 < 0.3f ? 0.7f : -0.3f); _hornLow += (x - _hornLow) * 0.30f;
            x = _hornLow * MathF.Min(1, _hornAt * 30) * MathF.Min(1, (_hornFor - _hornAt) * 20) * _crowd * 0.022f; l += x * (1 - 0.7f * _hornPan); r += x * (1 + 0.7f * _hornPan);
        }
    }
}
