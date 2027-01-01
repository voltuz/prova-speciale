using Godot;

namespace RallyGame;

/// <summary>The flashes of the spectators' cameras when it is dark: each goes off as the car comes past, some twice. Made from where the car is, so replays have them too.</summary>
public partial class StageWorld
{
    readonly Dictionary<(int, int), List<Person>> _photographers = []; const float FlashCell = 24, FlashTime = 0.11f;
    sealed class Flash { public MeshInstance3D Glare = null!; public ShaderMaterial Look = null!; public float Left; }
    readonly List<Flash> _flashes = []; readonly OmniLight3D?[] _bursts = new OmniLight3D?[2]; readonly float[] _burstLeft = new float[2];

    /// <summary>Whoever has a camera with a flash is worth remembering.</summary>
    void Keep(Person p)
    {
        if (_people.All[p.Model].Camera == null) return; var key = (Mathf.FloorToInt(p.At.Origin.X / FlashCell), Mathf.FloorToInt(p.At.Origin.Z / FlashCell)); if (!_photographers.TryGetValue(key, out var list)) _photographers[key] = list = []; list.Add(p);
    }
    public int Photographers => _photographers.Values.Sum(l => l.Count);

    void AddFlashes(Node3D crowd)
    {
        _flashes.Clear(); Flashed = 0;
        for (int k = 0; k < 16; k++)
        {
            var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/halo.gdshader") }; look.SetShaderParameter("colour", new Color("e8f0ff")); look.SetShaderParameter("strength", 0f);
            var glare = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One, Material = look }, Visible = false, ExtraCullMargin = 4, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; crowd.AddChild(glare); _flashes.Add(new Flash { Glare = glare, Look = look });
        }
        for (int k = 0; k < 2; k++) { crowd.AddChild(_bursts[k] = new OmniLight3D { OmniRange = 13, OmniAttenuation = 1.3f, LightColor = new Color("e8f0ff"), Visible = false, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }); _burstLeft[k] = 0; }
    }

    /// <summary>How many went off so far. For the check.</summary>
    public int Flashed { get; private set; }

    /// <summary>One moment: who presses the button as the car comes? Each has a distance of their own at which they do.</summary>
    /// <param name="where">Where someone who is awake stands now; null if they are running.</param>
    public void Photograph(float dt, Vector3 car, float speed, Func<Person, Transform3D?> where)
    {
        foreach (var f in _flashes) if (f.Left > 0) { f.Left -= dt; if (f.Left <= 0) f.Glare.Visible = false; else f.Look.SetShaderParameter("strength", 2.6f * Mathf.Min(1, f.Left / FlashTime * 1.6f)); }
        for (int k = 0; k < 2; k++) if (_bursts[k] is { } b && _burstLeft[k] > 0) { _burstLeft[k] -= dt; b.Visible = _burstLeft[k] > 0; b.LightEnergy = 7 * Mathf.Max(0, _burstLeft[k] / FlashTime); }
        if (Dark < 0.3f) return; // by day nobody sees them
        int cx = Mathf.FloorToInt(car.X / FlashCell), cz = Mathf.FloorToInt(car.Z / FlashCell);
        for (int x = cx - 2; x <= cx + 2; x++)
            for (int z = cz - 2; z <= cz + 2; z++)
            {
                if (!_photographers.TryGetValue((x, z), out var some)) continue;
                foreach (var p in some)
                {
                    float d = p.At.Origin.DistanceTo(car), was = p.Shot; p.Shot = d; if (was > 200 || d >= was || speed < 4) continue;
                    float h = Mathf.PosMod(p.At.Origin.X * 7.31f + p.At.Origin.Z * 3.17f, 1), first = 14 + 24 * h, second = h > 0.55f ? 5 + 6 * h : -1;
                    if (was > first && d <= first || was > second && d <= second) Go(p);
                }
            }

        void Go(Person p)
        {
            Transform3D at; if (p.Gone) { if (where(p) is not { } now) return; at = now; } else at = p.At;
            if (_flashes.Count == 0) return; var f = _flashes.MinBy(q => q.Left)!; Flashed++; var spot = at * (_people.All[p.Model].Camera!.Value + Vector3.Up * 0.08f);
            f.Left = FlashTime; f.Glare.Position = spot; f.Glare.Scale = Vector3.One * 0.75f; f.Glare.Visible = true; f.Look.SetShaderParameter("strength", 2.6f);
            int k = _burstLeft[0] <= _burstLeft[1] ? 0 : 1; if (_bursts[k] is not { } burst) return; _burstLeft[k] = FlashTime; burst.Position = spot - at.Basis.Z * 0.4f; burst.LightEnergy = 7; burst.Visible = true;
        }
    }
}
