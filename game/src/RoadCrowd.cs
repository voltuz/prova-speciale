using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The daring ones: they stand in the road, watch the car come and run off before it arrives. Each judges the time left until
/// the car is there against the time it takes to get clear, plus a personal safety margin of one to two seconds. Whoever sees
/// the car heading straight for them, on the road or beside it, runs out of its way. Nobody can ever be hit: as a last resort
/// someone still in the way is moved clear of the car, which looks like a jump and should not normally happen.
/// </summary>
public partial class RoadCrowd(StageWorld world, int level, bool summer) : Node3D
{
    public static readonly string[] Levels = ["None", "Few", "Normal", "Many"];
    static readonly int[] HowMany = [0, 9, 20, 42]; // per stage, whatever the size of the crowd beside the road

    internal enum Mood { Watching, Running, Leaping, Cheering, Strolling }

    public sealed class Runner
    {
        internal Mood Mood; internal Node3D Node = null!; internal MeshInstance3D Body = null!; internal ArrayMesh[] Frames = [];
        internal Vector3 Home, Safe, At; internal int Index; internal float Speed, Nerve, Yaw, Clock, Lift; internal bool Returns; internal int Seed, Dodge; internal Vector3 Refuge;
        /// <summary>For the automatic check: smallest gap to the car's body, and seconds left when the runner had cleared the road.</summary>
        public float Closest = 99, Spare = 99; public bool Ran, Leapt, Passed;
        /// <summary>Largest sudden move, in metres beyond what running explains: the player sees it as teleporting.</summary>
        public float Jump;
        public float At_m;
        public Vector3 Where => At;
        /// <summary>Where they stand once the car is coming.</summary>
        public Vector3 Rest => Refuge;
    }

    public readonly List<Runner> Runners = [];
    const float CarHalfWidth = 0.95f, CarFront = 2.3f, CarBack = 1.7f, Clear = 0.45f; // the car's body around its centre, and the least gap to it
    int _hint = -1;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        var route = world.Route; var rng = new Random(71); float R() => (float)rng.NextDouble();
        int wanted = HowMany[Math.Clamp(level, 0, 3)], apart = level >= 3 ? 25 : 45; // samples between groups, so there is always a stretch to breathe

        // Good places: somewhat before, in and after bends, in villages, and now and then on the straights.
        var places = new List<int>();
        foreach (var n in route.Notes) if (n.Severity <= 4) { places.Add(route.IndexAt(n.At - 14)); places.Add(route.IndexAt(n.At + n.Length + 10)); places.Add(route.IndexAt(n.At + n.Length * 0.5f)); }
        for (int i = route.IndexAt(120); i < route.FinishIndex - 30; i += 40) places.Add(i + rng.Next(20));
        foreach (int place in places.OrderBy(_ => rng.Next()).ToArray())
        {
            if (Runners.Count >= wanted) break;
            if (place < route.IndexAt(90) || place > route.FinishIndex - 25 || Runners.Any(r => Math.Abs(r.Index - place) < apart)) continue;
            int side = R() < 0.5f ? -1 : 1; if (!Open(place, side)) side = -side; if (!Open(place, side)) continue;
            int group = 1 + (R() < 0.55f ? 1 : 0) + (R() < 0.3f ? 1 : 0);
            for (int k = 0; k < group; k++) Add(place + rng.Next(-2, 3), side, k);
        }

        bool Open(int i, int s)
        {
            for (int k = -4; k <= 4; k += 2)
            {
                int j = Math.Clamp(i + k, 0, route.Count - 1);
                if (route.Bridge[j] > 0 || world.Land.Edge(j, s) is not ("none" or "ditch")) return false;
            }
            return true;
        }

        void Add(int i, int s, int k)
        {
            float half = route.Width[i] / 2, on = half * (k == 0 ? 0.78f - 0.78f * R() : 0.95f - 0.6f * R()), off = half + (world.Land.Edge(i, s) == "ditch" ? 0.95f + 0.25f * R() : 1.25f + 1.1f * R());
            // Out of the road on their own side, and a little further along it, away from the car.
            int to = Math.Clamp(i + 1 + rng.Next(2), 0, route.Count - 1); Vector3 home = world.OnGround(i, s * on), safe = world.OnGround(to, s * off);
            if (Mathf.Abs(safe.Y - home.Y) > 0.7f || world.Occupied(safe) || Runners.Any(r => r.Home.DistanceTo(home) < 0.8f || r.Safe.DistanceTo(safe) < 0.7f)) return;
            Runners.Add(new Runner { Home = home, Safe = safe, Refuge = safe, At = home, Index = i, At_m = route.At(i), Speed = 4.4f + 1.5f * R(), Nerve = 1.0f + 1.1f * R() * R(), Returns = R() < 0.6f, Seed = rng.Next(), Yaw = ToCar(i) + (R() - 0.5f) * 0.6f });
        }

        // Every runner gets five pictures of the same person: looking, three steps of running, cheering.
        StageWorld.Act[] acts = [StageWorld.Act.Look, StageWorld.Act.RunA, StageWorld.Act.RunMid, StageWorld.Act.RunB, StageWorld.Act.Cheer];
        var made = new MeshBuffer[Runners.Count, acts.Length];
        Parallel.For(0, Runners.Count, k => { for (int a = 0; a < acts.Length; a++) StageWorld.Person(made[k, a] = new MeshBuffer(), Transform3D.Identity, new Random(Runners[k].Seed), summer, acts[a]); });
        for (int k = 0; k < Runners.Count; k++)
        {
            var r = Runners[k];
            r.Frames = Enumerable.Range(0, acts.Length).Select(a => made[k, a].Mesh(Textures.Plain)).ToArray();
            r.Node = new Node3D(); r.Node.AddChild(r.Body = new MeshInstance3D { Mesh = r.Frames[0], VisibilityRangeEnd = 330 }); AddChild(r.Node);
            Show(r, 0);
        }
    }

    /// <summary>Direction from which the car comes, as a turn about the vertical.</summary>
    float ToCar(int i) { var d = world.Route.Dir[i]; return Mathf.Atan2(d.X, d.Y); }

    /// <summary>Everybody back to where they stood, for a new start.</summary>
    public void Restart()
    {
        _hint = -1;
        foreach (var r in Runners) { r.Mood = Mood.Watching; r.At = r.Home; r.Lift = 0; r.Clock = 0; r.Yaw = ToCar(r.Index); r.Closest = r.Spare = 99; r.Jump = 0; r.Dodge = 0; r.Safe = r.Refuge; r.Ran = r.Leapt = r.Passed = false; Show(r, 0); }
    }

    static void Show(Runner r, int frame)
    {
        if (r.Body.Mesh != r.Frames[frame]) r.Body.Mesh = r.Frames[frame];
        r.Node.Transform = new Transform3D(new Basis(Vector3.Up, r.Yaw) * new Basis(Vector3.Right, frame is >= 1 and <= 3 ? -0.16f : 0), r.At + Vector3.Up * r.Lift);
    }

    public override void _Process(double delta)
    {
        if (world.CarNow is { } now) { var (at, facing, velocity) = now(); Step(Mathf.Min((float)delta, 0.05f), at, facing, velocity); }
    }

    /// <summary>One moment of everybody's life. The check calls this with a made-up car.</summary>
    public void Step(float dt, Vector3 car, Basis facing, Vector3 velocity)
    {
        var route = world.Route;
        _hint = route.Nearest(car.X, car.Z, _hint); float speed = velocity.Length(), along = velocity.X * route.Dir[_hint].X + velocity.Z * route.Dir[_hint].Y;
        var toLocal = facing.Inverse(); float side = route.Side(_hint, car.X, car.Z);
        foreach (var r in Runners)
        {
            float ahead = (r.Index - _hint) * StageRoute.Step; // along the road, positive = the car has yet to come
            if (ahead > 260 || ahead < -140) { if (r.Mood == Mood.Cheering) { r.Mood = Mood.Watching; r.At = r.Safe; } continue; }
            r.Clock += dt; var stood = r.At;
            LookOut(r, car, velocity, speed, along > 1 ? (ahead - CarFront) / along : 99, side);
            float gap = Mathf.Max(0, ahead - CarFront), left = along > 1 ? gap / along : 99; // seconds until the car is here

            switch (r.Mood)
            {
                case Mood.Watching:
                    if (r.At.DistanceTo(r.Home) > 0.3f) break; // already safe and done
                    Turn(r, Mathf.Atan2(r.At.X - car.X, r.At.Z - car.Z), dt * 4);
                    // Time to reach the edge of the asphalt, not the safe spot behind it: that is what makes it close.
                    float edge = route.Width[r.Index] / 2 + 0.25f - Mathf.Abs(route.Side(r.Index, r.Home.X, r.Home.Z)), need = Mathf.Max(0.15f, edge) * 1.12f / r.Speed + 0.06f;
                    if (ahead > -3 && (left < need + r.Nerve || car.DistanceTo(r.At) < 9 && speed > 0.7f)) { r.Mood = Mood.Running; r.Ran = true; r.Clock = 0; }
                    Show(r, 0);
                    break;
                case Mood.Running or Mood.Leaping:
                    // Panic helps: the closer the car, the faster they go.
                    float hurry = r.Mood == Mood.Leaping ? 1.9f : r.Dodge != 0 ? 1.45f : 1 + 0.35f * Mathf.Clamp(1 - left / 1.2f, 0, 1); Vector3 way = r.Safe - r.At; way.Y = 0; float step = r.Speed * hurry * dt;
                    if (way.Length() <= step) { r.At = r.Safe; r.Mood = Mood.Cheering; r.Clock = 0; r.Lift = 0; if (r.Spare > 98) r.Spare = left; Show(r, 0); break; }
                    r.At += way.Normalized() * step; r.At.Y = Mathf.Lerp(r.At.Y, world.GroundHeight(r.At.X, r.At.Z), 1 - Mathf.Exp(-20 * dt));
                    r.Lift = r.Mood == Mood.Leaping ? Mathf.Max(0, 0.55f * Mathf.Sin(Mathf.Min(r.Clock / 0.45f, 1) * Mathf.Pi)) : 0.05f * Mathf.Abs(Mathf.Sin(r.Clock * 17));
                    if (r.Spare > 98 && Mathf.Abs(route.Side(r.Index, r.At.X, r.At.Z)) > route.Width[r.Index] / 2) r.Spare = left; // off the asphalt
                    Turn(r, Mathf.Atan2(-way.X, -way.Z), dt * 14);
                    Show(r, new[] { 1, 2, 3, 2 }[(int)(r.Clock * 11 * hurry) % 4]);
                    break;
                case Mood.Cheering:
                    Turn(r, Mathf.Atan2(r.At.X - car.X, r.At.Z - car.Z), dt * 9);
                    bool party = ahead < 6 && r.Clock < 5; r.Lift = party ? 0.13f * Mathf.Abs(Mathf.Sin(r.Clock * 8)) : 0;
                    if (r.Returns && ahead < -45 && r.Clock > 2.5f) { r.Mood = Mood.Strolling; r.Clock = 0; }
                    Show(r, party ? 4 : 0);
                    break;
                case Mood.Strolling:
                    Vector3 back = r.Home - r.At; back.Y = 0; if (ahead > -8 && car.DistanceTo(r.At) < 25) { r.Mood = Mood.Running; break; } // it came back!
                    if (back.Length() < 0.1f) { r.At = r.Home; r.Mood = Mood.Watching; break; }
                    r.At += back.Normalized() * Mathf.Min(1.5f * dt, back.Length()); r.At.Y = world.GroundHeight(r.At.X, r.At.Z); r.Lift = 0; Turn(r, Mathf.Atan2(-back.X, -back.Z), dt * 6);
                    Show(r, new[] { 0, 2 }[(int)(r.Clock * 4) % 2]);
                    break;
            }

            // The rule: never touched. Where the car is or will be in a moment, there is no one.
            if (r.At.DistanceSquaredTo(car) < 90)
            {
                Vector3 p = toLocal * (r.At - car); float reach = CarFront + Mathf.Max(0, speed) * 0.10f, wide = CarHalfWidth + Clear;
                if (Mathf.Abs(p.X) < wide && p.Z > -reach && p.Z < CarBack + Clear)
                {
                    if (r.Mood != Mood.Leaping) { r.Mood = Mood.Leaping; r.Clock = 0; r.Leapt = true; }
                    Vector3 away = toLocal * (r.Safe - car); p.X = wide * (Mathf.Abs(p.X) > 0.4f ? Mathf.Sign(p.X) : away.X >= 0 ? 1 : -1); r.At = car + facing * p;
                    r.At.Y = world.GroundHeight(r.At.X, r.At.Z); if ((r.Safe - r.At).Dot(facing.X * p.X) < 0) r.Safe = r.At + facing.X * Mathf.Sign(p.X) * 1.2f; // don't cross in front of it
                    Show(r, 1); p = toLocal * (r.At - car);
                }
                float dx = Mathf.Max(0, Mathf.Abs(p.X) - CarHalfWidth), dz = Mathf.Max(0, Mathf.Max(-p.Z - CarFront, p.Z - CarBack)); r.Closest = Mathf.Min(r.Closest, Mathf.Sqrt(dx * dx + dz * dz));
            }
            r.Jump = Mathf.Max(r.Jump, new Vector2(r.At.X - stood.X, r.At.Z - stood.Z).Length() - 12 * dt);
            if (ahead < 0) r.Passed = true;
        }
    }

    /// <summary>
    /// Is the car heading for this person? Then they run sideways out of its path in good time, off the road if there is time
    /// for it, whichever side is closer if not. This also saves those beside the road from a car that runs wide.
    /// </summary>
    /// <param name="arrives">Seconds until the car is here if it follows the road.</param>
    /// <param name="side">Where the car is across the road.</param>
    void LookOut(Runner r, Vector3 car, Vector3 velocity, float speed, float arrives, float side)
    {
        const float Early = 1.7f, Wide = CarHalfWidth + Clear + 0.45f;
        if (speed < 3 || r.Mood == Mood.Leaping) { r.Dodge = 0; return; }
        Vector3 v = new Vector3(velocity.X, 0, velocity.Z).Normalized(), right = new(-v.Z, 0, v.X), to = r.At - car; to.Y = 0;
        float left = (to.Dot(v) - CarFront) / speed, miss = to.Dot(right);
        if (left is < -0.15f or > Early || Mathf.Abs(miss) > Wide)
        {
            // Not straight ahead, but perhaps round the bend: the same if it stays on its line along the road.
            var d = world.Route.Dir[r.Index]; right = new(-d.Y, 0, d.X); left = arrives; miss = world.Route.Side(r.Index, r.At.X, r.At.Z) - side;
        }
        if (left is < -0.15f or > Early || Mathf.Abs(miss) > Wide) { if (left < -0.15f || left > Early) r.Dodge = 0; return; }
        if (r.Dodge == 0)
        {
            int off = (r.Refuge - r.At).Dot(right) + Outward(r) >= 0 ? 1 : -1, near = miss >= 0 ? 1 : -1;
            r.Dodge = (Wide - off * miss) / (r.Speed * 1.45f) < left - 0.25f ? off : near;
        }
        var spot = r.At + right * (r.Dodge * (Wide - r.Dodge * miss + 0.4f)); spot.Y = world.GroundHeight(spot.X, spot.Z);
        // Whoever is already running off the road keeps going if that is far enough.
        if ((r.Safe - r.At).Dot(right) * r.Dodge < (spot - r.At).Dot(right) * r.Dodge) r.Safe = spot;
        if (r.Mood != Mood.Running) { r.Mood = Mood.Running; r.Clock = 0; r.Ran = true; }

        // The side of the road they belong to, for someone who already stands at their refuge.
        float Outward(Runner q) { var d = world.Route.Dir[q.Index]; return 0.5f * (new Vector3(-d.Y, 0, d.X) * world.Route.Side(q.Index, q.Refuge.X, q.Refuge.Z)).Dot(right); }
    }

    static void Turn(Runner r, float to, float amount) => r.Yaw += Mathf.Clamp(Mathf.AngleDifference(r.Yaw, to), -amount, amount);
}
