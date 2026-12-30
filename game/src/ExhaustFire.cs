using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The end of an exhaust in the coordinates of the body model, the way it points, and its inner radius.</summary>
public readonly record struct Pipe(Vector3 End, Vector3 Way, float Radius);

/// <summary>
/// How a car's flames look. Reach: metres of the largest. Least: bangs weaker than this only glow inside the pipe; the longer the pipe,
/// the more of them burn out on the way. Life: seconds. Root is the colour at the pipe, Hot in the middle, Cool at the edge.
/// </summary>
public sealed record FlameLook(float Reach, float Least, float Life, Color Root, Color Hot, Color Cool, float Bright);

/// <summary>
/// Flames from the exhausts. The sound decides when fuel goes off, how hard and in which pipe; what is heard is seen at the same moment,
/// in replays too. At night each one lights the road and the back of the car.
/// </summary>
public partial class ExhaustFire : Node3D
{
    const int Puffs = 13;
    sealed class Flame { public MeshInstance3D Node = null!; public ShaderMaterial Look = null!; public float Age = 9, Size, Reach, Life = 1; }
    readonly CarInfo _car; readonly FlameLook _look; readonly Flame[][] _pipes; readonly int[] _next; readonly OmniLight3D _light; readonly RandomNumberGenerator _luck = new();
    /// <summary>Where the bangs come from.</summary>
    public CarAudio? Sound;
    /// <summary>For the automatic check: flames so far from each pipe, the longest in metres, and seconds with any burning.</summary>
    public readonly int[] Count; public float Longest { get; private set; } public float Burning { get; private set; }

    public ExhaustFire(CarInfo car, CarSpec spec)
    {
        _car = car; _look = car.Flames; Position = CarModel.Origin(spec); _next = new int[car.Pipes.Length]; Count = new int[car.Pipes.Length];
        var row = Row(); // two for each pipe: the next may come before the last has burnt out
        _pipes = [.. car.Pipes.Select(p => Enumerable.Range(0, 2).Select(_ => Make(p, row)).ToArray())];
        AddChild(_light = new OmniLight3D { OmniRange = 5, OmniAttenuation = 1.4f, LightColor = car.Flames.Cool.Lerp(car.Flames.Hot, 0.5f), Visible = false });
    }

    Flame Make(Pipe p, Mesh row)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/flame.gdshader") }; m.SetShaderParameter("wide", p.Radius); m.SetShaderParameter("hot", _look.Hot); m.SetShaderParameter("cool", _look.Cool); m.SetShaderParameter("root", _look.Root);
        var n = new MeshInstance3D { Mesh = row, MaterialOverride = m, Position = p.End, Basis = Basis.LookingAt(-p.Way.Normalized(), Vector3.Up), ExtraCullMargin = 3, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        AddChild(n); return new() { Node = n, Look = m };
    }

    /// <summary>The puffs of one flame as squares on one spot. The shader spreads them out.</summary>
    static ArrayMesh Row()
    {
        var at = new List<Vector3>(); var uv = new List<Vector2>(); var place = new List<Vector2>();
        for (int i = 0; i < Puffs; i++) foreach (var (x, y) in new[] { (0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1) }) { at.Add(new(x - 0.5f, y - 0.5f, 0)); uv.Add(new(x, y)); place.Add(new(i / (Puffs - 1f), 0)); }
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = at.ToArray(); a[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = place.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }

    /// <summary>Fuel goes off in a pipe, 0 to 1 hard.</summary>
    public void Fire(int pipe, float size)
    {
        pipe %= _pipes.Length; float out0 = (size - _look.Least) / (1 - _look.Least); var f = _pipes[pipe][_next[pipe] ^= 1];
        // What doesn't get as far as the open air is a short glow in the mouth of the pipe.
        f.Reach = out0 > 0 ? _look.Reach * (0.25f + 0.75f * out0) * _luck.RandfRange(0.85f, 1.15f) : 0.04f; f.Size = out0 > 0 ? 0.55f + 0.45f * out0 : 0.25f + 0.25f * size; f.Life = _look.Life * (0.7f + 0.5f * size) * _luck.RandfRange(0.85f, 1.2f); f.Age = 0;
        f.Look.SetShaderParameter("seed", _luck.RandfRange(0, 40)); f.Look.SetShaderParameter("reach", f.Reach);
        if (out0 > 0) { Count[pipe]++; Longest = Mathf.Max(Longest, f.Reach); }
    }

    /// <param name="speed">Of the car, m/s: the air takes the flame with it.</param>
    /// <param name="dark">How dark it is outside, 0 to 1. By day nobody notices the light of a flame on the road.</param>
    public void Update(float delta, float speed, float dark)
    {
        while (Sound != null && Sound.NextBang(out var b)) Fire(b.Pipe, b.Size);
        float glow = 0; bool seen = false; Vector3 at = default;
        for (int k = 0; k < _pipes.Length; k++)
            foreach (var f in _pipes[k])
            {
                if (f.Age > 1) { f.Node.Visible = false; continue; }
                float left = 1 - f.Age, shine = f.Size * left * left * Mathf.Min(1, f.Reach / 0.3f); f.Node.Visible = true; seen |= f.Reach > 0.05f;
                f.Look.SetShaderParameter("age", f.Age); f.Look.SetShaderParameter("power", _look.Bright * f.Size); f.Look.SetShaderParameter("swept", speed * f.Life * 0.10f);
                if (shine > glow) { glow = shine; at = _car.Pipes[k].End + _car.Pipes[k].Way * (0.12f + f.Reach * 0.5f); }
                f.Age += delta / f.Life; // after it was set, so that even the shortest is seen from its start
            }
        if (seen) Burning += delta; _light.Visible = glow > 0.02f; if (!_light.Visible) return;
        _light.Position = at; _light.LightEnergy = glow * _look.Bright * Mathf.Lerp(0.12f, 0.6f, dark);
    }
}
