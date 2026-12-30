using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The side mirrors of the car, with what the driver really sees in them. Each glass has a camera of its own that stands where the eye
/// seems to be behind the glass, and looks the way the light comes from. The glass bulges a little, as on real cars, so the eye seems
/// closer and more fits in. Only mirrors that are on screen cost anything, and only from a seat inside the car.
/// </summary>
public partial class SideMirrors : Node3D
{
    /// <summary>Metres: the smaller, the more the glass bulges and the more it shows.</summary>
    const float Bulge = 0.55f;
    /// <summary>Lines of the picture. On screen the glass is about 60 of its 480 lines high.</summary>
    const int Lines = 112;
    /// <summary>The glass is on a layer that its cameras leave out: no picture may show itself.</summary>
    const uint Layer = 4;
    sealed class Glass { public Vector3 At, Half; public MeshInstance3D Face = null!; public SubViewport View = null!; public Camera3D Eye = null!; public Vector3 Normal; }
    readonly List<Glass> _glasses = []; readonly CarInfo _car; readonly Vector3 _origin; Vector3 _seat;
    /// <summary>For the automatic check: how many there are, how many are being drawn, and whether to draw them even when they are beside the picture.</summary>
    public int Count => _glasses.Count; public bool Always; public int Drawn { get; private set; }
    public IEnumerable<(Vector3 at, Camera3D eye)> All => _glasses.Select(g => (_origin + g.At, g.Eye));

    public SideMirrors(CarInfo car, CarSpec spec, CarModel model)
    {
        _car = car; _origin = CarModel.Origin(spec); var all = model.MirrorGlass().ToArray();
        foreach (int side in new[] { -1, 1 })
        {
            var points = all.Where(t => Mathf.Sign(t[0].X) == side).SelectMany(t => t).ToArray(); if (points.Length == 0) continue; // the Stratos has only the driver's
            Vector3 lo = points.Aggregate((a, b) => a.Min(b)), hi = points.Aggregate((a, b) => a.Max(b)); var g = new Glass { At = (lo + hi) / 2, Half = (hi - lo) / 2 };
            g.View = new SubViewport { Size = new(Mathf.RoundToInt(Lines * g.Half.X / g.Half.Y), Lines), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, PositionalShadowAtlasSize = 0, GuiDisableInput = true, HandleInputLocally = false };
            g.Eye = new Camera3D { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off, Far = 450, Current = true, CullMask = 0xFFFFF & ~Layer }; g.View.AddChild(g.Eye); AddChild(g.View); _glasses.Add(g);
            var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/mirror.gdshader") }; look.SetShaderParameter("seen", g.View.GetTexture()); look.SetShaderParameter("glass", new Vector4(g.At.X, g.At.Y, g.Half.X, g.Half.Y));
            // The same triangles as the grey glass of the model, a hair in front of it and a little larger, or a grey line shows at its edge.
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = points.Select(p => g.At + (p - g.At) * 1.05f).ToArray(); var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            AddChild(g.Face = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, Position = _origin + Vector3.Back * 0.002f, Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
        }
    }

    /// <param name="car">Where the car is drawn in this frame.</param>
    /// <param name="seat">Where the driver sits in this view, relative to the car: the mirrors are set for that place. Null from outside.</param>
    public void Update(Camera3D camera, Transform3D car, Vector3? seat)
    {
        Drawn = 0; if (seat is { } s && s != _seat) { _seat = s; foreach (var g in _glasses) Set(g, s); }
        foreach (var g in _glasses)
        {
            var at = car * (_origin + g.At); bool seen = seat != null && (Always || camera.IsPositionInFrustum(at));
            g.View.RenderTargetUpdateMode = seen ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled; g.Face.Visible = seen; if (!seen) continue;
            Drawn++; Vector3 n = (car.Basis * g.Normal).Normalized(), sight = (at - camera.GlobalPosition).Normalized(), back = sight.Bounce(n);
            // The eye as it appears in a bulging mirror: behind the glass, and nearer than in a flat one.
            float near = Near(at.DistanceTo(camera.GlobalPosition));
            g.Eye.GlobalTransform = new Transform3D(Basis.LookingAt(back, car.Basis.Y), at - back * near); g.Eye.Near = near; g.Eye.Fov = Mathf.RadToDeg(2 * Mathf.Atan(g.Half.Y / near));
        }
    }

    /// <summary>Turns a mirror so that this seat sees the road behind and a strip of the car's own side.</summary>
    void Set(Glass g, Vector3 seat)
    {
        int side = Mathf.Sign(g.At.X); var tail = _car.TailLamp; float half = Mathf.Atan(g.Half.X / Near((seat - _origin).DistanceTo(g.At)));
        float corner = Mathf.Atan2(side * (side * (tail.X + 0.12f) - g.At.X), tail.Z - g.At.Z), outward = corner + half * 0.55f; // the corner of the car's tail about a quarter of the way in
        Vector3 want = new Vector3(side * Mathf.Sin(outward), -0.05f, Mathf.Cos(outward)).Normalized(), eye = (seat - _origin - g.At).Normalized(); g.Normal = (want + eye).Normalized();
    }
    static float Near(float d) => d * (Bulge / 2) / (d + Bulge / 2);
}
