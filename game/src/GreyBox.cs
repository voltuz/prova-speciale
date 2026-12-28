using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Placeholder car with the right size and proportions. The real model replaces it in step 3.</summary>
public static class GreyBox
{
    public static Node3D Body(CarSpec spec)
    {
        // z from the front axle back, half width low, half width high, bottom, top. Metres above ground.
        // Read off the three-view drawing on page 2 of the homologation form.
        (float z, float w0, float w1, float y0, float y1)[] low =
        [
            (-0.88f, 0.62f, 0.60f, 0.42f, 0.50f), (-0.55f, 0.78f, 0.74f, 0.24f, 0.62f), (0.0f, 0.87f, 0.80f, 0.20f, 0.74f),
            (0.45f, 0.85f, 0.78f, 0.18f, 0.80f), (1.55f, 0.85f, 0.80f, 0.18f, 0.86f), (2.18f, 0.88f, 0.84f, 0.22f, 0.86f), (2.80f, 0.80f, 0.80f, 0.42f, 0.80f),
        ];
        (float z, float w0, float w1, float y0, float y1)[] cabin =
        [
            (0.12f, 0.70f, 0.66f, 0.72f, 0.76f), (0.85f, 0.76f, 0.52f, 0.78f, 1.09f), (1.55f, 0.76f, 0.52f, 0.82f, 1.10f), (2.45f, 0.70f, 0.62f, 0.80f, 0.85f),
        ];
        float a = spec.Wheelbase * (1 - spec.FrontWeight), ground = -(spec.CgHeight - spec.RideHeight); // the body keeps its place around the centre of gravity
        var root = new Node3D();
        root.AddChild(Loft(low, a, ground, new Color("b9bdc4")));
        var top = Loft(cabin, a, ground, new Color("5b626d"));
        top.Name = "Cabin"; // hidden in the driver's eye view
        root.AddChild(top);
        // Nose stripe, so the front is obvious.
        root.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new(1.1f, 0.05f, 0.08f), Material = Textures.Material(new Color("d8342a")) },
            Position = new(0, ground + 0.47f, -a - 0.89f),
        });
        return root;
    }

    static MeshInstance3D Loft((float z, float w0, float w1, float y0, float y1)[] s, float a, float ground, Color color)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] Ring(int i)
        {
            var (z, w0, w1, y0, y1) = s[i];
            return [new(-w0, ground + y0, z - a), new(-w1, ground + y1, z - a), new(w1, ground + y1, z - a), new(w0, ground + y0, z - a)];
        }
        void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 t)
        {
            Vector3 n = (r - p).Cross(q - p).Normalized();
            foreach (var v in new[] { p, q, r, p, r, t }) { st.SetNormal(n); st.SetColor(Colors.White); st.AddVertex(v); }
        }
        for (int i = 0; i + 1 < s.Length; i++)
        {
            var f = Ring(i); var b = Ring(i + 1);
            for (int k = 0; k < 4; k++) { int m = (k + 1) % 4; Quad(f[m], b[m], b[k], f[k]); }
        }
        var first = Ring(0); var last = Ring(s.Length - 1);
        Quad(first[3], first[2], first[1], first[0]);
        Quad(last[0], last[1], last[2], last[3]);
        var mat = Textures.Material(color);
        return new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = mat };
    }

    public static Node3D Wheel(CarSpec spec, float width)
    {
        var spin = new Node3D();
        // Rubber colour tells the tyres apart: slick black, dusty brown, studded grey.
        var rubber = spec.Tyre switch { "Gravel" => new Color("3a3029"), "Snow" => new Color("3d434c"), _ => new Color("1d1d20") };
        var tyre = new CylinderMesh { TopRadius = spec.WheelRadius, BottomRadius = spec.WheelRadius, Height = width, RadialSegments = 12, Rings = 1, Material = Textures.Material(rubber) };
        spin.AddChild(new MeshInstance3D { Mesh = tyre, RotationDegrees = new(0, 0, 90) });
        for (int k = 0; k < 5; k++) // five spokes, so rotation is visible
        {
            var spoke = new BoxMesh { Size = new(width + 0.02f, 0.2f, 0.06f), Material = Textures.Material(new Color("e0b93c")) };
            float an = Mathf.Tau * k / 5;
            spin.AddChild(new MeshInstance3D { Mesh = spoke, Position = new(0, Mathf.Cos(an) * 0.1f, Mathf.Sin(an) * 0.1f), Rotation = new(an, 0, 0) });
        }
        return spin;
    }
}
