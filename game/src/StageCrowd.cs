using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Where the spectators stand. How they look is in People, how they are drawn in CrowdView, and who moves in RoadCrowd.</summary>
public partial class StageWorld
{
    public static readonly string[] CrowdLevels = ["None", "Few", "Medium", "High", "Group B"];
    static readonly float[] CrowdSize = [0, 1, 4.5f, 9, 15];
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

    /// <summary>Puts spectators along the stage. Can be called again at any time to change how many there are.</summary>
    public void BuildCrowd(int level)
    {
        Crowd = Math.Clamp(level, 0, CrowdLevels.Length - 1);
        _crowd?.QueueFree(); _crowd = null; Standing.Clear(); People = 0;
        float size = CrowdSize[Crowd]; bool groupB = Crowd == 4;
        Daring = null;
        if (size == 0) return;
        AddChild(_crowd = new Node3D { Name = "Crowd" }); ClearPeople();
        var rng = new Random(33); float R() => (float)rng.NextDouble();         var used = new HashSet<(int, int)>();

        bool Place(int i, int s, float off, int[]? who = null)
        {
            i = Math.Clamp(i, 3, Route.Count - 4);
            string edge = Land.Edge(i, s); if (edge == "bridge" || Route.Bridge[i + 3] > 0 || Route.Bridge[i - 3] > 0) return false;
            if (edge == "ditch") off = Mathf.Max(off, 3.5f); else if (edge == "bank") off = Mathf.Max(off, 3.9f); // on top, with the best view
            var p = Foot(i, s * (Half(i) + off)); p.X += (R() - 0.5f) * 1.4f; p.Z += (R() - 0.5f) * 1.4f; p.Y = GroundHeight(p.X, p.Z);
            var (n, d) = Land.Nearest(p.X, p.Z);
            // Firm, fairly level ground, clear of the road, of houses and of each other, and not too far below or above to see.
            if (Route.Side(n, p.X, p.Z) * Route.Curve[n] > 0.5f) return false; // too deep inside a hairpin, where the ground is a jumble
            if (d < Half(n) + 2.5f || Steep(p, groupB ? 0.45f : 0.30f) || Mathf.Abs(p.Y - P(n, 0).Y) > 5 || EndOfWall(p) || Land.HasSea && p.Y < Land.Sea + 1.8f) return false;
            if (_taken.Any(q => q.at.DistanceTo(new(p.X, p.Z)) < q.radius - 0.9f) || Land.Rivers.Any(r => r.To(p.X, p.Z).distance < r.HalfWidth + 2)) return false;
            if (!used.Add((Mathf.RoundToInt(p.X / 0.62f), Mathf.RoundToInt(p.Z / 0.62f)))) return false;
            // They look at the car coming: toward the road, turned a little back along it.
            Vector3 view = -Out(n, s) - new Vector3(Route.Dir[n].X, 0, Route.Dir[n].Y) * (0.2f + 0.9f * R());
            var t = new Transform3D(Basis.LookingAt(view, Vector3.Up).Rotated(Vector3.Up, (R() - 0.5f) * 0.5f), p); 
            int seed = rng.Next(); uint dice = (uint)(seed * 2654435761L); var choice = who ?? (groupB && dice % 100 < 40 ? _people.Cheering : _people.Any); // in the eighties hardly anybody stood there with folded arms
            float large = 0.95f + 0.10f * (seed % 997 / 997f); AddPerson(t.ScaledLocal(new(large, large, large)), choice[(int)(dice / 101 % choice.Length)], seed); Standing.Add(p); People++;
            return true;
        }
        void One(int i, int s, float off, int[] who) { for (int tries = 0; tries < 6; tries++) if (Place(i + rng.Next(-3, 4), s, off + 0.5f * tries, who)) return; }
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

        if (groupB) // and hardly a stretch without people: they line the road, thickest before and after the bends
            for (int i = Route.StartIndex + 10; i < Route.FinishIndex; i += 4)
            {
                float draw = 0.35f + 1.1f * Mathf.Clamp(Enumerable.Range(-6, 13).Max(k => Mathf.Abs(Route.Curve[Math.Clamp(i + k * 2, 0, Route.Count - 1)])) * 22, 0, 1); foreach (int s in new[] { -1, 1 }) if (StageLand.Noise(i * 0.045f, 11.5f + 30 * s) > 0.24f) { Group(i, s, 5.5f * draw, 2.6f, 1.3f, 2); Group(i, s, 2.5f * draw, 3.8f, 3, 2); }
            }

        // Those who work here: marshals and the press at the best bends, television at the start, at the finish and now and then between them.
        foreach (int i in new[] { Route.StartIndex + 4, Route.FinishIndex + 3 }) { One(i, 1, 2.7f, _people.Crew); One(i, -1, 2.7f, _people.Marshals); One(i, 1, 2.8f, _people.Press); }
        foreach (var note in Route.Notes)
        {
            if (note.Severity > 3) continue; int inside = note.Right ? 1 : -1, at = Route.IndexAt(note.At + note.Length * 0.4f);
            if (R() < 0.7f) One(Route.IndexAt(note.At) - 5, -inside, 2.8f, _people.Marshals); int press = (int)(R() * (note.Severity <= 1 ? 3 : 2) * Mathf.Min(more, 2)); for (int k = 0; k < press; k++) One(at + 3, inside, 2.7f, _people.Press); if (note.Severity <= 1 && R() < 0.45f) One(at + 6, inside, 3.2f, _people.Crew);
        }

        _crowd.AddChild(Daring = new RoadCrowd(this, OnRoad, Coast || Greece, groupB)); // without anyone in the road, too: it is also what wakes those beside it
        AddFlashes(_crowd); AddFires(_crowd); ShowCrowd();
    }
}
