using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// A pace note as a picture, without words. The road is drawn as it will come: a long bend sweeps, a sharp one kinks, one that
/// tightens curls up at the end and takes the colour of the number it ends with, and a road that narrows gets thinner.
/// Signs at the side say the rest.
/// </summary>
public static class NoteIcon
{
    public static readonly Vector2 Size = new(84, 94);
    static readonly Color Object = new("a9d4ff");
    public static Color Of(int grade) => grade switch { < 0 => Object, 0 or 1 => new("ff4a34"), 2 => new("ff8a2a"), 3 => new("ffc83a"), 4 => new("d8e04a"), _ => new("7fe07a") };

    /// <summary>The number a bend ends with: "chiude due" makes a 2 of a 4.</summary>
    static int End(PaceCall n) => n.Words.FirstOrDefault(w => w.StartsWith("tightens") && w.Length > 8) is { } t ? t[8] - '0' : n.Grade;

    /// <summary>The bar on top, which runs out as the bend comes closer: 1 far away, 0 there.</summary>
    public static void Bar(CanvasItem c, Vector2 corner, float s, PaceCall n, float near)
    {
        var size = Size * s; c.DrawRect(new Rect2(corner, new(size.X, 4)), new Color(1, 1, 1, 0.16f)); c.DrawRect(new Rect2(corner, new(size.X * Mathf.Clamp(near, 0, 1), 4)), Of(n.Grade));
    }

    /// <summary>
    /// The warnings he says before a call, in the corner the bend turns away from: the brake sign of every dashboard on red for "frena", an eye for "occhio",
    /// the warning sign of the road for "attenzione". The first and the last also get a frame, which is seen without looking.
    /// </summary>
    static void Warn(CanvasItem c, Rect2 box, PaceCall n, Vector2 at, float s)
    {
        if (n.Warn == "") return; var red = new Color("e02a1c");
        if (n.Warn != "watch") c.DrawRect(box.Grow(-1 * s), n.Warn == "brake" ? red : new Color("ffb02a"), false, 2 * s);
        if (n.Warn == "brake") { c.DrawCircle(at, 10.5f * s, red, true, -1, true); Icons.Draw(c, "warn_brake", at, 17 * s, Look.White); }
        else if (n.Warn == "watch") Icons.Draw(c, "warn_watch", at, 21 * s, Look.Gold);
        else
        {
            Vector2 P(float x, float y) => at + new Vector2(x, y) * s; c.DrawColoredPolygon([P(0, -11), P(12, 9), P(-12, 9)], red); c.DrawColoredPolygon([P(0, -6.5f), P(8, 6.8f), P(-8, 6.8f)], Look.White);
            c.DrawLine(P(0, -2.6f), P(0, 2.4f), new Color("1a1a1e"), 2.2f * s, true); c.DrawCircle(P(0, 4.8f), 1.2f * s, new Color("1a1a1e"), true, -1, true);
        }
    }

    /// <summary>Everything but the bar.</summary>
    /// <param name="next">The one that comes first. It gets a bar, so the picture leaves out the coloured edge.</param>
    public static void Draw(CanvasItem c, Vector2 corner, float s, PaceCall n, bool next)
    {
        var box = new Rect2(corner, Size * s); Color first = Of(n.Grade), last = Of(n.Bend ? End(n) : -1);
        c.DrawRect(box, Look.Panel with { A = next ? 0.82f : 0.62f });
        if (!next) c.DrawRect(new Rect2(box.Position, new(box.Size.X, 2.5f)), first);
        if (!n.Bend) { Icons.Draw(c, "note_" + n.Words[0], box.GetCenter() + new Vector2(0, 2), 58 * s, Object); Warn(c, box, n, box.Position + new Vector2(13, 15) * s, s); return; }

        bool Has(string w) => n.Words.Contains(w);
        // --- The way of the road: pieces of a length, each turning by an angle ---
        float all = n.Grade switch { 0 => 3.0f, 1 => 1.95f, 2 => 1.55f, 3 => 1.2f, 4 => 0.88f, 5 => 0.58f, _ => 0.36f }; int end = End(n); bool tightens = n.Words.Any(w => w.StartsWith("tightens"));
        var way = new List<(float length, float angle)> { (Has("late") ? 20 : 11, 0) }; float span = n.Grade == 0 ? 34 : 26;
        if (Has("long")) { span *= 1.9f; all *= 1.15f; } else if (Has("sharp")) span *= 0.3f;
        if (tightens) { float tail = end == n.Grade ? all * 0.75f : (end switch { 1 => 1.95f, 2 => 1.55f, 3 => 1.2f, 4 => 0.88f, _ => 0.6f }) - all * 0.3f; way.Add((span, all * 0.45f)); way.Add((span * 0.42f + 3, Mathf.Max(tail, 0.55f))); }
        else if (Has("opens")) { way.Add((span * 0.4f, all * 0.62f)); way.Add((span * 1.1f, all * 0.38f)); }
        else if (Has("double")) { way.Add((span * 0.3f, all * 0.62f)); way.Add((19, 0)); way.Add((span * 0.3f, all * 0.62f)); }
        else way.Add((span, all));
        way.Add((6, 0));

        var pts = new List<Vector2> { Vector2.Zero }; var dirs = new List<float> { 0 }; float a = 0; int turnsAt = 0, sign = n.Right ? 1 : -1; float turned = 0; int apex = 0;
        foreach (var (length, angle) in way)
        {
            if (angle > 0 && turnsAt == 0) turnsAt = pts.Count - 1; int steps = Math.Max(1, Mathf.CeilToInt(length / 1.5f));
            for (int i = 0; i < steps; i++) { a += angle / steps * sign; turned += angle / steps; pts.Add(pts[^1] + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (length / steps)); dirs.Add(a); if (turned < all * 0.5f) apex = pts.Count - 1; }
        }
        // As large as it fits, above the number, with room for the arrow head.
        var room = new Rect2(box.Position + new Vector2(13, 13) * s, new Vector2(Size.X - 26, n.Grade == 0 ? 68 : 53) * s); var tip = pts[^1] + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * 11;
        Vector2 lo = pts.Append(tip).Aggregate((p, q) => p.Min(q)), hi = pts.Append(tip).Aggregate((p, q) => p.Max(q)), span2 = hi - lo; float k = Mathf.Min(1.4f * s, Mathf.Min(room.Size.X / Mathf.Max(span2.X, 1), room.Size.Y / Mathf.Max(span2.Y, 1))); float wide = 7.8f * s;
        var off = new Vector2(room.GetCenter().X - (lo.X + hi.X) / 2 * k, room.End.Y - hi.Y * k); var road = pts.Select(p => off + p * k).ToArray(); int count = road.Length;
        float Along(int i) => Mathf.Clamp((i - turnsAt) / (float)Math.Max(1, count - 1 - turnsAt), 0, 1); Color Paint(int i) => first.Lerp(last, Mathf.SmoothStep(0.35f, 0.75f, Along(i))); float Width(int i) => Has("narrows") ? Mathf.Lerp(wide * 1.25f, wide * 0.42f, Mathf.SmoothStep(0.15f, 0.8f, Along(i))) : wide;
        Vector2 Across(int i) => new(Mathf.Cos(dirs[i]), Mathf.Sin(dirs[i])); // to the right of the road

        // Rails for a bridge, walls that close in, and the line to hold on the inside.
        void Beside(float side, float gap, int from, int to, Color col, float w) { var l = Enumerable.Range(from, Math.Max(2, to - from)).Where(i => i < count).Select(i => road[i] + Across(i) * side * (Width(i) / 2 + gap * s)).ToArray(); if (l.Length > 1) c.DrawPolyline(l, col, w * s, true); }
        if (Has("onbridge")) foreach (float side in new[] { -1f, 1f }) Beside(side, 4.2f, count / 5, count * 4 / 5, Object, 1.8f);
        if (Has("narrows")) foreach (float side in new[] { -1f, 1f }) Beside(side, 3.4f, turnsAt, count - 1, Look.White with { A = 0.75f }, 1.4f);
        for (int i = 0; i + 1 < count; i++) { c.DrawLine(road[i], road[i + 1], Paint(i), Width(i), true); c.DrawCircle(road[i + 1], Width(i + 1) / 2, Paint(i + 1), true, -1, true); }
        var fwd = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); var across = Across(count - 1); float head = 10.5f * s; c.DrawColoredPolygon([road[^1] + fwd * head * 1.05f, road[^1] + across * head * 0.86f - fwd * head * 0.25f, road[^1] - across * head * 0.86f - fwd * head * 0.25f], last);
        // What waits for whoever runs wide: rocks, or nothing at all, drawn like a cliff on a map.
        if (Has("rocksout") || Has("dropout"))
        {
            int from = turnsAt + (count - turnsAt) * 2 / 5, last1 = count - 3; float step = (Has("rocksout") ? 11 : 5.5f) * s, run = step; var stone = new Color("c9b896");
            for (int i = from; i <= last1; i++)
            {
                run += road[i].DistanceTo(road[i - 1]); if (run < step) continue; run = 0; var o = Across(i) * -sign; var p = road[i] + o * (Width(i) / 2 + (Has("rocksout") ? 6.2f : 2.4f) * s);
                if (Has("dropout")) { c.DrawLine(p, p + o * (i / 2 % 2 == 0 ? 6.5f : 4) * s, Look.White, 1.5f * s, true); continue; }
                float r = (i % 3 == 0 ? 3.2f : 4) * s; var rock = Enumerable.Range(0, 6).Select(q => p + Vector2.FromAngle(q * Mathf.Tau / 6 + i) * r * (q % 2 == 0 ? 1 : 0.78f)).ToArray(); c.DrawColoredPolygon(rock, stone); c.DrawPolyline([.. rock, rock[0]], new Color("4a4032"), 1 * s, true);
            }
            if (Has("dropout")) Beside(-sign, 2.4f, from, last1 + 1, Look.White, 1.5f);
        }
        if (Has("keepin")) Beside(sign, 3.6f, Math.Max(0, turnsAt - 2), count, Look.White, 2.2f);
        if (Has("late")) { var at = road[turnsAt]; var v = Across(turnsAt); c.DrawLine(at - v * 9 * s, at + v * 9 * s, Look.White, 2.4f * s, true); } // turn in here, not before

        // The number, and what it turns into.
        float y = box.End.Y - 6 * s; int size = (int)(23 * s);
        if (n.Grade > 0 && end != n.Grade)
        {
            float w1 = Look.Wide(Look.Head, $"{n.Grade}", size), w2 = Look.Wide(Look.Head, $"{end}", size), gap = 15 * s, x = box.GetCenter().X - (w1 + w2 + gap) / 2; Look.Title(c, x, y, $"{n.Grade}", size, Look.White); Look.Title(c, x + w1 + gap, y, $"{end}", size, last);
            float m = x + w1 + gap / 2, h = y - size * 0.33f; c.DrawColoredPolygon([new(m - 3.5f * s, h - 5 * s), new(m + 4 * s, h), new(m - 3.5f * s, h + 5 * s)], Look.Soft);
        }
        else if (n.Grade > 0) Look.Title(c, box.Position.X, y, $"{n.Grade}", size, Look.White, HorizontalAlignment.Center, box.Size.X);

        // Signs: cutting on the inside of the bend, everything else on the outside.
        float edge = 13 * s; var inner = new Vector2(n.Right ? box.End.X - edge : box.Position.X + edge, box.End.Y - (n.Grade == 0 ? 15 : 32) * s); var outer = new Vector2(n.Right ? box.Position.X + edge : box.End.X - edge, box.End.Y - 14 * s);
        if (Has("dontcut")) { c.DrawCircle(inner, 9 * s, Look.White, true, -1, true); c.DrawCircle(inner, 7.8f * s, new Color("d8231f"), true, -1, true); c.DrawRect(new Rect2(inner - new Vector2(5, 1.6f) * s, new Vector2(10, 3.2f) * s), Look.White); }
        else if (Has("cut")) { c.DrawCircle(inner, 9 * s, Look.White, true, -1, true); c.DrawCircle(inner, 7.8f * s, new Color("169a4e"), true, -1, true); Icons.Draw(c, "check", inner, 11 * s, Look.White); }
        if (Has("overcrest")) Icons.Draw(c, "note_crest", outer, 20 * s, Object); else if (Has("flat")) Icons.Draw(c, "note_flat", outer, 18 * s, Look.Good);
        else if (n.Words.FirstOrDefault(w => w == "throughford" || w is "ongravel" or "onasphalt" or "onrock" or "onsmooth" or "ongutter") is { } on) Icons.Draw(c, "note_" + (on == "throughford" ? "ford" : on[2..]), outer, 19 * s, on == "onsmooth" ? Look.Good : Object);
        Warn(c, box, n, new Vector2(n.Right ? box.Position.X + 13 * s : box.End.X - 13 * s, box.Position.Y + 15 * s), s);
    }
}

/// <summary>One picture that stays on screen. A picture takes dozens of smooth lines and circles, so it is only drawn again for another note.</summary>
public partial class NoteBox : Node2D // a Control would be moved to whole pixels
{
    PaceCall? _note; float _scale; bool _next;
    public override void _Ready() { ShowBehindParent = true; Visible = false; TextureFilter = TextureFilterEnum.LinearWithMipmaps; }
    public void Show(PaceCall note, Vector2 at, float scale, bool next)
    {
        Position = at; Visible = true; if (note.Equals(_note) && scale == _scale && next == _next) return;
        _note = note; _scale = scale; _next = next; QueueRedraw();
    }
    public override void _Draw() { if (_note is { } n) NoteIcon.Draw(this, Vector2.Zero, _scale, n, _next); }
}
