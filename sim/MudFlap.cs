namespace RallySim;

/// <summary>What pulls at a mud flap, measured in the car: the way the car speeds up in g (forward, to the right), how heavy
/// everything is (1 standing still, 0 in the air, more on landing), the air from the front and from the right in m/s, and how high its bolts are above the ground.</summary>
public readonly record struct FlapForces(float Ahead, float Side, float Weight, float Wind, float CrossWind, float Clear);

/// <summary>
/// A sheet of rubber behind a wheel, held along its upper edge. It hangs, stays behind when the car speeds up, swings forward under
/// braking, is blown back by the wind and flutters in it. Two halves that follow each other are enough for it to bend and whip.
/// Angles are in radians from straight down, positive to the back.
/// </summary>
public sealed class MudFlap
{
    readonly float rest, stiff, shelter;
    /// <param name="rest">How it hangs by itself.</param>
    /// <param name="length">Metres from the bolts to the lower edge.</param>
    /// <param name="stiff">How much the rubber wants to stay as it is: 1 bends under its own weight as much as gravity pulls it.</param>
    /// <param name="shelter">Share of the wind that reaches it behind the wheel.</param>
    public MudFlap(float rest, float length, float stiff, float shelter, uint seed) { this.rest = Upper = Lower = rest; Length = length; this.stiff = stiff; this.shelter = shelter; _seed = seed | 1; }

    /// <summary>Of the half near the bolts and the lower half.</summary>
    public float Upper { get; private set; } public float Lower { get; private set; }
    /// <summary>To the right, and how far its two lower corners are turned against each other.</summary>
    public float Sway { get; private set; } public float Twist { get; private set; }
    public readonly float Length;
    float _up, _low, _sway, _gust, _gust2, _turn; uint _seed; float _left;

    const float Dt = 1 / 240f, Drag = 0.0021f, Hold = 1.1f;

    float Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648f - 1; }

    public void Step(float dt, in FlapForces f)
    {
        _left = MathF.Min(_left + dt, 0.1f); // after a hitch it doesn't have to catch up
        for (; _left >= Dt; _left -= Dt) Tick(f);
    }

    void Tick(FlapForces f)
    {
        // Behind a turning wheel the air is never calm: gusts of about a tenth of a second.
        _gust += (Noise() - _gust) * 0.12f; _gust2 += (_gust - _gust2) * 0.12f; _turn += (Noise() - _turn) * 0.05f;
        float pull = 1.5f * 9.81f / Length, wind = Drag * shelter * f.Wind * MathF.Abs(f.Wind), gust = 1 + 1.0f * _gust2, thick = 2.6f + 0.10f * MathF.Abs(f.Wind);
        float Blown(float a, float air) { float c = MathF.Cos(a); return -f.Weight * MathF.Sin(a) + f.Ahead * c + air * c * MathF.Abs(c); }
        _up += (pull * (Blown(Upper, wind * gust) - stiff * (Upper - rest) + Hold * (Lower - Upper)) - thick * _up) * Dt;
        _low += (2.2f * pull * (Blown(Lower, 1.15f * wind * gust) - Hold * (Lower - Upper) - 0.4f * stiff * (Lower - rest)) - thick * _low) * Dt;
        Upper += _up * Dt; Lower += _low * Dt;
        // Forward it soon meets the tyre, backward it can only fold so far.
        if (Upper < rest - 0.12f) { Upper = rest - 0.12f; _up = MathF.Max(_up, -0.25f * _up); }
        if (Lower < rest - 0.40f) { Lower = rest - 0.40f; _low = MathF.Max(_low, -0.25f * _low); }
        if (Upper > 1.35f) { Upper = 1.35f; _up = MathF.Min(_up, 0); } if (Lower > 1.7f) { Lower = 1.7f; _low = MathF.Min(_low, 0); }
        // When the car sinks, the lower edge drags on the road and folds back.
        if (f.Clear < Length) { float least = MathF.Acos(Math.Clamp((f.Clear - 0.008f) / Length, 0, 1)); if (Upper < least * 0.7f) { Upper = least * 0.7f; _up = MathF.Max(_up, 0); } if (Lower < least * 1.25f) { Lower = MathF.Min(least * 1.25f, 1.7f); _low = MathF.Max(_low, 0); } }
        // A sheet hardly bends within its own plane, so it only leans a little.
        _sway += (pull * (-f.Weight * MathF.Sin(Sway) - f.Side - 0.0016f * shelter * f.CrossWind * MathF.Abs(f.CrossWind) - 6 * Sway) - 5 * _sway) * Dt; Sway = Math.Clamp(Sway + _sway * Dt, -0.25f, 0.25f);
        Twist += (Math.Clamp(1.1f * wind * _turn * 3 + 0.25f * f.Side * wind, -0.35f, 0.35f) - Twist) * 0.05f;
    }
}
