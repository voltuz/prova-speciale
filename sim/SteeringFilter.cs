namespace RallySim;

/// <summary>Makes keyboard and gamepad steering usable. Steering wheels bypass this.</summary>
public sealed class SteeringFilter
{
    /// <summary>0 = none, 1 = strong. Turns the front wheels toward the direction of travel in a slide.</summary>
    public float Help = 0.6f;
    float _value;

    public void Reset() => _value = 0;

    static float Beyond(float x, float free) => MathF.Sign(x) * MathF.Max(0, MathF.Abs(x) - free);

    /// <param name="input">-1 to 1, positive = right.</param>
    /// <returns>Road wheel angle in radians.</returns>
    public float Update(float dt, float input, bool digital, Vehicle car)
    {
        float v = MathF.Max(0, car.ForwardSpeed), max = car.Spec.MaxSteer;
        // Less lock at speed: enough to reach the front tyres' grip peak, not far past it.
        var surface = car.Spec.On(car.Wheels[0].Surface);
        float reach = MathF.Min(max, MathF.Atan(surface.AnglePeak) * 1.05f + car.Spec.Wheelbase * 9f / MathF.Max(v * v, 1f));
        float counter = 0;
        if (v > 5)
        {
            // Point the wheels where the car is going and damp the rotation. While the driver steers into a turn,
            // leave a useful slide alone and only catch what goes beyond it.
            float want = MathF.Abs(input);
            float slide = Beyond(car.SlipAngle, want * 0.20f);
            float yaw = Beyond(car.YawRate, want * (surface.Mu * car.Spec.SideGrip[1] * 9.81f / v + 0.35f));
            counter = (slide - 0.22f * yaw) * Help * Math.Clamp((v - 5) / 6, 0, 1);
        }

        float target = Math.Clamp(input * reach + counter, -max, max);
        float speed = digital ? (MathF.Abs(input) > 0.01f ? 1.9f : 3.2f) : 5.5f; // rad/s at the road wheels
        _value += Math.Clamp(target - _value, -speed * dt, speed * dt);
        return _value;
    }
}
