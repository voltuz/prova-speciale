namespace RallySim;

/// <summary>
/// What the steering wheel in the cabin shows when the player uses a gamepad or keyboard. Purely visual: a stick jumps from
/// side to side in an instant, a driver's hands don't. The wheel eases toward a hand position and never spins past 130 degrees.
/// </summary>
public sealed class HandWheel
{
    const float Most = 130, Softness = 2.0f, Calm = 0.13f, Fastest = 520; // degrees, shape, seconds, degrees per second
    float _speed;
    /// <summary>Degrees, positive = right.</summary>
    public float Angle { get; private set; }

    /// <param name="steer">Road wheel angle as a share of full lock, -1 to 1.</param>
    public void Update(float dt, float steer)
    {
        // Small corrections show clearly, big ones level off.
        float share = MathF.Min(MathF.Abs(steer), 1);
        float target = MathF.Sign(steer) * Most * (1 - MathF.Exp(-Softness * share)) / (1 - MathF.Exp(-Softness));
        // Critically damped spring: follows without overshoot or jitter, at any frame rate.
        for (float left = MathF.Min(dt, 0.25f); left > 0; left -= 0.005f)
        {
            float h = MathF.Min(left, 0.005f), w = 1 / Calm;
            _speed = Math.Clamp(_speed + ((target - Angle) * w * w - 2 * w * _speed) * h, -Fastest, Fastest);
            Angle += _speed * h;
        }
    }
}
