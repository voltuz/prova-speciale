using Godot;
using RallySim;

namespace RallyGame;

/// <summary>What tells the driver how fast the car is: marker posts at an even distance, and the sound of everything it goes past.</summary>
public partial class StageWorld
{
    /// <summary>White posts with a black band and a reflector, as along every Italian road without a barrier. They bend away, so they have no shape to hit.</summary>
    void BuildMarkers()
    {
        var m = new MeshBuffer(); Color white = new("eceae2"), black = new("1b1c20"); const int Apart = 11; // samples: 22 m
        for (int i = Route.StartIndex + 4; i < Route.FinishIndex + 30 && i < Route.Count - 4; i += Apart)
            foreach (int s in new[] { -1, 1 })
            {
                if (Route.Loose[i] || Route.Bridge[i] > 0 || Land.Edge(i, s) is not ("none" or "ditch") || Route.Piece[i].Look is "village" or "harbour") continue;
                var foot = Foot(i, s * (Half(i) + 0.62f)); if (Mathf.Abs(foot.Y - Route.Pos[i].Y) > 0.6f || Occupied(foot) || EndOfWall(foot) || Route.File.Splits.Any(q => Mathf.Abs(Route.At(i) - q) < 3)) continue;
                var t = new Transform3D(Along(i), foot); m.Box(t.TranslatedLocal(new(0, 0.40f, 0)), new(0.11f, 0.95f, 0.05f), white); m.Box(t.TranslatedLocal(new(0, 0.72f, 0)), new(0.115f, 0.17f, 0.055f), black);
                m.Box(t.TranslatedLocal(new(0, 0.72f, 0.03f)), new(0.05f, 0.11f, 0.01f), s > 0 ? new Color("ff5a3a") : new Color("f4f4ee")); // red on the right, white on the left
                _passed.Add((new(foot.X, foot.Z), 0.34f));
            }
        if (m.Count > 0) AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Plain), VisibilityRangeEnd = 0 });
    }

    /// <summary>Things that swish when the car goes past, and how much.</summary>
    readonly List<(Vector2 at, float size)> _passed = []; Dictionary<(int, int), (Vector2 at, float size)[]>? _passedAt; const float PassCell = 10;

    public override void Passing(Vector3 from, Vector3 to, Action<float, float> tell)
    {
        if (_passedAt == null)
        {
            // Trees and signs hide things from cameramen too, and houses take up room: both lists know where they stand.
            var all = _passed.Concat(_screens.Where(s => s.High > 1.6f && s.Radius > 0.25f && s.Low < 5).Select(s => (new Vector2(s.Foot.X, s.Foot.Z), Mathf.Clamp(0.25f + 0.2f * s.Radius, 0.3f, 0.8f)))).Concat(_taken.Where(t => t.radius > 3).Select(t => (t.at, 1f)));
            _passedAt = all.GroupBy(p => (Mathf.FloorToInt(p.Item1.X / PassCell), Mathf.FloorToInt(p.Item1.Y / PassCell))).ToDictionary(g => g.Key, g => g.ToArray());
        }
        Vector2 a = new(from.X, from.Z), way = new Vector2(to.X, to.Z) - a; float length = way.Length(); if (length < 0.01f) return; way /= length; Vector2 right = new(-way.Y, way.X);
        int cx = Mathf.FloorToInt(a.X / PassCell), cz = Mathf.FloorToInt(a.Y / PassCell); float left = 0, other = 0;
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int z = cz - 1; z <= cz + 1; z++)
                if (_passedAt.TryGetValue((x, z), out var some))
                    foreach (var (at, size) in some)
                    {
                        float ahead = (at - a).Dot(way); if (ahead < 0 || ahead >= length) continue;
                        float side = (at - a).Dot(right), near = Mathf.Clamp(1 - (Mathf.Abs(side) - 1.6f) / 6.5f, 0, 1); if (side < 0) left = Mathf.Max(left, size * near); else other = Mathf.Max(other, size * near);
                    }
        if (left > 0.05f) tell(left, -1); if (other > 0.05f) tell(other, 1);
    }

    int _besideHint = -1;
    public override (float Left, float Right) WallsBeside(Vector3 at)
    {
        int i = _besideHint = Route.Nearest(at.X, at.Z, _besideHint); float side = Route.Side(i, at.X, at.Z);
        float One(int s)
        {
            float hard = Land.Edge(i, s) switch { "wall" or "bridge" => 1, "bank" => 0.8f, "rail" => 0.45f, "blocks" or "rocks" => 0.4f, _ => 0 }; if (Route.Piece[i].Cliff && Route.Piece[i].Rise == (s < 0 ? "L" : "R")) hard = Mathf.Max(hard, 0.7f); if (Route.Piece[i].Look is "village") hard = Mathf.Max(hard, 0.6f);
            return hard * Mathf.Clamp(1.4f - (Half(i) - s * side) / 5, 0, 1);
        }
        return (One(-1), One(1));
    }
}
