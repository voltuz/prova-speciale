using Godot;

namespace RallyGame;

/// <summary>What someone beside the road is doing. From Compact on they have a camera, from Shoulder on they are at work there.</summary>
public enum Pose
{
    Hang, Folded, Hips, OneHip, Pockets, BehindBack, OnHead, Drink, Binoculars, LeanOver, Point, Thumb, // just watching
    Up, Wave, Clap, Fist, Scarf, Flag, Shout, Child, Flare, Smoke,                                      // enjoying it; the last two burn something at night
    Reach, Squat, Kneel, SitGround, SitChair,                                                           // down low
    Compact, CompactLow, Reflex, ReflexLow, Press, PressLow, Shoulder, Tripod, Marshal, MarshalFlag,
}

/// <summary>
/// Everyone who stands along the stages. A library of different people is built once: each from some 45 random choices, in a pose of their own, in a simple version for the
/// distance, and in the pictures they need to run away. The graphics card draws thousands of them from it, each with a size and clothes of their own.
/// </summary>
public static class People
{
    /// <summary>Own: their own way of standing. The others are frames for people who move; the person stays the same, with everything they carry. Left: only what they leave behind, a chair or a tripod.</summary>
    public enum Act { Own, RunA, RunMid, RunB, Cheer, Stand, Left }

    static readonly Color[] Skins = [new("f1c9a5"), new("e5b28c"), new("d49a70"), new("b87a50"), new("8a5636"), new("5f3a26")];
    static readonly Color[] Hairs = [new("e6c56a"), new("d9b04c"), new("6b4226"), new("4a2c1a"), new("2b1a12"), new("17120f"), new("9c4a22"), new("b9b4ac")]; // blond, brown, black, red, grey
    static readonly Color[] Tops = [new("c8322c"), new("2f62b5"), new("e8c23a"), new("efece0"), new("2f7d45"), new("d9742b"), new("7a4a90"), new("2c2f38"), new("6fb0d0"), new("d98aa6"), new("8a6b4a"), new("566247")];
    static readonly Color[] Legs = [new("2d3850"), new("3d5478"), new("25262b"), new("6b5a45"), new("8b8574"), new("4a4f58"), new("a08c6a")];
    static readonly Color Vest = new("d8f02a"), Band = new("9aa0a4"), Black = new("1b1c21"), Grey = new("50545e"), Glass = new("2b3a55");

    // Clothes are only marked on the meshes, in the alpha of their colour; what colour they are comes with each person. 1 top, 2 coat, 3 trousers, 4 hat, scarf or chair.
    static Color Zone(int zone) => new(1, 1, 1, 1 - zone * 0.2f);
    static ShaderMaterial? _cloth;
    /// <summary>The material of everyone made with marked clothes.</summary>
    public static ShaderMaterial Cloth
    {
        get
        {
            if (_cloth != null) return _cloth;
            string code = GD.Load<Shader>("res://shaders/ps1.gdshader").Code.Replace("void vertex() {", """
                instance uniform vec4 wear = vec4(-1.0); // for one person alone; a crowd brings it with each instance
                uniform vec3 dyes[19] : source_color;
                void vertex() {
                	int dye_zone = int(round((1.0 - COLOR.a) * 5.0));
                	if (dye_zone > 0) { vec4 worn = wear.x < 0.0 ? INSTANCE_CUSTOM : wear; COLOR.rgb *= dyes[clamp(int(worn[dye_zone - 1] + 0.5), 0, 18)]; }
                	COLOR.a = 1.0;
                """);
            _cloth = new ShaderMaterial { Shader = new Shader { Code = code } }; _cloth.SetShaderParameter("tint", Colors.White); _cloth.SetShaderParameter("dyes", Tops.Concat(Legs).ToArray()); return _cloth;
        }
    }
    /// <summary>A set of clothes: numbers of dyes for top, coat, trousers and hat.</summary>
    public static Vector4 Wear(int seed) { var r = new Random(seed); return new(r.Next(Tops.Length), r.Next(Tops.Length), Tops.Length + r.Next(Legs.Length), r.Next(Tops.Length)); }

    // --- The library ---

    /// <summary>One person of the library. Own and Far are how they stand, Moving the three steps of running and cheering.</summary>
    public sealed class Model { public Pose Pose; public ArrayMesh Own = null!, Far = null!; public ArrayMesh[] Frames = []; /// <summary>Where the camera is that may flash, in their own space.</summary>
        public Vector3? Camera; /// <summary>The model of what stays behind when they get up, or -1.</summary>
        public int Leaves = -1; /// <summary>Where a flare or a smoke can burns, in their own space: as they stand, and while they move.</summary>
        public Vector3? Tip; public Vector3 MovingTip; public bool Thing; /// <summary>They can't do elsewhere what they do here: sit, squat, or work at a tripod.</summary>
        public bool Settled => Pose is >= Pose.Reach and <= Pose.SitChair or Pose.Tripod; }

    public sealed class Library { public Model[] All = []; public int[] Any = [], Standing = [], Cheering = [], Crew = [], Press = [], Marshals = []; }
    static readonly Dictionary<(bool, bool), Library> _made = [];

    /// <summary>How many of each kind there are. Cameras: about one in thirteen has one.</summary>
    static readonly (Pose pose, int many)[] Mix =
    [
        (Pose.Hang, 9), (Pose.Folded, 15), (Pose.Hips, 9), (Pose.OneHip, 8), (Pose.Pockets, 15), (Pose.BehindBack, 5), (Pose.OnHead, 3), (Pose.Drink, 7), (Pose.Binoculars, 2), (Pose.LeanOver, 6), (Pose.Point, 7), (Pose.Thumb, 4),
        (Pose.Up, 9), (Pose.Wave, 9), (Pose.Clap, 9), (Pose.Fist, 5), (Pose.Scarf, 3), (Pose.Flag, 5), (Pose.Shout, 5), (Pose.Child, 4), (Pose.Flare, 3), (Pose.Smoke, 2), (Pose.Reach, 4), (Pose.Squat, 6), (Pose.Kneel, 4), (Pose.SitGround, 8), (Pose.SitChair, 8),
        (Pose.Compact, 6), (Pose.CompactLow, 2), (Pose.Reflex, 4), (Pose.ReflexLow, 2), (Pose.Press, 3), (Pose.PressLow, 3), (Pose.Shoulder, 3), (Pose.Tripod, 2), (Pose.Marshal, 3), (Pose.MarshalFlag, 2),
    ];

    public static Library Of(bool summer, bool greek)
    {
        if (_made.TryGetValue((summer, greek), out var have)) return have;
        var poses = Mix.SelectMany(x => Enumerable.Repeat(x.pose, x.many)).ToArray(); int persons = poses.Length;
        // After the people come the things some of them leave behind.
        int[] leaving = [.. Enumerable.Range(0, persons).Where(k => poses[k] is Pose.SitChair or Pose.Tripod)]; int count = persons + leaving.Length; var all = new Model[count]; var made = new MeshBuffer[count, 7]; var tips = new Vector3?[count, 7];
        Parallel.For(0, count, k =>
        {
            int who = k < persons ? k : leaving[k - persons]; void Make(int slot, Act act, bool far) => tips[k, slot] = Build(made[k, slot] = new MeshBuffer(), Transform3D.Identity, new Random(who * 7919 + 17), summer, poses[who], act, far, true, greek);
            if (k >= persons) { Make(0, Act.Left, false); Make(1, Act.Left, true); return; }
            Make(0, Act.Own, false); Make(1, Act.Own, true); for (int a = 1; a < 6; a++) Make(a + 1, (Act)a, false);
        });
        for (int k = 0; k < all.Length; k++)
        {
            ArrayMesh Mesh(int slot) => made[k, slot].Mesh(Cloth); var own = Mesh(0); if (k >= persons) { all[k] = new Model { Pose = poses[leaving[k - persons]], Thing = true, Own = own, Far = Mesh(1) }; continue; }
            all[k] = new Model { Pose = poses[k], Leaves = Array.IndexOf(leaving, k) is var q and >= 0 ? persons + q : -1, Own = own, Far = Mesh(1), Tip = tips[k, 0], MovingTip = tips[k, 6] ?? default, Frames = [own, Mesh(2), Mesh(3), Mesh(4), Mesh(5), Mesh(6)], Camera = poses[k] switch { Pose.Compact or Pose.Reflex or Pose.Press => new(0, 1.62f, -0.36f), Pose.CompactLow or Pose.ReflexLow or Pose.PressLow => new(0, 1.24f, -0.42f), _ => null } };
        }
        int[] Which(Func<Pose, bool> f) => [.. Enumerable.Range(0, all.Length).Where(k => !all[k].Thing && f(all[k].Pose))];
        return _made[(summer, greek)] = new Library
        {
            All = all, Any = Which(p => p < Pose.Press), Standing = Which(p => p is < Pose.Reach or Pose.Compact or Pose.Reflex && p != Pose.LeanOver), Cheering = Which(p => p is >= Pose.Up and <= Pose.Child), Crew = Which(p => p is Pose.Shoulder or Pose.Tripod),
            Press = Which(p => p is Pose.Press or Pose.PressLow), Marshals = Which(p => p is Pose.Marshal or Pose.MarshalFlag),
        };
    }

    // --- One person ---

    /// <summary>One person at a place, facing -Z.</summary>
    /// <param name="far">Without what nobody sees from a distance.</param>
    /// <param name="marked">Clothes only marked, for Cloth. Otherwise in their own colours, for Textures.Plain.</param>
    /// <returns>Where what they hold burns, if it does.</returns>
    public static Vector3? Build(MeshBuffer m, Transform3D at, Random rng, bool summer, Pose pose, Act act = Act.Own, bool far = false, bool marked = false, bool greek = false)
    {
        var extra = new Random(rng.Next()); // for choices only some poses need, so that every frame shows the same person
        // What they wear and carry is the same in every frame, so it must be chosen before anything that only some frames ask for.
        int bibs = extra.Next(3), lead = extra.NextDouble() < 0.75 ? 1 : -1; bool backwards = extra.NextDouble() < 0.15, tele = pose is Pose.Press or Pose.PressLow || extra.NextDouble() < 0.25, gun = pose is Pose.Press or Pose.PressLow || extra.NextDouble() < 0.4, silver = extra.NextDouble() < 0.5; Color mug = Tops[extra.Next(Tops.Length)]; var kit = new Random(extra.Next());
        float R() => (float)rng.NextDouble(); float E() => (float)extra.NextDouble();
        T Of<T>(T[] a) => a[rng.Next(a.Length)]; Color Dye() => Tops[extra.Next(Tops.Length)];
        bool own = act == Act.Own, works = pose >= Pose.Press;
        bool woman = R() < (works ? 0.2f : 0.47f), child = R() < 0.08f && pose is < Pose.Child and not (Pose.Drink or Pose.Point or Pose.Binoculars); if (pose == Pose.Child) woman = woman && R() < 0.3f;
        float tall = child ? 0.62f + 0.16f * R() : woman ? 0.90f + 0.13f * R() : 0.96f + 0.15f * R(), wide = 0.88f + 0.30f * R() * R() + (woman ? -0.04f : 0.03f);
        var t = at * new Transform3D(Basis.Identity.Scaled(new(tall * wide, tall, tall * wide)), Vector3.Zero);
        Color skin = Of(Skins), hair = Of(Hairs), top = Of(Tops), legs = Of(Legs), coat = Of(Tops).Darkened(0.15f), hatted = Of(Tops), shoes = R() < 0.4f ? new("e8e6de") : new("2a2420");
        if (marked) { top = Zone(1); coat = Zone(2).Darkened(0.15f); legs = Zone(3); hatted = Zone(4); }
        bool jacket = !summer ? R() < 0.72f : R() < 0.16f, sleeves = jacket || R() < (summer ? 0.12f : 0.45f), low = pose is >= Pose.Reach and <= Pose.SitChair or Pose.CompactLow or Pose.ReflexLow or Pose.PressLow, skirt = woman && !low && R() < (summer ? 0.34f : 0.16f), shorts = !skirt && R() < (summer ? 0.42f : 0.05f);
        if (summer && !woman && !child && !works && !jacket && R() < 0.06f) top = skin; // the one without a shirt

        void Put(Transform3D f, float x, float y, float z, float w, float h, float d, Color c) { if (!far || w * h * d > 0.0024f) m.Box(f * new Transform3D(Basis.Identity, new(x, y, z)), new(w, h, d), c); }
        void Rod(Transform3D f, Vector3 a, Vector3 b, float r, Color c) { var dir = b - a; if (dir.LengthSquared() < 1e-6f) return; m.Box(f * new Transform3D(Basis.LookingAt(dir, Mathf.Abs(dir.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up), (a + b) / 2), new(r, r, dir.Length()), c); }

        if (pose == Pose.SitChair && (own || act == Act.Left))
        {
            // A folding chair of canvas and thin steel.
            Put(t, 0, 0.44f, 0.02f, 0.54f, 0.04f, 0.46f, hatted); var back = t * new Transform3D(new Basis(Vector3.Right, 0.22f), new(0, 0.74f, 0.29f)); Put(back, 0, 0, 0, 0.54f, 0.40f, 0.03f, hatted);
            foreach (int s in new[] { -1, 1 }) { Rod(t, new(s * 0.27f, 0.02f, -0.20f), new(s * 0.27f, 0.46f, 0.24f), 0.03f, Grey); Rod(t, new(s * 0.27f, 0.02f, 0.26f), new(s * 0.27f, 0.62f, -0.20f), 0.03f, Grey); Rod(t, new(s * 0.27f, 0.46f, 0.24f), new(s * 0.27f, 0.95f, 0.34f), 0.03f, Grey); Put(t, s * 0.28f, 0.63f, 0.02f, 0.05f, 0.03f, 0.42f, hatted); }
        }
        if (pose == Pose.Tripod && (own || act == Act.Left))
        {
            foreach (var end in new Vector3[] { new(-0.42f, 0.02f, -0.35f), new(0.42f, 0.02f, -0.35f), new(0, 0.02f, -1.02f) }) Rod(t, new(0, 1.24f, -0.58f), end, 0.045f, Black); Put(t, 0, 1.30f, -0.58f, 0.13f, 0.10f, 0.13f, Black); Put(t, 0, 1.47f, -0.56f, 0.18f, 0.22f, 0.48f, Grey); Put(t, 0, 1.47f, -0.90f, 0.15f, 0.15f, 0.24f, Black); Put(t, 0, 1.47f, -1.04f, 0.19f, 0.17f, 0.06f, Black); Put(t, -0.02f, 1.60f, -0.36f, 0.14f, 0.10f, 0.12f, Black); Rod(t, new(0.04f, 1.30f, -0.52f), new(0.20f, 1.24f, -0.28f), 0.03f, Black);
        }
        if (act == Act.Left) return null; Vector3? tip = null;

        // Where hips, feet and knees are, and how far the upper body leans forward and turns.
        Vector3 hip = new(0, 0.86f, 0); float lean = 0, twist = own ? (E() - 0.5f) * 0.5f : 0; var foot = new Vector3[2]; var knee = new Vector3[2]; float stance = 0.09f + 0.05f * R();
        for (int k = 0; k < 2; k++) { int s = k * 2 - 1; foot[k] = new(s * stance, 0.05f, s * 0.03f); knee[k] = new(s * stance * 0.95f, 0.45f, -0.01f); }
        if (own)
        {
            int side = E() < 0.5f ? 0 : 1, sg = side * 2 - 1;
            switch (pose)
            {
                case Pose.Squat or Pose.Reach: hip = new(0, 0.34f, 0.12f); lean = pose == Pose.Reach ? 0.55f : 0.42f; for (int k = 0; k < 2; k++) { int s = k * 2 - 1; foot[k] = new(s * 0.14f, 0.05f, s * 0.05f - 0.06f); knee[k] = new(s * 0.21f, 0.47f, -0.30f); } break;
                case Pose.Kneel or Pose.CompactLow or Pose.ReflexLow or Pose.PressLow: hip = new(0, 0.49f, 0.03f); lean = 0.12f; foot[1] = new(0.13f, 0.05f, -0.34f); knee[1] = new(0.13f, 0.48f, -0.36f); foot[0] = new(-0.12f, 0.06f, 0.44f); knee[0] = new(-0.12f, 0.07f, 0.03f); break;
                case Pose.SitGround: hip = new(0, 0.12f, 0.1f); lean = E() < 0.5f ? 0.3f : -0.3f; twist *= 0.5f; for (int k = 0; k < 2; k++) { int s = k * 2 - 1; foot[k] = new(s * 0.13f, 0.05f, -0.50f - 0.12f * E()); knee[k] = new(s * 0.15f, 0.40f, -0.24f); } break;
                case Pose.SitChair: hip = new(0, 0.50f, 0.06f); lean = -0.12f; twist *= 0.5f; for (int k = 0; k < 2; k++) { int s = k * 2 - 1; foot[k] = new(s * 0.13f, 0.05f, -0.40f - 0.14f * E()); knee[k] = new(s * 0.13f, 0.50f, -0.36f); } break;
                case Pose.LeanOver: hip = new(0, 0.84f, 0.14f); lean = 0.72f; twist *= 0.4f; for (int k = 0; k < 2; k++) { int s = k * 2 - 1; foot[k] = new(s * 0.16f, 0.05f, 0); knee[k] = new(s * 0.16f, 0.46f, -0.05f); } break;
                case Pose.Thumb: hip = new(-0.04f, 0.72f, 0.16f); lean = 0.62f; twist = 0.25f; foot[0] = new(-0.20f, 0.05f, -0.16f); knee[0] = new(-0.21f, 0.47f, -0.20f); foot[1] = new(0.18f, 0.05f, 0.26f); knee[1] = new(0.17f, 0.44f, 0.02f); break;
                default:
                    // Nobody stands like a soldier: the weight on one leg, feet apart, or one in front of the other.
                    switch (extra.Next(5))
                    {
                        case 0: break;
                        case 1 or 2: hip.X = -sg * 0.05f; foot[side] = new(sg * 0.19f, 0.05f, -0.13f); knee[side] = new(sg * 0.15f, 0.46f, -0.12f); foot[1 - side] = new(-sg * 0.08f, 0.05f, 0.03f); knee[1 - side] = new(-sg * 0.09f, 0.45f, 0); lean = -0.03f; break;
                        case 3: for (int k = 0; k < 2; k++) { int s = k * 2 - 1; foot[k] = new(s * 0.20f, 0.05f, 0); knee[k] = new(s * 0.15f, 0.45f, -0.02f); } break;
                        default: foot[side] = new(sg * 0.10f, 0.05f, -0.24f); knee[side] = new(sg * 0.10f, 0.46f, -0.17f); foot[1 - side] = new(-sg * 0.11f, 0.05f, 0.14f); knee[1 - side] = new(-sg * 0.10f, 0.45f, 0.04f); hip.Z = -0.02f; lean = 0.05f; break;
                    }
                    if (pose is Pose.Point or Pose.Shout or Pose.Fist) lean += 0.14f;
                    break;
            }
        }
        else if (act is Act.RunA or Act.RunB)
            for (int k = 0; k < 2; k++) { int s = k * 2 - 1; bool ahead = (act == Act.RunA ? s : -s) > 0; foot[k] = ahead ? new(s * 0.08f, 0.17f, -0.44f) : new(s * 0.08f, 0.44f, 0.44f); knee[k] = ahead ? new(s * 0.09f, 0.55f, -0.30f) : new(s * 0.09f, 0.44f, 0.05f); }
        else if (act == Act.RunMid) { foot[1] = new(0.08f, 0.05f, 0.05f); knee[1] = new(0.09f, 0.45f, -0.05f); foot[0] = new(-0.08f, 0.40f, 0.26f); knee[0] = new(-0.09f, 0.48f, -0.12f); }

        var upper = new Transform3D(new Basis(Vector3.Up, twist) * new Basis(Vector3.Right, -lean), hip) * new Transform3D(Basis.Identity, new(0, -0.86f, 0)); var u = t * upper; var toUpper = upper.AffineInverse();
        for (int k = 0; k < 2; k++)
        {
            int s = k * 2 - 1; Rod(t, foot[k], knee[k], 0.115f, skirt || shorts ? skin : legs); Rod(t, knee[k], upper * new Vector3(s * 0.085f, 0.86f, 0), 0.145f, skirt ? skin : legs);
            bool flat = own && foot[k].Y < 0.055f; Put(t, foot[k].X, foot[k].Y - 0.015f, foot[k].Z - 0.04f, 0.10f, 0.08f, 0.25f, flat || !own ? shoes : shoes.Darkened(0.1f));
        }
        if (skirt) m.Cone(t, 0.52f, 0.92f, 0.25f, 0.15f, far ? 4 : 7, hatted.Darkened(0.15f), hatted);

        // Body: shirt, and for some an open jacket over it
        float shoulder = woman ? 0.38f : 0.44f;
        m.Quad(u * new Vector3(-shoulder / 2, 1.42f, -0.12f), u * new Vector3(shoulder / 2, 1.42f, -0.12f), u * new Vector3(-0.17f, 0.84f, -0.11f), u * new Vector3(0.17f, 0.84f, -0.11f), top, u.Basis * Vector3.Forward);
        m.Quad(u * new Vector3(-shoulder / 2, 1.42f, 0.12f), u * new Vector3(shoulder / 2, 1.42f, 0.12f), u * new Vector3(-0.17f, 0.84f, 0.11f), u * new Vector3(0.17f, 0.84f, 0.11f), top, u.Basis * Vector3.Back);
        foreach (int s in new[] { -1, 1 }) m.Quad(u * new Vector3(s * shoulder / 2, 1.42f, -0.12f), u * new Vector3(s * shoulder / 2, 1.42f, 0.12f), u * new Vector3(s * 0.17f, 0.84f, -0.11f), u * new Vector3(s * 0.17f, 0.84f, 0.11f), top.Darkened(0.12f), u.Basis * new Vector3(s, 0, 0));
        m.Quad(u * new Vector3(-shoulder / 2, 1.42f, -0.12f), u * new Vector3(shoulder / 2, 1.42f, -0.12f), u * new Vector3(-shoulder / 2, 1.42f, 0.12f), u * new Vector3(shoulder / 2, 1.42f, 0.12f), top, u.Basis * Vector3.Up);
        float stripe = R(); Color stripes = Of(Tops);
        if (pose is Pose.Marshal or Pose.MarshalFlag)
        {
            Put(u, 0, 1.13f, 0, shoulder + 0.03f, 0.58f, 0.27f, Vest); Put(u, 0, 1.02f, 0, shoulder + 0.04f, 0.055f, 0.28f, Band); Put(u, 0, 1.17f, 0, shoulder + 0.04f, 0.055f, 0.28f, Band);
        }
        else if (pose is Pose.Press or Pose.PressLow or Pose.Shoulder or Pose.Tripod)
        {
            Color bib = new[] { new Color("f07a1e"), new Color("2aa84a"), new Color("2c6fc0") }[bibs]; Put(u, 0, 1.15f, 0, shoulder + 0.03f, 0.54f, 0.27f, bib); foreach (int s in new[] { -1, 1 }) Put(u, 0, 1.18f, s * 0.137f, 0.25f, 0.18f, 0.012f, new("f4f3ec"));
        }
        else if (jacket)
        {
            Put(u, 0, 1.10f, 0.07f, shoulder + 0.05f, 0.68f, 0.17f, coat);
            foreach (int s in new[] { -1, 1 }) Put(u, s * (shoulder / 2 - 0.045f), 1.10f, -0.06f, 0.14f, 0.68f, 0.18f, coat);
        }
        else if (stripe < 0.25f) Put(u, 0, 1.14f, 0, shoulder * 0.96f + 0.02f, 0.10f, 0.265f, stripes); // a stripe across the shirt
        else if (stripe < 0.37f) Put(u, 0, 1.20f, -0.118f, 0.19f, 0.17f, 0.012f, stripes);             // a print on the chest

        // Arms: where the hands are; the elbows follow.
        Color sleeve = jacket ? coat : top; bool up = act == Act.Cheer;
        var hand = new Vector3[2]; var bend = new Vector3[2]; var show = new[] { true, true };
        void Arm(int s, Vector3 at0, Vector3 elbow) { hand[(s + 1) / 2] = at0; bend[(s + 1) / 2] = elbow; }
        void Both(Func<int, Vector3> h, Func<int, Vector3> e) { foreach (int s in new[] { -1, 1 }) Arm(s, h(s), e(s)); }
        void Hang(int s) => Arm(s, new(s * 0.27f, 0.84f, -0.03f), new(s * 0.3f, 0, 1)); void Pocket(int s) { Arm(s, new(s * 0.19f, 0.88f, -0.06f), new(s * 0.7f, 0, 0.7f)); show[(s + 1) / 2] = false; }
        void Hip(int s) => Arm(s, new(s * 0.19f, 0.95f, -0.04f), new(s, 0, 0.35f)); void OnKnee(int s) => Arm(s, toUpper * (knee[(s + 1) / 2] + new Vector3(0, 0.08f, -0.03f)), new(s, 0.2f, 0.2f));
        void Rest(int s) { float q = E(); if (q < 0.4f) Hang(s); else if (q < 0.75f) Pocket(s); else Hip(s); }
        if (!own)
        {
            if (up) Both(s => new(s * 0.30f, 1.90f + 0.03f * s, -0.05f), s => new(s, 0, 0));
            else if (act == Act.Stand) { Hang(1); Hang(-1); }
            else if (act == Act.RunMid) Both(s => new(s * 0.24f, 1.10f, -0.20f), s => new(s * 0.3f, 0, 1));
            else Both(s => (act == Act.RunA ? s < 0 : s > 0) ? new(s * 0.17f, 1.34f, -0.34f) : new(s * 0.27f, 0.97f, 0.05f), s => new(s * 0.2f, -0.4f, 1)); // arms swing against the legs
            // And nobody drops what they hold, least of all a child.
            switch (pose)
            {
                case Pose.Child: HoldChild(); break;
                case Pose.Flag: Arm(1, new(0.30f, 1.45f, -0.30f), new(0.5f, -1, 0)); Banner(); break;
                case Pose.MarshalFlag: Signal(); break;
                case Pose.Flare or Pose.Smoke: Burn(); break;
                case Pose.Scarf: if (up) Stretch(); else Put(u, hand[1].X, hand[1].Y - 0.18f, hand[1].Z, 0.05f, 0.42f, 0.14f, hatted); break;
                case Pose.Drink: if (!up) Mug(); break;
                case Pose.Binoculars: foreach (int s in new[] { -1, 1 }) Put(u, s * 0.04f, 1.20f, -0.17f, 0.06f, 0.14f, 0.07f, Black); break;
                case Pose.Compact or Pose.CompactLow: Arm(1, new(0.12f, 1.20f, -0.27f), new(1, -0.6f, 0.3f)); Small(new(0.06f, 1.24f, -0.31f)); break;
                case Pose.Reflex or Pose.ReflexLow or Pose.Press or Pose.PressLow: Arm(1, new(0.13f, 1.16f, -0.24f), new(1, -0.6f, 0.3f)); Large(new(0.02f, 1.20f, -0.24f)); break;
                case Pose.Shoulder: Betacam(); break;
            }
        }
        else switch (pose)
        {
            case Pose.Folded: Both(s => new(-s * 0.11f, 1.12f + s * 0.025f, -0.20f), s => new(s, -0.6f, 0)); break;
            case Pose.Hips: Both(s => new(s * 0.19f, 0.95f, -0.04f), s => new(s, 0, 0.35f)); break;
            case Pose.OneHip: Hip(lead); Rest(-lead); break;
            case Pose.Pockets: Pocket(1); Pocket(-1); break;
            case Pose.BehindBack: Both(s => new(s * 0.05f, 0.95f, 0.19f), s => new(s, 0, 0.3f)); break;
            case Pose.OnHead: Both(s => new(s * 0.11f, 1.76f, 0.03f), s => new(s, 0.1f, -0.3f)); break;
            case Pose.Drink: Arm(lead, E() < 0.4f ? new(lead * 0.07f, 1.52f, -0.22f) : new(lead * 0.16f, 1.16f, -0.30f), new(lead * 0.6f, -1, 0.2f)); Rest(-lead); Mug(); break;
            case Pose.Binoculars: Both(s => new(s * 0.09f, 1.60f, -0.22f), s => new(s, -0.8f, 0)); foreach (int s in new[] { -1, 1 }) Put(u, s * 0.04f, 1.64f, -0.21f, 0.06f, 0.07f, 0.16f, Black); break;
            case Pose.LeanOver or Pose.Squat: OnKnee(1); OnKnee(-1); break;
            case Pose.Kneel: Arm(1, toUpper * new Vector3(0.10f, 0.57f, -0.34f), new(1, 0, 0.3f)); Arm(-1, toUpper * new Vector3(0.02f, 0.59f, -0.30f), new(-1, 0, 0.2f)); break;
            case Pose.Point or Pose.Marshal: Arm(1, new(0.20f, 1.38f + 0.08f * E(), -0.56f), new(0.3f, -1, 0)); Rest(-1); break;
            case Pose.Thumb: OnKnee(-1); Arm(1, toUpper * new Vector3(0.20f, 0.98f, -0.66f), new(0.6f, -1, 0)); var fist = toUpper * new Vector3(0.20f, 1.05f, -0.68f); Put(u, fist.X, fist.Y, fist.Z, 0.035f, 0.09f, 0.035f, skin); break;
            case Pose.Reach: OnKnee(-1); Arm(1, new(0.16f, 1.20f, -0.57f), new(0.3f, -1, 0)); break;
            case Pose.Up: Both(s => new(s * (0.22f + 0.14f * E()), 1.84f + 0.1f * E(), -0.05f), s => new(s, 0, 0)); break;
            case Pose.Wave: Arm(lead, new(lead * (0.30f + 0.2f * E()), 1.82f, -0.08f), new(lead, -0.2f, 0)); Rest(-lead); break;
            case Pose.Clap: float high = 1.24f + 0.4f * E(); Both(s => new(s * 0.05f, high, -0.32f), s => new(s, -0.8f, 0)); break;
            case Pose.Fist: Arm(lead, new(lead * 0.22f, 1.74f, -0.24f), new(lead, -0.3f, 0)); Arm(-lead, new(-lead * 0.22f, 1.14f, -0.26f), new(-lead, -0.5f, 0.3f)); break;
            case Pose.Scarf: Both(s => new(s * 0.33f, 1.88f, -0.06f), s => new(s, 0, 0)); Stretch(); break;
            case Pose.Shout: Both(s => new(s * 0.085f, 1.58f, -0.21f), s => new(s, -0.7f, 0)); break;
            case Pose.Child: HoldChild(); break;
            case Pose.Flag: Arm(1, new(0.30f, 1.45f, -0.30f), new(0.5f, -1, 0)); Rest(-1); Banner(); break;
            case Pose.MarshalFlag: Signal(); Hang(-1); break;
            case Pose.Flare or Pose.Smoke: Burn(); Rest(-lead); break;
            case Pose.SitGround: if (lean > 0) Both(s => toUpper * new Vector3(s * 0.07f, 0.38f, -0.33f), s => new(s, 0, 0)); else Both(s => toUpper * new Vector3(s * 0.28f, 0.04f, 0.42f), s => new(s * 0.4f, 0, 1)); break;
            case Pose.SitChair: if (E() < 0.35f) { Arm(1, new(0.16f, 1.20f, -0.30f), new(0.7f, -1, 0)); Put(u, 0.16f, 1.25f, -0.33f, 0.065f, 0.13f, 0.065f, Dye()); } else OnKnee(1); Arm(-1, toUpper * new Vector3(-0.27f, 0.68f, -0.10f), new(-0.5f, 0, 1)); break;
            case Pose.Compact or Pose.CompactLow:
                Both(s => new(s * 0.10f, 1.58f, -0.31f), s => new(s, -0.9f, 0)); Small(new(0, 1.62f, -0.34f)); break;
            case Pose.Reflex or Pose.ReflexLow or Pose.Press or Pose.PressLow:
                Arm(1, new(0.11f, 1.58f, -0.24f), new(1, -0.9f, 0)); Arm(-1, new(-0.01f, 1.54f, tele ? -0.44f : -0.35f), new(-0.8f, -1, 0));
                Large(new(0, 1.63f, -0.24f)); break;
            case Pose.Shoulder:
                Betacam(); break;
            case Pose.Tripod:
                Arm(1, new(0.20f, 1.22f, -0.30f), new(1, -0.6f, 0.2f)); Arm(-1, new(-0.10f, 1.38f, -0.36f), new(-1, -0.6f, 0));
                break;
            default: Rest(1); Rest(-1); break;
        }
        for (int k = 0; k < 2; k++)
        {
            int s = k * 2 - 1; Vector3 a = new(s * (shoulder / 2 + 0.03f), 1.37f, 0), to = hand[k] - a; float upperArm = 0.29f, lower = 0.28f, reach = Mathf.Min(to.Length(), upperArm + lower - 0.005f); var dir = to.Normalized(); Vector3 h = a + dir * reach;
            float along = (upperArm * upperArm - lower * lower + reach * reach) / (2 * reach), off = Mathf.Sqrt(Mathf.Max(0, upperArm * upperArm - along * along)); var hint = bend[k]; hint -= dir * hint.Dot(dir); var elbow = a + dir * along + hint.Normalized() * off;
            Rod(u, a, elbow, 0.105f, sleeve); Rod(u, elbow, h, 0.085f, sleeves ? sleeve : skin); if (show[k]) Put(u, h.X, h.Y, h.Z, 0.09f, 0.09f, 0.09f, skin);
        }

        // Head, which looks ahead however the body leans
        const float Y = 1.62f; float look = (R() - 0.5f) * 0.7f, nod = (R() - 0.5f) * 0.2f; bool aims = own && pose is Pose.Binoculars or >= Pose.Compact and <= Pose.Tripod; if (aims) look = nod = 0;
        var t1 = u * new Transform3D(Basis.FromEuler(new(nod + lean * 0.85f, look - twist * 0.6f * (aims ? 0 : 1), pose == Pose.Shoulder && own ? 0.12f : 0)), new(0, Y, 0)); void Box(float x, float y, float z, float w, float h, float d, Color c) => Put(t1, x, y, z, w, h, d, c);
        Box(0, -0.16f, 0, 0.11f, 0.10f, 0.11f, skin); Box(0, 0, 0, 0.20f, 0.25f, 0.21f, skin); Box(0, -0.01f, -0.115f, 0.04f, 0.06f, 0.04f, skin.Darkened(0.08f));
        if (!far) foreach (int s in new[] { -1, 1 }) Box(s * 0.05f, 0.03f, -0.107f, 0.035f, 0.022f, 0.01f, new("20242c"));
        if (own && pose is Pose.Shout or Pose.Up or Pose.Fist || up) Box(0, -0.075f, -0.106f, 0.07f, 0.045f, 0.01f, new("5a2420")); // shouting
        bool bald = !woman && !child && R() < 0.12f; int style = rng.Next(4);
        if (!bald)
        {
            m.Box(t1 * new Transform3D(Basis.Identity, new(0, 0.135f, 0.012f)), new(0.225f, 0.07f, 0.235f), hair); Box(0, 0.05f, 0.105f, 0.22f, 0.17f, 0.045f, hair);
            if (woman)
            {
                if (style <= 1) { Box(0, -0.10f - 0.05f * style, 0.10f, 0.23f, 0.26f + 0.12f * style, 0.07f, hair); foreach (int s in new[] { -1, 1 }) Box(s * 0.108f, -0.03f, 0.03f, 0.03f, 0.24f, 0.13f, hair); } // long
                else if (style == 2) Rod(t1, new(0, 0.08f, 0.13f), new(0, -0.18f, 0.20f), 0.075f, hair);                                              // pony tail
                else { foreach (int s in new[] { -1, 1 }) Box(s * 0.108f, 0.02f, 0.02f, 0.03f, 0.16f, 0.15f, hair); Box(0, 0.14f, 0.13f, 0.11f, 0.11f, 0.09f, hair); } // bun
            }
            else if (style == 0) foreach (int s in new[] { -1, 1 }) Box(s * 0.106f, 0.02f, 0.03f, 0.025f, 0.15f, 0.13f, hair);                          // seventies hair over the ears
        }
        if (!woman && !child)
        {
            float b = R();
            if (b < 0.24f) { Box(0, -0.095f, -0.085f, 0.19f, 0.10f, 0.075f, hair); foreach (int s in new[] { -1, 1 }) Box(s * 0.095f, -0.05f, -0.03f, 0.03f, 0.15f, 0.09f, hair); } // full beard
            else if (b < 0.44f) Box(0, -0.052f, -0.112f, 0.11f, 0.028f, 0.02f, hair);                                                                    // moustache
            else if (b < 0.52f) Box(0, -0.11f, -0.105f, 0.07f, 0.06f, 0.03f, hair);                                                                      // goatee
        }
        if (R() < 0.20f && !aims) Box(0, 0.032f, -0.113f, 0.19f, 0.05f, 0.012f, new("15161a"));                                                         // sunglasses
        float hat = R(); if (pose == Pose.Child) hat = 0.5f; if (pose is Pose.Shoulder or Pose.Tripod) { hat = 0.5f; m.Box(t1 * new Transform3D(Basis.Identity, new(0, 0.17f, 0)), new(0.25f, 0.03f, 0.06f), Black); foreach (int s in new[] { -1, 1 }) Box(s * 0.12f, 0.01f, 0, 0.05f, 0.11f, 0.09f, Black); } // headphones
        if (hat < 0.20f) { float back = backwards ? -1 : 1; m.Box(t1 * new Transform3D(Basis.Identity, new(0, 0.165f, 0.005f)), new(0.235f, 0.09f, 0.245f), hatted); if (!far) Box(0, 0.135f, -0.18f * back, 0.18f, 0.02f, 0.14f, hatted.Darkened(0.2f)); } // cap, for some the wrong way round
        else if (hat < (summer ? 0.34f : 0.23f) && !far) { Color straw = summer ? new("dcc386") : new("5a4a3a"); m.Cone(t1, 0.115f, 0.135f, 0.25f, 0.24f, 9, straw, straw); m.Quad(t1 * new Vector3(-0.2f, 0.135f, -0.2f), t1 * new Vector3(0.2f, 0.135f, -0.2f), t1 * new Vector3(-0.2f, 0.135f, 0.2f), t1 * new Vector3(0.2f, 0.135f, 0.2f), straw, t1.Basis * Vector3.Up); m.Cone(t1, 0.13f, 0.25f, 0.135f, 0.11f, 8, straw, straw.Lightened(0.1f)); Box(0, 0.25f, 0, 0.16f, 0.01f, 0.16f, straw); } // straw or felt hat
        else if (!summer && hat is > 0.23f and < 0.44f) { m.Cone(t1, 0.06f, 0.22f, 0.135f, 0.09f, far ? 4 : 8, hatted, hatted.Lightened(0.12f)); Box(0, 0.235f, 0, 0.07f, 0.06f, 0.07f, Of(Tops)); }                      // woolly hat with a bobble
        else if (hat > 0.94f) Box(0, 0.12f, 0, 0.24f, 0.05f, 0.25f, hatted);                                                                            // headband
        if (!summer && R() < 0.3f) Put(u, 0, 1.46f, -0.01f, 0.24f, 0.09f, 0.24f, Of(Tops));                                                             // scarf
        if (R() < 0.13f && pose is not (Pose.SitChair or Pose.Child or Pose.BehindBack)) Put(u, 0, 1.14f, 0.20f, 0.28f, 0.38f, 0.14f, Of(Tops).Darkened(0.2f)); // rucksack
        return tip;

        void Mug() { var h = hand[(lead + 1) / 2]; Put(u, h.X, h.Y + 0.05f, h.Z - 0.03f, 0.065f, 0.13f, 0.065f, mug); }
        void Stretch() { for (int k = 0; k < 5; k++) Put(u, (k - 2) * 0.15f, 1.90f, -0.07f, 0.15f, 0.17f, 0.03f, k % 2 == 0 ? hatted : new("f2efe6")); }
        void HoldChild() { Both(s => new(s * 0.17f, 1.47f, -0.19f), s => new(s, -0.5f, 0.1f)); Toddler(); }
        void Small(Vector3 c) { Put(u, c.X, c.Y, c.Z, 0.14f, 0.085f, 0.045f, silver ? new("b9bcc0") : Black); Put(u, c.X + 0.01f, c.Y - 0.005f, c.Z - 0.03f, 0.05f, 0.05f, 0.03f, Grey); }
        void Large(Vector3 c)
        {
            Put(u, c.X, c.Y, c.Z, 0.17f, 0.11f, 0.09f, Black); Put(u, c.X, c.Y + 0.07f, c.Z, 0.07f, 0.05f, 0.08f, Black); if (gun) Put(u, c.X, c.Y + 0.15f, c.Z + 0.01f, 0.075f, 0.11f, 0.06f, Black); // a flash gun on top
            if (tele) { Put(u, c.X, c.Y - 0.005f, c.Z - 0.18f, 0.095f, 0.095f, 0.28f, new("d9d8cf")); Put(u, c.X, c.Y - 0.005f, c.Z - 0.34f, 0.12f, 0.12f, 0.06f, Black); } else Put(u, c.X, c.Y - 0.005f, c.Z - 0.11f, 0.085f, 0.085f, 0.15f, Black);
        }
        void Signal()
        {
            Arm(1, new(0.34f, 1.30f, -0.34f), new(0.5f, -1, 0));
            Rod(u, new(0.34f, 1.22f, -0.34f), new(0.50f, 1.92f, -0.42f), 0.03f, new("8b6b45")); foreach (var f in new[] { Vector3.Forward, Vector3.Back }) m.Quad(u * new Vector3(0.48f, 1.90f, -0.42f), u * new Vector3(0.90f, 1.84f, -0.36f), u * new Vector3(0.42f, 1.58f, -0.40f), u * new Vector3(0.84f, 1.50f, -0.34f), new("f2d21a"), u.Basis * f);
        }
        void Betacam()
        {
            // Betacam on the right shoulder, one hand on the lens, the other steadying it.
            Arm(1, new(0.19f, 1.50f, -0.36f), new(1, -0.8f, 0)); Arm(-1, new(0.07f, 1.52f, -0.46f), new(-0.7f, -1, 0));
            Put(u, 0.20f, 1.60f, 0.02f, 0.15f, 0.22f, 0.44f, Grey); Put(u, 0.20f, 1.60f, 0.28f, 0.13f, 0.18f, 0.10f, Black); Put(u, 0.20f, 1.60f, -0.34f, 0.12f, 0.12f, 0.28f, Black); Put(u, 0.20f, 1.60f, -0.50f, 0.15f, 0.13f, 0.05f, Black); Put(u, 0.06f, 1.65f, -0.20f, 0.10f, 0.08f, 0.15f, Black); Put(u, 0.20f, 1.76f, -0.12f, 0.05f, 0.05f, 0.30f, Black);
        }

        void Burn()
        {
            bool can = pose == Pose.Smoke; Vector3 h = can ? new(lead * 0.36f, 1.78f, -0.20f) : new(lead * 0.30f, 1.86f, -0.14f), end = h + (can ? new Vector3(0, 0.14f, 0) : new Vector3(lead * 0.05f, 0.30f, -0.07f)); Arm(lead, h, new(lead, -0.2f, 0)); tip = at.AffineInverse() * (u * end);
            if (can) Put(u, h.X, h.Y + 0.06f, h.Z, 0.07f, 0.17f, 0.07f, new("8d9196")); else Rod(u, h, end, 0.035f, new("b3261e"));
        }

        // A child on somebody's shoulders
        void Toddler()
        {
            Color shirt = Tops[kit.Next(Tops.Length)], trousers = Legs[kit.Next(Legs.Length)], little = Hairs[kit.Next(Hairs.Length)]; bool cheers = kit.NextDouble() < 0.6 && act is Act.Own or Act.Stand || up;
            Put(u, 0, 1.90f, 0.05f, 0.25f, 0.34f, 0.17f, shirt); Put(u, 0, 2.20f, 0.03f, 0.18f, 0.21f, 0.19f, skin); m.Box(u * new Transform3D(Basis.Identity, new(0, 2.31f, 0.04f)), new(0.20f, 0.06f, 0.21f), little); Put(u, 0, 2.23f, 0.13f, 0.19f, 0.15f, 0.04f, little);
            foreach (int s in new[] { -1, 1 })
            {
                if (!far) Put(u, s * 0.045f, 2.22f, -0.067f, 0.03f, 0.02f, 0.01f, new("20242c"));
                Rod(u, new(s * 0.09f, 1.75f, 0.02f), new(s * 0.15f, 1.66f, -0.16f), 0.10f, trousers); Rod(u, new(s * 0.15f, 1.66f, -0.16f), new(s * 0.14f, 1.38f, -0.17f), 0.085f, trousers); Put(u, s * 0.14f, 1.35f, -0.20f, 0.08f, 0.07f, 0.17f, new("e8e6de"));
                Vector3 h = cheers ? new(s * 0.28f, 2.36f, -0.04f) : new(s * 0.11f, 1.78f, -0.14f); Rod(u, new(s * 0.14f, 2.02f, 0.04f), h, 0.075f, shirt); Put(u, h.X, h.Y, h.Z, 0.07f, 0.07f, 0.07f, skin);
            }
        }
        void Banner()
        {
            Rod(u, new(0.30f, 1.35f, -0.30f), new(0.36f, 2.35f, -0.34f), 0.03f, new("8b6b45"));
            if (greek && kit.NextDouble() < 0.75)
            {
                Color blue = new("1c5aa8"), white = new("f4f4f0"); void Strip(float x0, float x1, float y0, float y1, float out0, Color c) { foreach (var f in new[] { Vector3.Forward, Vector3.Back }) { Vector3 o = new(0.36f + x0, 1.95f + y0, -0.34f), z = f * out0; m.Quad(u * (o + z), u * (o + new Vector3(x1 - x0, 0, 0.05f) + z), u * (o + new Vector3(0, y1 - y0, 0) + z), u * (o + new Vector3(x1 - x0, y1 - y0, 0.05f) + z), c, u.Basis * f); } }
                for (int k = 0; k < 9; k++) Strip(0, 0.63f, k * 0.047f, (k + 1) * 0.047f, 0, k % 2 == 0 ? blue : white);
                Strip(0, 0.235f, 0.188f, 0.423f, 0.004f, blue); Strip(0.094f, 0.141f, 0.188f, 0.423f, 0.008f, white); Strip(0, 0.235f, 0.282f, 0.329f, 0.008f, white); return;
            }
            Color[] flag = kit.NextDouble() < 0.6 ? [new("1c7a46"), new("f0efe8"), new("ce2024")] : [Tops[kit.Next(Tops.Length)], Tops[kit.Next(Tops.Length)], Tops[kit.Next(Tops.Length)]];
            for (int k = 0; k < 3; k++) foreach (var f in new[] { Vector3.Forward, Vector3.Back }) { Vector3 o = new(0.36f + 0.2f * k, 1.98f, -0.34f + 0.04f * (k % 2)), w = new(0.2f, 0, 0.04f - 0.08f * (k % 2)), h = new(0, 0.38f, 0); m.Quad(u * o, u * (o + w), u * (o + h), u * (o + w + h), flag[k], u.Basis * f); }
        }
    }
}
