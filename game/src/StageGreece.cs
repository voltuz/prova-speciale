using Godot;
using RallySim;

namespace RallyGame;

/// <summary>What grows and stands along the gravel stages in Greece: firs, scrub and olives, shrines, chapels, beehives, goats, and the stones on the road.</summary>
public partial class StageWorld
{
    // --- Stones ---

    /// <summary>The stones in the road are those the wheels feel (StageRoute.Stone). Along its edges lie the ones that cars have thrown out, and boulders.</summary>
    void BuildStones()
    {
        var rng = new Random(83); float R() => (float)rng.NextDouble();
        var seen = new HashSet<(int, int)>(); var set = new List<Transform3D>(); var pebbles = new[] { new List<Transform3D>(), [], [] }; var boulders = new List<Transform3D>(); var solid = new StaticBody3D();
        for (int i = 2; i < Route.Count - 2; i++)
        {
            if (!Route.Loose[i] || Route.Bridge[i] > 0 || Route.Bridge[i + 1] > 0) continue;
            for (float side = -Half(i); side <= Half(i); side += 0.55f)
                for (float along = 0; along < StageRoute.Step; along += 0.7f)
                {
                    var c = Route.Pos[i]; var d = Route.Dir[i]; float x = c.X - d.Y * side + d.X * along, z = c.Z + d.X * side + d.Y * along; var cell = (Mathf.FloorToInt(x / StageRoute.StoneCell), Mathf.FloorToInt(z / StageRoute.StoneCell));
                    if (!seen.Add(cell) || !Route.Stone(cell.Item1, cell.Item2, Route.Nearest(x, z, i), out var at, out float radius, out float height)) continue;
                    var (n, off) = Land.Nearest(at.X, at.Y); if (off > Half(n)) continue;
                    set.Add(new Transform3D(new Basis(Vector3.Up, R() * 6).Scaled(new(radius, height * 1.15f, radius)), new(at.X, GroundHeight(at.X, at.Y), at.Y)));
                }
            // Loose chips: thick along the edges, on the outside of bends, and on the ridge between the tracks.
            int kind = Route.Piece[i].Paint switch { "red" => 1, "earth" => 2, _ => 0 };
            foreach (int s in new[] { -1, 1 })
            {
                bool outside = Route.Curve[i] * s < -1 / 90f; float many = (outside ? 2.2f : 1.1f) * (Route.Piece[i].Paint == "stony" ? 1.5f : 1);
                for (float k = R(); k < many; k++) { float side = s * (Half(i) + 0.45f - 0.8f * R()); var p = Foot(i, side); p.X += (R() - 0.5f) * 1.8f; p.Z += (R() - 0.5f) * 1.8f; pebbles[kind].Add(Stand(p with { Y = GroundHeight(p.X, p.Z) }, R() * 6, 0.7f + 0.8f * R())); }
            }
            if (R() < 0.35f) { var p = P(i, Route.Swept[i] + (R() - 0.5f) * 0.5f); pebbles[kind].Add(Stand(p with { Y = GroundHeight(p.X, p.Z) }, R() * 6, 0.5f + 0.5f * R())); }
            foreach (int s in new[] { -1, 1 })
            {
                string edge = Land.Edge(i, s); bool lined = edge == "rocks"; if (!lined && !(edge is "bank" or "none" && R() < 0.028f)) continue;
                if (lined && R() < 0.22f) continue; // here and there one has rolled away
                float size = lined ? 0.45f + 0.55f * R() * R() : 0.3f + 0.35f * R(); var p = Foot(i, s * (Half(i) + 0.75f + size * 0.5f + (lined ? 0.25f : 0.5f) * R()));
                boulders.Add(new Transform3D(new Basis(Vector3.Up, R() * 6).Scaled(new(size, size * (0.7f + 0.4f * R()), size * (0.8f + 0.4f * R()))), p - Vector3.Up * size * 0.25f));
                solid.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = size * 0.62f }, Transform = new Transform3D(Basis.Identity, p + Vector3.Up * size * 0.10f) });
            }
        }
        if (boulders.Count > 0) AddChild(solid);
        Boulder ??= RockMesh(6, new("8f8a7e"), new("efeadd")); var stone = new MeshBuffer(); stone.Cone(Transform3D.Identity, -0.3f, 0.82f, 1, 0.66f, 6, new("a39b8a"), new("cfc7b6")); stone.Cone(Transform3D.Identity, 0.82f, 1, 0.66f, 0, 6, new("d8d0c0"), new("ebe5d6")); // worn flat on top
        ArrayMesh Chips(int seed, Color lo, Color hi)
        {
            var m = new MeshBuffer(); var r = new Random(seed);
            for (int k = 0; k < 9; k++) { float a = r.NextSingle() * 6.3f, d = 0.55f * MathF.Sqrt(r.NextSingle()), q = 0.022f + 0.055f * r.NextSingle() * r.NextSingle(); m.Box(new Transform3D(Basis.FromEuler(new(a * 0.09f - 0.25f, a * 3, 0.3f - a * 0.08f)), new(Mathf.Cos(a) * d, q * 0.35f, Mathf.Sin(a) * d)), new(q * 2.1f, q * 1.1f, q * 1.6f), lo.Lerp(hi, r.NextSingle())); } // broken stone has edges
            return m.Mesh(Textures.Plain);
        }
        Scatter(stone.Mesh(Textures.Plain), set, 85, null, false); Scatter(Boulder, boulders, 260);
        (Color, Color)[] tones = [(new("a39b88"), new("f2ecdc")), (new("9a6a4c"), new("e2cdb4")), (new("857b6a"), new("d2c9b6"))];
        for (int k = 0; k < 3; k++) Scatter(Chips(k * 40 + 11, tones[k].Item1, tones[k].Item2), pebbles[k], 48, null, false);
        foreach (var t in boulders) _screens.Add(new(t.Origin, t.Basis.X.Length() * 0.9f, -0.2f, t.Basis.Y.Length() * 1.1f));
    }

    ArrayMesh? Boulder;
    static ArrayMesh RockMesh(int seed, Color lo, Color hi) { var m = new MeshBuffer(); m.Blob(Transform3D.Identity.Translated(new(0, 0.35f, 0)), new(1, 0.85f, 0.9f), 7, 4, 0.6f, seed, lo, hi); return m.Mesh(Textures.Plain); }

    // --- Plants ---

    void BuildGreekPlants()
    {
        var plain = Textures.Plain;
        // Greek fir: tall and dense, with branches down to the ground wherever it has room, dark with paler shoots in June.
        ArrayMesh Fir(int seed)
        {
            var m = new MeshBuffer(); var t = Transform3D.Identity; Color lo = new("22301f"), hi = new("56693f"); int tiers = 7; float tall = 12.5f + 2.0f * (seed % 3), wide = 2.5f + 0.25f * (seed % 2);
            m.Cone(t, -0.6f, 2.0f, 0.30f, 0.24f, 5, new("5a5148"), new("7d7266"));
            for (int k = 0; k < tiers; k++) { float a = (float)k / tiers, y = 0.9f + a * (tall - 2.4f); m.Cone(t.Rotated(Vector3.Up, k * 0.45f + seed), y, Mathf.Min(tall, y + 3.6f - 1.2f * a), wide * (1 - 0.80f * a), 0.02f + 0.25f * (1 - a) * (k < tiers - 1 ? 1 : 0), 7, lo.Lerp(hi, 0.15f * k / tiers), hi); }
            return m.Mesh(plain);
        }
        // Black pine: a straight grey trunk and a crown of flat layers.
        ArrayMesh Black(int seed)
        {
            var m = new MeshBuffer(); var t = Transform3D.Identity; m.Cone(t, -0.6f, 8.6f, 0.30f, 0.14f, 6, new("5b5049"), new("8c7a6a")); Color lo = new("223f2a"), hi = new("567a46");
            for (int k = 0; k < 4; k++) { float a = k * 2.2f + seed; m.Blob(t.Translated(new(Mathf.Cos(a) * 0.7f, 5.2f + k * 1.25f, Mathf.Sin(a) * 0.7f)), new(2.3f - 0.30f * k, 0.8f, 2.2f - 0.30f * k), 7, 3, 0.35f, seed * 7 + k, lo, hi); }
            return m.Mesh(plain);
        }
        // Aleppo pine: a leaning, often crooked trunk and a light, yellowish green crown in clumps.
        ArrayMesh Aleppo(int seed)
        {
            var m = new MeshBuffer(); float lean = 0.10f + 0.07f * (seed % 3); var t = new Transform3D(Basis.FromEuler(new(lean, seed, 0)), Vector3.Zero); Color bark = new("6f5645"), lit = new("9a7b64"), lo = new("3b4a28"), hi = new("85935a");
            m.Cone(t, -0.6f, 6.0f, 0.27f, 0.13f, 6, bark, lit);
            for (int k = 0; k < 5; k++) { float a = k * 1.35f + seed, far = k == 4 ? 0 : 1.6f; Vector3 at = new(Mathf.Cos(a) * far, 5.2f + 0.6f * (k % 3) + (k == 4 ? 1.6f : 0), Mathf.Sin(a) * far); m.Cone(t * new Transform3D(Basis.LookingAt(at - new Vector3(0, 3.8f, 0), Vector3.Forward) * Basis.FromEuler(new(-Mathf.Pi / 2, 0, 0)), new(0, 3.8f, 0)), 0, 2.0f, 0.09f, 0.04f, 4, bark, lit); m.Blob(t.Translated(at), new(1.7f, 1.05f, 1.6f), 6, 4, 0.45f, seed * 11 + k, lo, hi); }
            return m.Mesh(plain);
        }
        // Kermes oak, bitten into dense domes by the goats.
        ArrayMesh Oak(int seed) { var m = new MeshBuffer(); Color lo = new("26371c"), hi = new("5f7440"); for (int k = 0; k < 3; k++) { float a = k * 2.1f + seed; m.Blob(Transform3D.Identity.Translated(new(Mathf.Cos(a) * 0.55f, 0.55f + 0.12f * k, Mathf.Sin(a) * 0.55f)), new(0.95f, 0.85f, 0.9f), 7, 4, 0.42f, seed * 5 + k, lo, hi); } return m.Mesh(plain); }
        ArrayMesh Cushion(int seed, Color lo, Color hi) { var m = new MeshBuffer(); m.Blob(Transform3D.Identity.Translated(new(0, 0.18f, 0)), new(0.50f, 0.34f, 0.47f), 7, 4, 0.35f, seed, lo, hi); m.Blob(Transform3D.Identity.Translated(new(0.5f, 0.12f, 0.2f)), new(0.32f, 0.23f, 0.30f), 6, 3, 0.35f, seed + 1, lo, hi); return m.Mesh(plain); }

        var firs = new[] { new List<Transform3D>(), [], [] }; var blacks = new[] { new List<Transform3D>(), [] }; var aleppos = new[] { new List<Transform3D>(), [], [] }; var olives = new[] { new List<Transform3D>(), [] };
        var oaks = new[] { new List<Transform3D>(), [] }; var cypresses = new List<Transform3D>(); var cushions = new[] { new List<Transform3D>(), [], [] }; var rocks = new List<Transform3D>(); var tufts = new List<Transform3D>();
        var brooms = new List<Transform3D>(); var thistles = new List<Transform3D>(); var asphodels = new List<Transform3D>(); var ferns = new List<Transform3D>(); var oleanders = new List<Transform3D>(); var distant = new List<Transform3D>(); var saplings = new List<Transform3D>();
        var rng = new Random(29); float R() => (float)rng.NextDouble();
        bool Wet(float y) => Land.HasSea && y < Land.Sea + 1.8f;
        bool Water(float x, float z) => Land.Rivers.Any(r => { var (dr, _) = r.To(x, z); return dr < r.HalfWidth + 2; }) || Route.Fords.Any(f => { var p = Route.Pos[f.Index]; var d = Route.Dir[f.Index]; return Mathf.Abs((x - p.X) * d.X + (z - p.Z) * d.Y) < 4.5f && new Vector2(x - p.X, z - p.Z).Length() < 30; });

        // Trees, scrub and rocks: one try on every cell of a loose grid around the road. Olives stand in rows, as they were planted.
        float x0 = Route.Pos.Min(p => p.X) - 520, x1 = Route.Pos.Max(p => p.X) + 520, z0 = Route.Pos.Min(p => p.Z) - 520, z1 = Route.Pos.Max(p => p.Z) + 520; const float Cell = 6;
        for (float gz = z0; gz < z1; gz += Cell)
            for (float gx = x0; gx < x1; gx += Cell)
            {
                float jx = R(), jz = R(), dice = R(), turn = R() * 6, size = 0.75f + 0.55f * R(), kind = R(), extra = R();
                var (i, d) = Land.Nearest(gx, gz); if (d > 520) continue;
                string look = Route.Piece[i].Look; bool grove = look == "olive" && d < 95 && StageLand.Noise(gx / 70 + 9, gz / 70) > 0.30f;
                float x = gx + (grove ? 0.7f : Cell) * jx, z = gz + (grove ? 0.7f : Cell) * jz; (i, d) = Land.Nearest(x, z); float off = d - Half(i);
                if (off < (look == "fir" ? 3.6f : 4.6f) || _taken.Any(t => t.at.DistanceSquaredTo(new(x, z)) < t.radius * t.radius)) continue;
                float bank = Land.BankAt(i, Route.Side(i, x, z) < 0 ? -1 : 1); if (bank > 0.5f && off < 4.6f) continue;
                float wood = StageLand.Noise(x / 55 + 3, z / 55);
                float trees = look switch { "fir" => 0.70f, "bare" => wood > 0.66f ? 0.28f : 0.015f, "mine" => wood > 0.55f ? 0.22f : 0.03f, "olive" => grove ? 0.62f : 0.10f, "pine" => wood > 0.36f ? 0.38f : 0.08f, "scrub" => wood > 0.72f ? 0.16f : 0.02f, _ => 0.10f };
                float scrub = look switch { "fir" => 0.10f, "bare" => 0.30f, "mine" => 0.18f, "olive" => grove ? 0.05f : 0.35f, "pine" => 0.34f, "scrub" => 0.62f, _ => 0.14f };
                if (off > 80 && look is not "fir") { bool high = !Land.HasSea; trees = high ? wood > 0.42f ? 0.52f : 0.04f : wood > 0.60f ? 0.22f : 0.04f; scrub = high ? 0.14f : 0.40f; }
                if (Land.HasSea && Route.Side(i, x, z) * Land.SeaSign > 0 && Land.Shore(i) < 120) trees *= 0.4f; // the slope down to the sea is steep and dry, and open to the view
                if (off > 180) { trees *= 0.62f; if (Land.HasSea) trees = Mathf.Max(trees, 0.12f); }
                if (dice > trees + scrub) continue;
                float y = Land.Height(x, z, i, d), slope = Mathf.Abs(Land.Height(x + 2, z) - y) + Mathf.Abs(Land.Height(x, z + 2) - y); if (Wet(y) || Water(x, z)) continue;
                var at = new Vector3(x, off < 16 ? GroundHeight(x, z) : y, z);
                if (dice < trees)
                {
                    if (slope > 3.6f) continue;
                    if (off > 180) { distant.Add(Stand(at, turn, size * 1.1f)); continue; }
                    float thick = 0.27f;
                    if (Land.HasSea)
                    {
                        if (look == "olive" && off < 95) { olives[rng.Next(2)].Add(Stand(at, turn, size)); thick = 0.32f; }
                        else if (look is "olive" or "village" && kind > 0.72f) cypresses.Add(Stand(at, turn, size * (0.9f + 0.4f * extra)));
                        else aleppos[rng.Next(3)].Add(Stand(at, turn, size));
                    }
                    else if (kind < (look == "fir" ? 0.90f : 0.72f)) firs[rng.Next(3)].Add(Stand(at, turn, size * (look == "fir" ? 1.05f : 0.72f) * (extra < 0.15f ? 0.55f : 1)));
                    else blacks[rng.Next(2)].Add(Stand(at, turn, size));
                    if (off < 40) Block(new Transform3D(Basis.Identity, at + Vector3.Up * 2), new CylinderShape3D { Radius = thick * size, Height = 5 });
                }
                else if (off < 130)
                {
                    if (slope > 4.4f) continue;
                    if (kind < (look switch { "bare" => 0.42f, "scrub" => 0.24f, "mine" => 0.5f, _ => 0.14f }))
                    {
                        rocks.Add(new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * size * (0.35f + extra * extra * 1.3f)), at - Vector3.Up * 0.15f));
                        if (off < 30) Block(new Transform3D(Basis.Identity, at + Vector3.Up * 0.15f), new SphereShape3D { Radius = 0.62f * size * (0.35f + extra * extra * 1.3f) });
                    }
                    else if (look == "fir") saplings.Add(Stand(at, turn, 0.10f + 0.16f * extra));
                    else if (kind < (look == "bare" ? 0.62f : 0.72f)) oaks[rng.Next(2)].Add(Stand(at, turn, size * (0.7f + 0.8f * extra)));
                    else if (kind > 0.94f && look is "scrub" or "pine" or "olive") brooms.Add(Stand(at, turn, size));
                    else cushions[extra < 0.12f ? 2 : extra < 0.5f ? 1 : 0].Add(Stand(at, turn, size * 1.1f));
                }
            }

        // Close to the road: dry grass, cushions of thyme and burnet, thistles.
        for (int i = 2; i < Route.Count - 2; i++)
        {
            if (Route.Bridge[i] > 0 || Route.Bridge[i + 1] > 0) continue;
            string look = Route.Piece[i].Look;
            foreach (int s in new[] { -1, 1 })
            {
                string edge = Land.Edge(i, s); int n = look switch { "village" => 1, "mine" => 2, "fir" => 5, _ => 6 };
                for (int k = 0; k < n; k++)
                {
                    float off = 1.1f + 8.5f * R() * R(); if (edge == "ditch" && off is > 1.3f and < 2.7f && R() < 0.7f || edge == "wall" && off < 1.8f || edge == "bank" && off is > 1.4f and < 3.5f) continue;
                    var at = Foot(i, s * (Half(i) + off)); at.X += (R() - 0.5f) * 1.6f; at.Z += (R() - 0.5f) * 1.6f; float y = GroundHeight(at.X, at.Z), kind = R(); if (Steep(at) || Wet(y) || Water(at.X, at.Z)) continue;
                    var (near, d) = Land.Nearest(at.X, at.Z); if (d < Half(near) + 0.7f) continue;
                    var t = Stand(at with { Y = y - 0.03f }, R() * 6, 0.6f + 0.6f * R());
                    if (kind < 0.13f && off > 2) { if (!Taken(at)) cushions[R() < 0.2f ? 2 : R() < 0.5f ? 1 : 0].Add(t); }
                    else if (look == "fir" && kind < 0.40f) ferns.Add(t); else if (kind < 0.22f) thistles.Add(t); else if (kind < 0.27f && !Land.HasSea) asphodels.Add(t); else if (kind < 0.285f && look != "fir" && off > 2.4f) brooms.Add(t); else tufts.Add(t);
                }
            }
            // Grass on the ridge between the tracks, where few cars pass.
            if (Route.Loose[i] && look == "fir" && Route.Width[i] < 5 && StageLand.Noise(i * 0.05f, 77) > 0.55f) { var p = P(i, Route.Swept[i] + (R() - 0.5f) * 0.25f); tufts.Add(Stand(p with { Y = GroundHeight(p.X, p.Z) - 0.05f }, R() * 6, 0.35f + 0.2f * R())); }
        }
        // Boulders and oleanders follow every stream, wet or dry.
        foreach (var (mid, _) in Route.Fords) for (int k = 0; k < 34; k++) { var at = Foot(mid, (R() < 0.5f ? -1 : 1) * (Half(mid) + 2.6f + 20 * R())); var d = Route.Dir[mid]; float along = (R() - 0.5f) * 6.5f, size = 0.16f + 0.5f * R() * R(); at.X += d.X * along; at.Z += d.Y * along; at.Y = GroundHeight(at.X, at.Z); var (n, clear) = Land.Nearest(at.X, at.Z); if (clear > Half(n) + 1.6f + size) rocks.Add(new Transform3D(new Basis(Vector3.Up, R() * 6).Scaled(Vector3.One * size), at - Vector3.Up * size * 0.2f)); }
        foreach (var (mid, _) in Route.Fords) for (int k = 0; k < 26; k++) { var at = Foot(mid, (R() < 0.5f ? -1 : 1) * (Half(mid) + 5 + 20 * R())); var d = Route.Dir[mid]; float along = (R() < 0.5f ? -1 : 1) * (4.8f + 3 * R()); at.X += d.X * along; at.Z += d.Y * along; at.Y = GroundHeight(at.X, at.Z); var (n, away) = Land.Nearest(at.X, at.Z); if (away > Half(n) + 2.5f && !Steep(at)) (Land.HasSea ? oleanders : ferns).Add(Stand(at, R() * 6, 0.9f + 0.6f * R())); }
        foreach (var r in Land.Rivers.Where(r => !r.Gorge && Land.HasSea)) for (float u = -90; u < 90; u += 3) { float v = (R() < 0.5f ? -1 : 1) * (r.HalfWidth + 2.2f + 2 * R()); var p = r.Point(u); var at = new Vector3(p.X - r.Along.Y * v, 0, p.Y + r.Along.X * v); at.Y = GroundHeight(at.X, at.Z); var (n, away) = Land.Nearest(at.X, at.Z); if (away > Half(n) + 3 && !Steep(at)) oleanders.Add(Stand(at, R() * 6, 1 + 0.5f * R())); }

        foreach (var l in firs) { Hides(l, 2.5f, 0.6f, 5); Hides(l, 1.6f, 5, 9); Hides(l, 0.8f, 9, 12.5f); } foreach (var l in blacks) Hides(l, 2.4f, 4.4f, 9.8f); foreach (var l in aleppos) Hides(l, 2.8f, 4.0f, 8.4f);
        foreach (var l in olives) Hides(l, 2.4f, 1.5f, 4.3f); foreach (var l in oaks) Hides(l, 1.3f, -0.2f, 1.5f); foreach (var l in cushions) Hides(l, 0.6f, 0, 0.5f); Hides(cypresses, 0.8f, 0.4f, 8.2f); Hides(brooms, 0.7f, 0, 1.3f); Hides(oleanders, 0.8f, 0, 1.6f); Hides(rocks, 1.0f, -0.2f, 1.1f);
        _grass.AddRange(tufts.Concat(thistles).Concat(asphodels).Concat(ferns).Select(t => t.Origin));

        List<Color> Tones(List<Transform3D> l, float spread) => [.. l.Select(t => { float k = 1 - spread / 2 + spread * StageLand.Noise(t.Origin.X * 0.7f, t.Origin.Z * 0.7f); return new Color(k * (0.95f + 0.1f * StageLand.Noise(t.Origin.X, 5)), k, k * 0.95f); })];
        foreach (var l in new[] { tufts, thistles, asphodels, ferns, brooms }.Concat(cushions)) Planted.AddRange(l.Select(t => t.Origin));
        for (int k = 0; k < 3; k++) { Scatter(Fir(k + 1), firs[k], 480, Tones(firs[k], 0.40f)); Scatter(Aleppo(k + 2), aleppos[k], 480, Tones(aleppos[k], 0.35f)); }
        for (int k = 0; k < 2; k++) { Scatter(Black(k * 3 + 1), blacks[k], 480, Tones(blacks[k], 0.35f)); Scatter(Olive(k + 1), olives[k], 380, Tones(olives[k], 0.35f)); Scatter(Oak(k * 4 + 2), oaks[k], 260, Tones(oaks[k], 0.45f)); }
        (Color, Color)[] cushion = [(new("5f6646"), new("a3a57c")), (new("7a7350"), new("c0b080")), (new("64603f"), new("a583a0"))]; // burnet, dry brush, thyme in flower
        for (int k = 0; k < 3; k++) Scatter(Cushion(k * 9 + 4, cushion[k].Item1, cushion[k].Item2), cushions[k], 130, Tones(cushions[k], 0.35f), false);
        Scatter(Fir(5), saplings, 170, Tones(saplings, 0.4f)); Scatter(Cypress(4), cypresses, 520, Tones(cypresses, 0.3f)); Scatter(Boulder ??= RockMesh(6, new("8f8a7e"), new("efeadd")), rocks, 320, Tones(rocks, 0.25f));
        Scatter(Cross("broom", 1.5f, 1.35f), brooms, 170, null, false); Scatter(Cross("oleander", 1.9f, 1.7f), oleanders, 190, null, false); Scatter(Cross("thistle", 0.7f, 0.85f), thistles, 75, null, false); Scatter(Cross("asphodel", 0.7f, 1.0f), asphodels, 80, null, false);
        Scatter(Cross("fern", 1.0f, 0.75f), ferns, 80, Tones(ferns, 0.35f), false); Scatter(Cross("tuft_dry", 0.75f, 0.5f), tufts, 75, Tones(tufts, 0.35f), false);
        var far = new MeshBuffer();
        if (Land.HasSea) far.Blob(Transform3D.Identity.Translated(new(0, 2.6f, 0)), new(2.9f, 2.4f, 2.8f), 6, 4, 0.4f, 3, new("3c4c2a"), new("7f8c4c"));
        else far.Cone(Transform3D.Identity, 0.2f, 12.0f, 2.5f, 0, 5, new("27382a"), new("475c3e"));
        Scatter(far.Mesh(plain), distant, 1500, Tones(distant, 0.4f), false);
    }

    bool Taken(Vector3 at) => _taken.Any(t => t.at.DistanceSquaredTo(new(at.X, at.Z)) < t.radius * t.radius);

    // --- What people built ---

    static readonly Color White = new("efece2"), Blue = new("2f6fb4"), Tile = new("b4603e"), Marble = new("ece6d6"), Rust = new("8a4a30"), OldWood = new("74604a");

    /// <summary>A free, fairly level place beside the road for something of this radius. X of the result runs along the road, -Z looks at it.</summary>
    bool Site(int from, int to, float gap, float radius, float level, out Transform3D place, out int index, int only = 0)
    {
        for (int k = 0; k <= to - from; k++)
        {
            int i = index = (from + to) / 2 + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
            foreach (int s in only != 0 ? new[] { only } : (from / 7) % 2 == 0 ? [1, -1] : new[] { -1, 1 })
            {
                if (Route.Bridge[i] > 0 || Route.Fords.Any(f => Math.Abs(f.Index - i) < 14)) continue;
                var at = Foot(i, s * (Half(i) + gap + radius)); var (n, d) = Land.Nearest(at.X, at.Z); if (d < Half(n) + gap + radius * 0.8f || Land.HasSea && at.Y < Land.Sea + 3) continue;
                if (_taken.Any(t => t.at.DistanceTo(new(at.X, at.Z)) < t.radius + radius) || Land.Rivers.Any(r => r.To(at.X, at.Z).distance < r.HalfWidth + radius + 4)) continue;
                float low = float.MaxValue, high = float.MinValue; for (int q = 0; q < 8; q++) { float a = q * Mathf.Pi / 4, h = GroundHeight(at.X + Mathf.Cos(a) * radius * 0.8f, at.Z + Mathf.Sin(a) * radius * 0.8f); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
                if (high - low > level || Mathf.Abs(at.Y - Route.Pos[i].Y) > 7) continue;
                place = new Transform3D(new Basis(new Vector3(Route.Dir[i].X, 0, Route.Dir[i].Y), Vector3.Up, Out(i, s)), at with { Y = low }); return true;
            }
        }
        place = default; index = 0; return false;
    }

    /// <summary>What was asked for in the stage file but found no room. For the automatic check.</summary>
    public readonly List<string> Homeless = [];

    void BuildLandmarks()
    {
        var m = new MeshBuffer(); var stone = new MeshBuffer(); var tiles = new MeshBuffer(); var rng = new Random(47); float R() => (float)rng.NextDouble();
        void Claim(Transform3D t, float radius) => _taken.Add((new(t.Origin.X, t.Origin.Z), radius));
        void Hide(Transform3D t, float radius, float high) => _screens.Add(new(t.Origin, radius, -0.2f, high));

        // A shrine on a post, as families put up where someone had, or was spared, an accident: a little house with a lamp and an icon inside.
        void Shrine(Transform3D t)
        {
            bool metal = R() < 0.5f; Color body = metal ? Blue : White, roof = metal ? Blue.Darkened(0.2f) : Tile;
            if (metal) m.Box(t.TranslatedLocal(new(0, 0.5f, 0)), new(0.08f, 1.4f, 0.08f), new("6d7076")); else stone.Box(t.TranslatedLocal(new(0, 0.35f, 0)), new(0.55f, 1.3f, 0.5f), Colors.White, 0.8f);
            m.Box(t.TranslatedLocal(new(0, 1.05f, 0)), new(0.62f, 0.08f, 0.55f), body); foreach (int e in new[] { -1, 1 }) m.Box(t.TranslatedLocal(new(e * 0.27f, 1.32f, 0)), new(0.06f, 0.5f, 0.5f), body); m.Box(t.TranslatedLocal(new(0, 1.32f, 0.22f)), new(0.56f, 0.5f, 0.06f), body);
            m.Box(t.TranslatedLocal(new(0, 1.28f, 0.17f)), new(0.24f, 0.32f, 0.02f), new("c9a040")); m.Box(t.TranslatedLocal(new(0, 1.28f, 0.155f)), new(0.17f, 0.24f, 0.02f), new("7a3428")); m.Box(t.TranslatedLocal(new(0.17f, 1.14f, 0)), new(0.06f, 0.11f, 0.06f), new("d8402c")); // icon and oil lamp
            foreach (int e in new[] { -1, 1 }) m.Quad(t * new Vector3(e * 0.36f, 1.54f, -0.30f), t * new Vector3(e * 0.36f, 1.54f, 0.30f), t * new Vector3(0, 1.78f, -0.30f), t * new Vector3(0, 1.78f, 0.30f), roof, t.Basis * new Vector3(e, 1, 0));
            m.Tri(t * new Vector3(-0.32f, 1.55f, -0.24f), t * new Vector3(0.32f, 1.55f, -0.24f), t * new Vector3(0, 1.76f, -0.24f), default, default, default, body, t.Basis * Vector3.Forward); m.Box(t.TranslatedLocal(new(0, 1.92f, 0)), new(0.03f, 0.28f, 0.03f), new("3a3a3c")); m.Box(t.TranslatedLocal(new(0, 1.96f, 0)), new(0.16f, 0.03f, 0.03f), new("3a3a3c"));
            for (int k = 0; k < 11; k++) { float a = k * 0.571f + 0.1f * R(); Vector3 at = t * new Vector3(Mathf.Cos(a) * 0.95f, 0, Mathf.Sin(a) * 0.95f); at.Y = GroundHeight(at.X, at.Z) + 0.05f; m.Box(new Transform3D(new Basis(Vector3.Up, a * 5), at), new(0.20f, 0.15f, 0.15f), White); } // whitewashed stones around it
            Block(t.TranslatedLocal(new(0, 0.8f, 0)), new BoxShape3D { Size = new(0.4f, 2, 0.4f) }); Hide(t, 0.35f, 2); Claim(t, 1.2f);
        }

        void Chapel(Transform3D t, float size, bool dome)
        {
            t = t.ScaledLocal(Vector3.One * size); var b = t.Basis; const float W = 1.9f, H = 2.7f, D = 3.1f; // stands with its side to the road
            m.Box(t.TranslatedLocal(new(0, H / 2 - 0.6f, 0)), new(D * 2, H + 1.2f, W * 2), White); m.Box(t.TranslatedLocal(new(0, -0.05f, 0)), new(D * 2 + 0.7f, 0.5f, W * 2 + 0.7f), new("cfc9ba"));
            foreach (int e in new[] { -1, 1 }) { tiles.Quad(t * new Vector3(-D - 0.25f, H - 0.05f, e * (W + 0.3f)), t * new Vector3(D + 0.25f, H - 0.05f, e * (W + 0.3f)), t * new Vector3(-D - 0.25f, H + 1.0f, 0), t * new Vector3(D + 0.25f, H + 1.0f, 0), new(0, 1), new(3, 1), new(0, 0), new(3, 0), Colors.White, b * new Vector3(0, 1, e * 0.6f)); m.Tri(t * new Vector3(e * D, H, -W), t * new Vector3(e * D, H, W), t * new Vector3(e * D, H + 0.93f, 0), default, default, default, White, b * new Vector3(e, 0, 0)); }
            m.Cone(t.TranslatedLocal(new(D, 0, 0)), -0.5f, H - 0.4f, 1.15f, 1.15f, 8, White, White); tiles.Cone(t.TranslatedLocal(new(D, 0, 0)), H - 0.4f, H + 0.35f, 1.35f, 0, 8, Colors.White, Colors.White); // apse, to the east as far as the road allows
            m.Box(t.TranslatedLocal(new(-D - 0.02f, 1.0f, 0)), new(0.08f, 2.0f, 0.95f), Blue); foreach (float x in new[] { -1.3f, 1.2f }) foreach (int e in new[] { -1, 1 }) m.Box(t.TranslatedLocal(new(x, 1.65f, e * (W + 0.01f))), new(0.34f, 0.75f, 0.05f), new("39434e"));
            foreach (int e in new[] { -1, 1 }) m.Box(t.TranslatedLocal(new(-D + 0.15f, H + 1.15f, e * 0.42f)), new(0.35f, 1.3f, 0.26f), White); m.Box(t.TranslatedLocal(new(-D + 0.15f, H + 1.85f, 0)), new(0.4f, 0.25f, 1.15f), White); m.Cone(t.TranslatedLocal(new(-D + 0.15f, H + 1.05f, 0)), 0, 0.45f, 0.20f, 0.08f, 6, new("9a7a34"), new("c8a14a")); // bell
            Vector3 cross = new(-D + 0.15f, H + 2.3f, 0);
            if (dome) { m.Cone(t, H + 0.2f, H + 2.1f, 1.15f, 1.15f, 8, White, White); for (int k = 0; k < 8; k++) { float a = Mathf.Tau * (k + 0.5f) / 8; m.Box(t * new Transform3D(new Basis(Vector3.Up, -a), new(Mathf.Cos(a) * 1.07f, H + 1.45f, Mathf.Sin(a) * 1.07f)), new(0.06f, 0.75f, 0.26f), new("39434e")); } tiles.Blob(t.TranslatedLocal(new(0, H + 2.05f, 0)), new(1.30f, 1.0f, 1.30f), 8, 6, 0, 1, Colors.White, Colors.White); cross = new(0, H + 3.35f, 0); }
            m.Box(t.TranslatedLocal(cross), new(0.07f, 0.65f, 0.07f), new("44464a")); m.Box(t.TranslatedLocal(cross + Vector3.Up * 0.08f), new(0.07f, 0.07f, 0.36f), new("44464a"));
            Block(new Transform3D(b.Orthonormalized(), t * new Vector3(0.4f, 1.6f, 0)), new BoxShape3D { Size = new Vector3(D * 2 + 1.6f, 4, W * 2 + 0.3f) * size }); Claim(t, 5.2f * size);
        }

        void Hives(Transform3D t)
        {
            Color[] paint = [new("59bb98"), new("d8d4bd"), new("71a0b1"), new("59bb98"), new("8fbf7a"), new("e0cf80")];
            for (int r = 0; r < 2; r++) for (int c = 0; c < 9; c++)
                {
                    if (R() < 0.1f) continue; Vector3 at = t * new Vector3((c - 4) * 0.95f + 0.1f * R(), 0, r * 1.7f - 0.8f); at.Y = GroundHeight(at.X, at.Z); var h = new Transform3D(t.Basis * Basis.FromEuler(new(0, (R() - 0.5f) * 0.2f, 0)), at); var col = paint[rng.Next(paint.Length)]; bool two = R() < 0.4f;
                    m.Box(h.TranslatedLocal(new(0, 0.12f, 0)), new(0.46f, 0.16f, 0.5f), new("7d766a")); m.Box(h.TranslatedLocal(new(0, 0.34f, 0)), new(0.44f, 0.28f, 0.52f), col); if (two) m.Box(h.TranslatedLocal(new(0, 0.61f, 0)), new(0.44f, 0.24f, 0.52f), paint[rng.Next(paint.Length)]);
                    float top = two ? 0.76f : 0.51f; m.Box(h.TranslatedLocal(new(0, top, 0)), new(0.5f, 0.07f, 0.58f), new("c9ccd0")); m.Box(h.TranslatedLocal(new(0.05f, top + 0.08f, 0.04f)), new(0.2f, 0.11f, 0.17f), new("b3ac9c")); m.Box(h.TranslatedLocal(new(0, 0.23f, -0.262f)), new(0.26f, 0.03f, 0.02f), new("2c2a28"));
                }
            Claim(t, 5);
        }

        void Goat(Transform3D t, bool sheep)
        {
            Color[] coat = sheep ? [new("e6decb"), new("d8ceb8"), new("efe9da")] : [new("3a2c22"), new("6d4a30"), new("d9d0be"), new("8a7a68"), new("1f1c1b")]; var c = coat[rng.Next(coat.Length)]; t = t.ScaledLocal(Vector3.One * (R() < 0.2f ? 0.6f : 0.88f + 0.2f * R())); bool eats = R() < 0.5f;
            m.Box(t.TranslatedLocal(new(0, 0.62f, 0)), new(sheep ? 0.42f : 0.30f, sheep ? 0.44f : 0.36f, 0.92f), c); foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { -0.34f, 0.34f }) m.Box(t.TranslatedLocal(new(s * 0.10f, 0.22f, z)), new(0.07f, 0.46f, 0.08f), sheep ? new("5a4c40") : c.Darkened(0.2f));
            var head = t * new Transform3D(Basis.FromEuler(new(eats ? -1.0f : 0.35f, 0, 0)), new(0, 0.74f, -0.42f)); m.Box(head.TranslatedLocal(new(0, 0, -0.16f)), new(0.14f, 0.17f, 0.36f), c); m.Box(head.TranslatedLocal(new(0, 0.02f, -0.40f)), new(0.13f, 0.15f, 0.24f), sheep ? new("5a4c40") : c.Lightened(0.08f));
            foreach (int s in new[] { -1, 1 }) { m.Box(head.TranslatedLocal(new(s * 0.11f, 0.06f, -0.33f)), new(0.12f, 0.04f, 0.06f), c.Darkened(0.1f)); if (!sheep) m.Box(head * new Transform3D(Basis.FromEuler(new(-0.6f, 0, 0)), new(s * 0.05f, 0.18f, -0.26f)), new(0.03f, 0.24f, 0.04f), new("6e6252")); }
        }
        void Flock(Transform3D t, float wide, int count)
        {
            bool sheep = R() < 0.4f;
            for (int k = 0; k < count; k++) { Vector3 at = t * new Vector3((R() - 0.5f) * wide * 1.7f, 0, (R() - 0.5f) * wide * 1.2f); at.Y = GroundHeight(at.X, at.Z); if (Steep(at)) continue; var g = new Transform3D(new Basis(Vector3.Up, R() * 6.3f), at); Goat(g, R() < 0.12f ? !sheep : sheep); Hide(g, 0.4f, 0.95f); }
            GreekFlags = false; Vector3 man = t * new Vector3(wide * 0.75f, 0, -wide * 0.35f); man.Y = GroundHeight(man.X, man.Z); var stands = new Transform3D(Basis.LookingAt(-t.Basis.Z, Vector3.Up), man); Person(m, stands, new Random(12), false, Act.Look); m.Box(stands.TranslatedLocal(new(0.38f, 0.75f, -0.25f)), new(0.035f, 1.5f, 0.035f), OldWood); // his crook
        }

        // A fold of dry stone with a shed of tin sheets, where shepherds spend the summer.
        void Fold(Transform3D t)
        {
            const int N = 18; const float Wide = 6.5f; Vector3 At(int k, float up, float r = Wide) { float a = Mathf.Tau * k / N; var p = t * new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r * 0.8f); return p with { Y = GroundHeight(p.X, p.Z) + up }; }
            for (int k = 0; k < N; k++)
            {
                if (k == N * 3 / 4) continue; Vector3 a = At(k, -0.4f), b = At(k + 1, -0.4f), c = At(k, 1.05f + 0.15f * R()), d = At(k + 1, 1.12f), ai = At(k, -0.4f, Wide - 0.45f), bi = At(k + 1, -0.4f, Wide - 0.45f), ci = ai with { Y = c.Y }, di = bi with { Y = d.Y }; var o = (a + b) / 2 - t.Origin;
                stone.Quad(a, b, c, d, new(k, 1), new(k + 1, 1), new(k, 0), new(k + 1, 0), Colors.White, o with { Y = 0 }); stone.Quad(ai, bi, ci, di, new(k, 1), new(k + 1, 1), new(k, 0), new(k + 1, 0), Colors.White, -o with { Y = 0 }); stone.Quad(c, d, ci, di, new(k, 0), new(k + 1, 0), new(k, 0.3f), new(k + 1, 0.3f), Colors.White, Vector3.Up);
            }
            var shed = t.TranslatedLocal(new(1.6f, 0, 2.6f)); shed.Origin.Y = GroundHeight(shed.Origin.X, shed.Origin.Z); stone.Box(shed.TranslatedLocal(new(0, 0.9f, 0.9f)), new(5, 2.4f, 0.4f), Colors.White, 0.5f); foreach (int e in new[] { -1, 1 }) stone.Box(shed.TranslatedLocal(new(e * 2.4f, 0.8f, 0)), new(0.4f, 2.2f, 2.2f), Colors.White, 0.5f);
            for (int k = 0; k < 7; k++) m.Quad(shed * new Vector3(-2.8f + k * 0.8f, 1.75f, -1.4f), shed * new Vector3(-2.02f + k * 0.8f, 1.75f, -1.4f), shed * new Vector3(-2.8f + k * 0.8f, 2.25f, 1.3f), shed * new Vector3(-2.02f + k * 0.8f, 2.25f, 1.3f), k % 3 == 1 ? Rust : new("a9adb0"), shed.Basis * new Vector3(0, 1, -0.2f));
            m.Box(shed.TranslatedLocal(new(0, 1.72f, -1.35f)), new(5.4f, 0.12f, 0.12f), OldWood); Claim(t, 8); Hide(t, 6.4f, 1.1f); Hide(shed, 2.6f, 2.3f); Flock(t, 5, 9); Block(t.TranslatedLocal(new(0, 0.5f, 0)), new CylinderShape3D { Radius = Wide * 0.85f, Height = 2.4f });
        }

        // An abandoned bauxite works: a loading bunker on legs, a leaning conveyor, heaps of red ore, a rusty wagon.
        void Mine(Transform3D t)
        {
            var concrete = new Color("a8a096"); foreach (int e in new[] { -1, 1 }) foreach (float z in new[] { -1.6f, 1.6f }) m.Box(t.TranslatedLocal(new(e * 1.9f, 1.4f, z)), new(0.5f, 4.4f, 0.5f), concrete);
            m.Box(t.TranslatedLocal(new(0, 5.0f, 0)), new(4.8f, 2.8f, 4.2f), concrete.Darkened(0.05f)); m.Box(t.TranslatedLocal(new(0, 6.5f, 0)), new(5.1f, 0.25f, 4.5f), Rust); m.Cone(t.TranslatedLocal(new(0, 2.4f, 0)), 0, 1.2f, 0.6f, 1.6f, 6, Rust, Rust.Lightened(0.15f));
            Vector3 low = new(12, 0.6f, 1.2f), high = new(2.2f, 7.2f, 0); var way = high - low; var belt = t * new Transform3D(Basis.LookingAt(way, Vector3.Up), (low + high) / 2); m.Box(belt, new(1.0f, 0.35f, way.Length()), Rust); foreach (int e in new[] { -1, 1 }) m.Box(belt.TranslatedLocal(new(e * 0.5f, 0.35f, 0)), new(0.08f, 0.45f, way.Length()), Rust.Darkened(0.25f)); foreach (float u in new[] { 0.3f, 0.65f }) { var p = low + way * u; m.Box(t.TranslatedLocal(p with { Y = p.Y / 2 - 0.4f }), new(0.22f, p.Y + 0.8f, 0.22f), Rust.Darkened(0.2f)); }
            foreach (var (x, z, h) in new[] { (12.5f, 2f, 2.6f), (8.5f, 5.5f, 3.4f), (-6f, 3.2f, 2.2f) }) { var c = t.TranslatedLocal(new(x, 0, z)); c.Origin.Y = GroundHeight(c.Origin.X, c.Origin.Z); m.Cone(c, -1, h, h * 1.7f, 0.2f, 9, new("8e4429"), new("c06f48")); }
            var cart = t.TranslatedLocal(new(-4.5f, 0.75f, -2.4f)); m.Box(cart, new(2.2f, 0.9f, 1.3f), Rust); m.Box(cart.TranslatedLocal(new(0, 0.46f, 0)), new(1.9f, 0.05f, 1.0f), new("7e3a26")); foreach (int e in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Box(cart.TranslatedLocal(new(e * 0.7f, -0.55f, z * 0.5f)), new(0.4f, 0.4f, 0.1f), new("3c3532"));
            var mouth = t.TranslatedLocal(new(-7.5f, 0, 6.2f)); mouth.Origin.Y = GroundHeight(mouth.Origin.X, mouth.Origin.Z); m.Cone(mouth.TranslatedLocal(new(0, 0, 3.4f)), -1, 5.4f, 6.4f, 1.6f, 9, new("7d4a38"), new("b27a5e")); // the way into the mountain
            m.Box(mouth.TranslatedLocal(new(0, 1.6f, -2.2f)), new(4.6f, 4.2f, 1.2f), concrete); m.Box(mouth.TranslatedLocal(new(0, 1.3f, -2.82f)), new(3.0f, 3.0f, 0.05f), new("0c0a0a")); foreach (float z in new[] { 0f, 1, 2 }) m.Box(mouth * new Transform3D(Basis.FromEuler(new(0.25f, 0.5f, 0)), new(1.2f + z * 0.55f, 2.35f + z * 0.32f, -3.2f - z * 0.95f)), new(0.62f, 0.62f, 1.1f), new("d8b02c")); // its yellow air hose
            Block(mouth.TranslatedLocal(new(0, 1.6f, 0)), new BoxShape3D { Size = new(5, 5, 6) });
            Block(t.TranslatedLocal(new(0, 3, 0)), new BoxShape3D { Size = new(5, 8, 4.4f) }); Claim(t, 9); Hide(t, 3.4f, 7);
        }

        // What is left of a small temple: a floor of marble, three columns up, the rest in pieces around it.
        void Ruin(Transform3D t)
        {
            for (int k = 0; k < 3; k++) m.Box(t.TranslatedLocal(new(0, -0.35f + k * 0.28f, 0)), new(12.5f - k * 0.7f, 0.9f, 7.5f - k * 0.7f), Marble.Darkened(0.12f - 0.05f * k));
            void Drum(Transform3D q, float r, float h) => m.Cone(q, 0, h, r, r * 0.95f, 10, Marble.Darkened(0.16f), Marble);
            foreach (var (x, high) in new[] { (-4.6f, 5), (-2.6f, 5), (-0.6f, 5), (1.4f, 2), (3.4f, 1), (5.0f, 3) })
            {
                for (int k = 0; k < high; k++) Drum(t.TranslatedLocal(new(x + 0.03f * R(), 0.6f + k * 0.92f, -2.6f)), 0.46f - 0.018f * k, 0.90f);
                if (high == 5) { m.Cone(t.TranslatedLocal(new(x, 5.2f, -2.6f)), 0, 0.28f, 0.40f, 0.62f, 10, Marble, Marble); m.Box(t.TranslatedLocal(new(x, 5.58f, -2.6f)), new(1.25f, 0.24f, 1.25f), Marble); }
                Block(t.TranslatedLocal(new(x, 1.5f, -2.6f)), new CylinderShape3D { Radius = 0.5f, Height = 4 });
            }
            m.Box(t.TranslatedLocal(new(-3.6f, 6.0f, -2.6f)), new(3.3f, 0.6f, 0.9f), Marble.Darkened(0.05f));
            for (int k = 0; k < 9; k++) { Vector3 at = t * new Vector3((R() - 0.5f) * 13, 0, 4.4f + 2.4f * R()); at.Y = GroundHeight(at.X, at.Z) + 0.42f; Drum(new Transform3D(Basis.FromEuler(new(Mathf.Pi / 2, R() * 6, 0)), at), 0.44f, 0.85f); }
            Claim(t, 8); for (int k = -1; k < 2; k++) Hide(t.TranslatedLocal(new(k * 3.4f, 0, -2.6f)), 1.6f, k < 0 ? 6.3f : 2);
        }

        // A spring by the road with a trough, in the shade of a plane tree.
        void Trough(Transform3D t)
        {
            stone.Box(t.TranslatedLocal(new(0, 0.9f, 0.4f)), new(2.8f, 2.6f, 0.6f), Colors.White, 0.5f); m.Box(t.TranslatedLocal(new(0, 2.25f, 0.4f)), new(3.0f, 0.14f, 0.8f), Marble); m.Box(t.TranslatedLocal(new(0, 1.55f, 0.09f)), new(0.7f, 0.45f, 0.04f), Marble); m.Box(t.TranslatedLocal(new(0, 0.95f, -0.05f)), new(0.06f, 0.06f, 0.4f), new("7a7c80"));
            stone.Box(t.TranslatedLocal(new(0, 0.2f, -0.45f)), new(2.8f, 0.7f, 1.0f), Colors.White, 0.5f); m.Box(t.TranslatedLocal(new(0, 0.56f, -0.45f)), new(2.4f, 0.03f, 0.62f), new("4f8896")); Block(t.TranslatedLocal(new(0, 1, 0)), new BoxShape3D { Size = new(3, 2.6f, 1.9f) }); Claim(t, 2.4f); Hide(t, 1.4f, 2.4f);
            var tree = t.TranslatedLocal(new(3.6f, 0, 2.2f)); tree.Origin.Y = GroundHeight(tree.Origin.X, tree.Origin.Z); Plane(tree);
        }
        void Plane(Transform3D t)
        {
            Color bark = new("8a8470"), lit = new("cfc8b0"), lo = new("3f6a2c"), hi = new("8fb452"); m.Cone(t, -0.6f, 4.2f, 0.75f, 0.45f, 7, bark, lit);
            foreach (float a in new[] { 0.4f, 1.9f, 3.4f, 5.0f }) { m.Cone(t.TranslatedLocal(new(0, 3.8f, 0)) * new Transform3D(Basis.FromEuler(new(Mathf.Sin(a) * 0.8f, 0, -Mathf.Cos(a) * 0.8f)), Vector3.Zero), 0, 4.4f, 0.30f, 0.12f, 5, bark, lit); m.Blob(t.TranslatedLocal(new(Mathf.Cos(a) * 3.2f, 7.4f + 0.7f * Mathf.Sin(a * 3), Mathf.Sin(a) * 3.2f)), new(3.0f, 2.2f, 3.0f), 7, 4, 0.4f, (int)(a * 10), lo, hi); }
            m.Blob(t.TranslatedLocal(new(0, 9.4f, 0)), new(3.4f, 2.5f, 3.4f), 8, 5, 0.4f, 5, lo, hi); Block(t.TranslatedLocal(new(0, 2, 0)), new CylinderShape3D { Radius = 0.7f, Height = 6 }); _screens.Add(new(t.Origin, 5, 5, 12)); Claim(t, 2);
        }

        // Where people come to spend the day: their cars, a tent, a parasol and a fire for the meat.
        void Camp(Transform3D t)
        {
            Color[] paint = [new("e9e6dc"), new("b8322a"), new("3c5f94"), new("d2b04a"), new("7d8a6a"), new("8f9aa6"), new("d8cdb4"), new("2f4f4a")]; int cars = 3 + rng.Next(3);
            for (int k = 0; k < cars; k++)
            {
                Vector3 at = t * new Vector3((k - cars / 2f) * 2.7f + 0.8f, 0, 2.6f + 0.7f * R()); at.Y = GroundHeight(at.X, at.Z); Vector3 ahead = -t.Basis.Z.Rotated(Vector3.Up, (R() - 0.5f) * 0.3f), right = ahead.Cross(Vector3.Up); // each stands on the slope as it is
                ahead.Y = (GroundHeight(at.X + ahead.X * 1.3f, at.Z + ahead.Z * 1.3f) - GroundHeight(at.X - ahead.X * 1.3f, at.Z - ahead.Z * 1.3f)) / 2.6f; Parked(new Transform3D(Basis.LookingAt(ahead, Vector3.Up), at), paint[rng.Next(paint.Length)], R() < 0.4f);
            }
            var tent = t.TranslatedLocal(new(-5.2f, 0, -0.6f)); tent.Origin.Y = GroundHeight(tent.Origin.X, tent.Origin.Z); var canvas = R() < 0.5f ? new Color("d08a35") : new Color("4c7a9c");
            foreach (int e in new[] { -1, 1 }) m.Quad(tent * new Vector3(e * 1.2f, 0, -1.3f), tent * new Vector3(e * 1.2f, 0, 1.3f), tent * new Vector3(0, 1.35f, -1.3f), tent * new Vector3(0, 1.35f, 1.3f), canvas, tent.Basis * new Vector3(e, 1, 0)); m.Tri(tent * new Vector3(-1.2f, 0, 1.3f), tent * new Vector3(1.2f, 0, 1.3f), tent * new Vector3(0, 1.35f, 1.3f), default, default, default, canvas.Darkened(0.2f), tent.Basis * Vector3.Back); m.Tri(tent * new Vector3(-1.2f, 0, -1.3f), tent * new Vector3(1.2f, 0, -1.3f), tent * new Vector3(0, 1.35f, -1.3f), default, default, default, canvas.Darkened(0.45f), tent.Basis * Vector3.Forward);
            foreach (var (x, a, b) in new[] { (-1.6f, new Color("d8402c"), White), (2.4f, new Color("2f6fb4"), White) })
            {
                var p = t.TranslatedLocal(new(x, 0, -1.4f)); p.Origin.Y = GroundHeight(p.Origin.X, p.Origin.Z); m.Box(p.TranslatedLocal(new(0, 1.05f, 0)), new(0.05f, 2.1f, 0.05f), White); for (int k = 0; k < 8; k++) { Vector3 q0 = new(Mathf.Cos(k * Mathf.Pi / 4) * 1.15f, 1.85f, Mathf.Sin(k * Mathf.Pi / 4) * 1.15f), q1 = new(Mathf.Cos((k + 1) * Mathf.Pi / 4) * 1.15f, 1.85f, Mathf.Sin((k + 1) * Mathf.Pi / 4) * 1.15f), tip = new(0, 2.25f, 0); foreach (int f in new[] { -1, 1 }) m.Tri(p * q0, p * q1, p * tip, default, default, default, (k % 2 == 0 ? a : b).Darkened(f < 0 ? 0.35f : 0), Vector3.Up * f); }
                m.Box(p.TranslatedLocal(new(0.7f, 0.36f, 0)), new(0.8f, 0.06f, 0.6f), White); foreach (int e in new[] { -1, 1 }) m.Box(p.TranslatedLocal(new(0.7f + e * 0.3f, 0.17f, 0)), new(0.05f, 0.36f, 0.5f), new("8a9098")); _screens.Add(new(p.Origin, 1.1f, 1.7f, 2.3f));
            }
            var grill = t.TranslatedLocal(new(0.5f, 0, -0.4f)); grill.Origin.Y = GroundHeight(grill.Origin.X, grill.Origin.Z); m.Box(grill.TranslatedLocal(new(0, 0.62f, 0)), new(0.9f, 0.16f, 0.4f), new("2b2b2d")); m.Box(grill.TranslatedLocal(new(0, 0.71f, 0)), new(0.8f, 0.04f, 0.3f), new("a8502c")); foreach (int e in new[] { -1, 1 }) m.Box(grill.TranslatedLocal(new(e * 0.38f, 0.28f, 0)), new(0.04f, 0.6f, 0.3f), new("2b2b2d"));
            Claim(t, 6.2f);
        }
        void Parked(Transform3D t, Color c, bool pickup)
        {
            Color glass = new("2c3742"), black = new("1f2022"); float half = 0.8f, back = pickup ? 0.25f : 1.35f, front = -0.85f;
            m.Box(t.TranslatedLocal(new(0, 0.62f, 0)), new(half * 2, 0.52f, 3.9f), c); m.Box(t.TranslatedLocal(new(0, 0.42f, 0)), new(half * 2 + 0.03f, 0.12f, 4.02f), new("4c4f54"));
            Vector3 V(float x, float y, float z) => t * new Vector3(x, y, z); float s = 0.62f;
            m.Quad(V(-half, 0.88f, front), V(half, 0.88f, front), V(-s, 1.40f, front + 0.5f), V(s, 1.40f, front + 0.5f), glass, t.Basis * new Vector3(0, 0.6f, -1)); m.Quad(V(-half, 0.88f, back), V(half, 0.88f, back), V(-s, 1.40f, back - 0.35f), V(s, 1.40f, back - 0.35f), glass, t.Basis * new Vector3(0, 0.6f, 1)); m.Quad(V(-s, 1.41f, front + 0.5f), V(s, 1.41f, front + 0.5f), V(-s, 1.41f, back - 0.35f), V(s, 1.41f, back - 0.35f), c, Vector3.Up);
            foreach (int e in new[] { -1, 1 }) { m.Quad(V(e * half, 0.88f, front), V(e * half, 0.88f, back), V(e * s, 1.40f, front + 0.5f), V(e * s, 1.40f, back - 0.35f), glass, t.Basis * new Vector3(e, 0.4f, 0)); foreach (float z in new[] { -1.22f, 1.22f }) { m.Cone(t * new Transform3D(Basis.FromEuler(new(0, 0, Mathf.Pi / 2)), new(e * 0.72f + 0.09f, 0.30f, z)), 0, 0.18f, 0.30f, 0.30f, 9, black, black); m.Box(t.TranslatedLocal(new(e * 0.82f, 0.30f, z)), new(0.02f, 0.26f, 0.26f), new("9da1a6")); } m.Box(t.TranslatedLocal(new(e * 0.58f, 0.68f, -1.96f)), new(0.28f, 0.16f, 0.03f), new("f0ecd8")); m.Box(t.TranslatedLocal(new(e * 0.62f, 0.68f, 1.96f)), new(0.24f, 0.15f, 0.03f), new("a82a22")); }
            if (pickup) m.Box(t.TranslatedLocal(new(0, 0.885f, 1.12f)), new(half * 2 - 0.2f, 0.02f, 1.5f), black);
            Block(t.TranslatedLocal(new(0, 0.7f, 0)), new BoxShape3D { Size = new(1.65f, 1.3f, 4.0f) }); Hide(t.TranslatedLocal(new(0, 0, -1)), 0.9f, 1.0f); Hide(t.TranslatedLocal(new(0, 0, 0.7f)), 0.95f, 1.45f);
        }

        // What the stage file asks for.
        for (int i = 1; i < Route.Count; i++)
        {
            var piece = Route.Piece[i]; if (piece.Landmark == "none" || Route.Piece[i - 1] == piece) continue;
            int end = i; while (end + 1 < Route.Count && Route.Piece[end + 1] == piece) end++;
            var (gap, radius, level) = piece.Landmark switch { "shrine" => (1.7f, 0.5f, 0.5f), "chapel" => (5f, 4.6f, 2.6f), "church" => (3.5f, 6.5f, 3.5f), "hives" => (4f, 4.4f, 2.4f), "flock" => (4.5f, 7f, 6f), "fold" => (6f, 7f, 3.2f), "mine" => (6f, 8f, 5f), "ruin" => (5f, 7f, 2.6f), "trough" => (1.6f, 1.6f, 1.2f), "camp" => (3.2f, 5.6f, 2.6f), _ => throw new InvalidDataException($"Unknown landmark {piece.Landmark}") };
            if (!Site(Math.Max(4, i - 45), Math.Min(Route.Count - 5, end + 45), gap, radius, level, out var t, out _)) { Homeless.Add($"{piece.Landmark} at {Route.At(i):F0} m"); continue; }
            switch (piece.Landmark)
            {
                case "shrine": Shrine(t); break; case "chapel": Chapel(t, 1, false); break; case "church": Chapel(t.TranslatedLocal(Vector3.Up * 0.3f), 1.5f, true); break; case "hives": Hives(t); break; case "flock": Claim(t, 3); Flock(t, 8, 20); break;
                case "fold": Fold(t); break; case "mine": Mine(t); break; case "ruin": Ruin(t); break; case "trough": Trough(t); break; case "camp": Camp(t); break;
            }
        }

        // Wire fences on wooden posts, along pastures and groves.
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3? last = null;
            for (int i = Route.StartIndex + 12; i < Route.FinishIndex - 12; i += 2)
            {
                var at = Foot(i, s * (Half(i) + 4.0f)); var (n, d) = Land.Nearest(at.X, at.Z);
                bool here = Route.Piece[i].Look is "bare" or "olive" or "pine" && !Route.Piece[i].Cliff && StageLand.Noise(i * 0.012f + 40 * s, 8.5f) > 0.56f && Land.Edge(i, s) is "none" or "ditch" && d > Half(n) + 3.6f && !Steep(at) && !Taken(at) && !Route.Fords.Any(f => Math.Abs(f.Index - i) < 12) && Mathf.Abs(at.Y - Route.Pos[i].Y) < 1.6f && MathF.Abs(Route.Curve[i]) < 1 / 45f && !Route.File.Splits.Any(q => Mathf.Abs(Route.At(i) - q) < 24);
                if (!here) { last = null; continue; }
                m.Box(new Transform3D(Basis.FromEuler(new((R() - 0.5f) * 0.16f, R() * 3, (R() - 0.5f) * 0.16f)), at + Vector3.Up * 0.45f), new(0.09f, 1.35f, 0.09f), OldWood);
                if (last is { } from) foreach (float up in new[] { 0.35f, 0.65f, 0.95f }) { Vector3 a = from + Vector3.Up * up, b = at + Vector3.Up * up, o = Vector3.Up * 0.012f; foreach (int f in new[] { -1, 1 }) m.Quad(a - o, b - o, a + o, b + o, new Color("8d9094"), Out(i, f)); }
                last = at;
            }
        }
        AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Plain) }); if (stone.Count > 0) AddChild(new MeshInstance3D { Mesh = stone.Mesh(Textures.Named(WallTexture)) }); if (tiles.Count > 0) AddChild(new MeshInstance3D { Mesh = tiles.Mesh(Textures.Named("roof")) });
    }

    /// <summary>Red and white tape on sticks round the outside of the slowest bends: the marshals' way of telling people where not to stand.</summary>
    void BuildTape()
    {
        var m = new MeshBuffer();
        foreach (var note in Route.Notes)
        {
            if (note.Severity > 1 || !Route.Loose[Route.IndexAt(note.At)]) continue;
            int from = Route.IndexAt(note.At) - 1, to = Route.IndexAt(note.At + note.Length) + 2, s = note.Right ? -1 : 1; Vector3? last = null;
            for (int i = from; i <= to; i += 2)
            {
                var foot = Foot(i, s * (Half(i) + (Land.Edge(i, s) == "rocks" ? 2.6f : 2.0f))); if (Route.Bridge[i] > 0 || Mathf.Abs(foot.Y - Route.Pos[i].Y) > 1.3f || Route.Fords.Any(f => Math.Abs(f.Index - i) < 4) || Taken(foot)) { last = null; continue; }
                m.Box(new Transform3D(Basis.Identity, foot + Vector3.Up * 0.45f), new(0.05f, 1.2f, 0.05f), OldWood);
                if (last is { } a0)
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 At(float u) => a0.Lerp(foot, u) + Vector3.Up * (0.95f - 0.5f * u * (1 - u)); Vector3 a = At(k / 8f), b = At((k + 1) / 8f), o = Vector3.Up * 0.04f; foreach (int f in new[] { -1, 1 }) m.Quad(a - o, b - o, a + o, b + o, k % 2 == 0 ? new Color("d8302a") : Colors.White, Out(i, f));
                    }
                last = foot;
            }
        }
        if (m.Count > 0) AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Plain), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
