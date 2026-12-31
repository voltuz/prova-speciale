namespace RallySim;

/// <summary>
/// One line of the co-driver's book: a bend, or something on a straight that the driver must know (Grade -1).
/// Clip is the name of its recording and spells out everything it says: "in_r4_tightens2_dontcut" is "in destra quattro chiude due, non tagliare".
/// </summary>
public sealed record PaceCall(float At, float Length, int Grade, bool Right, string Link, string[] Words)
{
    /// <summary>Metres to the next call as they are read out, 0 when the next one is linked or follows too closely.</summary>
    public int Gap { get; set; }
    /// <summary>
    /// What he says before it, if anything: "brake" (frena!) where a lot of speed has to go, "caution" (attenzione) where a mistake ends badly or the road
    /// does the unexpected, "watch" (occhio) for something small to look out for.
    /// </summary>
    public string Warn { get; init; } = "";
    /// <summary>How fast a good driver goes through it, m/s.</summary>
    public float Speed { get; init; }
    public bool Bend => Grade >= 0;
    string Core => (Link == "" ? "" : Link + "_") + (Bend ? (Right ? "r" : "l") + Grade : "");
    /// <summary>Only side and number, for when there is no time for more.</summary>
    public string Brief => Bend ? Core : Clip;
    public string Clip => Core + (Words.Length == 0 ? "" : (Bend ? "_" : "") + string.Join("_", Words));
}

/// <summary>
/// Writes pace notes like a crew on its reconnaissance. A bend is judged by how fast the car gets through it on the line it
/// would really take, not by its radius on the map. Kinks that need no thought are left out and count as straight; bends that
/// are driven as one are called as one; and a word is added only where the driver does something else because of it.
/// </summary>
public static class PaceNotes
{
    const float Side = 8.6f, Brake = 7.5f, Top = 44, Step = StageRoute.Step;
    /// <summary>Metres that are ever read out.</summary>
    public static readonly int[] Distances = [30, 40, 50, 60, 70, 80, 100, 120, 150, 200, 250, 300, 400];
    static readonly float[] Class = [0, 48, 60, 74, 92, 114]; // km/h from which a bend is a 1, 2, 3, 4, 5, 6
    // On gravel a car is slower everywhere. A number stands for the shape of a bend, so the limits between them come down with the grip.
    const float LooseSide = 6.3f, LooseBrake = 5.4f, LooseTop = 40;
    static bool Loose(StageRoute r) => r.File.Surface == "gravel";
    /// <summary>What a speed on this stage would be on dry asphalt.</summary>
    static float AsOnTarmac(StageRoute r, float v) => Loose(r) ? v * MathF.Sqrt(Side / LooseSide) : v;

    sealed class Bend
    {
        public int From, To, Sign; public float Angle, Speed, First, Second; public bool Flat, Hairpin, Double;
        public int Length => (int)((To - From) * Step);
    }

    /// <summary>The smoothest line through the road, as curvature at each sample: wide in, across the apex, wide out.</summary>
    public static float[] Line(StageRoute r)
    {
        float[] off = [];
        int last = 0;
        foreach (int skip in new[] { 8, 4, 2 }) // from coarse to fine, each starting from the one before
        {
            int n = (r.Count - 1) / skip + 1; float h = skip * Step; var o = new float[n]; var k = new float[n]; var room = new float[n];
            for (int i = 0; i < n; i++)
            {
                float sum = 0; int c = 0; for (int j = Math.Max(0, i * skip - skip / 2); j <= Math.Min(r.Count - 1, i * skip + skip / 2); j++) { sum += r.Curve[j]; c++; }
                k[i] = sum / c; room[i] = MathF.Max(0.2f, r.Width[i * skip] / 2 - 1.15f);
                if (last > 0) { float at = i * skip / (float)last; int a = Math.Min((int)at, off.Length - 1), b = Math.Min(a + 1, off.Length - 1); o[i] = Math.Clamp(off[a] + (off[b] - off[a]) * (at - a), -room[i], room[i]); }
            }
            float C(int i) => k[i] + (o[i - 1] - 2 * o[i] + o[i + 1]) / (h * h);
            for (int round = 0; round < 500; round++)
                for (int q = 2; q < n - 2; q++)
                {
                    int i = (round & 1) == 0 ? q : n - 1 - q;
                    // The offset here that makes the squared curvature of this point and its neighbours smallest.
                    float want = o[i] - h * h * (C(i - 1) - 2 * C(i) + C(i + 1)) / 6;
                    o[i] = Math.Clamp(o[i] + 1.5f * (want - o[i]), -room[i], room[i]);
                }
            off = o; last = skip;
        }
        var line = new float[r.Count]; float fine = last * Step;
        for (int i = 0; i < r.Count; i++)
        {
            float At(int j) { j = Math.Clamp(j, 1, off.Length - 2); return (off[j - 1] - 2 * off[j] + off[j + 1]) / (fine * fine); }
            int a = i / last; float t = (i % last) / (float)last; line[i] = r.Curve[i] + At(a) + (At(a + 1) - At(a)) * t;
        }
        var smooth = new float[r.Count]; // a car cannot follow a jolt of a few metres
        for (int i = 0; i < r.Count; i++) { float s = 0; int c = 0; for (int j = Math.Max(0, i - 3); j <= Math.Min(r.Count - 1, i + 3); j++) { s += line[j]; c++; } smooth[i] = s / c; }
        return smooth;
    }

    /// <summary>What the line allows at each sample, and what a car reaches between the bends, both in m/s.</summary>
    public static (float[] Limit, float[] Speed) Pace(StageRoute r, float[] line)
    {
        var (side, brake, top) = Loose(r) ? (LooseSide, LooseBrake, LooseTop) : (Side, Brake, Top);
        var limit = line.Select(c => MathF.Min(top * 1.5f, MathF.Sqrt(side / MathF.Max(MathF.Abs(c), 1e-4f)))).ToArray(); var v = limit.Select(x => MathF.Min(top, x)).ToArray();
        v[0] = 0; for (int i = 1; i <= r.StartIndex; i++) v[i] = 0.5f;
        for (int i = r.StartIndex + 1; i < r.Count; i++) { float pull = MathF.Min(Loose(r) ? 4.6f : 5.5f, 130 / MathF.Max(v[i - 1], 1)) - 9.81f * (r.Pos[i].Y - r.Pos[i - 1].Y) / Step; v[i] = MathF.Min(v[i], MathF.Sqrt(MathF.Max(1, v[i - 1] * v[i - 1] + 2 * pull * Step))); }
        for (int i = r.Count - 2; i >= 0; i--) v[i] = MathF.Min(v[i], MathF.Sqrt(v[i + 1] * v[i + 1] + 2 * brake * Step));
        return (limit, v);
    }

    public static List<PaceCall> Write(StageRoute r)
    {
        var line = Line(r); var (limit, speed) = Pace(r, line);
        int first = r.StartIndex, end = r.FinishIndex;

        // --- Find the bends, and join what is driven as one ---
        var bends = new List<Bend>();
        for (int i = first; i < end;)
        {
            if (MathF.Abs(r.Curve[i]) < 1 / 300f) { i++; continue; }
            int from = i, sign = MathF.Sign(r.Curve[i]); float angle = 0; while (i < end && r.Curve[i] * sign > 1 / 300f) angle += MathF.Abs(r.Curve[i++]) * Step;
            if (angle < 0.10f) continue; // the road only wanders a little
            if (bends.Count > 0 && bends[^1] is var b && b.Sign == sign && (from - b.To) * Step < 16) { b.To = i; b.Angle += angle; }
            else bends.Add(new() { From = from, To = i, Sign = sign, Angle = angle });
        }
        int Grade(float v, bool hairpin) { if (hairpin) return 0; v = AsOnTarmac(r, v); int g = 1; for (int k = 2; k < Class.Length + 1; k++) if (v * 3.6f >= Class[k - 1]) g = k; return g; }
        foreach (var b in bends)
        {
            int n = b.To - b.From; float Peak(float a, float z) => Enumerable.Range(b.From + (int)(a * n), Math.Max(1, (int)((z - a) * n))).Max(j => r.Curve[j] * b.Sign);
            b.First = Peak(0, 0.42f); b.Second = Peak(0.58f, 1); float sharp = Peak(0, 1), middle = Enumerable.Range(b.From + n * 3 / 10, Math.Max(1, n * 4 / 10)).Min(j => r.Curve[j] * b.Sign);
            b.Speed = Enumerable.Range(b.From, n).Min(j => limit[j]); b.Hairpin = b.Angle > 2.2f && 1 / sharp < 25;
            b.Double = !b.Hairpin && b.Angle > 1.0f && middle < 0.4f * MathF.Min(b.First, b.Second);
            // Flat: the car isn't fast enough there for the bend to matter.
            b.Flat = Enumerable.Range(b.From, n).All(j => speed[j] < limit[j] * 0.94f);
        }
        // Left out: flicks that the line swallows. They become part of the distance.
        bends.RemoveAll(b => b.Flat && b.Angle < 0.62f || AsOnTarmac(r, b.Speed) * 3.6f > 140 && b.Angle < 0.9f);

        // --- Crests: how light the car gets, in g ---
        float Light(int i) { int a = Math.Max(0, i - 6), z = Math.Min(r.Count - 1, i + 6); float k = (r.Pos[a].Y - 2 * r.Pos[i].Y + r.Pos[z].Y) / (36 * Step * Step); return -k * speed[i] * speed[i] / 9.81f; }
        var crests = new List<(int At, float Light)>();
        for (int i = first + 10; i < end - 5; i++) { float l = Light(i); if (l > 0.16f && Enumerable.Range(i - 8, 17).All(j => Light(j) <= l)) crests.Add((i, l)); }

        // --- What the road is made of, and what lies across it ---
        static string Ground(StagePiece p) => p.Paint == "stony" ? "rock" : StageRoute.IsLoose(p.Paint) ? "gravel" : "asphalt";
        var things = new List<(int At, string Word)>();
        for (int i = first + 5; i < end - 10; i++) if (Ground(r.Piece[i]) != Ground(r.Piece[i - 1])) things.Add((i, Ground(r.Piece[i]) == "gravel" && Ground(r.Piece[i - 1]) == "rock" ? "smooth" : Ground(r.Piece[i]))); // off the rock is good news
        foreach (var f in r.Fords) things.Add((f.Index, "ford"));
        foreach (int g in r.Gutters) if (speed[g] > 17.5f && g > first + 5 && g < end - 5) things.Add((g, "gutter")); // slower than that it is only a bump
        things.Sort((a, b) => a.At.CompareTo(b.At)); var told = new HashSet<int>(); int rocksTold = -999, voidTold = -999;
        // Rocks where a car ends up that runs wide: from the middle of a bend to a little beyond it.
        bool Rocks(Bend b, Bend? next) { int to = Math.Min(b.To + 11, next == null ? r.Count : next.From + 3); return r.Boulders.Any(o => o.Side == -b.Sign && o.Index >= (b.From + b.To) / 2 && o.Index <= to && o.Out - o.Radius - r.Width[o.Index] / 2 < 1.4f); }

        // --- Put it into words ---
        var calls = new List<PaceCall>(); var used = new HashSet<int>();
        string Inside(int i, int side) => r.Bridge[i] > 0 ? "bridge" : side < 0 ? r.Piece[i].Left : r.Piece[i].Right;
        bool Drop(int i, int side) => r.Piece[i].Cliff && r.Piece[i].Rise == (side < 0 ? "R" : "L");
        for (int k = 0; k < bends.Count; k++)
        {
            var b = bends[k]; var next = k + 1 < bends.Count ? bends[k + 1] : null; int n = b.To - b.From; float gap = k == 0 ? 999 : (b.From - bends[k - 1].To) * Step, after = next == null ? 999 : (next.From - b.To) * Step;
            int g = Grade(b.Speed, b.Hairpin), entry = g; string link = gap < 12 ? "in" : gap < 28 ? "per" : ""; var words = new List<string>();

            // The shape. A bend that gets tighter is named by how it begins, and by what it turns into.
            bool tightens = b.Second > 1.3f * b.First && b.Angle > 0.5f, opens = b.First > 1.45f * b.Second && b.Angle > 0.9f && !b.Hairpin;
            if (b.Double) words.Add("double");
            else if (b.Length > 85 && b.Angle > 0.7f && !b.Hairpin || b.Length / b.Speed > 3.6f && !b.Hairpin) words.Add("long");
            else if (!b.Hairpin && g <= 2 && b.Angle > 0.95f && b.Length < 46) words.Add("sharp");
            if (tightens) { entry = b.Hairpin ? 0 : Math.Min(6, Grade(b.Speed * MathF.Sqrt(b.Second / MathF.Max(b.First, 1e-3f)), false)); if (entry > g) words.Add("tightens" + g); else words.Add("tightens"); }
            else if (opens) words.Add("opens");
            if (b.Flat && g >= 5) words.Add("flat");

            // What is there.
            foreach (var c in crests) if (c.At > b.From - 12 && c.At < b.From + n * 0.7f && used.Add(c.At)) { words.Add("overcrest"); break; }
            int mid = (b.From + b.To) / 2;
            if (Enumerable.Range(b.From, n).Any(j => r.Bridge[j] > 0)) words.Add("onbridge");
            else if (r.Width[Math.Min(b.To + 3, r.Count - 1)] < r.Width[Math.Max(0, b.From - 3)] - 0.65f && r.Width[Math.Min(b.To + 3, r.Count - 1)] < 6) words.Add("narrows");

            // A new kind of road, a stream or a gutter belongs to the bend it lies in, or to the next one if there is no straight to say it on.
            // Only one of them: water first, then the road, then a gutter. What the road becomes behind the middle of a bend can wait for the next.
            string thing = ""; int since = k == 0 ? first : bends[k - 1].To;
            var here = Enumerable.Range(0, things.Count).Where(q => !told.Contains(q) && things[q].At <= b.To && things[q].At >= (k == 0 ? first : bends[k - 1].From) && (things[q].At >= b.From - 9 || (things[q].At - since) * Step < 10 && b.From - things[q].At < 25)).ToArray();
            foreach (string kind in new[] { "ford", "", "gutter" }) if (thing == "" && here.Where(q => kind == "" ? things[q].Word is not ("ford" or "gutter") && things[q].At < (b.From + b.To) / 2 : things[q].Word == kind).DefaultIfEmpty(-1).Last() is >= 0 and var it) { thing = things[it].Word; told.Add(it); }
            foreach (int q in here) if (things[q].Word == "gutter") told.Add(q);
            if (thing != "") words.Add(thing switch { "ford" => "throughford", "gutter" => "ongutter", _ => "on" + thing });
            bool rocks = Rocks(b, next), empty = !rocks && Enumerable.Range((b.From + b.To) / 2, Math.Max(1, (b.To - b.From) / 2 + 4)).Count(j => j < end && Drop(j, -b.Sign) && Inside(j, -b.Sign) == "none") * Step > 14;

            // What to do. Only where a driver would be tempted.
            bool cuts = b.Angle > 0.75f && g is >= 1 and <= 4; int a0 = b.From + n / 5, a1 = b.To - n / 5; var inside = Enumerable.Range(a0, Math.Max(1, a1 - a0)).Select(j => Drop(j, b.Sign) ? "drop" : Inside(j, b.Sign)).ToArray();
            string act = "";
            if (cuts && inside.Any(e => e is "ditch" or "blocks" or "rocks" or "drop")) act = "dontcut";
            else if (cuts && g is 2 or 3 && b.Angle < 1.7f && inside.All(e => e == "none") && r.Piece[mid].Look is not ("village" or "harbour")) act = "cut";
            // The next bend goes the other way and is slower: stay on the inside, or it catches the car on the wrong side of the road.
            bool keep = next != null && after < 28 && next.Sign != b.Sign && !b.Hairpin && Grade(next.Speed, next.Hairpin) is var ng && ng <= 2 && g - ng >= 1;
            if (keep && act != "dontcut") words.Add("keepin");
            else if (entry - g >= 2 && act != "dontcut") words.Add("late"); // turning in early would run out of road where it tightens
            if (act != "" && !(act == "cut" && words.Any(w => w is "keepin" or "late" or "narrows"))) words.Add(act);
            // Nobody listens to more than three things about one bend. The shape and the warning matter most.
            if (rocks) words.Add("rocksout"); else if (empty && (g <= 4 || entry > g) && b.From - voidTold > 75) { words.Add("dropout"); voidTold = b.From; }
            foreach (string least in new[] { "sharp", "ongutter", "cut", "narrows", "keepin", "long", "opens" }) if (words.Count > 3) words.Remove(least);

            // The warning, one at most. If every bend had one, none would count.
            float before = 0; for (int j = Math.Max(k == 0 ? first : (bends[k - 1].From + bends[k - 1].To) / 2, b.From - 50); j < b.From; j++) before = MathF.Max(before, speed[j]);
            string warn = before - b.Speed > 2.1f * (Loose(r) ? LooseBrake : Brake) && g <= 3 ? "brake" // two seconds hard on the pedal
                : entry - g >= 2 || words.Contains("throughford") || words.Contains("dropout") ? "caution"
                : rocks && b.From - rocksTold > 100 || thing is "rock" or "gravel" || words.Contains("overcrest") && g <= 4 ? "watch" : "";
            if (rocks) rocksTold = b.To;
            calls.Add(new(r.At(b.From), b.Length, entry, b.Sign > 0, link, [.. words]) { Speed = b.Speed, Warn = warn });
        }

        // Things on the straights between them.
        bool Free(int i, float room) => calls.All(c => !c.Bend || r.At(i) < c.At - room || r.At(i) > c.At + c.Length + 5);
        void Add(int i, float length, string word, string warn = "") => calls.Add(new(r.At(i), length, -1, false, "", [word]) { Speed = speed[i], Warn = warn });
        foreach (var c in crests) if (c.Light > 0.22f && !used.Contains(c.At) && Free(c.At, 14)) Add(c.At, 6, c.Light > 1.0f ? "jump" : "crest", c.Light > 1.0f ? "caution" : "");
        for (int q = 0; q < things.Count; q++) if (told.Add(q)) Add(things[q].At, 10, things[q].Word, things[q].Word switch { "ford" => "caution", "gutter" or "asphalt" or "smooth" => "", _ => "watch" });
        for (int i = first + 10; i < end - 10; i++)
        {
            if (r.Bridge[i] > 0 && r.Bridge[i - 1] <= 0 && Free(i, 8)) Add(i, 20, "bridge");
            if (r.Piece[i].Rough >= 0.6f && r.Piece[i - 1].Rough < 0.6f) // broken road, said once where it begins
            {
                int to = i; while (to < end && r.Piece[to].Rough >= 0.55f) to++;
                if ((to - i) * Step > 45 && Free(i, 10)) Add(i, 10, "bumpy");
            }
        }
        calls.Sort((a, b) => a.At.CompareTo(b.At));
        for (int k = 0; k < calls.Count; k++)
        {
            var c = calls[k];
            if (!c.Bend && k > 0 && calls[k - 1] is { Bend: false } p && c.At - p.At < 40) { calls.RemoveAt(k--); continue; } // one thing at a time
            if (c.Link != "" && (k == 0 || !calls[k - 1].Bend)) calls[k] = c with { Link = "" };
        }
        for (int k = 0; k + 1 < calls.Count; k++) { float gap = calls[k + 1].At - calls[k].At - calls[k].Length; calls[k].Gap = calls[k + 1].Link != "" || gap < 25 ? 0 : Distances.MinBy(d => MathF.Abs(d - gap)); }
        return calls;
    }
}
