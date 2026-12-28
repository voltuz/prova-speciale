using Godot;
using RallySim;

namespace RallyGame;

public partial class Hud : Control
{
    public PlayerCar Car = null!;
    public bool Telemetry;
    public CarCamera Camera = null!;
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
            float line = size.Y * 0.14f;
            foreach (string s in Message.Split('\n')) { Text(new(0, line), s, 16, Colors.White, HorizontalAlignment.Center, size.X); line += 22; }
        }
        if (Telemetry) DrawTelemetry(car);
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
