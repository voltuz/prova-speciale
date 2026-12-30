using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The mud flaps of a car model: finds where they hang on the model, and moves them. What pulls at them is worked out from what a replay
/// records anyway, so they need nothing of their own on the tape.
/// </summary>
public sealed class MudFlaps
{
    readonly ShaderMaterial _look; readonly MudFlap?[] _flaps = new MudFlap?[4]; readonly Vector4[] _hinge = new Vector4[4], _swing = new Vector4[4]; float _weight = 1;
    /// <summary>For the automatic check. In the order of the wheels, null where there is none.</summary>
    public IReadOnlyList<MudFlap?> All => _flaps;
    /// <summary>The angle each was built at.</summary>
    public readonly float[] Rests = new float[4];

    /// <param name="points">Corners of the rubber with how far down each is: 0 at the bolts, 1 at the lower edge.</param>
    public MudFlaps(ShaderMaterial look, (Vector3 at, float down)[] points, CarSpec spec, FlapKind kind)
    {
        _look = look; float half = spec.Wheelbase / 2; var rests = Rests;
        for (int k = 0; k < 4; k++)
        {
            var mine = points.Where(p => (p.at.X > 0 ? 1 : 0) + (p.at.Z > half ? 2 : 0) == k).ToArray(); if (mine.Length == 0) continue;
            var top = mine.Where(p => p.down <= 0).MinBy(p => p.at.Y).at; var low = mine.MaxBy(p => p.down).at; float length = top.Y - low.Y, rest = Mathf.Atan2(low.Z - top.Z, length);
            _hinge[k] = new(mine.Average(p => p.at.X), top.Y, top.Z, length); rests[k] = rest; _flaps[k] = new MudFlap(rest, length / Mathf.Cos(rest), kind.Stiff, k < 2 ? 0.8f : 1, (uint)(k * 7919 + 13)); _swing[k] = new(rest, rest, 0, 0);
        }
        _look.SetShaderParameter("hinge", _hinge); _look.SetShaderParameter("rests", new Vector4(rests[0], rests[1], rests[2], rests[3])); _look.SetShaderParameter("halfway", half); _look.SetShaderParameter("swing", _swing);
    }

    /// <param name="motion">Of the car, in its own directions.</param>
    /// <param name="push">Acceleration in g: to the right, forward.</param>
    public void Update(float dt, Vehicle sim, Vector3 motion, Vector2 push, float down)
    {
        float load = 0; foreach (var w in sim.Wheels) load += w.Load; _weight = Mathf.Lerp(_weight, Mathf.Clamp(load / (sim.Spec.Mass * 9.81f), 0, 4), 1 - Mathf.Exp(-dt / 0.02f));
        for (int k = 0; k < 4; k++)
        {
            if (_flaps[k] is not { } flap) continue; var wheel = sim.Wheels[k]; float ground = wheel.Grounded ? sim.HubPosition(k).Y - sim.Spec.WheelRadius - down : -9;
            flap.Step(dt, new FlapForces(push.Y, push.X, _weight, -motion.Z, motion.X, _hinge[k].Y - ground)); _swing[k] = new(flap.Upper, flap.Lower, flap.Sway, flap.Twist);
        }
        _look.SetShaderParameter("swing", _swing);
    }
}

/// <summary>What a car's flaps are made of.</summary>
public sealed record FlapKind(Color Colour, float Stiff);
