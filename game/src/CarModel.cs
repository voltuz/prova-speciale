using Godot;
using RallySim;

namespace RallyGame;

/// <summary>A car's body and wheels, made by the build scripts in tools. Materials are matched by name.</summary>
public partial class CarModel : Node3D
{
    static readonly Dictionary<string, Color> Palette = new()
    {
        ["paint"] = Colors.White, ["black"] = new("1b1b1f"), ["glass"] = new("26323e"), ["lamp"] = new("fff6cf"),
        ["red"] = new("8c1810"), ["amber"] = new("f08a1c"), ["metal"] = new("85858c"), ["mirror"] = new("85858c"), ["well"] = new("0b0b0d"),
        ["lining"] = new("5a5856"), ["dash"] = new("77746f"), ["pad"] = new("413f3e"), ["cloth"] = new("4d4b52"), ["belt"] = new("ff3226"),
        ["alu"] = new("e4e2dc"), ["white"] = new("fff9e8"), ["tape"] = new("8f979c"), ["tube"] = new("66645f"), ["floor"] = new("3b3937"), ["switch"] = new("26252a"), ["suede"] = new("34312f"), ["anodised"] = new("4b4a49"),
        ["rim"] = new("f2c21e"), ["flap"] = new("b5b5aa"), ["seam"] = new("4a4a4a"), ["tyre"] = new("1d1d20"), ["fan"] = new("131316"), ["gold"] = new("d8ac3a"),
        ["lens"] = new("d6dee2"), ["spot"] = new("d6dee2"), ["wood"] = new("4a281a"), ["taillens"] = new("a01c14"),
    };
    readonly ShaderMaterial _tail = Textures.Material(Palette["red"]), _lamp = Textures.Material(Palette["lamp"]);
    readonly ShaderMaterial _lens, _tailLens, _spot; // lamps with a picture of their glass, from the livery

    public CarModel(CarInfo car, CarSpec spec)
    {
        var livery = GD.Load<Texture2D>($"res://models/{car.Livery}.png"); _lens = Textures.Material(Colors.White, livery); _tailLens = Textures.Material(Colors.White, livery); _spot = Textures.Material(Colors.White, livery); _spot.SetShaderParameter("shine_until", 0.5f);
        var flap = Textures.Flap(car.Flaps.Colour);
        var body = Load(car, car.Body, new() { ["red"] = _tail, ["lamp"] = _lamp, ["lens"] = _lens, ["taillens"] = _tailLens, ["spot"] = _spot, ["paint"] = Textures.Paint(Palette["paint"], livery), ["flap"] = flap });
        body.Position = Origin(spec);
        AddChild(body);
        foreach (var mi in body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++) if (mi.Mesh.SurfaceGetMaterial(i).ResourceName == "mirror") _glass.Add((mi.Mesh, i));
        Flaps = new MudFlaps(flap, [.. Rubber(body)], spec, car.Flaps);
        if (car.Cover != "") { _cover = Load(car, car.Cover, new() { ["paint"] = Textures.Paint(Palette["paint"], livery) }); _cover.Position = body.Position; AddChild(_cover); }
        _lamp.SetShaderParameter("shine_until", 0.5f); _lens.SetShaderParameter("shine_until", 0.5f); // the glass of the reversing lamps is the same material
    }

    readonly Node3D? _cover;
    public readonly MudFlaps Flaps;
    static IEnumerable<(Vector3, float)> Rubber(Node body)
    {
        foreach (var mi in body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if (mi.Mesh.SurfaceGetMaterial(i).ResourceName != "flap") continue; var a = mi.Mesh.SurfaceGetArrays(i); var p = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var uv = a[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                for (int k = 0; k < p.Length; k++) yield return (p[k], uv[k].Y);
            }
    }
    readonly List<(Mesh mesh, int surface)> _glass = [];
    /// <summary>The glass of the side mirrors as triangles, in the coordinates of the model: left ones with negative x.</summary>
    public IEnumerable<Vector3[]> MirrorGlass()
    {
        foreach (var (mesh, surface) in _glass)
        {
            var arrays = mesh.SurfaceGetArrays(surface); var p = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var n = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            for (int i = 0; i + 2 < n.Length; i += 3) yield return [p[n[i]], p[n[i + 1]], p[n[i + 2]]];
        }
    }

    /// <summary>The models have the front axle at z = 0 and the ground at y = 0; the car node is the centre of gravity.</summary>
    public static Vector3 Origin(CarSpec spec) => new(0, -(spec.CgHeight - spec.RideHeight), -spec.Wheelbase * (1 - spec.FrontWeight));

    /// <param name="mode">0 off, 1 dipped: only the outer lamps, 2 full beam.</param>
    /// <param name="dipped">How far from the middle those begin.</param>
    public void Lamps(int mode, float dipped, bool brake)
    {
        bool on = mode > 0; foreach (var m in new[] { _lamp, _lens }) m.SetShaderParameter("shine_x", mode == 1 ? dipped : 0);
        if (_cover != null) _cover.Visible = !on; // crews took it off for the night stages
        _tail.SetShaderParameter("tint", brake ? new Color(2.6f, 0.35f, 0.2f) : on ? new Color(1.3f, 0.16f, 0.1f) : Palette["red"]); _tail.SetShaderParameter("shine", !on ? 0 : brake ? 0.8f : 0.35f);
        _lamp.SetShaderParameter("shine", on ? 2.5f : 0);
        _lens.SetShaderParameter("shine", on ? 2.6f : 0); _lens.SetShaderParameter("tint", on ? new Color(1.25f, 1.15f, 0.9f) : Colors.White);
        _spot.SetShaderParameter("shine", mode == 2 ? 2.6f : 0); _spot.SetShaderParameter("tint", mode == 2 ? new Color(1.25f, 1.15f, 0.9f) : Colors.White);
        _tailLens.SetShaderParameter("shine", brake ? 1.1f : on ? 0.4f : 0); _tailLens.SetShaderParameter("tint", brake ? new Color(1.7f, 0.75f, 0.5f) : on ? new Color(1.2f, 0.65f, 0.5f) : Colors.White);
    }

    // Kept, not loaded anew for every wheel: now and then the garbage collector let go of a scene in the very moment Godot handed it out again.
    static readonly Dictionary<string, PackedScene> Scenes = [];
    public static Node3D Load(CarInfo car, string model, Dictionary<string, ShaderMaterial> own)
    {
        if (!Scenes.TryGetValue(model, out var scene)) Scenes[model] = scene = GD.Load<PackedScene>($"res://models/{model}.glb"); var root = scene.Instantiate<Node3D>();
        foreach (var node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)node;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                string name = mi.Mesh.SurfaceGetMaterial(i).ResourceName;
                if (!own.TryGetValue(name, out var mat)) own[name] = mat = Textures.Material(car.Colours.TryGetValue(name, out var c) ? c : Palette[name]);
                mi.SetSurfaceOverrideMaterial(i, mat);
            }
        }
        return root;
    }

    /// <summary>Where a wheel stands on the car and which way it points: travel, steering, toe and camber.</summary>
    public static Transform3D Stand(Vehicle sim, int i)
    {
        var at = sim.HubPosition(i); var axle = sim.AxleDirection(i); var right = new Vector3(axle.X, axle.Y, axle.Z).Normalized();
        var up = (Vector3.Up - right * right.Y).Normalized(); return new Transform3D(new Basis(right, up, right.Cross(up)), new(at.X, at.Y, at.Z));
    }

    /// <summary>A wheel that spins about X. The model is one metre in radius and width, so it scales to the fitted tyre.</summary>
    public static Node3D Wheel(CarInfo car, CarSpec spec, bool front, bool left)
    {
        // Rubber colour tells the tyres apart: black for tarmac, dusty for gravel.
        var rubber = Textures.Material(spec.Tyre == "Gravel" ? new Color("40352b") : new Color("1d1d20"));
        var mesh = Load(car, spec.Tyre == "Gravel" && car.GravelWheel != "" ? car.GravelWheel : front && car.FrontWheel != "" ? car.FrontWheel : car.Wheel, new() { ["tyre"] = rubber });
        mesh.Scale = new(front ? spec.WidthFront : spec.WidthRear, spec.WheelRadius, spec.WheelRadius);
        if (left) mesh.RotationDegrees = new(0, 180, 0);
        float over = front ? (spec.TrackFront + spec.WidthFront) / 2 - car.TyresTo.X : (spec.TrackRear + spec.WidthRear) / 2 - car.TyresTo.Y; if (over > 0) mesh.Position = new(left ? over : -over, 0, 0);
        var spin = new Node3D();
        spin.AddChild(mesh);
        return spin;
    }
}
