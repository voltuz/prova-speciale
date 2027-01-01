using Godot;
using RallySim;

namespace RallyGame;

public partial class Hud : Control
{
    public PlayerCar Car = null!;
    public bool Telemetry;
    public CarCamera Camera = null!;
    public StageRun? Run;
    /// <summary>During a replay only speed, gear and revs are shown, and nothing over a TV picture.</summary>
    public bool Replaying;
    public Settings Settings = null!;
    public string Message = "";
    double _messageTime;

    public void Say(string text, double seconds = 3) { Message = text; _messageTime = seconds; }

    public override void _Ready()
    {
        ProcessPriority = 1; // after the car, the clock and the co-driver, or everything on screen is a frame behind them
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        foreach (var box in _boxes) AddChild(box);
    }

    float _bar = 1; // how far the bar of the start line is up
    /// <summary>On the start line nothing is shown but the bar with what is still to do.</summary>
    bool Waiting => !Replaying && Run is { State: StageRun.Phase.Waiting };
    public override void _Process(double delta) { _messageTime -= delta; _bar = Mathf.MoveToward(_bar, Waiting ? 1 : 0, (float)delta * 4); ShowNotes((float)delta); QueueRedraw(); }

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
        if (Replaying && Camera.View == Replay.TvView) return;
        if (!Waiting && (!Camera.Inside || Settings.CockpitReadout)) DrawReadout(car, x, y);
        if (Replaying) return;

        if (_messageTime > 0)
        {
            Prompts.Text(this, new(0, 98), Message, 15, Colors.White, size.X, true);
        }
        if (Telemetry) DrawTelemetry(car);
        if (Run != null) DrawStage(Run, size);
    }

    void DrawStage(StageRun run, Vector2 size)
    {
        if (_bar > 0) DrawStartLine(run, size, Look.Ease(_bar));
        if (run.State == StageRun.Phase.Waiting) return;
        if (run.State == StageRun.Phase.Countdown || run.State == StageRun.Phase.Running && run.Clock < 1.2f) DrawCount(run, size);

        // Still turned while the clock is about to run: this can't wait.
        if ((run.State == StageRun.Phase.Countdown || run.State == StageRun.Phase.Running && run.Clock < 2) && run.Controls.WheelAngle is { } a && Mathf.Abs(a) > Controls.Straight)
        {
            var r = new Rect2(size.X / 2 - 140, 292, 280, 46); Look.Slant(this, r, Look.Red); Rim(new(r.Position.X + 36, r.GetCenter().Y), 32, a, Colors.White);
            Look.Title(this, r.Position.X + 62, r.Position.Y + 21, "WHEEL NOT STRAIGHT", 16, Colors.White); Look.Text(this, r.Position.X + 62, r.Position.Y + 37, Turned(a), 13, Colors.White);
        }

        float right = size.X - 16;
        Look.Board(this, new Rect2(right - 132, 10, 136, 46), 0.72f);
        Look.Digits(this, right - 4, 37, StageRun.Format(run.Clock), 24, Colors.White);
        // How far along the stage, with the splits marked.
        float done = Mathf.Clamp(run.Distance / run.World.Route.Length, 0, 1);
        DrawRect(new Rect2(right - 124, 45, 120, 4), new Color(1, 1, 1, 0.22f)); DrawRect(new Rect2(right - 124, 45, 120 * done, 4), Look.Gold);
        foreach (float s in run.World.Route.File.Splits) DrawRect(new Rect2(right - 124 + 120 * s / run.World.Route.Length, 43, 2, 8), Colors.White);

    }

    static string Turned(float a) => $"{Mathf.Abs(a):F0}\u00b0 to the {(a > 0 ? "right" : "left")}, turn it {(a > 0 ? "left" : "right")}";
    /// <summary>A steering wheel turned as far as the real one.</summary>
    void Rim(Vector2 at, float size, float degrees, Color c) { DrawSetTransform(at, Mathf.DegToRad(degrees)); Icons.Draw(this, "drive", Vector2.Zero, size, c); DrawSetTransform(Vector2.Zero); }

    /// <summary>The seconds to the start in one box, with five lamps that light up below, and then the word to go.</summary>
    void DrawCount(StageRun run, Vector2 size)
    {
        int n = Mathf.CeilToInt(run.CountdownLeft); bool go = run.State == StageRun.Phase.Running; float w = go ? 190 : 128; var r = new Rect2((size.X - w) / 2, 192, w, 84);
        Look.Slant(this, r, go ? new Color("0a7a45") : Look.Panel with { A = 0.8f });
        if (go) { Look.Title(this, r.Position.X, 256, "VIA!", 60, Colors.White, HorizontalAlignment.Center, w); return; }
        if (n > 0) Look.Title(this, r.Position.X, 251, n.ToString(), 62, n <= 3 ? Look.Gold : Colors.White, HorizontalAlignment.Center, w);
        for (int i = 0; i < 5; i++) Look.Slant(this, new Rect2(r.Position.X + 13 + i * 19.5f, 263, 18, 6), i <= 5 - n ? Look.Red.Lightened(0.12f) : new Color(1, 1, 1, 0.16f), 0.3f);
    }

    /// <summary>
    /// The bar on the start line, like a caption on television: the stage, and what still has to be done before the countdown.
    /// A ring fills as a control is pressed; the wheel turns with the real one, and its ring shows how far it is off.
    /// </summary>
    void DrawStartLine(StageRun run, Vector2 size, float up)
    {
        var controls = run.Controls; var stage = Stages.Find(run.World.Id); var parts = new List<(string icon, string name, string todo, float value, bool ok, bool wheel)>();
        if (controls.NeededAtTheStart("Handbrake")) parts.Add(("handbrake", "Handbrake", "pull and hold", controls.Value("Handbrake"), controls.AtTheStart("Handbrake"), false));
        if (controls.NeededAtTheStart("Clutch")) parts.Add(("clutch", "Clutch", "press and hold", controls.Value("Clutch"), controls.AtTheStart("Clutch"), false));
        if (controls.WheelAngle is { } turned) parts.Add(("drive", "Wheel", controls.WheelSilent ? "turn it a little" : $"{Mathf.Abs(turned):F0}\u00b0, turn {(turned > 0 ? "left" : "right")}", turned, !controls.WheelSilent && Mathf.Abs(turned) <= Controls.Straight, true));
        const float High = 72, Each = 154; float w = Mathf.Min(size.X - 56, 330 + Each * parts.Count), x = (size.X - w) / 2, y = size.Y - 26 - High + (1 - up) * 110, mid = y + High / 2 + 1;
        Look.Board(this, new Rect2(x, y, w, High), 0.9f);
        Look.Sign(this, new Rect2(x + 14, y + 15, 68, 44), stage.Number); float room = w - Each * parts.Count - 100; Look.Title(this, x + 94, mid - 2, stage.Name, Look.Fit(Look.Head, stage.Name, 23, room), Look.White);
        string about = $"{run.World.Route.Length / 1000:F1} km, {Daylight.Clock(run.Hour)}" + (run.Best is { } b ? $", to beat {StageRun.Format(b.Time)}" : ""); Look.Text(this, x + 95, mid + 17, about, Look.Fit(Look.Body, about, 12, room), Look.Soft);
        x += w - Each * parts.Count;
        foreach (var (icon, name, todo, value, ok, wheel) in parts)
        {
            // The wheel is only a warning, so it is red when it's wrong; the others are simply still to do.
            bool silent = wheel && controls.WheelSilent; Color c = ok ? Look.Good : silent ? Look.Soft : wheel ? Look.Bad : Look.Gold; var at = new Vector2(x + 32, mid);
            DrawRect(new Rect2(x, y + 14, 1, High - 26), Look.Line); DrawArc(at, 22, 0, Mathf.Tau, 40, new Color(1, 1, 1, 0.13f), 3.5f, true); float ring = wheel ? silent || ok ? 0 : Mathf.Clamp(value / 360, -1, 1) : Mathf.Clamp(value / 0.5f, 0, 1);
            if (ok) DrawArc(at, 22, 0, Mathf.Tau, 40, c, 3.5f, true); else if (Mathf.Abs(ring) > 0.02f) DrawArc(at, 22, -Mathf.Pi / 2, -Mathf.Pi / 2 + ring * Mathf.Tau, 40, c, 3.5f, true);
            if (wheel) Rim(at, 26, value, c); else Icons.Draw(this, icon, at, icon == "handbrake" ? 32 : 25, c);
            Look.Title(this, x + 62, mid - 1, name, 14, Look.White); if (ok) Icons.Draw(this, "check", new(x + 68, mid + 11), 12, c); Look.Text(this, x + (ok ? 77 : 62), mid + 15, ok ? wheel ? "straight" : "held" : todo, 11, c, HorizontalAlignment.Left, Each - 62);
            x += Each;
        }
    }

    /// <summary>He decides what is shown: see CoDriver.Row.</summary>
    public CoDriverVoice? Voice;
    readonly NoteBox[] _boxes = [.. Enumerable.Range(0, 9).Select(_ => new NoteBox())];
    const float NotesTop = 10;
    List<CoDriver.Picture> _row = [];
    /// <summary>
    /// The pace notes exactly as the co-driver has read them, as pictures in one row with the metres between them. In the middle of the screen is where the car
    /// is now: the bend it is in or comes to, and between two bends the metres. To the right of it is what comes after, in order. They lie behind what is
    /// drawn anew in every frame.
    /// </summary>
    void ShowNotes(float dt)
    {
        _row = !Replaying && Voice != null ? Voice.Row() : []; while (_row.Count > _boxes.Length) _row.RemoveAt(_row.Count - 1);
        // All bends are of the same size, so that a new one is seen at once. If the row would reach the clock, those after the first get smaller.
        float small = 1; while (small > 0.5f && Enumerable.Range(1, Math.Max(0, _row.Count - 1)).Sum(k => Wide(k, small)) > Size.X / 2 - 142 - NoteIcon.Size.X / 2) small -= 0.05f;
        float x = (Size.X - NoteIcon.Size.X) / 2, middle = NotesTop + NoteIcon.Size.Y / 2; foreach (var b in _boxes) if (!_row.Any(b.Is)) b.Visible = false;
        for (int k = 0; k < _row.Count; k++)
        {
            var p = _row[k]; bool large = Large(k); float s = k == 0 ? 1 : small; var size = (large ? NoteIcon.Size : NoteIcon.Metres) * s;
            var box = _boxes.FirstOrDefault(b => b.Visible && b.Is(p)) ?? _boxes.First(b => !b.Visible); var to = new Vector2(x, middle - size.Y / 2); x += Wide(k, s);
            // A new one is there at once. When a bend is done the others slide up, so that the eye can follow them.
            box.Show(p, box.Visible ? new(Mathf.Lerp(box.Position.X, to.X, 1 - Mathf.Exp(-dt * 22)), to.Y) : to, s, large, k == 0, k > 0 && p.Call is { Link: not "" }); box.Fill(k == 0 ? p.Done : 0);
        }
    }
    /// <summary>Metres are as large as a bend while the car is on its way to the next one. Before that they are a small plate between two boxes.</summary>
    bool Large(int k) => _row[k].Call != null || k == 0;
    /// <summary>A picture and the gap after it. Small plates touch the boxes on either side.</summary>
    float Wide(int k, float s) => !Large(k) ? NoteIcon.Metres.X * s : NoteIcon.Size.X * s + (k + 1 < _row.Count && !Large(k + 1) ? 0 : 6);

    /// <summary>How much of the right edge the readout takes, for whatever else lies at the bottom.</summary>
    public const float ReadoutWide = 232;
    void DrawReadout(Vehicle car, float x, float y)
    {
        float left = x + 176 - ReadoutWide;
        string gear = car.Gear switch { -1 => "R", 0 => "N", _ => car.Gear.ToString() };
        Look.Board(this, new Rect2(left, y - 68, ReadoutWide - 4, 86), 0.72f);
        // The pedals as they lie in the car, clutch, brake and throttle, filling from below. What the player presses, whatever the driving helps make of it.
        var feet = Car.Pedals; float px = left + 11;
        foreach (var (pressed, colour) in new[] { (feet.Z, new Color("4f9dff")), (feet.Y, new Color("ff4030")), (feet.X, Look.Good) })
        {
            const float High = 66; float up = High * Mathf.Clamp(pressed, 0, 1);
            DrawRect(new Rect2(px, y - 55, 9, High), new Color(1, 1, 1, 0.16f)); DrawRect(new Rect2(px, y - 55 + High - up, 9, up), colour); px += 13;
        }
        Look.Title(this, x, y - 25, gear, 42, Look.Gold);
        Look.Digits(this, x + 124, y - 25, $"{Car.Motion.Length() * 3.6f:F0}", 42, Colors.White);
        Look.Text(this, x + 130, y - 25, "km/h", 13, Look.Soft);
        // Headlights, with the signs and colours every dashboard has: green and slanting for dipped, blue and straight for full beam.
        var (lamp, shade) = Car.Lights.Mode switch { CarLights.Full => ("lamp_full", new Color("4f9dff")), CarLights.Dipped => ("lamp_dipped", Look.Good), _ => ("lamp_off", Look.White with { A = 0.28f }) };
        Icons.Draw(this, lamp, new(x + 146, y - 50), 24, shade);

        // Driving helps: hidden when off, white when on, orange while stepping in.
        float lx = left;
        foreach (var (name, level, acting) in new[] { ("ABS", car.Assists.Abs, car.AbsActing), ("TC", car.Assists.Traction, car.TractionActing), ("STAB", car.Assists.Stability, car.StabilityActing) })
        {
            if (level > 0.01f)
            {
                float w = name.Length * 9 + 8;
                DrawRect(new Rect2(lx, y - 86, w, 15), acting ? new Color("ff8a1e") : Look.Panel with { A = 0.72f });
                DrawString(ThemeDB.FallbackFont, new(lx, y - 74), name, HorizontalAlignment.Center, w, 12, acting ? new Color("1a1a1e") : Colors.White);
                lx += w + 5;
            }
        }

        float rev = Mathf.Clamp(car.Rpm / Car.Info.RevScale, 0, 1), red = car.Spec.ShiftUpRpm / Car.Info.RevScale;
        DrawRect(new Rect2(x, y - 14, 160, 10), new Color(0, 0, 0, 0.55f));
        DrawRect(new Rect2(x, y - 14, 160 * rev, 10), rev > red ? new Color("ff4030") : new Color("6fd0ff"));
        DrawRect(new Rect2(x + 160 * red, y - 16, 2, 14), new Color("ff4030"));
        if (car.Spec.Turbo)
        {
            // Boost: a thin line under the revs. It shows the lag, and when to be back on the throttle.
            DrawRect(new Rect2(x, y - 3, 160, 3), new Color(0, 0, 0, 0.55f)); DrawRect(new Rect2(x, y - 3, 160 * car.Boost, 3), new Color("ff9a3c"));
        }
        Look.Text(this, x, y + 12, $"{car.Rpm:F0} rpm", 11, Look.Soft);
        Look.Text(this, x, y + 12, $"{car.Spec.Tyre} tyres", 11, Look.Gold, HorizontalAlignment.Right, 160);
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
