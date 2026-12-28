namespace RallySim;

/// <summary>
/// What the co-driver's helmet microphone sends along with the voice: the engine and wind it picks up while it is open,
/// and breath. The microphone opens by itself when someone speaks and closes a moment later.
/// </summary>
public sealed class Intercom(float sampleRate)
{
    // Set from the game thread; smoothed here.
    public volatile bool Open;
    /// <summary>Speed of the car in m/s, and how hard it shakes right now, 0 to 1.</summary>
    public volatile float Speed, Shake;
    volatile float _inhale;
    /// <summary>One quick breath in, 0 to 1.</summary>
    public void Breathe(float strength) => _inhale = strength;

    float _gate, _speed, _shake, _low, _high, _band, _wind, _windSlow, _age = 9, _size, _b1, _b2, _b3;
    uint _seed = 9176;
    float Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648f - 1; }

    /// <summary>One sample. Engine is what the car sounds like in the cabin at this moment.</summary>
    public float Next(float engine)
    {
        float dt = 1 / sampleRate;
        _gate += ((Open ? 1 : 0) - _gate) * (Open ? 60 : 9) * dt;
        _speed += (Speed - _speed) * 4 * dt; _shake += (Shake - _shake) * 20 * dt;
        float n = Noise();
        // A small capsule: nothing below 350 Hz, nothing above 3 kHz, and quickly overdriven.
        _low += (engine - _low) * 2200 * dt; _high += (engine - _low - _high) * 18000 * dt;
        float motor = MathF.Tanh(_high * 5) * 0.058f;
        // Air rushing over it, uneven like real wind, and more of it when the head is thrown about.
        _windSlow += (Noise() - _windSlow) * 25 * dt; _wind += (n - _wind) * 9000 * dt; _band += (_wind - _band) * 2500 * dt;
        float air = (_wind - _band) * MathF.Min(1, _speed / 40) * (0.060f + 0.070f * _shake + 0.50f * MathF.Abs(_windSlow));
        // In through the mouth: noise with the colour of an open throat, swelling and then cut off.
        if (_inhale > 0) { _size = _inhale; _inhale = 0; _age = 0; }
        float breath = 0;
        if (_age < 0.34f)
        {
            _age += dt; float x = _age / 0.34f, swell = x < 0.7f ? x / 0.7f : (1 - x) / 0.3f, hz = 1300 + 500 * x, f = 2 * MathF.Sin(MathF.PI * hz * dt);
            _b1 += f * _b2; _b2 += f * (n - _b1 - 0.55f * _b2); _b3 += (n - _b3) * 15000 * dt;
            breath = (_b2 * 0.30f + (n - _b3) * 0.05f) * MathF.Max(0, swell) * MathF.Max(0, swell) * _size * 0.95f;
        }
        return (motor + air + breath) * _gate;
    }
}
