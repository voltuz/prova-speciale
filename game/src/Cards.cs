using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Base for the drawn panels beside the menus.</summary>
public abstract partial class Card : Control
{
    protected static readonly Color Gold = new("ffd54a"), Soft = new(1, 1, 1, 0.7f), Panel = new(0.05f, 0.06f, 0.09f, 0.90f);
    protected static Font Face => ThemeDB.FallbackFont;
    protected void Text(float x, float y, string s, int size, Color c, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1) => DrawString(Face, new(x, y), s, align, width, size, c);
    /// <summary>Text over several lines. Returns the height used.</summary>
    protected float Lines(float x, float y, string s, int size, Color c, float width)
    {
        DrawMultilineString(Face, new(x, y), s, HorizontalAlignment.Left, width, size, -1, c);
        return Face.GetMultilineStringSize(s, HorizontalAlignment.Left, width, size).Y;
    }
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
}

/// <summary>A stage at a glance: photo, map seen from above, height profile, figures and best time.</summary>
public partial class StageCard : Card
{
    StageInfo? _stage;
    Result? _best;
    Texture2D? _photo;
    Vector2[] _map = [];
    float[] _height = [];

    public StageInfo? Stage
    {
        get => _stage;
        set
        {
            if (value == null || _stage == value) return;
            _stage = value; _photo = value.Photo;
            if (value.Route is { } r)
            {
                var part = Enumerable.Range(r.StartIndex, r.FinishIndex - r.StartIndex + 1).Where(i => (i - r.StartIndex) % 4 == 0 || i == r.FinishIndex).ToArray();
                _map = [.. part.Select(i => new Vector2(r.Pos[i].X, r.Pos[i].Z))]; _height = [.. part.Select(i => r.Pos[i].Y + r.File.StartAltitude)];
                _best = Boards.Stage(value.Id).List.FirstOrDefault();
            }
            else { var loop = TestArea.NewRoad().Points; _map = [.. loop, loop[0]]; _height = []; _best = null; }
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_stage is not { } s) return;
        const float Pw = 320, Ph = 180, Pad = 8; float w = Size.X;
        DrawRect(new Rect2(Vector2.Zero, Size), Panel); DrawRect(new Rect2(0, 0, w, 3), Gold);
        if (_photo != null) DrawTextureRect(_photo, new Rect2(Pad, Pad + 3, Pw, Ph), false);

        // The map, as large as it fits, with north up.
        var box = new Rect2(Pw + 2 * Pad, Pad + 3, w - Pw - 3 * Pad, Ph); DrawRect(box, new Color(1, 1, 1, 0.05f)); box = box.Grow(-12);
        Vector2 lo = _map.Aggregate((a, b) => a.Min(b)), hi = _map.Aggregate((a, b) => a.Max(b)), span = hi - lo;
        float k = Mathf.Min(box.Size.X / span.X, box.Size.Y / span.Y); var off = box.Position + (box.Size - span * k) / 2;
        var line = _map.Select(p => off + (p - lo) * k).ToArray();
        DrawPolyline(line, Colors.White, 2);
        DrawCircle(line[0], 3.5f, new Color("5fe07a")); if (_height.Length > 0) DrawCircle(line[^1], 3.5f, new Color("ff5a3c"));

        float y = Ph + 2 * Pad + 3;
        if (_height.Length > 0)
        {
            // Height along the stage. The scale never exaggerates a nearly level road into a mountain.
            float low = _height.Min(), high = _height.Max(), range = Mathf.Max(high - low, 60), h = 44, x0 = Pad, wide = w - 2 * Pad;
            var top = _height.Select((v, i) => new Vector2(x0 + wide * i / (_height.Length - 1), y + h - (v - low) / range * (h - 6))).ToArray();
            for (int i = 0; i + 1 < top.Length; i++) DrawColoredPolygon([top[i], top[i + 1], new(top[i + 1].X, y + h + 1), new(top[i].X, y + h + 1)], new Color(1, 0.835f, 0.29f, 0.22f));
            DrawPolyline(top, Gold, 1.5f);
            y += h + 17;
            Text(Pad, y, $"{s.Route!.Length / 1000:F1} km   {s.Route.File.Surface}   {low:F0} to {high:F0} m above the sea", 13, Colors.White);
            Text(0, y, _best is { } b ? $"best {StageRun.Format(b.Time)}" : "no time yet", 13, Gold, HorizontalAlignment.Right, w - Pad);
        }
        else { y += 12; Text(Pad, y, $"{TestArea.NewRoad().Length / 1000:F1} km loop   tarmac and gravel   no clock", 13, Colors.White); }
        Lines(Pad, y + 19, s.About, 13, Soft, w - 2 * Pad);
    }
}

/// <summary>The ten best runs, with what each was driven with. One line can be marked as the run just finished.</summary>
public partial class BoardCard : Card
{
    string _title = "", _note = "";
    IReadOnlyList<Result> _list = [];
    int _mark;
    public int Shown => _list.Count;

    public void Show(string title, string note, IReadOnlyList<Result> list, int mark = 0) { _title = title; _note = note; _list = list; _mark = mark; QueueRedraw(); }

    static string Level(float? v) => v is { } x ? new[] { "-", "Low", "Med", "Full" }[Math.Clamp(Mathf.RoundToInt(x * 3), 0, 3)] : "?";

    public override void _Draw()
    {
        float w = Size.X; DrawRect(new Rect2(Vector2.Zero, Size), Panel); DrawRect(new Rect2(0, 0, w, 3), Gold);
        Text(10, 24, _title, 16, Colors.White); Text(0, 24, _note, 12, Soft, HorizontalAlignment.Right, w - 10);
        (string head, float at, float wide, bool right)[] cols = [("", 0, 16, true), ("Time", 18, 50, true), ("Gap", 69, 50, true), ("Car", 126, 47, false), ("Date", 174, 62, false), ("Start", 237, 36, false), ("Tyres", 274, 48, false), ("Gears", 323, 38, false), ("ABS", 360, 29, false), ("TC", 389, 28, false), ("Stab", 417, 31, false)];
        float k = (w - 12) / 446, y = 46;
        void Row(string[] cells, Color c) { for (int i = 0; i < cells.Length; i++) Text(cols[i].at * k, y, cells[i], 12, c, cols[i].right ? HorizontalAlignment.Right : HorizontalAlignment.Left, cols[i].wide * k); }
        Row([.. cols.Select(c => c.head)], Gold);
        for (int i = 0; i < Leaderboard.Size; i++)
        {
            y += 20;
            if (i % 2 == 0) DrawRect(new Rect2(4, y - 14, w - 8, 20), new Color(1, 1, 1, 0.03f));
            if (i >= _list.Count) { Row([$"{i + 1}"], new Color(1, 1, 1, 0.25f)); continue; }
            var r = _list[i]; bool lit = i + 1 == _mark;
            if (lit) DrawRect(new Rect2(4, y - 14, w - 8, 20), new Color(1, 0.835f, 0.29f, 0.22f));
            Row([$"{i + 1}", StageRun.Format(r.Time), i == 0 ? "" : $"+{r.Time - _list[0].Time:F2}", Cars.Of(r).Name, r.Date.Year < 2000 ? "?" : r.Date.ToString("d MMM yy"), r.Hour is { } h ? Daylight.Clock(h) : "day",
                 r.Tyres == "" ? "?" : r.Tyres.Capitalize(), r.AutoGears switch { true => "Auto", false => "Man.", _ => "?" }, Level(r.Abs), Level(r.Traction), Level(r.Stability)], lit || i == 0 ? Colors.White : new Color(1, 1, 1, 0.82f));
        }
        if (_list.Count == 0) Text(0, 46 + 20 * 5, "No times yet. Finish a run to open the list.", 13, Soft, HorizontalAlignment.Center, w);
        else if (_list.Any(r => r.Abs == null)) Text(10, Size.Y - 8, "? = not recorded before version 0.2.0", 11, new Color(1, 1, 1, 0.5f));
    }
}

/// <summary>A heading with a few lines below it, for a mode or the car.</summary>
public partial class TextCard : Card
{
    string _title = "", _body = "";
    (string name, string value)[] _facts = [];
    /// <summary>Height of a line of facts.</summary>
    public float Line = 19;
    public void Show(string title, string body, params (string, string)[] facts) { _title = title; _body = body; _facts = facts; QueueRedraw(); }
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Panel with { A = 0.72f }); DrawRect(new Rect2(0, 0, Size.X, 3), Gold);
        float y = Line + 26; Text(12, Line + 6, _title, 16, Colors.White);
        if (_body != "") y += Lines(12, y, _body, 13, new Color(1, 1, 1, 0.85f), Size.X - 24) + Line - 14;
        foreach (var (name, value) in _facts) { Text(12, y, name, 13, Soft); Text(0, y, value, 13, Colors.White, HorizontalAlignment.Right, Size.X - 12); y += Line; }
    }
}
