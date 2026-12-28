using Godot;
using RallySim;

namespace RallyGame;

public partial class Hud : Control
{
    public PlayerCar Car = null!;
    public bool Telemetry;
    public CarCamera Camera = null!;
    public StageRun? Run;
    public Settings Settings = null!;
    public string Message = "";
    double _messageTime;

    public void Say(string text, double seconds = 3) { Message = text; _messageTime = seconds; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta) { _messageTime -= delta; QueueRedraw(); }

    void Text(Vector2 at, string s, int size, Color c, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1)
    {
        var font = ThemeDB.FallbackFont;
        DrawString(font, at + Vector2.One, s, align, width, size, new Color(0, 0, 0, 0.7f));
        DrawString(font, at, s, align, width, size, c);
    }

    public override void _Draw()
    {
        var car = Car.Sim; Vector2 size = Size;
        float x = size.X - 176, y = size.Y - 24;
        if (Camera.View != 2 || Settings.CockpitReadout) DrawReadout(car, x, y);

        if (_messageTime > 0)
        {
            Prompts.Text(this, new(0, size.Y * 0.14f - 14), Message, 15, Colors.White, size.X, true);
        }
        if (Telemetry) DrawTelemetry(car);
        if (Run != null) DrawStage(Run, size);
    }

    void DrawStage(StageRun run, Vector2 size)
    {
        if (run.State == StageRun.Phase.Countdown)
        {
            int n = Mathf.CeilToInt(run.CountdownLeft);
            Text(new(0, size.Y * 0.30f), run.World.Route.File.Name, 26, Colors.White, HorizontalAlignment.Center, size.X);
            Text(new(0, size.Y * 0.30f + 24), $"{run.World.Route.Length / 1000:F1} km" + (run.Best is { } b ? $"   best {StageRun.Format(b.Time)}" : ""), 15, new Color("ffd54a"), HorizontalAlignment.Center, size.X);
            string gears = Settings.AutoGears ? "" : "   {Shift down} {Shift up} gears" + (Settings.AutoClutch ? "" : "   {Clutch} clutch");
            Prompts.Text(this, new(185, size.Y * 0.80f), "{Throttle} throttle   {Brake} brake   {Handbrake} handbrake" + gears + "\n{Camera} camera   {Look back} look back   {Reset car} back to the road   {Menu} menu", 13, Colors.White, size.X - 370, true); // clear of the speedometer
            if (n > 0) Text(new(0, size.Y * 0.58f), n.ToString(), 72, n <= 3 ? new Color("ff5a3c") : Colors.White, HorizontalAlignment.Center, size.X);
        }
        else if (run.State == StageRun.Phase.Running && run.Clock < 1.2f) Text(new(0, size.Y * 0.58f), "VIA!", 72, new Color("5fe07a"), HorizontalAlignment.Center, size.X);

        float right = size.X - 16;
        DrawRect(new Rect2(right - 128, 10, 132, 44), new Color(0, 0, 0, 0.45f));
        Text(new(right - 124, 34), StageRun.Format(run.Clock), 24, Colors.White, HorizontalAlignment.Right, 124);
        // How far along the stage, with the splits marked.
        float done = Mathf.Clamp(run.Distance / run.World.Route.Length, 0, 1);
        DrawRect(new Rect2(right - 124, 43, 124, 5), new Color(1, 1, 1, 0.25f)); DrawRect(new Rect2(right - 124, 43, 124 * done, 5), new Color("ffd54a"));
        foreach (float s in run.World.Route.File.Splits) DrawRect(new Rect2(right - 124 + 124 * s / run.World.Route.Length, 41, 2, 9), Colors.White);

        if (run.State == StageRun.Phase.Finished) DrawResult(run, size); else DrawNotes(run, size);
    }

    /// <summary>The next bends as a co-driver would call them: arrow, number (1 tight to 6 fast), distance.</summary>
    void DrawNotes(StageRun run, Vector2 size)
    {
        var next = run.World.Route.Notes.Where(n => n.At + n.Length * 0.55f > run.Distance && n.At < run.Distance + 330).Take(3).ToArray();
        float x = size.X / 2 - 34;
        for (int k = 0; k < next.Length; k++)
        {
            var n = next[k]; float s = k == 0 ? 1 : 0.68f, w = 68 * s, h = 66 * s;
            Color c = n.Severity switch { 0 or 1 => new("ff4a34"), 2 => new("ff8a2a"), 3 => new("ffc83a"), 4 => new("d8e04a"), _ => new("7fe07a") };
            DrawRect(new Rect2(x, 10, w, h), new Color(0, 0, 0, k == 0 ? 0.62f : 0.42f)); DrawRect(new Rect2(x, 10, w, 3 * s), c);
            // Arrow: straight up, then bent by how sharp the corner is.
            float turn = n.Severity switch { 0 => 3.0f, 1 => 1.9f, 2 => 1.5f, 3 => 1.15f, 4 => 0.85f, 5 => 0.55f, _ => 0.32f } * (n.Right ? 1 : -1);
            var at = new Vector2(x + w / 2 - (n.Right ? 7 : -7) * s, 10 + h * 0.72f); float a = -Mathf.Pi / 2; var pts = new List<Vector2> { at };
            for (int q = 0; q < 10; q++) { at += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4.1f * s; if (q > 1) a += turn / 8; pts.Add(at); }
            DrawPolyline([.. pts], c, 4.5f * s);
            var tip = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var side = new Vector2(-tip.Y, tip.X); DrawColoredPolygon([at + tip * 9 * s, at + side * 6 * s, at - side * 6 * s], c);
            Text(new(x, 10 + h - 5 * s), n.Severity == 0 ? "H" : n.Severity.ToString(), (int)(17 * s), Colors.White, HorizontalAlignment.Center, w);
            float to = n.At - run.Distance; string below = k == 0 && to > 5 ? $"{Mathf.Round(to / 10) * 10:F0} m" : "";
            if (n.Extra != "") below += (below == "" ? "" : "  ") + n.Extra;
            if (n.Into && k + 1 < next.Length)
            {
                // Linked bends: a bar joins the two boxes, and the call says so.
                below += (below == "" ? "" : "  ") + "into";
                DrawRect(new Rect2(x + w - 1, 10 + h * 0.36f, 8, 5 * s), new Color("ffd54a"));
            }
            if (k == 0) Text(new(x - 60, 10 + h + 15), below, 12, Colors.White, HorizontalAlignment.Center, w + 120);
            x += w + 6;
        }
    }

    void DrawResult(StageRun run, Vector2 size)
    {
        float w = 330, h = 96 + 18 * run.Splits.Count, x = (size.X - w) / 2, y = size.Y * 0.24f;
        DrawRect(new Rect2(x, y, w, h), new Color(0.05f, 0.06f, 0.09f, 0.88f)); DrawRect(new Rect2(x, y, w, 4), new Color("ffd54a"));
        Text(new(x, y + 28), run.NewBest ? "NEW BEST TIME" : "FINISH", 18, run.NewBest ? new Color("5fe07a") : Colors.White, HorizontalAlignment.Center, w);
        string gap = run.PreviousBest is { } p ? $"   {run.Clock - p:+0.00;-0.00}" : "";
        Text(new(x, y + 58), StageRun.Format(run.Clock) + gap, 26, Colors.White, HorizontalAlignment.Center, w);
        for (int i = 0; i < run.Splits.Count; i++) Text(new(x, y + 78 + 18 * i), $"Split {i + 1}   {StageRun.Format(run.Splits[i])}", 13, new Color(1, 1, 1, 0.8f), HorizontalAlignment.Center, w);
        Prompts.Text(this, new(x, y + h - 23), "{Reset car} drive it again   {Menu} menu", 12, new Color("ffd54a"), w, true);
    }

    void DrawReadout(Vehicle car, float x, float y)
    {
        string gear = car.Gear switch { -1 => "R", 0 => "N", _ => car.Gear.ToString() };
        Text(new(x, y - 26), gear, 44, new Color("ffd54a"));
        Text(new(x + 40, y - 26), $"{Car.LinearVelocity.Length() * 3.6f:F0}", 44, Colors.White, HorizontalAlignment.Right, 84);
        Text(new(x + 128, y - 26), "km/h", 14, Colors.White);

        // Driving helps: hidden when off, white when on, orange while stepping in.
        float lx = x;
        foreach (var (name, level, acting) in new[] { ("ABS", car.Assists.Abs, car.AbsActing), ("TC", car.Assists.Traction, car.TractionActing), ("STAB", car.Assists.Stability, car.StabilityActing) })
        {
            if (level > 0.01f)
            {
                float w = name.Length * 9 + 8;
                DrawRect(new Rect2(lx, y - 84, w, 15), acting ? new Color("ff8a1e") : new Color(0, 0, 0, 0.45f));
                DrawString(ThemeDB.FallbackFont, new(lx, y - 72), name, HorizontalAlignment.Center, w, 12, acting ? new Color("1a1a1e") : Colors.White);
                lx += w + 5;
            }
        }

        float rev = Mathf.Clamp(car.Rpm / 9000, 0, 1), red = car.Spec.ShiftUpRpm / 9000;
        DrawRect(new Rect2(x, y - 14, 160, 10), new Color(0, 0, 0, 0.55f));
        DrawRect(new Rect2(x, y - 14, 160 * rev, 10), rev > red ? new Color("ff4030") : new Color("6fd0ff"));
        DrawRect(new Rect2(x + 160 * red, y - 16, 2, 14), new Color("ff4030"));
        Text(new(x, y + 12), $"{car.Rpm:F0} rpm", 12, Colors.White);
        Text(new(x, y + 12), $"{car.Spec.Tyre} tyres", 12, new Color("ffd54a"), HorizontalAlignment.Right, 160);
    }

    void DrawTelemetry(Vehicle car)
    {
        DrawRect(new Rect2(8, 8, 226, 206), new Color(0, 0, 0, 0.6f));
        var i = Car.LastInput;
        Bar(new(16, 18), "Throttle", car.Throttle, new Color("7ee07a"));
        Bar(new(16, 32), "Brake", i.Brake, new Color("ff6a5a"));
        Bar(new(16, 46), "Handbrake", i.Handbrake, new Color("ffb14a"));
        Text(new(16, 72), $"steer {Mathf.RadToDeg(i.Steer):F0}°   slide {Mathf.RadToDeg(car.SlipAngle):F0}°   {car.Wheels[2].Surface}", 12, Colors.White);
        for (int k = 0; k < 4; k++)
        {
            var w = car.Wheels[k];
            var at = new Vector2(k % 2 == 0 ? 50 : 150, k < 2 ? 112 : 172);
            // Green has grip in hand, yellow is at the peak, red is sliding.
            float s = w.SlipTotal;
            Color c = !w.Grounded ? new Color(0.4f, 0.4f, 0.45f) : s < 1 ? new Color("4ec860").Lerp(new Color("ffe14a"), s) : new Color("ffe14a").Lerp(new Color("ff3a2a"), Mathf.Min(s - 1, 1));
            float r = 6 + 16 * Mathf.Clamp(w.Load / 7000, 0, 1);
            DrawRect(new Rect2(at - new Vector2(r * 0.6f, r), new Vector2(r * 1.2f, r * 2)), c);
            Text(at + new Vector2(18, 4), $"{w.Load / 9.81f:F0} kg", 11, Colors.White);
        }
    }

    void Bar(Vector2 at, string label, float v, Color c)
    {
        Text(at + new Vector2(0, 9), label, 11, Colors.White);
        DrawRect(new Rect2(at + new Vector2(70, 0), new(130, 9)), new Color(1, 1, 1, 0.15f));
        DrawRect(new Rect2(at + new Vector2(70, 0), new(130 * Mathf.Clamp(v, 0, 1), 9)), c);
    }
}
