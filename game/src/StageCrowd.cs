using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Spectators. Every one is built on their own from random choices, and each group becomes one mesh.</summary>
public partial class StageWorld
{
    public static readonly string[] CrowdLevels = ["None", "Few", "Normal", "Many", "Huge"];
    static readonly float[] CrowdSize = [0, 0.35f, 1, 2.3f, 4.5f];
    /// <summary>Index into CrowdLevels.</summary>
    public int Crowd = 2;
    public int People { get; private set; }
    /// <summary>How many stand in the road and run at the last second, index into RoadCrowd.Levels.</summary>
    public int OnRoad = 2;
    public RoadCrowd? Daring { get; private set; }
    /// <summary>Position and velocity of the car, once there is one.</summary>
    public Func<(Vector3 at, Basis facing, Vector3 velocity)>? CarNow;
    Node3D? _crowd;

    /// <summary>Where each spectator stands. For the automatic check.</summary>
    public readonly List<Vector3> Standing = [];

    static readonly Color[] Skins = [new("f1c9a5"), new("e5b28c"), new("d49a70"), new("b87a50"), new("8a5636"), new("5f3a26")];
    static readonly Color[] Hairs = [new("e6c56a"), new("d9b04c"), new("6b4226"), new("4a2c1a"), new("2b1a12"), new("17120f"), new("9c4a22"), new("b9b4ac")]; // blond, brown, black, red, grey
    static readonly Color[] Tops = [new("c8322c"), new("2f62b5"), new("e8c23a"), new("efece0"), new("2f7d45"), new("d9742b"), new("7a4a90"), new("2c2f38"), new("6fb0d0"), new("d98aa6"), new("8a6b4a"), new("566247")];
    static readonly Color[] Legs = [new("2d3850"), new("3d5478"), new("25262b"), new("6b5a45"), new("8b8574"), new("4a4f58"), new("a08c6a")];

    /// <summary>Whether the flags they wave are Greek.</summary>
    static bool GreekFlags;
    public enum Act { Own, RunA, RunMid, RunB, Cheer, Look }

    /// <summary>One person at the origin, facing -Z, about 45 choices rolled from the random numbers.</summary>
    /// <param name="act">Own: their own way of standing. The others are frames for people who move; the person stays the same.</param>
    public static void Person(MeshBuffer m, Transform3D at, Random rng, bool summer, Act act = Act.Own)
    {
        var extra = new Random(rng.Next()); // for choices only some poses need, so that every frame shows the same person
        float R() => (float)rng.NextDouble();
        T Of<T>(T[] a) => a[rng.Next(a.Length)];
        bool woman = R() < 0.47f, child = R() < 0.09f;
        float tall = child ? 0.62f + 0.16f * R() : woman ? 0.90f + 0.13f * R() : 0.96f + 0.15f * R(), wide = 0.88f + 0.30f * R() * R() + (woman ? -0.04f : 0.03f);
        var t = at * new Transform3D(Basis.Identity.Scaled(new(tall * wide, tall, tall * wide)), Vector3.Zero);
        Color skin = Of(Skins), hair = Of(Hairs), top = Of(Tops), legs = Of(Legs), shoes = R() < 0.4f ? new("e8e6de") : new("2a2420");
        bool jacket = !summer ? R() < 0.72f : R() < 0.16f, sleeves = jacket || R() < (summer ? 0.12f : 0.45f), skirt = woman && R() < (summer ? 0.34f : 0.16f), shorts = !skirt && R() < (summer ? 0.42f : 0.05f);
        void Box(float x, float y, float z, float w, float h, float d, Color c) => m.Box(t * new Transform3D(Basis.Identity, new(x, y, z)), new(w, h, d), c);
        void Limb(Vector3 a, Vector3 b, float r, Color c)
        {
            Vector3 dir = b - a; var basis = Basis.LookingAt(dir, Mathf.Abs(dir.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up);
            m.Box(t * new Transform3D(basis, (a + b) / 2), new(r, r, dir.Length()), c);
        }

        // Legs
        float hip = 0.86f, stance = 0.09f + 0.05f * R();
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 foot = new(s * stance, 0.05f, s * 0.03f), knee = new(s * stance * 0.95f, 0.45f, -0.01f), top0 = new(s * 0.085f, hip, 0);
            bool bare = skirt || shorts;
            float swing = act switch { Act.RunA => s, Act.RunB => -s, _ => 0 };
            if (act is Act.RunA or Act.RunB) { foot = swing > 0 ? new(s * 0.08f, 0.17f, -0.44f) : new(s * 0.08f, 0.44f, 0.44f); knee = swing > 0 ? new(s * 0.09f, 0.55f, -0.30f) : new(s * 0.09f, 0.44f, 0.05f); }
            else if (act == Act.RunMid) { foot = s > 0 ? new(0.08f, 0.05f, 0.05f) : new(-0.08f, 0.40f, 0.26f); knee = s > 0 ? new(0.09f, 0.45f, -0.05f) : new(-0.09f, 0.48f, -0.12f); }
            Limb(foot, knee, 0.115f, bare ? skin : legs); Limb(knee, top0, 0.145f, skirt ? skin : legs);
            Box(foot.X, foot.Y - 0.015f, foot.Z - 0.04f - s * 0.03f * (act == Act.Own ? 1 : 0), 0.10f, 0.08f, 0.25f, shoes);
        }
        if (skirt) { Color cloth0 = Of(Tops); m.Cone(t, 0.52f, 0.92f, 0.25f, 0.15f, 7, cloth0.Darkened(0.15f), cloth0); }

        // Body: shirt, and for some an open jacket over it
        float shoulder = woman ? 0.38f : 0.44f;
        m.Quad(t * new Vector3(-shoulder / 2, 1.42f, -0.12f), t * new Vector3(shoulder / 2, 1.42f, -0.12f), t * new Vector3(-0.17f, 0.84f, -0.11f), t * new Vector3(0.17f, 0.84f, -0.11f), top, t.Basis * Vector3.Forward);
        m.Quad(t * new Vector3(-shoulder / 2, 1.42f, 0.12f), t * new Vector3(shoulder / 2, 1.42f, 0.12f), t * new Vector3(-0.17f, 0.84f, 0.11f), t * new Vector3(0.17f, 0.84f, 0.11f), jacket ? legs : top, t.Basis * Vector3.Back);
        foreach (int s in new[] { -1, 1 }) m.Quad(t * new Vector3(s * shoulder / 2, 1.42f, -0.12f), t * new Vector3(s * shoulder / 2, 1.42f, 0.12f), t * new Vector3(s * 0.17f, 0.84f, -0.11f), t * new Vector3(s * 0.17f, 0.84f, 0.11f), top.Darkened(0.12f), t.Basis * new Vector3(s, 0, 0));
        m.Quad(t * new Vector3(-shoulder / 2, 1.42f, -0.12f), t * new Vector3(shoulder / 2, 1.42f, -0.12f), t * new Vector3(-shoulder / 2, 1.42f, 0.12f), t * new Vector3(shoulder / 2, 1.42f, 0.12f), top, t.Basis * Vector3.Up);
        Color coat = Of(Tops).Darkened(0.15f);
        if (jacket)
        {
            Box(0, 1.10f, 0.07f, shoulder + 0.05f, 0.68f, 0.17f, coat);
            foreach (int s in new[] { -1, 1 }) Box(s * (shoulder / 2 - 0.045f), 1.10f, -0.06f, 0.14f, 0.68f, 0.18f, coat);
        }
        else if (R() < 0.25f) Box(0, 1.14f, 0, shoulder * 0.96f + 0.02f, 0.10f, 0.265f, Of(Tops)); // a stripe across the shirt

        // Arms: hanging, folded, on the hips, waving, clapping, taking a picture, or holding a flag
        Color sleeve = jacket ? coat : top; int pose = rng.Next(10);
        pose = act switch { Act.Own => pose, Act.Cheer => 4, Act.Look => pose is 4 or 5 or 6 or 8 ? pose : pose < 3 ? 8 : 5, _ => 0 };
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 a = new(s * (shoulder / 2 + 0.03f), 1.37f, 0), elbow, hand;
            switch (pose)
            {
                case 0 or 1: elbow = new(s * 0.27f, 1.10f, 0.02f); hand = new(s * 0.26f, 0.84f, -0.04f); break;
                case 2: elbow = new(s * 0.29f, 1.12f, -0.02f); hand = new(-s * 0.08f, 1.14f, -0.21f); break;
                case 3: elbow = new(s * 0.40f, 1.13f, 0.03f); hand = new(s * 0.20f, 0.93f, -0.04f); break;
                case 4: elbow = new(s * 0.36f, 1.58f, 0); hand = new(s * 0.30f, 1.90f + 0.04f * s, -0.05f); break;                                   // both up
                case 5 or 6: if (s > 0) { elbow = new(0.38f, 1.50f, 0); hand = new(0.42f, 1.86f, -0.05f); } else { elbow = new(-0.27f, 1.10f, 0.02f); hand = new(-0.26f, 0.84f, -0.04f); } break; // one up
                case 7: elbow = new(s * 0.30f, 1.15f, -0.12f); hand = new(s * 0.06f, 1.32f, -0.32f); break;                                          // clapping
                case 8: elbow = new(s * 0.30f, 1.24f, -0.16f); hand = new(s * 0.09f, 1.55f, -0.27f); break;                                          // camera
                default: if (s > 0) { elbow = new(0.32f, 1.20f, -0.16f); hand = new(0.30f, 1.45f, -0.30f); } else { elbow = new(-0.27f, 1.10f, 0.02f); hand = new(-0.26f, 0.84f, -0.04f); } break; // flag
            }
            if (act is Act.RunA or Act.RunB)
            {
                bool ahead = act == Act.RunA ? s < 0 : s > 0; // arms swing against the legs
                elbow = ahead ? new(s * 0.27f, 1.13f, -0.14f) : new(s * 0.29f, 1.15f, 0.24f); hand = ahead ? new(s * 0.17f, 1.34f, -0.34f) : new(s * 0.27f, 0.97f, 0.05f);
            }
            else if (act == Act.RunMid) { elbow = new(s * 0.29f, 1.11f, 0.05f); hand = new(s * 0.24f, 1.10f, -0.20f); }
            Limb(a, elbow, 0.105f, sleeve); Limb(elbow, hand, 0.085f, sleeves ? sleeve : skin); Box(hand.X, hand.Y, hand.Z, 0.09f, 0.09f, 0.09f, skin);
        }
        if (pose == 8) { Box(0, 1.57f, -0.30f, 0.17f, 0.11f, 0.08f, new("1e1f24")); Box(0, 1.57f, -0.36f, 0.08f, 0.08f, 0.07f, new("50545e")); }
        if (pose == 9)
        {
            Limb(new(0.30f, 1.35f, -0.30f), new(0.36f, 2.35f, -0.34f), 0.03f, new("8b6b45"));
            if (GreekFlags && extra.NextDouble() < 0.75)
            {
                Color blue = new("1c5aa8"), white = new("f4f4f0"); void Cloth(float x0, float x1, float y0, float y1, float up, Color c) { foreach (var f in new[] { Vector3.Forward, Vector3.Back }) { Vector3 o = new(0.36f + x0, 1.95f + y0, -0.34f), z = f * up; m.Quad(t * (o + z), t * (o + new Vector3(x1 - x0, 0, 0.05f) + z), t * (o + new Vector3(0, y1 - y0, 0) + z), t * (o + new Vector3(x1 - x0, y1 - y0, 0.05f) + z), c, t.Basis * f); } }
                for (int k = 0; k < 9; k++) Cloth(0, 0.63f, k * 0.047f, (k + 1) * 0.047f, 0, k % 2 == 0 ? blue : white);
                Cloth(0, 0.235f, 0.188f, 0.423f, 0.004f, blue); Cloth(0.094f, 0.141f, 0.188f, 0.423f, 0.008f, white); Cloth(0, 0.235f, 0.282f, 0.329f, 0.008f, white);
                goto Head;
            }
            Color[] flag = extra.NextDouble() < 0.6 ? [new("1c7a46"), new("f0efe8"), new("ce2024")] : [Tops[extra.Next(Tops.Length)], Tops[extra.Next(Tops.Length)], Tops[extra.Next(Tops.Length)]];
            for (int k = 0; k < 3; k++) foreach (var f in new[] { Vector3.Forward, Vector3.Back }) { Vector3 o = new(0.36f + 0.2f * k, 1.98f, -0.34f + 0.04f * (k % 2)), w = new(0.2f, 0, 0.04f - 0.08f * (k % 2)), h = new(0, 0.38f, 0); m.Quad(t * o, t * (o + w), t * (o + h), t * (o + w + h), flag[k], t.Basis * f); }
        }

        // Head
        Head:
        const float Y = 1.62f; float look = (R() - 0.5f) * 0.7f; var turn = new Transform3D(Basis.FromEuler(new((R() - 0.5f) * 0.2f, look, 0)), new(0, Y, 0));
        var body = t; t *= turn; // from here on, relative to the head
        Box(0, -0.16f, 0, 0.11f, 0.10f, 0.11f, skin); Box(0, 0, 0, 0.20f, 0.25f, 0.21f, skin); Box(0, -0.01f, -0.115f, 0.04f, 0.06f, 0.04f, skin.Darkened(0.08f));
        foreach (int s in new[] { -1, 1 }) Box(s * 0.05f, 0.03f, -0.107f, 0.035f, 0.022f, 0.01f, new("20242c"));
        bool bald = !woman && !child && R() < 0.12f; int style = rng.Next(4);
        if (!bald)
        {
            Box(0, 0.135f, 0.012f, 0.225f, 0.07f, 0.235f, hair); Box(0, 0.05f, 0.105f, 0.22f, 0.17f, 0.045f, hair);
            if (woman)
            {
                if (style <= 1) { Box(0, -0.10f - 0.05f * style, 0.10f, 0.23f, 0.26f + 0.12f * style, 0.07f, hair); foreach (int s in new[] { -1, 1 }) Box(s * 0.108f, -0.03f, 0.03f, 0.03f, 0.24f, 0.13f, hair); } // long
                else if (style == 2) { Limb(new(0, 0.08f, 0.13f), new(0, -0.18f, 0.20f), 0.075f, hair); }                                              // pony tail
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
        if (R() < 0.20f) { Box(0, 0.032f, -0.113f, 0.19f, 0.05f, 0.012f, new("15161a")); }                                                              // sunglasses
        float hat = R(); Color cloth = Of(Tops);
        if (hat < 0.17f) { Box(0, 0.165f, 0.005f, 0.235f, 0.09f, 0.245f, cloth); Box(0, 0.135f, -0.18f, 0.18f, 0.02f, 0.14f, cloth.Darkened(0.2f)); }     // cap
        else if (hat < (summer ? 0.32f : 0.21f)) { Color straw = summer ? new("dcc386") : new("5a4a3a"); m.Cone(t, 0.115f, 0.135f, 0.25f, 0.24f, 9, straw, straw); m.Quad(t * new Vector3(-0.2f, 0.135f, -0.2f), t * new Vector3(0.2f, 0.135f, -0.2f), t * new Vector3(-0.2f, 0.135f, 0.2f), t * new Vector3(0.2f, 0.135f, 0.2f), straw, t.Basis * Vector3.Up); m.Cone(t, 0.13f, 0.25f, 0.135f, 0.11f, 8, straw, straw.Lightened(0.1f)); Box(0, 0.25f, 0, 0.16f, 0.01f, 0.16f, straw); } // straw or felt hat
        else if (!summer && hat < 0.42f) { m.Cone(t, 0.06f, 0.22f, 0.135f, 0.09f, 8, cloth, cloth.Lightened(0.12f)); Box(0, 0.235f, 0, 0.07f, 0.06f, 0.07f, Of(Tops)); }                      // woolly hat with a bobble
        else if (hat > 0.94f) { Box(0, 0.12f, 0, 0.24f, 0.05f, 0.25f, cloth); }                                                                         // headband
        t = body;
        if (!summer && R() < 0.3f) Box(0, 1.46f, -0.01f, 0.24f, 0.09f, 0.24f, Of(Tops));                                                                 // scarf
        if (R() < 0.13f) Box(0, 1.14f, 0.20f, 0.28f, 0.38f, 0.14f, Of(Tops).Darkened(0.2f));                                                            // rucksack
    }

    /// <summary>Rows of people to look at up close. For the photo tour.</summary>
    public void LineUp(Vector3 at, bool summer)
    {
        var m = new MeshBuffer(); for (int r = 0; r < 2; r++) for (int c = 0; c < 11; c++) Person(m, new Transform3D(Basis.FromEuler(new(0, Mathf.Pi, 0)), new(c * 0.95f - 4.75f + r * 0.4f, r * 0.55f, -r * 1.6f)), new Random(c * 7 + r * 131 + (summer ? 1000 : 5)), summer);
        AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Plain), Position = at });
    }

    /// <summary>Puts spectators along the stage. Can be called again at any time to change how many there are.</summary>
    public void BuildCrowd(int level)
    {
        Crowd = Math.Clamp(level, 0, CrowdLevels.Length - 1);
        _crowd?.QueueFree(); _crowd = null; Standing.Clear(); People = 0;
        float size = CrowdSize[Crowd];
        Daring = null; GreekFlags = Greece;
        if (size == 0) return;
        AddChild(_crowd = new Node3D { Name = "Crowd" });
        var rng = new Random(33); float R() => (float)rng.NextDouble(); var spots = new Dictionary<(int, int), List<(Transform3D at, int seed)>>();
        var used = new HashSet<(int, int)>();

        bool Place(int i, int s, float off)
        {
            i = Math.Clamp(i, 3, Route.Count - 4);
            string edge = Land.Edge(i, s); if (edge == "bridge" || Route.Bridge[i + 3] > 0 || Route.Bridge[i - 3] > 0) return false;
            if (edge == "ditch") off = Mathf.Max(off, 3.5f); else if (edge == "bank") off = Mathf.Max(off, 3.9f); // on top, with the best view
            var p = Foot(i, s * (Half(i) + off)); p.X += (R() - 0.5f) * 1.4f; p.Z += (R() - 0.5f) * 1.4f; p.Y = GroundHeight(p.X, p.Z);
            var (n, d) = Land.Nearest(p.X, p.Z);
            // Firm, fairly level ground, clear of the road, of houses and of each other, and not too far below or above to see.
            if (Route.Side(n, p.X, p.Z) * Route.Curve[n] > 0.5f) return false; // too deep inside a hairpin, where the ground is a jumble
            if (d < Half(n) + 2.5f || Steep(p, 0.30f) || Mathf.Abs(p.Y - P(n, 0).Y) > 5 || Land.HasSea && p.Y < Land.Sea + 1.8f) return false;
            if (_taken.Any(q => q.at.DistanceTo(new(p.X, p.Z)) < q.radius - 0.9f) || Land.Rivers.Any(r => r.To(p.X, p.Z).distance < r.HalfWidth + 2)) return false;
            if (!used.Add((Mathf.RoundToInt(p.X / 0.62f), Mathf.RoundToInt(p.Z / 0.62f)))) return false;
            // They look at the car coming: toward the road, turned a little back along it.
            Vector3 view = -Out(n, s) - new Vector3(Route.Dir[n].X, 0, Route.Dir[n].Y) * (0.2f + 0.9f * R());
            var t = new Transform3D(Basis.LookingAt(view, Vector3.Up).Rotated(Vector3.Up, (R() - 0.5f) * 0.5f), p); var tile = (Mathf.FloorToInt(p.X / 40), Mathf.FloorToInt(p.Z / 40));
            if (!spots.TryGetValue(tile, out var list)) spots[tile] = list = [];
            list.Add((t, rng.Next())); Standing.Add(p); People++;
            return true;
        }
        void Group(int i, int s, float want, float from, float depth, int spread)
        {
            int n = (int)want + (R() < want % 1 ? 1 : 0);
            for (int k = 0; k < n; k++) for (int tries = 0; tries < 5; tries++) if (Place(i + rng.Next(-spread, spread + 1), s, from + depth * R() * (0.4f + 0.6f * R()))) break;
        }

        float more = Mathf.Sqrt(size); // bigger crowds are both larger groups and more places
        foreach (int i in new[] { Route.StartIndex, Route.FinishIndex }) foreach (int s in new[] { -1, 1 }) Group(i + 4, s, 17 * size, 3.0f, 3 + 2.5f * more, 7 + (int)(5 * more));
        foreach (float split in Route.File.Splits) foreach (int s in new[] { -1, 1 }) Group(Route.IndexAt(split), s, 7 * size, 3.0f, 4, 6);
        foreach (var note in Route.Notes)
        {
            // Tight bends draw people: mostly on the inside and before the bend, a few on the outside further back.
            float pull = note.Severity switch { 0 => 1.7f, 1 => 1.2f, 2 => 0.85f, 3 => 0.6f, 4 => 0.35f, _ => 0.16f }; int inside = note.Right ? 1 : -1, at = Route.IndexAt(note.At + note.Length * 0.4f);
            if (R() < pull * 0.55f * more) Group(at, inside, 8 * pull * size, 3.2f, 4 + 2 * more, 5);
            if (R() < pull * 0.40f * more) Group(Route.IndexAt(note.At) - 4, -inside, 5 * pull * size, 4.5f, 5, 6);
        }
        for (int i = Route.StartIndex + 30; i < Route.FinishIndex - 10; i += 9) // people in the villages, and pairs and families along the way
        {
            bool home = Route.Piece[i].Look is "village" or "harbour";
            if (R() < (home ? 0.75f : 0.13f) * more) Group(i, R() < 0.5f ? -1 : 1, home ? 2.5f * size : 1 + 2.4f * R() * more, home ? 2.6f : 3.4f, home ? 2.5f : 5, home ? 4 : 1);
        }

        if (OnRoad > 0) _crowd.AddChild(Daring = new RoadCrowd(this, OnRoad, Coast || Greece));

        bool summer = Coast || Greece; var tiles = spots.ToArray(); var meshes = new MeshBuffer[tiles.Length];
        Parallel.For(0, tiles.Length, k => { var m = meshes[k] = new MeshBuffer(); var (cx, cz) = tiles[k].Key; var centre = new Vector3(cx * 40 + 20, 0, cz * 40 + 20); foreach (var (at, seed) in tiles[k].Value) Person(m, at.Translated(-centre), new Random(seed), summer); });
        for (int k = 0; k < tiles.Length; k++)
            _crowd.AddChild(new MeshInstance3D { Mesh = meshes[k].Mesh(Textures.Plain), Position = new(tiles[k].Key.Item1 * 40 + 20, 0, tiles[k].Key.Item2 * 40 + 20), VisibilityRangeEnd = 330 });
    }
}
