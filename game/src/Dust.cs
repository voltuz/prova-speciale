using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Dust and stones from the wheels on loose ground. It is made from what the car shows at the moment, so replays need nothing
/// recorded. The cloud hangs in the air behind the car and drifts off with the wind.
/// </summary>
public partial class Dust : Node3D
{
    const int Clouds = 420, Stones = 56;
    struct Cloud { public Vector3 At, Way; public float Age, Life, Size, Grow, Dense, Own; public Color Colour; public bool Falls; }
    struct Chip { public Vector3 At, Way, Turn; public float Age, Size, Floor; public Color Colour; }
    readonly Cloud[] _clouds = new Cloud[Clouds]; readonly Chip[] _chips = new Chip[Stones]; int _next, _nextChip;
    readonly float[] _owed = new float[4], _owedChips = new float[4]; readonly float[] _data = new float[Clouds * 20], _chipData = new float[Stones * 16];
    readonly MultiMesh _mesh, _chipMesh; readonly Random _luck = new(); bool _still = true; Vector3 _was;
    /// <summary>For the automatic check: clouds made so far.</summary>
    public int Made { get; private set; }
    static readonly Vector3 Wind = new(0.55f, 0, -0.35f);

    public Dust()
    {
        TopLevel = true; PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dust.gdshader") } }, InstanceCount = Clouds };
        AddChild(new MultiMeshInstance3D { Multimesh = _mesh, CustomAabb = new Aabb(-Vector3.One * 5000, Vector3.One * 10000), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var stone = new MeshBuffer(); stone.Blob(Transform3D.Identity, new(0.5f, 0.36f, 0.42f), 5, 3, 0.5f, 4, new("b8b2a4"), new("f0ece0"));
        _chipMesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = stone.Mesh(Textures.Plain), InstanceCount = Stones };
        AddChild(new MultiMeshInstance3D { Multimesh = _chipMesh, CustomAabb = new Aabb(-Vector3.One * 5000, Vector3.One * 10000), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int i = 0; i < Clouds; i++) _clouds[i].Age = 9; for (int i = 0; i < Stones; i++) _chips[i].Age = 9;
        Write();
    }

    float R(float a, float b) => a + (b - a) * _luck.NextSingle();

    /// <param name="foot">Where each wheel touches the ground.</param>
    public void Update(float delta, Vehicle car, Vector3[] foot, Vector3 motion, World world)
    {
        float speed = motion.Length(); if ((foot[2] - _was).Length() > 25) Clear(); _was = foot[2]; bool any = false; delta = Mathf.Min(delta, 0.1f);
        for (int k = 0; k < 4; k++)
        {
            var w = car.Wheels[k]; if (!w.Grounded || w.Surface == Surface.Tarmac) { _owed[k] = 0; continue; }
            // Rolling lifts a little, sliding and spinning a lot. The front wheels' share is mostly lost under the car.
            float slide = Mathf.Min(w.SlideSpeed / 7, 1.6f), work = Mathf.Min(speed / 24, 1.5f) * (0.45f + 0.9f * slide) + 0.5f * slide; if (work < 0.05f) continue;
            var at = foot[k]; var (ground, much) = world.DustAt(at, w.Surface); if (much < 0) { Splash(k, at, motion, delta, speed); continue; }
            if (much == 0) continue;
            _owed[k] += delta * work * much * (k < 2 ? 9 : 26); var aside = new Vector3(-motion.Z, 0, motion.X).Normalized();
            for (; _owed[k] >= 1; _owed[k]--)
            {
                Made++; ref var c = ref _clouds[_next]; _next = (_next + 1) % Clouds; float strong = Mathf.Min(1, 0.45f + 0.5f * work);
                // Spread along the way driven since the last frame, or a fast car leaves separate balls.
                c = new() { At = at - motion * delta * R(0, 1) + Vector3.Up * 0.12f, Way = motion * R(0.10f, 0.26f) + aside * R(-0.9f, 0.9f) + Vector3.Up * R(0.3f, 1.1f), Life = R(2.4f, 5.2f) * (0.7f + 0.5f * strong), Size = R(0.5f, 0.9f), Grow = R(2.4f, 5.4f) * (0.5f + 0.6f * strong), Dense = R(0.42f, 0.70f) * strong * Mathf.Min(1, 0.4f + much), Own = R(0, 1), Colour = ground.Lightened(R(0, 0.12f)) };
            }
            _owedChips[k] += delta * much * slide * (2 + speed * 0.5f);
            for (; _owedChips[k] >= 1; _owedChips[k]--)
            {
                ref var c = ref _chips[_nextChip]; _nextChip = (_nextChip + 1) % Stones; float back = Mathf.Clamp(w.SlideSpeed * 0.35f, 0.5f, 5);
                c = new() { At = at + Vector3.Up * 0.06f, Floor = at.Y, Way = motion * R(0.35f, 0.75f) - motion.Normalized() * back * R(0.2f, 1) + aside * R(-2.2f, 2.2f) + Vector3.Up * R(1.2f, 4.2f), Turn = new(R(-9, 9), R(-9, 9), R(-9, 9)), Size = R(0.03f, 0.085f), Colour = ground.Lightened(R(0, 0.3f)) };
            }
        }
        for (int i = 0; i < Clouds; i++)
        {
            ref var c = ref _clouds[i]; if (c.Age >= 1) continue;
            any = true; c.Age += delta / c.Life; if (c.Falls) c.Way += Vector3.Down * 9.81f * delta; else c.Way = c.Way.Lerp(Wind, 1 - Mathf.Exp(-delta * 2.6f)); c.At += c.Way * delta;
        }
        for (int i = 0; i < Stones; i++)
        {
            ref var c = ref _chips[i]; if (c.Age >= 1) continue;
            any = true; c.Age += delta / 1.6f; c.Way += Vector3.Down * 9.81f * delta; c.At += c.Way * delta;
            if (c.At.Y < c.Floor) { c.At.Y = c.Floor; c.Way = new(c.Way.X * 0.5f, -c.Way.Y * 0.35f, c.Way.Z * 0.5f); c.Turn *= 0.5f; }
        }
        if (any || !_still) Write(); _still = !any;
    }

    /// <summary>A sheet of water to either side, gone in half a second.</summary>
    void Splash(int k, Vector3 at, Vector3 motion, float delta, float speed)
    {
        _owed[k] += delta * Mathf.Min(speed / 8, 2) * 55; var aside = new Vector3(-motion.Z, 0, motion.X).Normalized() * (k % 2 == 0 ? -1 : 1);
        for (; _owed[k] >= 1; _owed[k]--)
        {
            Made++; ref var c = ref _clouds[_next]; _next = (_next + 1) % Clouds; float hard = Mathf.Min(1, speed / 16);
            c = new() { At = at - motion * delta * R(0, 1), Way = motion * R(0.3f, 0.7f) + aside * R(0.5f, 5.5f) * hard + Vector3.Up * R(1.5f, 5.5f) * hard, Life = R(0.35f, 0.75f), Size = R(0.2f, 0.4f), Grow = R(0.7f, 1.6f), Dense = R(0.35f, 0.6f), Own = R(0, 1), Colour = new Color("e6ecec"), Falls = true };
        }
    }

    /// <summary>After a jump to another place, nothing of the old cloud may follow.</summary>
    public void Clear() { for (int i = 0; i < Clouds; i++) _clouds[i].Age = 9; for (int i = 0; i < Stones; i++) _chips[i].Age = 9; _still = false; }

    void Write()
    {
        for (int i = 0; i < Clouds; i++)
        {
            ref var c = ref _clouds[i]; int o = i * 20; bool on = c.Age < 1; float grown = Mathf.Sqrt(Mathf.Min(c.Age, 1)), size = c.Size + c.Grow * grown;
            _data[o] = _data[o + 5] = _data[o + 10] = 1; _data[o + 3] = c.At.X; _data[o + 7] = c.At.Y + size * 0.30f; _data[o + 11] = c.At.Z; // the lower part would only cut into the ground
            _data[o + 12] = c.Colour.R; _data[o + 13] = c.Colour.G; _data[o + 14] = c.Colour.B; _data[o + 15] = 1;
            _data[o + 16] = on ? size : 0; _data[o + 17] = on ? c.Dense * Mathf.Min(1, c.Age * 14) * (1 - c.Age) * (1 - c.Age * 0.4f) : 0; _data[o + 18] = c.Own;
        }
        _mesh.Buffer = _data;
        for (int i = 0; i < Stones; i++)
        {
            ref var c = ref _chips[i]; int o = i * 16; var b = c.Age < 1 ? Basis.FromEuler(c.Turn * c.Age * 1.6f).Scaled(Vector3.One * c.Size) : new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero);
            (_chipData[o], _chipData[o + 1], _chipData[o + 2], _chipData[o + 3]) = (b.X.X, b.Y.X, b.Z.X, c.At.X); (_chipData[o + 4], _chipData[o + 5], _chipData[o + 6], _chipData[o + 7]) = (b.X.Y, b.Y.Y, b.Z.Y, c.At.Y); (_chipData[o + 8], _chipData[o + 9], _chipData[o + 10], _chipData[o + 11]) = (b.X.Z, b.Y.Z, b.Z.Z, c.At.Z);
            (_chipData[o + 12], _chipData[o + 13], _chipData[o + 14], _chipData[o + 15]) = (c.Colour.R, c.Colour.G, c.Colour.B, 1);
        }
        _chipMesh.Buffer = _chipData;
    }
}
