using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;

namespace RallySim;

/// <summary>
/// The pivots of one axle, as in the car file: right-hand wheel, metres, x from the middle of the car outwards, y up from the
/// ground at ride height 0, z backwards from the middle of the wheel.
/// </summary>
public sealed class AxleSpec
{
    /// <summary>Height of the wheel's middle in the position the points are given for.</summary>
    public float Hub { get; set; }
    /// <summary>Rods between car and wheel carrier, each [on the car, on the carrier]. A wishbone is two that share an end.</summary>
    public float[][][] Links { get; set; } = [];
    /// <summary>[top mount, lower end of the leg on the carrier], for an axle with struts.</summary>
    public float[][] Strut { get; set; } = [];
    /// <summary>The track rod of a steered axle, as a link. The rack moves its inner end sideways.</summary>
    public float[][] Tie { get; set; } = [];
    /// <summary>For a live axle, one stiff beam from wheel to wheel: [height of the guide in the middle that holds it sideways, distance of the
    /// springs from the middle]. Links then holds only its two rods lengthwise, the lower one first; a guide in the middle counts as one. Empty for
    /// independent wheels.</summary>
    public float[] Beam { get; set; } = [];
    public bool Solid => Beam.Length == 2;
}

/// <summary>Where a wheel stands and how it moves, seen from the car. Sideways is outwards, so it holds for both sides.</summary>
public struct WheelPose
{
    /// <summary>Middle of the wheel and foot of the tyre, measured from where the foot is at rest.</summary>
    public Vector3 Hub, Foot;
    /// <summary>Direction of the wheel's axle, outwards.</summary>
    public Vector3 Axle;
    /// <summary>Travel of the spring, and its share of the wheel's travel.</summary>
    public float Spring, SpringRise;
    /// <summary>How far foot (out) and hub (back), seen along the wheel as it is turned, move and how far the carrier turns forward for
    /// each metre the wheel goes up. These are what decides roll centre, anti-dive and anti-squat.</summary>
    public float FootOut, HubBack, Turn;
    /// <summary>The same for each radian of steering outwards, and how much of it this wheel follows.</summary>
    public float SteerOut, SteerBack, SteerTurn, SteerSpring, SteerShare;
    /// <summary>Radians. Camber is negative with the top leaning in, toe positive with the front pointing in.</summary>
    public readonly float Camber => -MathF.Asin(Axle.Y);
    public readonly float Toe => MathF.Atan2(-Axle.Z, Axle.X);
}

/// <summary>
/// Works out once how one axle's rods guide the wheel over the whole travel and steering, then answers from a table. Nothing
/// here is a setting: camber change, bump steer, Ackermann, trail and roll centre all follow from where the pivots are.
/// </summary>
public sealed class Suspension
{
    const int Rows = 25, Columns = 21; // travel, steering
    static readonly ConcurrentDictionary<string, Suspension> Known = new();
    readonly int _columns;
    readonly float _low, _step, _lock;
    readonly WheelPose[] _table;

    /// <param name="hubDrop">How much lower than in the points given the hub sits on its carrier. Setups with more ground
    /// clearance use such carriers, so that the rods don't hang down.</param>
    /// <param name="maxSteer">Largest mean steering angle of the two wheels, rad. 0 for an axle that doesn't steer.</param>
    public static Suspension Of(AxleSpec axle, string name, float halfTrack, float radius, float rideHeight, float droop, float bump, float maxSteer, float camber, float toe, float hubDrop)
    {
        // The same car is built many times over, and the table never changes.
        var numbers = axle.Links.SelectMany(l => l).Concat(axle.Strut).Concat(axle.Tie).SelectMany(p => p).Concat(axle.Beam).Concat([axle.Hub, axle.Links.Length, axle.Beam.Length, axle.Strut.Length, axle.Tie.Length, halfTrack, radius, rideHeight, droop, bump, maxSteer, camber, toe, hubDrop]);
        string key = string.Join(' ', numbers.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));
        return Known.GetOrAdd(key, _ => new Suspension(axle, name, halfTrack, radius, rideHeight, droop, bump, maxSteer, camber, toe, hubDrop));
    }

    Suspension(AxleSpec axle, string name, float halfTrack, float radius, float rideHeight, float droop, float bump, float maxSteer, float camber, float toe, float hubDrop)
    {
        bool steers = maxSteer > 0;
        if (axle.Beam.Length is not (0 or 2)) throw new InvalidDataException($"{name}: a beam needs two numbers, the height of its guide and the distance of its springs from the middle");
        // Going straight up, a beam keeps its wheels upright and in line. Three rods from far away do just that; what happens when it tilts is
        // up to the vehicle, which knows both wheels.
        if (axle.Solid) axle = new AxleSpec { Hub = axle.Hub, Links = [.. axle.Links, .. new[] { (0f, 0f), (0.2f, 0f), (0f, 0.2f) }.Select(p => new[] { new[] { halfTrack - 500, axle.Hub + p.Item1, p.Item2 }, new[] { halfTrack, axle.Hub + p.Item1, p.Item2 } })] };
        if (axle.Links.Any(l => l.Length != 2 || l.Any(p => p.Length != 3)) || axle.Strut.Length is not (0 or 2) || axle.Strut.Any(p => p.Length != 3) || axle.Tie.Any(p => p.Length != 3))
            throw new InvalidDataException($"{name}: every pivot needs three numbers, every rod two pivots");
        if (steers != (axle.Tie.Length == 2)) throw new InvalidDataException($"{name}: a steered axle needs a tie rod, another must not have one");
        if (axle.Links.Length + axle.Tie.Length / 2 + axle.Strut.Length != 5) throw new InvalidDataException($"{name}: five rods must hold the wheel, a strut counts as two");

        var solver = new Solver(axle, halfTrack, radius, hubDrop);
        float rest = -rideHeight;
        solver.Align(rest, camber * MathF.PI / 180, toe * MathF.PI / 180);
        _columns = steers ? Columns : 1; _lock = maxSteer;
        _low = -droop - 0.02f; _step = (droop + bump + 0.06f) / (Rows - 1);

        // How far the rack moves for each steering angle, taken as the mean of both wheels.
        var rack = new double[_columns];
        double Mean(double s) { double a = (solver.Outwards(rest, s) - solver.Outwards(rest, -s)) / 2; return double.IsFinite(a) ? a : throw new InvalidDataException($"{name}: the rods jam when steering"); }
        for (int c = 0; c < _columns / 2; c++)
        {
            double want = maxSteer * (1 - c / (double)(_columns / 2)), lo = 0, hi = 0.01;
            double way = Math.Sign(Mean(0.002));
            while (Mean(way * hi) < want) { lo = hi; hi += 0.01; if (hi > 0.3) throw new InvalidDataException($"{name}: the rods can't steer the wheels {want * 57.3:F0} degrees"); }
            for (int i = 0; i < 24; i++) { double mid = (lo + hi) / 2; if (Mean(way * mid) < want) lo = mid; else hi = mid; }
            rack[c] = -way * lo; rack[_columns - 1 - c] = way * lo;
        }

        var raw = new Solver.State[Rows * _columns];
        for (int c = 0; c < _columns; c++)
        {
            solver.Restart();
            for (int r = 0; r < Rows; r++)
            {
                // From the middle out, so every solution starts next to the last one.
                int k = r <= Rows / 2 ? Rows / 2 - r : r; if (r == Rows / 2 + 1) solver.Restart();
                raw[k * _columns + c] = solver.At(rest + _low + k * _step, rack[c]) ?? throw new InvalidDataException($"{name}: the rods jam at {(_low + k * _step) * 1000:F0} mm of travel");
            }
        }
        solver.Restart(); var still = solver.At(rest, 0)!.Value;

        // Spring travel is measured by the lower joint, counted as the wheel travel that takes it there when driving straight.
        double Rise(int r) => raw[r * _columns + _columns / 2].Joint;
        float Spring(double joint)
        {
            int r = 0; while (r < Rows - 2 && Rise(r + 1) < joint) r++;
            return _low + (float)(r + (joint - Rise(r)) / (Rise(r + 1) - Rise(r))) * _step;
        }
        for (int r = 0; r < Rows - 1; r++) if (Rise(r + 1) <= Rise(r)) throw new InvalidDataException($"{name}: the lower rod folds over");

        _table = new WheelPose[raw.Length];
        for (int i = 0; i < raw.Length; i++) { var s = raw[i]; _table[i] = new WheelPose { Hub = s.Hub - still.Foot, Foot = s.Foot - still.Foot, Axle = s.Axle, Spring = Spring(s.Joint) }; }
        float turnStep = _columns > 1 ? 2 * maxSteer / (_columns - 1) : 1;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < _columns; c++)
            {
                ref var p = ref _table[r * _columns + c];
                int r0 = Math.Max(0, r - 1), r1 = Math.Min(Rows - 1, r + 1), c0 = Math.Max(0, c - 1), c1 = Math.Min(_columns - 1, c + 1);
                int a = r0 * _columns + c, b = r1 * _columns + c; float h = (r1 - r0) * _step;
                // Along the wheel's own directions, turned as it is, because the tyre's forces act along them.
                var side = Vector3.Normalize(new(p.Axle.X, 0, p.Axle.Z)); var back = new Vector3(-side.Z, 0, side.X);
                p.FootOut = Vector3.Dot(_table[b].Foot - _table[a].Foot, side) / h; p.HubBack = Vector3.Dot(_table[b].Hub - _table[a].Hub, back) / h;
                p.SpringRise = (_table[b].Spring - _table[a].Spring) / h; p.Turn = -(float)(raw[b].Pitch - raw[a].Pitch) / h;
                if (_columns == 1) continue;
                a = r * _columns + c0; b = r * _columns + c1; h = (c1 - c0) * turnStep;
                p.SteerOut = Vector3.Dot(_table[b].Foot - _table[a].Foot, side) / h; p.SteerBack = Vector3.Dot(_table[b].Hub - _table[a].Hub, back) / h;
                p.SteerSpring = (_table[b].Spring - _table[a].Spring) / h; p.SteerTurn = -(float)(raw[b].Pitch - raw[a].Pitch) / h;
                p.SteerShare = (_table[a].Toe - _table[b].Toe) / h;
            }
    }

    /// <param name="travel">Travel from rest, metres, positive with the wheel up.</param>
    /// <param name="steer">Steering angle, rad, positive when this wheel turns outwards.</param>
    public WheelPose At(float travel, float steer = 0)
    {
        float y = Math.Clamp((travel - _low) / _step, 0, Rows - 1.001f); int r = (int)y; y -= r;
        float x = _columns == 1 ? 0 : Math.Clamp((steer / _lock + 1) * (_columns - 1) / 2, 0, _columns - 1.001f); int c = (int)x; x -= c;
        int i = r * _columns + c, side = _columns == 1 ? 0 : 1;
        ref var a = ref _table[i]; ref var b = ref _table[i + side]; ref var d = ref _table[i + _columns]; ref var e = ref _table[i + _columns + side];
        float wa = (1 - x) * (1 - y), wb = x * (1 - y), wd = (1 - x) * y, we = x * y;
        return new WheelPose
        {
            Hub = a.Hub * wa + b.Hub * wb + d.Hub * wd + e.Hub * we,
            Foot = a.Foot * wa + b.Foot * wb + d.Foot * wd + e.Foot * we,
            Axle = Vector3.Normalize(a.Axle * wa + b.Axle * wb + d.Axle * wd + e.Axle * we),
            Spring = a.Spring * wa + b.Spring * wb + d.Spring * wd + e.Spring * we,
            SpringRise = a.SpringRise * wa + b.SpringRise * wb + d.SpringRise * wd + e.SpringRise * we,
            FootOut = a.FootOut * wa + b.FootOut * wb + d.FootOut * wd + e.FootOut * we,
            HubBack = a.HubBack * wa + b.HubBack * wb + d.HubBack * wd + e.HubBack * we,
            Turn = a.Turn * wa + b.Turn * wb + d.Turn * wd + e.Turn * we,
            SteerOut = a.SteerOut * wa + b.SteerOut * wb + d.SteerOut * wd + e.SteerOut * we,
            SteerBack = a.SteerBack * wa + b.SteerBack * wb + d.SteerBack * wd + e.SteerBack * we,
            SteerTurn = a.SteerTurn * wa + b.SteerTurn * wb + d.SteerTurn * wd + e.SteerTurn * we,
            SteerSpring = a.SteerSpring * wa + b.SteerSpring * wb + d.SteerSpring * wd + e.SteerSpring * we,
            SteerShare = a.SteerShare * wa + b.SteerShare * wb + d.SteerShare * wd + e.SteerShare * we,
        };
    }

    /// <summary>Finds the position of the wheel carrier in which every rod has its own length.</summary>
    sealed class Solver
    {
        public readonly record struct State(Vector3 Hub, Vector3 Foot, Vector3 Axle, double Joint, double Pitch);
        readonly record struct V(double X, double Y, double Z)
        {
            public static V operator +(V a, V b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static V operator -(V a, V b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static V operator *(V a, double k) => new(a.X * k, a.Y * k, a.Z * k);
            public double Dot(V o) => X * o.X + Y * o.Y + Z * o.Z;
            public V Cross(V o) => new(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
            public double Length => Math.Sqrt(Dot(this));
            public Vector3 Single => new((float)X, (float)Y, (float)Z);
        }

        readonly V _hub; readonly double _radius;
        readonly (V car, V carrier, double length)[] _rods; readonly bool _strut, _tie; readonly V _top, _leg, _e1, _e2;
        readonly double[] _pose = new double[6]; // shift of the hub, turn as a rotation vector
        V _axle = new(1, 0, 0);

        public Solver(AxleSpec a, float halfTrack, float radius, float drop)
        {
            static V P(float[] p) => new(p[0], p[1], p[2]);
            _hub = new(halfTrack, a.Hub, 0); _radius = radius; _tie = a.Tie.Length == 2; _strut = a.Strut.Length == 2;
            _rods = [.. a.Links.Concat(_tie ? [a.Tie] : []).Select(l => (P(l[0]), P(l[1]) - _hub + new V(0, drop, 0), (P(l[0]) - P(l[1])).Length))];
            if (!_strut) return;
            _top = P(a.Strut[0]); _leg = P(a.Strut[1]) - _hub + new V(0, drop, 0); var d = _top - P(a.Strut[1]); d *= 1 / d.Length;
            _e1 = d.Cross(new(0, 0, 1)); _e1 *= 1 / _e1.Length; _e2 = d.Cross(_e1);
        }

        public void Restart() => Array.Clear(_pose);

        static V Turned(V v, double[] p)
        {
            var w = new V(p[3], p[4], p[5]); double a = w.Length; if (a < 1e-12) return v + w.Cross(v);
            var k = w * (1 / a); return v * Math.Cos(a) + k.Cross(v) * Math.Sin(a) + k * (k.Dot(v) * (1 - Math.Cos(a)));
        }

        V Foot(double[] p)
        {
            // The lowest point of the wheel: straight down within its own plane.
            var a = Turned(_axle, p); var down = new V(0, -1, 0) - a * -a.Y; return _hub + new V(p[0], p[1], p[2]) + down * (_radius / down.Length);
        }

        void Miss(double[] p, double foot, double rack, double[] miss)
        {
            var at = _hub + new V(p[0], p[1], p[2]); int n = 0;
            for (int i = 0; i < _rods.Length; i++)
            {
                var (car, carrier, length) = _rods[i]; if (_tie && i == _rods.Length - 1) car += new V(rack, 0, 0);
                miss[n++] = (at + Turned(carrier, p) - car).Length - length;
            }
            if (_strut) { var t = _top - at - Turned(_leg, p); miss[n++] = t.Dot(Turned(_e1, p)); miss[n++] = t.Dot(Turned(_e2, p)); }
            miss[n] = Foot(p).Y - foot;
        }

        bool Solve(double foot, double rack)
        {
            double[] m = new double[6], q = new double[6], trial = new double[6]; var j = new double[6, 7];
            for (int round = 0; round < 40; round++)
            {
                Miss(_pose, foot, rack, m);
                if (m.Max(Math.Abs) < 1e-9) return true;
                for (int c = 0; c < 6; c++)
                {
                    const double e = 1e-6; _pose.CopyTo(trial, 0); trial[c] += e; Miss(trial, foot, rack, q);
                    for (int r = 0; r < 6; r++) j[r, c] = (q[r] - m[r]) / e;
                }
                for (int r = 0; r < 6; r++) j[r, 6] = -m[r];
                for (int c = 0; c < 6; c++)
                {
                    int best = c; for (int r = c + 1; r < 6; r++) if (Math.Abs(j[r, c]) > Math.Abs(j[best, c])) best = r;
                    if (Math.Abs(j[best, c]) < 1e-9) return false;
                    for (int k = 0; k < 7; k++) (j[c, k], j[best, k]) = (j[best, k], j[c, k]);
                    for (int r = 0; r < 6; r++) { if (r == c) continue; double f = j[r, c] / j[c, c]; for (int k = c; k < 7; k++) j[r, k] -= f * j[c, k]; }
                }
                // Short steps: a rod must not flip over to its other solution.
                double most = 0; for (int c = 0; c < 6; c++) most = Math.Max(most, Math.Abs(j[c, 6] / j[c, c]));
                for (int c = 0; c < 6; c++) _pose[c] += j[c, 6] / j[c, c] * Math.Min(1, 0.15 / most);
            }
            return false;
        }

        /// <summary>Sets the wheel on its carrier so that it has this camber and toe at rest, as in a workshop.</summary>
        public void Align(double foot, double camber, double toe)
        {
            for (int i = 0; i < 6; i++)
            {
                if (!Solve(foot, 0)) throw new InvalidDataException("The suspension doesn't reach its own rest position");
                double level = Math.Cos(camber); var want = new V(level * Math.Cos(toe), -Math.Sin(camber), -level * Math.Sin(toe));
                var back = new[] { 0, 0, 0, -_pose[3], -_pose[4], -_pose[5] }; _axle = Turned(want, back);
            }
        }

        /// <summary>Angle by which the wheel has turned outwards from rest.</summary>
        public double Outwards(double foot, double rack)
        {
            Restart(); for (int i = 1; i <= 4; i++) if (!Solve(foot, rack * i / 4)) return double.NaN;
            var a = Turned(_axle, _pose); Restart(); Solve(foot, 0); var b = Turned(_axle, _pose); return Math.Atan2(a.Z, a.X) - Math.Atan2(b.Z, b.X);
        }

        public State? At(double foot, double rack)
        {
            if (!Solve(foot, rack)) return null;
            var first = _rods[0].carrier; var up = Turned(new V(0, 1, 0), _pose);
            return new((_hub + new V(_pose[0], _pose[1], _pose[2])).Single, Foot(_pose).Single, Turned(_axle, _pose).Single, (_hub + new V(_pose[0], _pose[1], _pose[2]) + Turned(first, _pose)).Y, Math.Atan2(up.Z, up.Y));
        }
    }
}
