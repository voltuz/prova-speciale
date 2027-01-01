using System.Collections.Concurrent;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The spectators who move. Some stand in the road, watch the car come and run off before it arrives: each judges the time left until the car is there against
/// the time it takes to get clear, plus a personal safety margin. In the days of Group B whole walls of people stood like that and opened in front of the car.
/// Those beside the road are part of the landscape until a car leaves the road toward them; then they wake up and run like the others. Nobody runs blindly:
/// they only take ground a person can run over, never far from the road, to a place the car isn't heading for, which may be the road itself once the car has
/// left it. Whoever stands behind a wall or a rail stays there calmly, as the car can't get at them. When a car has crashed or stands beside the road, people keep
/// some metres away from it and leave its way back to the road free. Nobody can ever be hit: as a last resort someone still in the way is moved clear of the car, which looks like a jump and should not normally happen.
/// </summary>
public partial class RoadCrowd(StageWorld world, int level, bool summer, bool groupB) : Node3D
{
    public static readonly string[] Levels = ["None", "Few", "Normal", "Many"];
    static readonly int[] HowMany = [0, 9, 20, 42]; // per stage, whatever the size of the crowd beside the road

    internal enum Mood { Watching, Running, Leaping, Cheering, Strolling }

    public sealed class Runner
    {
        internal Mood Mood; internal MeshInstance3D? Body; internal ArrayMesh[] Frames = []; internal bool Settled; internal float Large = 1; internal StageWorld.Person Person = null!;
        internal Vector3 Home, Safe, At; internal int Index; internal float Speed, Nerve, Early = 1.7f, Yaw, Facing = float.NaN, Clock, Lift, Thought; internal bool Returns, Flees, Calm; internal int Seed; internal Vector3 Refuge;
        /// <summary>The corners of the way they came, to walk back the same way.</summary>
        internal readonly List<Vector3> Trail = [];
        /// <summary>How far from the road and how far above or below it they stand by themselves. They may not get much further than that.</summary>
        internal float Out, Up;
        /// <summary>For the automatic check: smallest gap to the car's body, and seconds left when the runner had cleared the road.</summary>
        public float Closest = 99, Spare = 99; public bool Ran, Leapt, Passed;
        /// <summary>Largest sudden move, in metres beyond what running explains: the player sees it as teleporting.</summary>
        public float Jump;
        /// <summary>Also for the check: how far beside the road they got, how far above or below it, and the steepest ground they ran over.</summary>
        public float Far, High, Steep;
        /// <summary>Further out, higher or lower than a sensible person would go.</summary>
        public bool TooFar => Far > Mathf.Max(8, Out + 4) || High > Mathf.Max(2.8f, Up + 1.6f);
        public float At_m;
        public Vector3 Where => At;
        /// <summary>Where they stand once the car is coming.</summary>
        public Vector3 Rest => Refuge;
        /// <summary>Where they stand until then.</summary>
        public Vector3 Waits => Home;
        /// <summary>One of those beside the road who have woken up.</summary>
        public bool Bystander { get; internal set; }

    }

    public readonly List<Runner> Runners = [];
    const float CarHalfWidth = 0.95f, CarFront = 2.3f, CarBack = 1.7f, Clear = 0.45f; // the car's body around its centre, and the least gap to it
    const float Wide = CarHalfWidth + Clear + 0.45f, Sprint = 1.45f;
    int _hint = -1;

    // --- The ground as someone on foot sees it ---

    /// <summary>One square of ground: its height, how far that is above the edge of the road, how far beside the road it lies, and behind which wall, if any.</summary>
    readonly record struct Ground(float Y, float Up, float Out, int Zone, bool Shut);
    const float Cell = 0.7f; readonly ConcurrentDictionary<(int, int), Ground> _ground = new();

    Ground GroundAt(float x, float z) => _ground.GetOrAdd((Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), q =>
    {
        float px = (q.Item1 + 0.5f) * Cell, pz = (q.Item2 + 0.5f) * Cell; var route = world.Route; var (i, _) = world.Land.Nearest(px, pz); float side = route.Side(i, px, pz), half = route.Width[i] / 2, beyond = Mathf.Abs(side) - half;
        float y = world.GroundHeight(px, pz); int s = side < 0 ? -1 : 1, zone = 0; bool shut = beyond > -0.2f && (world.Occupied(new(px, y, pz)) || world.Wet(y) || world.Land.Rivers.Any(r => r.To(px, pz).distance < r.HalfWidth + 1)) || beyond > 0 && route.Bridge[i] > 0;
        if (beyond > 0) for (int k = i - 1; k <= i; k++) if (world.Walls!.At(k, s) is { } w && Mathf.Max(w.Up, w.Up1) > 0.3f) { float off = (w.Off + w.Off1) / 2, thick = Barriers.Size(w.Kind).Thick; if (beyond > off + thick + 0.1f) zone = s < 0 ? 1 : 2; else if (beyond > off - 0.35f) shut = true; }
        return new(y, y - route.Pos[i].Y, beyond, zone, shut);
    });

    /// <summary>Whether someone can run straight from one place to another: over firm, fairly level ground, past no wall, house or water, and not up a mountain or down a cliff.</summary>
    bool CanRun(Runner r, Vector3 from, Vector3 to)
    {
        var way = to - from; way.Y = 0; float length = way.Length(); int n = Math.Max(1, Mathf.CeilToInt(length / 0.5f)); var last = GroundAt(from.X, from.Z); float farthest = Mathf.Max(4.5f, r.Out + 2), up = Mathf.Max(1.5f, r.Up + 0.8f);
        for (int k = 1; k <= n; k++)
        {
            var p = from + way * k / n; var g = GroundAt(p.X, p.Z); if (g.Shut || g.Zone != last.Zone || g.Out > farthest && g.Out > last.Out || Mathf.Abs(g.Up) > up && Mathf.Abs(g.Up) > Mathf.Abs(last.Up) || Mathf.Abs(g.Y - last.Y) > 0.48f) return false;
            last = g;
        }
        return true;
    }

    /// <summary>Whether a wall, rail or parapet runs between two places, so that no car gets from one to the other. Round its end, or where it sinks into the ground, is not through it.</summary>
    public bool Between(Vector3 a, Vector3 b)
    {
        var way = b - a; way.Y = 0; int n = Math.Max(1, Mathf.CeilToInt(way.Length() / 0.4f)), hint = -1; var route = world.Route; (int side, float past)? last = null;
        for (int k = 0; k <= n; k++)
        {
            var p = a + way * k / n; hint = route.Nearest(p.X, p.Z, hint); float side = route.Side(hint, p.X, p.Z), beyond = Mathf.Abs(side) - route.Width[hint] / 2; int s = side < 0 ? -1 : 1; (int, float)? now = null;
            for (int i = hint; i >= hint - 1 && now == null; i--) if (world.Walls!.At(i, s) is { } w && Mathf.Min(w.Up, w.Up1) > 0.45f) now = (s, beyond - (w.Off + w.Off1) / 2 - Barriers.Size(w.Kind).Thick / 2);
            if (last is var (was, before) && now is var (here, after) && was == here && before < 0 != after < 0) return true; last = now;
        }
        return false;
    }

    // --- Who is there ---

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        var route = world.Route; var rng = new Random(71); float R() => (float)rng.NextDouble();
        int wanted = HowMany[Math.Clamp(level, 0, 3)], apart = level >= 3 ? 25 : 45; // samples between groups, so there is always a stretch to breathe

        bool Open(int i, int s)
        {
            for (int k = -4; k <= 4; k += 2) { int j = Math.Clamp(i + k, 0, route.Count - 1); if (route.Bridge[j] > 0 || world.Land.Edge(j, s) is not ("none" or "ditch") || world.Walls!.At(j, s) != null) return false; }
            return true;
        }

        if (groupB && level > 0) Walls(rng, R); // the brave
        // Good places: somewhat before, in and after bends, in villages, and now and then on the straights.
        var places = new List<int>();
        foreach (var n in route.Notes) if (n.Severity <= 4) { places.Add(route.IndexAt(n.At - 14)); places.Add(route.IndexAt(n.At + n.Length + 10)); places.Add(route.IndexAt(n.At + n.Length * 0.5f)); }
        for (int i = route.IndexAt(120); i < route.FinishIndex - 30; i += 40) places.Add(i + rng.Next(20));
        int walls = Runners.Count;
        foreach (int place in places.OrderBy(_ => rng.Next()).ToArray())
        {
            if (Runners.Count - walls >= wanted) break;
            if (place < route.IndexAt(90) || place > route.FinishIndex - 25 || Runners.Any(r => Math.Abs(r.Index - place) < apart)) continue;
            int side = R() < 0.5f ? -1 : 1; if (!Open(place, side)) side = -side; if (!Open(place, side)) continue;
            int group = 1 + (R() < 0.55f ? 1 : 0) + (R() < 0.3f ? 1 : 0);
            for (int k = 0; k < group; k++) Add(place + rng.Next(-2, 3), side, k);
        }

        void Add(int i, int s, int k)
        {
            float half = route.Width[i] / 2, on = half * (k == 0 ? 0.78f - 0.78f * R() : 0.95f - 0.6f * R()), off = half + (world.Land.Edge(i, s) == "ditch" ? 0.95f + 0.25f * R() : 1.25f + 1.1f * R());
            // Out of the road on their own side, and a little further along it, away from the car.
            int to = Math.Clamp(i + 1 + rng.Next(2), 0, route.Count - 1); Vector3 home = world.OnGround(i, s * on), safe = world.OnGround(to, s * off);
            if (Mathf.Abs(safe.Y - home.Y) > 0.7f || world.Occupied(safe) || Runners.Any(r => r.Home.DistanceTo(home) < 0.8f || r.Safe.DistanceTo(safe) < 0.7f)) return;
            Runners.Add(new Runner { Home = home, Safe = safe, Refuge = safe, At = home, Index = i, At_m = route.At(i), Speed = 4.4f + 1.5f * R(), Nerve = 1.0f + 1.1f * R() * R(), Returns = R() < 0.6f, Seed = rng.Next(), Yaw = ToCar(i) + (R() - 0.5f) * 0.6f });
        }

        foreach (var r in Runners) Join(r);
        // The ground around them, now rather than while the car comes.
        Parallel.ForEach(Runners, r => { for (float x = -5; x <= 5; x += Cell) for (float z = -5; z <= 5; z += Cell) GroundAt(r.Refuge.X + x, r.Refuge.Z + z); });
    }

    /// <summary>Until the car comes near, they are part of the landscape like everyone else.</summary>
    void Join(Runner r)
    {
        var who = world.Faces.Standing; r.Large = 0.95f + 0.10f * (r.Seed % 997 / 997f); r.Facing = r.Yaw;
        r.Person = world.AddPerson(Place(r.Home, r.Yaw, r.Large), who[(int)((uint)(r.Seed * 2654435761L) / 101 % who.Length)], r.Seed, true); r.Frames = world.Faces.All[r.Person.Model].Frames; r.Settled = world.Faces.All[r.Person.Model].Settled;
    }
    static Transform3D Place(Vector3 at, float yaw, float large) => new(new Basis(Vector3.Up, yaw).Scaled(new(large, large, large)), at);

    readonly Stack<MeshInstance3D> _spare = [];
    /// <summary>Steps out of the landscape, to be able to move.</summary>
    void Rise(Runner r)
    {
        if (r.Body != null) return; if (_spare.Count > 0) { r.Body = _spare.Pop(); r.Body.Visible = true; } else AddChild(r.Body = new MeshInstance3D { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off });
        r.Body.Mesh = r.Frames[0]; r.Body.SetInstanceShaderParameter("wear", r.Person.Wear); r.Person.Gone = true; Show(r, 0);
    }
    void Fade(Runner r) { if (r.Body is not { } b) return; b.Visible = false; _spare.Push(b); r.Body = null; r.Person.Gone = false; world.CrowdChanged(); }

    /// <summary>
    /// Group B, as in Portugal and on Corsica in the eighties: at the best places people fill the road from both sides until hardly a car's width is left, and open
    /// in front of the car like a zip. Behind it they close in again.
    /// </summary>
    void Walls(Random rng, Func<float> R)
    {
        var route = world.Route; var spots = new List<int>(); 
        var good = route.Notes.Where(n => n.Severity <= 4).OrderBy(n => n.Severity).SelectMany(n => new[] { route.IndexAt(n.At - 12), route.IndexAt(n.At + n.Length + 12) }).Concat(Enumerable.Range(0, route.Count / 45).Select(k => k * 45 + rng.Next(20)));
        foreach (int at in good) if (at > route.IndexAt(70) && at < route.FinishIndex - 30 && spots.All(q => Math.Abs(q - at) > 52)) spots.Add(at); // about 100 m from one to the next, or there would be no air to drive
        foreach (int middle in spots)
        {
            int reach = 10 + rng.Next(9);
            for (int i = middle - reach; i <= middle + reach; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    if (route.Bridge[i] > 0 || world.Land.Edge(i, s) is not ("none" or "ditch" or "bank") || world.Walls!.At(i, s) != null || world.Walls.At(i - 1, s) != null) continue;
                    float half = route.Width[i] / 2, thick = 1 - Mathf.Abs(i - middle) / (reach + 1f); // fullest in the middle
                    int n = (int)(1.6f + 3.2f * thick * (0.6f + 0.8f * R()) + R());
                    for (int k = 0; k < n; k++)
                    {
                        // The bold ones in front, the others at the edge and behind it.
                        float full = Mathf.Sqrt(thick), inward = k == 0 ? Mathf.Min(half - 0.6f, 0.5f + (half - 0.9f) * full * (0.35f + 0.65f * R())) : k == 1 ? (half - 1.2f) * 0.75f * full * R() : 0.5f * thick * R() - 0.35f * (k - 1), on = half - inward, off = half + 0.5f + 0.42f * k + 0.35f * R(), along = (R() - 0.5f) * StageRoute.Step;
                        Vector3 ahead = new Vector3(route.Dir[i].X, 0, route.Dir[i].Y) * along, home = world.OnGround(i, s * on) + ahead, safe = world.OnGround(i, s * Mathf.Max(off, on + 0.1f)) + ahead;
                        home.Y = world.GroundHeight(home.X, home.Z); safe.Y = world.GroundHeight(safe.X, safe.Z); if (Mathf.Abs(safe.Y - route.Pos[i].Y) > 0.9f || world.Occupied(safe) || world.Occupied(home)) continue;
                        bool near = false; for (int q = Runners.Count - 1; q >= Math.Max(0, Runners.Count - 40) && !near; q--) near = Runners[q].Home.DistanceSquaredTo(home) < 0.24f || Runners[q].Refuge.DistanceSquaredTo(safe) < 0.16f; if (near) continue;
                        Runners.Add(new Runner { Home = home, Safe = safe, Refuge = safe, At = home, Index = i, At_m = route.At(i), Speed = 5.2f + 1.4f * R(), Nerve = 0.14f + 0.32f * R(), Early = 0.58f + 0.34f * R(), Returns = true, Seed = rng.Next(), Yaw = ToCar(i) + (R() - 0.5f) * 0.7f });
                    }
                }
        }
    }

    /// <summary>Direction from which the car comes, as a turn about the vertical.</summary>
    float ToCar(int i) { var d = world.Route.Dir[i]; return Mathf.Atan2(d.X, d.Y); }

    /// <summary>Everybody back to where they stood, for a new start.</summary>
    public void Restart()
    {
        _hint = -1; _heading = float.NaN; _turning = 0; Forget();
        foreach (var r in Runners) { r.Mood = Mood.Watching; r.At = r.Home; r.Lift = 0; r.Clock = 0; r.Yaw = r.Facing; r.Closest = r.Spare = 99; r.Jump = r.Far = r.High = r.Steep = 0; r.Flees = r.Calm = false; r.Safe = r.Refuge; r.Trail.Clear(); r.Ran = r.Leapt = r.Passed = false; Show(r, 0); }
    }

    static void Show(Runner r, int frame)
    {
        if (r.Body == null) return; if (frame == 0 && r.Settled && r.At.DistanceSquaredTo(r.Home) > 0.15f) frame = 5; // no chair to sit on here
        if (r.Body.Mesh != r.Frames[frame]) r.Body.Mesh = r.Frames[frame];
        r.Body.Transform = new Transform3D((new Basis(Vector3.Up, r.Yaw) * new Basis(Vector3.Right, r.Mood is Mood.Running or Mood.Leaping && frame is >= 1 and <= 3 ? -0.16f : 0)).Scaled(new(r.Large, r.Large, r.Large)), r.At + Vector3.Up * r.Lift); r.Person.Now = r.Body.Transform;
    }

    // --- Those beside the road ---

    /// <summary>For the check: whoever woke up stays on the list, to be looked at afterwards.</summary>
    public bool KeepAwake; float _heading = float.NaN, _turning; readonly List<StageWorld.Person> _found = [];

    /// <summary>Wakes the people beside the road whom the car is about to reach. In a bend the car points at somebody all the time, so it has to be really on its way off the road.</summary>
    void Wake(float dt, Vector3 car, Vector3 velocity, float speed)
    {
        _found.Clear(); if (_stranded) { foreach (var q in world.Sleeping(car, Room)) if (_found.Count < 60 && Mathf.Abs(q.At.Origin.Y - car.Y) < 2.6f && InTheRoom(q.At.Origin) > 0.3f && !Between(car, q.At.Origin)) _found.Add(q); }
        if (speed >= 1.5f) Ahead(dt, car, velocity, speed);
        GetUp();
    }

    /// <summary>Those who are where the car will be in a moment.</summary>
    void Ahead(float dt, Vector3 car, Vector3 velocity, float speed)
    {
        float heading = Mathf.Atan2(velocity.X, velocity.Z); if (!float.IsNaN(_heading) && dt > 0) _turning = Mathf.Lerp(_turning, Mathf.Clamp(Mathf.AngleDifference(_heading, heading) / dt, -2, 2), 1 - Mathf.Exp(-dt / 0.08f)); _heading = heading;
        // Where it will be if it goes on turning as now.
        var p = car; float way = heading; var route = world.Route; int hint = _hint;
        for (float t = 0; t < 1.3f; t += 0.1f)
        {
            hint = route.Nearest(p.X, p.Z, hint); float beyond = Mathf.Abs(route.Side(hint, p.X, p.Z)) - route.Width[hint] / 2;
            if (beyond > 0.2f) foreach (var q in world.Sleeping(p, Mathf.Max(3.2f, speed * 0.06f + 2.4f))) if (Mathf.Abs(q.At.Origin.Y - p.Y) < 2.6f && _found.Count < 60 && !_found.Contains(q) && !Between(p, q.At.Origin)) _found.Add(q);
            way += _turning * 0.1f; var next = p + new Vector3(Mathf.Sin(way), 0, Mathf.Cos(way)) * speed * 0.1f; if (Between(p, next)) break; // there the wall stops it
            p = next; if (beyond > 0.2f) p.Y = GroundAt(p.X, p.Z).Y + 0.45f;
        }
    }

    void GetUp()
    {
        var route = world.Route;
        foreach (var q in _found)
        {
            var at = q.At; int i = route.Nearest(at.Origin.X, at.Origin.Z); var z = at.Basis.Z; float yaw = Mathf.Atan2(z.X, z.Z), h = Mathf.Abs(Mathf.Sin(at.Origin.X * 12.9898f + at.Origin.Z * 78.233f)); var g = GroundAt(at.Origin.X, at.Origin.Z); // the same person is always as quick
            var model = world.Faces.All[q.Model]; if (model.Leaves >= 0 && !q.Left) { q.Left = true; world.AddPerson(at, model.Leaves, 0, true).Wear = q.Wear; } // chair and tripod stay
            var r = new Runner { Bystander = true, Person = q, Large = z.Length(), Frames = model.Frames, Settled = model.Settled, Home = at.Origin, Safe = at.Origin, Refuge = at.Origin, At = at.Origin, Index = i, At_m = route.At(i), Speed = 4.6f + 1.4f * h, Nerve = 1, Returns = true, Yaw = yaw, Facing = yaw, Out = g.Out, Up = Mathf.Abs(g.Up) }; Runners.Add(r); Rise(r);
        }
        if (_found.Count > 0) world.CrowdChanged();
    }

    /// <summary>Once the car is far away, those beside the road belong to the landscape again.</summary>
    void Sleep() { for (int k = Runners.Count - 1; k >= 0; k--) if (Runners[k] is { Bystander: true, Body: null }) Runners.RemoveAt(k); }

    // --- What they do ---

    public override void _Process(double delta)
    {
        if (world.CarNow is { } now) { var (at, facing, velocity) = now(); Step(Mathf.Min((float)delta, 0.05f), at, facing, velocity); }
    }

    Func<StageWorld.Person, Transform3D?>? _where;
    /// <summary>One moment of everybody's life. The check calls this with a made-up car.</summary>
    public void Step(float dt, Vector3 car, Basis facing, Vector3 velocity)
    {
        var route = world.Route;
        _hint = route.Nearest(car.X, car.Z, _hint); float speed = velocity.Length(), along = velocity.X * route.Dir[_hint].X + velocity.Z * route.Dir[_hint].Y;
        var toLocal = facing.Inverse(); float side = route.Side(_hint, car.X, car.Z); Strand(dt, car, facing, velocity, speed, side); Wake(dt, car, velocity, speed); bool tired = false; int thinkers = 14;
        foreach (var r in Runners)
        {
            float ahead = (r.Index - _hint) * StageRoute.Step; // along the road, positive = the car has yet to come
            if (ahead > 85 || ahead < -110) { if (r.Mood != Mood.Watching) { r.Mood = Mood.Watching; r.Safe = r.Refuge; r.At = r.Returns ? r.Home : r.Refuge; r.Lift = 0; r.Trail.Clear(); Show(r, 0); } if (r.Body != null) { r.Yaw = r.Facing; Fade(r); tired |= r.Bystander; } continue; }
            Rise(r);
            r.Clock += dt; r.Thought += dt; var stood = r.At;
            LookOut(r, car, velocity, speed, along > 1 ? (ahead - CarFront) / along : 99, side);
            if (_stranded && StandClear(r, car, toLocal, thinkers > 0)) thinkers--;
            float gap = Mathf.Max(0, ahead - CarFront), left = along > 1 ? gap / along : 99; // seconds until the car is here

            switch (r.Mood)
            {
                case Mood.Watching:
                    if (r.Bystander || r.At.DistanceTo(r.Home) > 0.3f) break; // safe where they are
                    Turn(r, Mathf.Atan2(r.At.X - car.X, r.At.Z - car.Z), dt * 4);
                    // Time to reach the edge of the asphalt, not the safe spot behind it: that is what makes it close.
                    float edge = route.Width[r.Index] / 2 + 0.25f - Mathf.Abs(route.Side(r.Index, r.Home.X, r.Home.Z)), need = Mathf.Max(0.15f, edge) * 1.12f / r.Speed + 0.06f;
                    if (ahead > -3 && (left < need + r.Nerve || car.DistanceTo(r.At) < 9 && speed > 0.7f)) { r.Mood = Mood.Running; r.Ran = true; r.Clock = 0; }
                    Show(r, 0);
                    break;
                case Mood.Running or Mood.Leaping:
                    // Panic helps: the closer the car, the faster they go.
                    float hurry = r.Mood == Mood.Leaping ? 1.9f : r.Calm ? 0.62f : r.Flees ? Sprint : 1 + 0.35f * Mathf.Clamp(1 - left / 1.2f, 0, 1); Vector3 way = r.Safe - r.At; way.Y = 0; float step = r.Speed * hurry * dt;
                    if (way.Length() <= step) { r.At = r.Safe with { Y = world.GroundHeight(r.Safe.X, r.Safe.Z) }; r.Mood = Mood.Cheering; r.Clock = 0; r.Lift = 0; r.Flees = r.Calm = false; if (r.Spare > 98) r.Spare = left; Show(r, 0); break; }
                    r.At += way.Normalized() * step; r.At.Y = Mathf.Lerp(r.At.Y, world.GroundHeight(r.At.X, r.At.Z), 1 - Mathf.Exp(-20 * dt));
                    r.Lift = r.Mood == Mood.Leaping ? Mathf.Max(0, 0.55f * Mathf.Sin(Mathf.Min(r.Clock / 0.45f, 1) * Mathf.Pi)) : 0.05f * Mathf.Abs(Mathf.Sin(r.Clock * 17));
                    if (r.Spare > 98 && Mathf.Abs(route.Side(r.Index, r.At.X, r.At.Z)) > route.Width[r.Index] / 2) r.Spare = left; // off the asphalt
                    Turn(r, Mathf.Atan2(-way.X, -way.Z), dt * 14);
                    Show(r, new[] { 1, 2, 3, 2 }[(int)(r.Clock * 11 * hurry) % 4]);
                    break;
                case Mood.Cheering:
                    Turn(r, Mathf.Atan2(r.At.X - car.X, r.At.Z - car.Z), dt * 9); bool strayed = r.At.DistanceTo(r.Refuge) > 0.5f;
                    bool party = ahead < 6 && !strayed && r.Clock < 5; r.Lift = party ? 0.13f * Mathf.Abs(Mathf.Sin(r.Clock * 8)) : 0;
                    // Back to their places: behind the car as soon as the fright is over, or once it stands still.
                    if (_stranded) { } // not before it has gone
                    else if (r.Early < 1.65f ? ahead < -9 && r.Clock > 0.7f : strayed ? r.Clock > 2 && (ahead < -25 || car.DistanceTo(r.At) > 30) : r.Returns && !r.Bystander && ahead < -45 && r.Clock > 2.5f) { r.Mood = Mood.Strolling; r.Clock = 0; }
                    Show(r, party ? 4 : 0);
                    break;
                case Mood.Strolling:
                    if (r.Trail.Count == 0 && ahead > -8 && car.DistanceTo(r.At) < 25 && speed > 1 && !r.Bystander) { r.Safe = r.Refuge; r.Mood = Mood.Running; break; } // it came back!
                    Vector3 goal = r.Trail.Count > 0 ? r.Trail[^1] : r.Returns ? r.Home : r.Refuge, back = goal - r.At; back.Y = 0;
                    if (back.Length() < 0.1f) { if (r.Trail.Count > 0) { r.Trail.RemoveAt(r.Trail.Count - 1); break; } r.At = goal; r.Safe = r.Refuge; r.Mood = Mood.Watching; r.Lift = 0; r.Yaw = r.Facing; Show(r, 0); break; }
                    r.At += back.Normalized() * Mathf.Min((r.Early < 1.65f ? 2.4f : 1.5f) * dt, back.Length()); r.At.Y = world.GroundHeight(r.At.X, r.At.Z); r.Lift = 0; Turn(r, Mathf.Atan2(-back.X, -back.Z), dt * 6);
                    Show(r, new[] { 5, 2 }[(int)(r.Clock * 4) % 2]);
                    break;
            }

            // The rule: never touched. Where the car is or will be in a moment, there is no one.
            if (r.At.DistanceSquaredTo(car) < 90)
            {
                Vector3 p = toLocal * (r.At - car); float reach = CarFront + 0.3f + Mathf.Max(0, speed) * 0.17f, wide = CarHalfWidth + Clear;
                bool touched = p.Z > -CarFront - 0.3f - speed * dt * 2 && Mathf.Abs(p.X) < CarHalfWidth + 0.22f; // whatever stands between them
                if (Mathf.Abs(p.X) < wide && p.Z > -reach && p.Z < CarBack + Clear && (touched || !Between(car, r.At)))
                {
                    if (r.Mood != Mood.Leaping) { r.Mood = Mood.Leaping; r.Clock = 0; r.Leapt = true; }
                    float to = Mathf.Abs(p.X) > 0.4f ? Mathf.Sign(p.X) : (toLocal * (r.Safe - car)).X >= 0 ? 1 : -1; if (Mathf.Abs(p.X) < 0.8f && !Firm(to) && Firm(-to)) to = -to; bool Firm(float s) { var q = car + facing * (p with { X = s * (wide + 0.5f) }); var g = GroundAt(q.X, q.Z); return !g.Shut && Mathf.Abs(g.Y - r.At.Y) < 1; }
                    // A leap to the side, as fast as anyone jumps for their life. Only who would really be touched is simply put clear of it.
                    float need = wide * to - p.X, leap = Mathf.Min(Mathf.Abs(need), 10.5f * dt); if (touched) leap = Mathf.Max(leap, CarHalfWidth + 0.24f - p.X * to);
                    p.X += leap * Mathf.Sign(need); r.At = car + facing * p; r.At.Y = world.GroundHeight(r.At.X, r.At.Z);
                    if ((r.Safe - r.At).Dot(facing.X * p.X) < 0.3f) { var on = r.At + facing.X * to * 1.2f; r.Safe = CanRun(r, r.At, on) ? on : r.At + facing.X * to * 0.15f; } // don't cross in front of it
                    Show(r, 1); p = toLocal * (r.At - car);
                }
                float dx = Mathf.Max(0, Mathf.Abs(p.X) - CarHalfWidth), dz = Mathf.Max(0, Mathf.Max(-p.Z - CarFront, p.Z - CarBack)); if (Mathf.Abs(r.At.Y - car.Y) < 3) r.Closest = Mathf.Min(r.Closest, Mathf.Sqrt(dx * dx + dz * dz));
            }
            r.Jump = Mathf.Max(r.Jump, new Vector2(r.At.X - stood.X, r.At.Z - stood.Z).Length() - 12 * dt);
            if (r.At != stood)
            {
                var (near, _) = world.Land.Nearest(r.At.X, r.At.Z); float beyond = Mathf.Abs(route.Side(near, r.At.X, r.At.Z)) - route.Width[near] / 2; r.Far = Mathf.Max(r.Far, beyond); if (beyond > 0) r.High = Mathf.Max(r.High, Mathf.Abs(world.GroundHeight(r.At.X, r.At.Z) - route.Pos[near].Y));
                float went = new Vector2(r.At.X - stood.X, r.At.Z - stood.Z).Length(); if (went > 0.03f && beyond > 0.3f) r.Steep = Mathf.Max(r.Steep, Mathf.Abs(world.GroundHeight(r.At.X, r.At.Z) - world.GroundHeight(stood.X, stood.Z)) / went);
            }
            if (ahead < 0) r.Passed = true;
        }
        if (tired && !KeepAwake) Sleep();
        world.Photograph(dt, car, speed, _where ??= p => { var r = Runners.Find(q => q.Person == p); return r is { Mood: Mood.Watching or Mood.Cheering } ? Place(r.At, r.Yaw, r.Large) : null; });
    }

    /// <summary>Is the car heading for this person? Then they look for a place out of its way and run there in good time.</summary>
    /// <param name="arrives">Seconds until the car is here if it follows the road.</param>
    /// <param name="side">Where the car is across the road.</param>
    void LookOut(Runner r, Vector3 car, Vector3 velocity, float speed, float arrives, float side)
    {
        if (speed < 1.2f || r.Mood == Mood.Leaping || Mathf.Abs(r.At.Y - car.Y) > 2.8f || car.DistanceSquaredTo(r.At) > 120 * 120) return;
        Vector3 v = new Vector3(velocity.X, 0, velocity.Z).Normalized(), right = new(-v.Z, 0, v.X); var route = world.Route; bool away = Mathf.Abs(side) > route.Width[_hint] / 2 + 0.4f; // the car has left the road

        // Seconds until the car comes past a place on its present line, or along the road if it stays on that, and by how much it misses it.
        (float left, float miss) Straight(Vector3 p) { var to = p - car; return ((to.X * v.X + to.Z * v.Z - CarFront) / speed, to.X * right.X + to.Z * right.Z); }
        bool InTheWay(Vector3 p, float soon)
        {
            var (left, miss) = Straight(p); bool walled = GroundAt(p.X, p.Z).Zone != 0; if (walled && Between(car, p)) return false; // behind a wall
            if (left > -(CarFront + CarBack + 0.5f) / speed && left < soon && Mathf.Abs(miss) < Wide) return true;
            return !away && !walled && arrives > -0.15f && arrives < soon && Mathf.Abs(route.Side(r.Index, p.X, p.Z) - side) < Wide; // round the bend
        }
        float early = speed < 8 ? Mathf.Min(r.Early, 1.2f) : r.Early; if (!InTheWay(r.At, early)) return;
        bool runs = r.Mood == Mood.Running; r.Flees = true;
        var rest = r.Safe - r.At; rest.Y = 0; bool good = rest.Length() > 0.3f && !InTheWay(r.Safe, early + 0.7f);
        if (good) { if (!runs) Start(); return; }   // there is a safe place already
        if (r.Thought < 0.12f) return;              // nobody thinks faster
        r.Thought = 0;

        var (mine, off) = Straight(r.At); float best = float.MaxValue; Vector3 spot = r.At; float speedy = r.Speed * Sprint;
        void Try(Vector3 p)
        {
            var to = p - r.At; to.Y = 0; float length = to.Length(); if (length < 0.4f || !CanRun(r, r.At, p)) return;
            var (_, miss) = Straight(p); float time = length / speedy, cost = time; var g = GroundAt(p.X, p.Z);
            // Across its path only if there is time for it.
            if (mine > -0.2f && mine < 3 && Mathf.Sign(miss) != Mathf.Sign(off) && Mathf.Abs(off) > 0.25f && (Mathf.Abs(off) + Wide) / speedy > mine - 0.25f) cost += 6;
            if (InTheWay(p, early + 0.7f)) cost += 4 + Mathf.Max(0, Wide - Mathf.Abs(miss));
            if (_stranded) cost += 2 * InTheRoom(p); cost += g.Out < 0.3f ? away ? 0.05f : 1.5f : 0;      // on the road again is fine when the car isn't
            cost += 0.05f * p.DistanceTo(r.Refuge) + 0.12f * Mathf.Abs(g.Up) - 0.06f * Mathf.Min(Mathf.Abs(miss), 4);
            if (cost < best) { best = cost; spot = p; }
        }
        Try(r.Refuge); Try(r.Home);
        for (int k = 0; k < 14; k++) { float a = Mathf.Tau * k / 14; var dir = right * Mathf.Cos(a) + v * Mathf.Sin(a); foreach (float far in new[] { 1.4f, 2.3f, 3.4f, 4.8f }) Try(r.At + dir * far); }
        if (best == float.MaxValue) return;
        spot.Y = GroundAt(spot.X, spot.Z).Y; if (r.Trail.Count == 0 || r.Trail[^1].DistanceTo(r.At) > 0.6f) r.Trail.Add(r.At); if (r.Trail.Count > 12) r.Trail.RemoveRange(1, r.Trail.Count - 12);
        r.Safe = spot; if (!runs) Start();
        void Start() { r.Calm = false; r.Mood = Mood.Running; r.Clock = 0; r.Ran = true; }
    }

    // --- A car that stands where it shouldn't ---

    const float Room = 13; bool _stranded, _raced; float _still, _gone; Vector3 _was = Vector3.Inf, _going, _car; Basis _into; Vector3 _out1, _out2;
    /// <summary>Whether people keep away from the car because it has crashed or stands beside the road.</summary>
    public bool Stranded => _stranded;
    void Forget() { _stranded = _raced = false; _still = _gone = 0; _was = Vector3.Inf; }

    /// <summary>Notices that the car has hit something, or stands beside the road or across it, and that it is under way again.</summary>
    void Strand(float dt, Vector3 car, Basis facing, Vector3 velocity, float speed, float side)
    {
        if (dt <= 0) return; if (_was != Vector3.Inf && car.DistanceTo(_was) > 3 + speed * dt * 2) Forget(); // put back on the road, or the replay has jumped
        var route = world.Route; var d = route.Dir[_hint]; float half = route.Width[_hint] / 2, along = Mathf.Abs(-facing.Z.X * d.X - facing.Z.Z * d.Y); bool off = Mathf.Abs(side) > half - 0.3f, across = along < 0.8f;
        bool hit = _was != Vector3.Inf && (_going - velocity).Length() > Mathf.Max(2, 50 * dt); _was = car; _going = velocity; _raced |= speed > 6;
        _still = speed < 3 ? _still + dt : 0; if (!_stranded && _raced && _hint < route.FinishIndex && (hit && speed < 8 && (off || across || speed < 3) || _still > 0.5f && (off || across))) { _stranded = true; _gone = 0; }
        if (!_stranded) return;
        // Over once it drives along the road again.
        _gone = speed > 7 && !off && !across ? _gone + dt : 0; if (_gone > 0.6f) { _stranded = _raced = false; return; }
        _car = car; _into = facing.Inverse(); _out1 = world.OnGround(Math.Min(_hint + 5, route.Count - 1), 0); _out2 = world.OnGround(Math.Max(_hint - 4, 0), 0);
    }

    /// <summary>How many metres someone stands inside the room a stranded car needs: around it, in front of and behind it, and on its ways back to the road.</summary>
    public float InTheRoom(Vector3 p)
    {
        if (Mathf.Abs(p.Y - _car.Y) > 2.8f) return 0; var q = _into * (p - _car); float x = Mathf.Abs(q.X) - CarHalfWidth, z = Mathf.Abs(q.Z) - 2;
        float round = 4 - new Vector2(Mathf.Max(0, x), Mathf.Max(0, z)).Length(), lane = z < 7.5f ? Mathf.Min(1.6f - x, 7.5f - z) : 0; return Mathf.Max(0, Mathf.Max(Mathf.Max(round, lane), Mathf.Max(Way(_out1), Way(_out2))));
        float Way(Vector3 to) { Vector2 a = new(_car.X, _car.Z), b = new Vector2(to.X, to.Z) - a, c = new Vector2(p.X, p.Z) - a; float t = Mathf.Clamp(c.Dot(b) / Mathf.Max(b.LengthSquared(), 0.01f), 0, 1); return 2.8f - (c - b * t).Length(); }
    }

    /// <summary>Steps back from a stranded car, at a jog and not all at the same moment. True if this took some thinking.</summary>
    bool StandClear(Runner r, Vector3 car, Basis toLocal, bool may)
    {
        if (r.Mood == Mood.Leaping || r.Mood == Mood.Running && !r.Calm || car.DistanceSquaredTo(r.At) > 20 * 20) return false;
        float here = InTheRoom(r.At); if (here < 0.3f && r.Mood is not (Mood.Running or Mood.Strolling)) return false; if (r.Mood == Mood.Running && InTheRoom(r.Safe) < 0.2f) return false;
        float patience = 0.15f + 0.7f * Mathf.PosMod(r.Home.X * 7.31f + r.Home.Z * 3.17f, 1); if (!may || r.Thought < patience || Between(car, r.At)) return false; r.Thought = 0;
        float best = here * 2; Vector3 spot = r.At; float first = patience * 9;
        void Try(Vector3 p)
        {
            var to = p - r.At; to.Y = 0; float length = to.Length(); if (length < 0.4f) return; float deep = InTheRoom(p), cost = deep * 2 + length * 0.12f + 0.03f * p.DistanceTo(r.Refuge); if (cost >= best) return;
            if (GroundAt(p.X, p.Z).Out < 0.3f && deep <= 0) cost += 1.5f; // rather beside the road than on it
            for (float t = 0.25f; t < 1.01f; t += 0.25f) { var q = toLocal * (r.At + to * t - car); if (Mathf.Abs(q.X) < CarHalfWidth + 0.5f && q.Z > -CarFront - 0.5f && q.Z < CarBack + 0.5f) return; } // not through the car
            if (cost >= best || !CanRun(r, r.At, p)) return; foreach (var o in Runners) if (o != r && o.Body != null && o.Safe.DistanceSquaredTo(p) < 0.4f) { cost += 2; break; } // nor into somebody
            foreach (var _ in world.Sleeping(p, 0.6f)) { cost += 2; break; }
            if (cost < best) { best = cost; spot = p; }
        }
        Try(r.Refuge); for (int k = 0; k < 14; k++) { float a = first + Mathf.Tau * k / 14; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); foreach (float far in new[] { 1.2f, 2.2f, 3.4f, 4.8f, 6.5f }) Try(r.At + dir * far); }
        if (spot == r.At) { if (r.Mood == Mood.Strolling && here < 0.3f) { r.Mood = Mood.Cheering; r.Clock = 5; } return true; } // stays where it is
        spot.Y = GroundAt(spot.X, spot.Z).Y; if (r.Trail.Count == 0 || r.Trail[^1].DistanceTo(r.At) > 0.6f) r.Trail.Add(r.At); if (r.Trail.Count > 12) r.Trail.RemoveRange(1, r.Trail.Count - 12);
        r.Safe = spot; r.Mood = Mood.Running; r.Calm = true; r.Flees = false; r.Clock = 0; r.Ran = true; return true;
    }

    static void Turn(Runner r, float to, float amount) => r.Yaw += Mathf.Clamp(Mathf.AngleDifference(r.Yaw, to), -amount, amount);
}
