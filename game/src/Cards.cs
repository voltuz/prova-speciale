using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The road of a stage as the menus draw it: from above and from the side. Worked out once per stage.</summary>
public sealed class StageArt
{
    static readonly Dictionary<string, StageArt> _all = [];
    public static StageArt Of(StageInfo s) { if (!_all.TryGetValue(s.Id, out var a)) _all[s.Id] = a = new(s); return a; }

    readonly Vector2[] _map; readonly float[] _height, _marks;
    /// <summary>Kilometres, bends, metres climbed, lowest and highest point, mean width.</summary>
    public readonly float Length, Low, High, Climb, Width; public readonly int Bends; public readonly string Surface;
    public readonly bool Loop;

    StageArt(StageInfo s)
    {
        if (s.Route is { } r)
        {
            var part = Enumerable.Range(r.StartIndex, r.FinishIndex - r.StartIndex + 1).Where(i => (i - r.StartIndex) % 4 == 0 || i == r.FinishIndex).ToArray();
            _map = [.. part.Select(i => new Vector2(r.Pos[i].X, r.Pos[i].Z))]; _height = [.. part.Select(i => r.Pos[i].Y + r.File.StartAltitude)]; _marks = [.. r.File.Splits.Select(d => d / r.Length)];
            Length = r.Length / 1000; Bends = r.Notes.Count(n => n.At > 0 && n.At < r.Length); Surface = r.File.Surface; Low = _height.Min(); High = _height.Max(); Width = part.Average(i => r.Width[i]);
            for (int i = 1; i < _height.Length; i++) Climb += Mathf.Max(0, _height[i] - _height[i - 1]);
        }
        else { var road = TestArea.NewRoad(); _map = [.. road.Points, road.Points[0]]; _height = _marks = []; Length = road.Length / 1000; Surface = "tarmac and gravel"; Loop = true; }
    }

    /// <summary>The road from above, as large as it fits, north up. Done shows how far along someone is, 0 to 1.</summary>
    public void Map(CanvasItem c, Rect2 box, float thick = 2.4f, float? done = null)
    {
        Vector2 lo = _map.Aggregate((a, b) => a.Min(b)), hi = _map.Aggregate((a, b) => a.Max(b)), span = hi - lo; float k = Mathf.Min(box.Size.X / span.X, box.Size.Y / span.Y); var off = box.Position + (box.Size - span * k) / 2;
        var line = _map.Select(p => off + (p - lo) * k).ToArray();
        c.DrawPolyline([.. line.Select(p => p + new Vector2(1, 1.5f))], new Color(0, 0, 0, 0.6f), thick + 2.5f, true); c.DrawPolyline(line, Look.White, thick, true);
        if (done is { } d) { int n = Math.Clamp((int)(d * (line.Length - 1)), 0, line.Length - 1); if (n > 1) c.DrawPolyline(line[..(n + 1)], Look.Gold, thick, true); c.DrawCircle(line[n], thick * 2.4f, Look.Ink, true, -1, true); c.DrawCircle(line[n], thick * 1.7f, Look.Gold, true, -1, true); }
        foreach (float m in _marks) Dot(line[(int)(m * (line.Length - 1))], Look.Gold, 0.8f);
        Dot(line[0], Look.Good, 1.2f); if (!Loop) Dot(line[^1], Look.Bad, 1.2f);
        void Dot(Vector2 at, Color col, float r) { c.DrawCircle(at, thick * r + 1.2f, Look.Ink, true, -1, true); c.DrawCircle(at, thick * r, col, true, -1, true); }
    }

    /// <summary>Height along the stage. The scale never exaggerates a nearly level road into a mountain.</summary>
    public void Profile(CanvasItem c, Rect2 box, float? done = null)
    {
        if (_height.Length == 0) return;
        float range = Mathf.Max(High - Low, 60); Vector2 P(int i) => new(box.Position.X + box.Size.X * i / (_height.Length - 1), box.End.Y - 1 - (_height[i] - Low) / range * (box.Size.Y - 5));
        var top = Enumerable.Range(0, _height.Length).Where(i => i % 3 == 0 || i == _height.Length - 1).Select(P).ToArray(); 
        for (int i = 0; i + 1 < top.Length; i++) c.DrawPolygon([top[i], top[i + 1], new(top[i + 1].X, box.End.Y), new(top[i].X, box.End.Y)], [Look.Gold with { A = 0.42f }, Look.Gold with { A = 0.42f }, Look.Gold with { A = 0.06f }, Look.Gold with { A = 0.06f }]);
        c.DrawPolyline(top, Look.Gold, 1.4f, true);
        foreach (float m in _marks) { float x = box.Position.X + box.Size.X * m; c.DrawLine(new(x, box.Position.Y), new(x, box.End.Y), new Color(1, 1, 1, 0.25f), 1); }
        if (done is { } d) { float x = box.Position.X + box.Size.X * d; c.DrawRect(new Rect2(x - 1, box.Position.Y - 2, 2, box.Size.Y + 2), Look.White); }
    }
}

/// <summary>The ten best runs, with what each was driven with. One line can be marked as the run just finished.</summary>
public partial class BoardCard : Control
{
    string _title = "", _note = "";
    IReadOnlyList<Result> _list = [];
    int _mark;
    public int Shown => _list.Count;

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }
    public void Show(string title, string note, IReadOnlyList<Result> list, int mark = 0) { _title = title; _note = note; _list = list; _mark = mark; QueueRedraw(); }

    static readonly Color[] Medals = [new("f4c542"), new("c9ced6"), new("cd8a4b")];

    public override void _Draw()
    {
        float w = Size.X; Look.Board(this, new Rect2(Vector2.Zero, Size)); const float Pad = 12;
        Look.Title(this, Pad, 25, _title, 18, Look.White); Look.Text(this, 0, 24, _note, 12, Look.Soft, HorizontalAlignment.Right, w - Pad);
        bool helps = _list.Any(r => r.Abs == null); float top = 50, row = Mathf.Min(27, (Size.Y - top - (helps ? 18 : 6)) / Leaderboard.Size), wide = w - 2 * Pad;
        // Columns as shares of the width.
        float X(float share) => Pad + wide * share; int size = row >= 24 && wide > 500 ? 14 : 13; bool roomy = wide > 620, tight = wide < 500;
        // Time, gap, car, date, start, tyres, gears, helps
        float[] at = roomy ? [0.065f, 0.19f, 0.28f, 0.455f, 0.585f, 0.68f, 0.79f, 0.865f] : tight ? [0.065f, 0.185f, 0.305f, 0.412f, 0.545f, 0.672f, 0.738f, 0.818f] : [0.065f, 0.18f, 0.285f, 0.39f, 0.525f, 0.635f, 0.765f, 0.845f];
        string[] heads = ["Time", "Gap", "Car", "Date", "Start", "Tyres", "Gears", "ABS  TC  STAB"]; for (int k = 0; k < heads.Length; k++) Look.Text(this, X(at[k]), top - 6, heads[k], tight ? 10 : 11, Look.Gold);
        for (int i = 0; i < Leaderboard.Size; i++)
        {
            float y = top + row * i, mid = y + row / 2, line = mid + size * 0.36f; bool lit = i + 1 == _mark, there = i < _list.Count;
            DrawRect(new Rect2(4, y + 1, w - 8, row - 2), lit ? Look.Gold with { A = 0.24f } : new Color(1, 1, 1, i % 2 == 0 ? 0.045f : 0.015f)); if (lit) DrawRect(new Rect2(4, y + 1, 3, row - 2), Look.Gold);
            if (i < 3 && there) { DrawCircle(new(X(0.026f), mid), row * 0.38f, Medals[i], true, -1, true); Look.Title(this, X(0.026f) - 12, mid + 4.5f, $"{i + 1}", 12, Look.Ink, HorizontalAlignment.Center, 24); }
            else Look.Title(this, X(0.026f) - 12, mid + 4.5f, $"{i + 1}", 12, there ? Look.Soft : Look.White with { A = 0.22f }, HorizontalAlignment.Center, 24);
            if (!there) continue;
            var r = _list[i]; var car = Cars.Of(r); Color c = lit || i == 0 ? Look.White : Look.White with { A = 0.86f };
            Look.Title(this, X(at[0]), line, StageRun.Format(r.Time), size + 1, c); if (i > 0) Look.Text(this, X(at[1]), line, $"+{r.Time - _list[0].Time:F2}", size - 1, Look.Soft);
            float name = X(at[2]); if (roomy) { float h = row - 4, k = h * car.Picture.GetWidth() / car.Picture.GetHeight(); DrawTextureRect(car.Picture, new Rect2(name - 4, y + 2, k, h), false); name += k + 2; }
            Look.Text(this, name, line, car.Name, size - 1, c); Look.Text(this, X(at[3]), line, r.Date.Year < 2000 ? "?" : r.Date.ToString(roomy ? "d MMM yyyy" : "d MMM yy"), size - 1, Look.Soft);
            Icons.Draw(this, r.Hour is not { } h0 || h0 is > 6.5f and < 20 ? "sun" : "moon", new(X(at[4]) + 6, mid), 12, Look.Soft); Look.Text(this, X(at[4]) + 16, line, r.Hour is { } hour ? Daylight.Clock(hour) : "day", size - 1, Look.Soft);
            if (r.Tyres is "tarmac" or "gravel") { Icons.Draw(this, r.Tyres, new(X(at[5]) + 7, mid), 16, c); if (!tight) Look.Text(this, X(at[5]) + 17, line, r.Tyres.Capitalize(), size - 2, Look.Soft); } else Look.Text(this, X(at[5]), line, r.Tyres == "" ? "?" : tight && r.Tyres == "mixed" ? "Mix" : r.Tyres.Capitalize(), size - 2, Look.Soft);
            if (r.AutoGears is { } auto) Icons.Draw(this, auto ? "auto" : "manual", new(X(at[6]) + 10, mid), 17, c); else Look.Text(this, X(at[6]) + 6, line, "?", size - 1, Look.Soft);
            for (int k = 0; k < 3; k++)
            {
                // Each driving help as three small steps: none lit is off, all lit is full.
                float x = X(at[7]) + k * (tight ? 24 : 27); if ((k == 0 ? r.Abs : k == 1 ? r.Traction : r.Stability) is not { } v) { Look.Text(this, x + 6, line, "?", size - 1, Look.Soft); continue; }
                for (int q = 0; q < 3; q++) DrawRect(new Rect2(x + q * 6.5f, mid + 5 - (q + 1) * 3.4f, 5, (q + 1) * 3.4f), Mathf.RoundToInt(v * 3) > q ? Look.Gold : new Color(1, 1, 1, 0.14f));
            }
        }
        if (_list.Count == 0) Look.Text(this, 0, top + row * 4.6f, "No times yet. Finish a run to open the list.", 14, Look.Soft, HorizontalAlignment.Center, w);
        else if (helps) Look.Text(this, Pad, Size.Y - 6, "? = not recorded before version 0.2.0", 10, Look.Faint);
    }
}

/// <summary>What stands on the screen while a place loads. It doesn't move, since the game builds the place in one go.</summary>
public partial class LoadingCard(Session next, Rally? rally) : Control
{
    static readonly string[] Hints =
    [
        "\"Taglia\" means you can cut the bend. \"Non tagliare\" means something is waiting there.", "1 is the tightest bend, 6 the fastest. \"Tornante\" is a hairpin.",
        "Brake in a straight line, then ease off as you turn in: the tail helps you round.", "The blue ghost is your best run. The results show at which split you lost time.",
        "Damp woods and dusty bends have less grip than they show.", "Headlights come on by themselves at dusk. A button switches them by hand.",
        "\"Chiude\" means the bend tightens. Keep something in hand.", "Lift gently on loose ground. A sudden lift swings the tail round.",
    ];
    static int _hint = System.Random.Shared.Next(8);

    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); TextureFilter = TextureFilterEnum.LinearWithMipmaps; _hint++; }

    public override void _Draw()
    {
        var s = Stages.Find(next.Track); var art = StageArt.Of(s); float w = Size.X, h = Size.Y, x = Mathf.Max(34, (w - 1200) / 2); var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all, Look.Ink); bool night = s.Sky.At(next.Hour).Dark > 0.5f; if (s.Photos.Length > 0) Look.Cover(this, s.Photos[night ? s.Photos.Length - 1 : 0], all, Look.White);
        Look.Blend(this, new Rect2(0, 0, w * 0.75f, h), new Color(0, 0, 0, 0.72f), new Color(0, 0, 0, 0), false); Look.Blend(this, new Rect2(0, h * 0.45f, w, h * 0.55f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.85f)); Look.Stripes(this, 0, 0, w);

        Look.Sign(this, new Rect2(x, 52, 112, 66), s.Number); Look.Title(this, x + 128, 98, s.Name, Look.Fit(Look.Head, s.Name, 44, w - x * 2 - 340), Look.White);
        Look.Text(this, x + 130, 118, rally != null ? $"Rally, stage {rally.Done.Count + 1} of {rally.Route.Length}" : next.Mode == Mode.Free ? "Free drive" : "Time trial", 14, Look.Gold);
        float y = 158; void Fact(string icon, string value, string name) { Look.Fact(this, x + 2, y, icon, value, name, 24); y += 35; }
        Fact("length", $"{art.Length:F1} km", art.Surface); if (!art.Loop) { Fact("bends", $"{art.Bends}", "bends"); Fact("climb", $"{art.Low:F0} to {art.High:F0} m", "above the sea"); }
        Fact(SkyRow.Light(s.Sky, next.Hour).icon, Daylight.Clock(next.Hour), SkyRow.Light(s.Sky, next.Hour).word);
        var car = Cars.Find(next.Car); Fact("car", car.Name, next.Tyres != null ? $"{next.Tyres} tyres" : car.Group);

        var map = new Rect2(w - x - 210, 44, 210, 210); Look.Board(this, map, 0.6f); art.Map(this, map.Grow(-20), 3); if (!art.Loop) art.Profile(this, new Rect2(x, h - 128, w - 2 * x, 58));
        Look.Slant(this, new Rect2(x, h - 52, 128, 24), Look.Gold); Look.Title(this, x, h - 34, "LOADING", 16, Look.Ink, HorizontalAlignment.Center, 128); Look.Text(this, x + 142, h - 35, Hints[_hint % Hints.Length], 13, Look.White);
    }
}
