using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Large cards side by side that behave like one line of a menu: left and right choose, accept goes on, the mouse chooses by
/// pointing. The chosen card is wider. What is on a card is drawn by the screen; frame, dimming and movement are the same everywhere.
/// </summary>
public partial class CardRow : MenuRow
{
    readonly string[] _names; readonly Action<CardRow, int, Rect2, float> _draw; readonly Action<int>? _changed; readonly Action<int> _accept; readonly string _help;
    readonly float[] _on; float _focus, _scroll;
    /// <summary>Widths compared with each other, if they aren't all the same.</summary>
    public float[]? Shares;
    float Share(int i) => Shares?[i] ?? 1;
    public float Gap = 10, Grow = 0.22f, Least = 150;
    /// <summary>How dark the cards that aren't chosen are.</summary>
    public float Dim = 0.42f;
    /// <summary>For a setting rather than a way onwards: a click or accept changes it and the selection stays. Pointing alone changes nothing.</summary>
    public bool Setting;
    /// <summary>For doors to other screens: nothing stands out while the selection is in another row.</summary>
    public bool Quiet;
    public int Index { get; private set; }
    public IReadOnlyList<string> Names => _names;

    /// <param name="draw">Row to draw on, number of the card, its place, and how far it is chosen, 0 to 1.</param>
    public CardRow(string[] names, int index, Action<CardRow, int, Rect2, float> draw, Action<int>? changed, Action<int> accept, string help = "{Change} choose   {Accept} select") : base("", bare: true)
    {
        _names = names; _draw = draw; _changed = changed; _accept = accept; _help = help; Index = Math.Clamp(index, 0, names.Length - 1);
        _on = new float[names.Length]; _on[Index] = 1; ClipContents = true;
    }

    public override string State => _names[Index];
    public override string Help => _help;
    public override void Accept() { if (Setting) Choose((Index + 1) % _names.Length); else _accept(Index); }
    public override void Adjust(int direction) => Choose(Index + direction);
    public void Choose(int i)
    {
        i = Math.Clamp(i, 0, _names.Length - 1); if (i == Index) return;
        Index = i; _changed?.Invoke(i); QueueRedraw();
    }

    float Even => (Size.X - Gap * (_names.Length - 1)) / _on.Select((on, i) => Share(i) * (1 + Grow * on)).Sum();
    float Unit => Mathf.Max(Least, Even);
    /// <summary>The card nearest to a place on the screen, from left to right.</summary>
    public int Below(float x) => Enumerable.Range(0, _names.Length).MinBy(i => Mathf.Abs(GlobalPosition.X + Place(i).GetCenter().X - x));
    public Rect2 Place(int i)
    {
        float unit = Unit, x = -_scroll; for (int k = 0; k < i; k++) x += unit * Share(k) * (1 + Grow * _on[k]) + Gap;
        return new Rect2(x, 0, unit * Share(i) * (1 + Grow * _on[i]), Size.Y);
    }

    public override bool Point(Vector2 at) => !Setting && Pick(at);
    bool Pick(Vector2 at)
    {
        for (int i = 0; i < _names.Length; i++) if (i != Index && Place(i).HasPoint(at)) { Choose(i); return true; }
        return false;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } m) return;
        if (!Setting) { Pick(m.Position); base._GuiInput(e); return; }
        GrabFocus(); AcceptEvent(); if (Pick(m.Position)) MenuSound.Play(MenuSound.Kind.Accept);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        float step = (float)delta * 7; bool moving = false;
        for (int i = 0; i < _on.Length; i++) { float want = i == Index && (!Quiet || HasFocus()) ? 1 : 0; if (_on[i] != want) { _on[i] = Mathf.MoveToward(_on[i], want, step); moving = true; } }
        float focus = HasFocus() ? 1 : 0; if (_focus != focus) { _focus = Mathf.MoveToward(_focus, focus, step); moving = true; }
        // More cards than fit: the chosen one stays in view.
        float unit = Unit, all = unit * (_names.Length + Grow) + Gap * (_names.Length - 1), at = Index * (unit + Gap), scroll = Even >= Least || all <= Size.X + 1 ? 0 : Mathf.Clamp(at - (Size.X - unit) / 2, 0, all - Size.X);
        if (Mathf.Abs(scroll - _scroll) > 0.3f) { _scroll = Mathf.Lerp(_scroll, scroll, 1 - Mathf.Exp((float)delta * -12)); moving = true; } else _scroll = scroll;
        if (moving) QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < _names.Length; i++)
        {
            var r = Place(i); float on = Look.Ease(_on[i]);
            _draw(this, i, r, on);
            if (on < 1) DrawRect(r, new Color(0.02f, 0.025f, 0.04f, Dim * (1 - on)));
            DrawRect(r.Grow(-0.75f), Look.White with { A = 0.16f }, false, 1);
            if (on <= 0) continue;
            var edge = Look.White.Lerp(Look.Gold, _focus) with { A = on * (0.45f + 0.55f * _focus) };
            DrawRect(r.Grow(-1), edge, false, 2); DrawRect(new Rect2(r.Position.X, r.End.Y - 4, r.Size.X, 4), edge);
        }
    }
}

/// <summary>The start time on a picture of the whole day: the colours of the sky, the ways of sun and moon, and a mark that left and right move by half an hour and the mouse drags.</summary>
public partial class SkyRow : MenuRow
{
    /// <summary>Where an hour is on the strip, measured from the corner of the row.</summary>
    public Vector2 Spot(float hour) => Strip.Position + new Vector2(Strip.Size.X * hour / 24, Strip.Size.Y / 2);
    public static readonly string[] Hours = ["Now", .. Enumerable.Range(0, 48).Select(i => Daylight.Clock(i / 2f))];
    readonly Daylight _sky; readonly Action<int> _set; readonly Func<float> _hour; readonly SkyState[] _day; readonly float[] _also;
    public int Index { get; private set; }

    /// <param name="also">Hours after the start at which more stages of a rally begin.</param>
    public SkyRow(Daylight sky, int index, Func<float> hour, Action<int> set, float[]? also = null) : base("", bare: true)
    {
        _sky = sky; _set = set; _hour = hour; _also = also ?? []; Index = index; _day = [.. Enumerable.Range(0, 97).Select(i => sky.At(i / 4f))];
    }
    public override string State => Hours[Index];
    public override void Accept() => Adjust(1);
    public override void Adjust(int direction) { Index = Mathf.PosMod(Index + direction, Hours.Length); _set(Index); QueueRedraw(); }
    public override string Help => "{Change} half an hour   {Accept} later";
    public override void _GuiInput(InputEvent e)
    {
        // Pressed on the strip, the line goes there and follows the mouse until it is let go, also beside the strip.
        if (e is not InputEventMouse m) return;
        bool on = Strip.Grow(6).HasPoint(m.Position); MouseDefaultCursorShape = on || _drag ? CursorShape.Hsize : CursorShape.Arrow;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _drag = b.Pressed && on; if (b.Pressed) GrabFocus(); AcceptEvent(); QueueRedraw(); }
        if (!_drag) return;
        int to = 1 + Math.Clamp(Mathf.RoundToInt((m.Position.X - Strip.Position.X) / Strip.Size.X * 48), 0, 47); AcceptEvent(); if (to == Index) return;
        Index = to; _set(Index); MenuSound.Play(MenuSound.Kind.Move); QueueRedraw();
    }
    bool _drag;

    Rect2 Strip => new(132, 9, Size.X - 146, Size.Y - 32);
    double _wait;
    public override void _Ready() { FocusEntered += QueueRedraw; FocusExited += QueueRedraw; }
    public override void _Process(double delta) { if (Index == 0 && (_wait -= delta) < 0) { _wait = 5; QueueRedraw(); } }

    /// <summary>What an hour means, in a word, with its icon.</summary>
    public static (string word, string icon) Light(Daylight sky, float hour)
    {
        var s = sky.At(hour);
        return s.SunHeight > 10 ? ("day", "sun") : s.SunHeight > -0.8f ? ("low sun", "twilight") : s.SunHeight > -7 ? ("twilight", "twilight") : s.MoonHeight > 4 && s.MoonLit > 0.25f ? ("moonlight", "moon") : ("night", "moon");
    }

    public override void _Draw()
    {
        bool lit = HasFocus(); float hour = _hour(); var (word, icon) = Light(_sky, hour);
        DrawRect(new Rect2(Vector2.Zero, Size), lit ? Look.Panel.Lerp(Look.Gold, 0.13f) : Look.Panel); DrawRect(new Rect2(Vector2.Zero, Size).Grow(-0.75f), lit ? Look.Gold : Look.Line, false, lit ? 1.6f : 1);
        Look.Text(this, 12, 19, "Start time", 12, Look.Soft); Look.Title(this, 12, 47, Daylight.Clock(hour), 28, Look.White);
        Icons.Draw(this, icon, new(21, Size.Y - 15), 17, Look.Gold); Look.Text(this, 34, Size.Y - 11, Index == 0 ? $"{word}, now" : word, 12, Look.Gold);

        var s = Strip; float At(float h) => s.Position.X + s.Size.X * h / 24; static Color C(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
        for (int i = 0; i + 1 < _day.Length; i++)
        {
            float x0 = At(i / 4f), x1 = At((i + 1) / 4f); Color a = C(_day[i].Zenith), b = C(_day[i + 1].Zenith), d = C(_day[i + 1].Haze), e = C(_day[i].Haze);
            DrawPolygon([new(x0, s.Position.Y), new(x1, s.Position.Y), new(x1, s.End.Y), new(x0, s.End.Y)], [a, b, d, e]);
            if (_day[i].Stars > 0.5f && i % 3 == 0) DrawCircle(new(x0 + 2, s.Position.Y + 4 + i * 37 % 100 / 100f * s.Size.Y * 0.6f), 0.6f, Look.White with { A = 0.7f });
        }
        float ground = s.End.Y - 6; Vector2 Spot(float h, float height) => new(At(h), ground - Mathf.Clamp(height, 0, 72) / 72 * (s.Size.Y - 16));
        void Way(Func<SkyState, float> height, Color col) { for (int i = 0; i + 1 < _day.Length; i++) if (height(_day[i]) > 0 && height(_day[i + 1]) > 0) DrawLine(Spot(i / 4f, height(_day[i])), Spot((i + 1) / 4f, height(_day[i + 1])), col, 1.3f); }
        Way(d => d.MoonHeight, new Color(0.85f, 0.9f, 1, 0.55f)); Way(d => d.SunHeight, new Color(1, 0.9f, 0.55f, 0.9f));
        DrawRect(new Rect2(s.Position.X, ground, s.Size.X, 6), new Color(0.05f, 0.07f, 0.08f, 0.85f));
        for (int h = 0; h <= 24; h += 3) { DrawRect(new Rect2(At(h) - 0.5f, ground, 1, 6), Look.Soft); Look.Text(this, At(h) - 15, Size.Y - 7, $"{h}", 10, Look.Soft, HorizontalAlignment.Center, 30); }

        void Mark(float h, Color col, float wide, string? name)
        {
            h = (h % 24 + 24) % 24; var now = _sky.At(h); DrawRect(new Rect2(At(h) - wide / 2, s.Position.Y - 3, wide, s.Size.Y + 6), col);
            if (now.MoonHeight > 0 && now.SunHeight < 4) DrawCircle(Spot(h, now.MoonHeight), 3.6f, new Color("dfe6f5")); if (now.SunHeight > -1) DrawCircle(Spot(h, now.SunHeight), 5, new Color("ffe27a"));
            if (name != null) { bool left = At(h) > s.End.X - 34; DrawRect(new Rect2(left ? At(h) - 29 : At(h) + 1, s.Position.Y - 3, 28, 13), col); Look.Title(this, left ? At(h) - 29 : At(h) + 1, s.Position.Y + 7, name, 10, Look.Ink, HorizontalAlignment.Center, 28); }
        }
        foreach (var (after, i) in _also.Select((a, i) => (a, i))) if (after > 0) Mark(hour + after, Look.Cream, 1.5f, $"PS{i + 1}");
        Mark(hour, Look.Gold, _drag ? 4 : 2.5f, _also.Length > 0 ? "PS1" : null);
        // A handle below, so it can be seen that the line moves.
        float x = At(hour); DrawColoredPolygon([new(x, ground - 2), new(x + 6, ground + 6), new(x + 6, ground + 12), new(x - 6, ground + 12), new(x - 6, ground + 6)], _drag ? Look.White : Look.Gold);
    }
}

/// <summary>One large button: START.</summary>
public partial class BigRow : MenuRow
{
    readonly string _text, _icon, _help; readonly Action _do; float _t;
    public BigRow(string text, string icon, Action act, string help) : base("", bare: true) { _text = text; _icon = icon; _do = act; _help = help; }
    public override string State => _text;
    public override string Help => _help;
    public override void Accept() => _do();
    public override void _Ready() { FocusEntered += QueueRedraw; FocusExited += QueueRedraw; }
    public override void _Process(double delta) { if (HasFocus() && IsVisibleInTree()) { _t += (float)delta; QueueRedraw(); } }
    public override void _Draw()
    {
        bool lit = HasFocus(); var r = new Rect2(Vector2.Zero, Size); Look.Slant(this, r, lit ? Look.Gold : new Color(0.16f, 0.18f, 0.22f, 0.95f));
        if (lit) { float x = Mathf.PosMod(_t * 0.55f, 2.2f) * Size.X - 40; if (x < Size.X - 60 && x > 8) Look.Slant(this, new Rect2(x, 0, 46, Size.Y), new Color(1, 1, 1, 0.22f)); } // a glint passes over it
        var ink = lit ? Look.Ink : Look.White; int size = (int)(Size.Y * 0.58f); float w = Look.Wide(Look.Head, _text.ToUpperInvariant(), size), all = w + size + 12, left = (Size.X - all) / 2;
        Icons.Draw(this, _icon, new(left + size / 2f, Size.Y / 2), size * 1.1f, ink); Look.Title(this, left + size + 12, Size.Y / 2 + size * 0.35f, _text.ToUpperInvariant(), size, ink);
    }
}
