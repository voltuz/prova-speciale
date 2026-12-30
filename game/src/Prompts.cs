using Godot;

namespace RallyGame;

public enum PadStyle { Keyboard, PlayStation, Xbox }

/// <summary>One button, key or stick direction to draw. To is the axis direction, 0 for a whole stick.</summary>
public readonly record struct Glyph(BindKind Kind, int Code, float To = 0)
{
    public static Glyph Key(Key k) => new(BindKind.Key, (int)k);
    public static Glyph Pad(JoyButton b) => new(BindKind.Button, (int)b);
    public static implicit operator Glyph(Binding b) => new(b.Kind, b.Code, b.To > b.From ? 1 : -1);
}

/// <summary>
/// Knows which device the player used last and draws its buttons. Text can contain {Action} and shows the button that is
/// bound to it right now, for example "{Handbrake} handbrake".
/// </summary>
public partial class Prompts : Node
{
    public static Settings Settings = null!;
    /// <summary>What the player is using now.</summary>
    public static PadStyle Using { get; private set; }
    /// <summary>The look of the gamepad, also while the keyboard is in use.</summary>
    public static PadStyle Pad { get; private set; } = PadStyle.Xbox;
    /// <summary>Lets the automatic check pretend a gamepad is plugged in.</summary>
    public static PadStyle? Pretend;
    static int _version;
    /// <summary>Changes whenever icons need drawing again.</summary>
    public static int Version => _version;

    static readonly Color Dark = new("23252c"), Light = new("f2f2ee"), Grey = new("9aa0a8");

    public static bool IsGamepad(int device) => Pretend != null || Input.IsJoyKnown(device);

    static PadStyle StyleOf(int device)
    {
        if (Pretend is { } p) return p;
        string name = Input.GetJoyName(device).ToLowerInvariant();
        bool sony = Input.GetJoyInfo(device).TryGetValue("vendor_id", out var v) && v.AsString() is "1356" or "0x054c" or "054c";
        return sony || new[] { "ps3", "ps4", "ps5", "dualshock", "dualsense", "sony", "playstation" }.Any(name.Contains) ? PadStyle.PlayStation : PadStyle.Xbox;
    }

    public static void Refresh()
    {
        if (Settings.Icons == "PlayStation") Pad = PadStyle.PlayStation;
        else if (Settings.Icons == "Xbox") Pad = PadStyle.Xbox;
        else if (Input.GetConnectedJoypads().Cast<int?>().FirstOrDefault(d => Input.IsJoyKnown(d!.Value)) is { } id) Pad = StyleOf(id);
        if (Using != PadStyle.Keyboard) Using = Pad;
        _version++;
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Refresh();
        Input.JoyConnectionChanged += Changed;
    }

    public override void _ExitTree() => Input.JoyConnectionChanged -= Changed;
    void Changed(long device, bool connected) { Binding.Forget((int)device); Refresh(); }

    public override void _Input(InputEvent e) => Notice(e);

    public static void Notice(InputEvent e)
    {
        PadStyle now;
        if (e is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true }) now = PadStyle.Keyboard;
        else if (e is InputEventJoypadButton { Pressed: true } or InputEventJoypadMotion && IsGamepad(e.Device) && (e is not InputEventJoypadMotion m || Mathf.Abs(m.AxisValue) > 0.5f))
        {
            if (!IsGamepad(e.Device)) return;
            var style = Settings.Icons switch { "PlayStation" => PadStyle.PlayStation, "Xbox" => PadStyle.Xbox, _ => StyleOf(e.Device) };
            if (style != Pad) { Pad = style; _version++; }
            now = style;
        }
        else return;
        if (now != Using) { Using = now; _version++; }
    }

    /// <summary>The icons for an action on the device in use. Falls back to the other device if nothing is bound.</summary>
    public static Glyph[] For(string action)
    {
        bool pad = Using != PadStyle.Keyboard;
        switch (action)
        {
            case "Menu": return [pad ? Glyph.Pad(JoyButton.Start) : Glyph.Key(Key.Escape)];
            case "Accept": return [pad ? Glyph.Pad(JoyButton.A) : Glyph.Key(Key.Enter)];
            case "Back": return [pad ? Glyph.Pad(JoyButton.B) : Glyph.Key(Key.Escape)];
            case "Reset": return [pad ? Glyph.Pad(JoyButton.X) : Glyph.Key(Key.Backspace)];
            case "Clear": return [pad ? Glyph.Pad(JoyButton.Y) : Glyph.Key(Key.Delete)];
            case "Tabs": return pad ? [Glyph.Pad(JoyButton.LeftShoulder), Glyph.Pad(JoyButton.RightShoulder)] : [Glyph.Key(Key.Q), Glyph.Key(Key.E)];
            case "Change": return pad ? [Glyph.Pad(JoyButton.DpadLeft), Glyph.Pad(JoyButton.DpadRight)] : [Glyph.Key(Key.Left), Glyph.Key(Key.Right)];
            case "Rev": var rev = Controls.RevBindings(Settings).Where(b => b.IsKey || b.Device == "").ToArray(); return (rev.FirstOrDefault(b => b.IsKey != pad) ?? rev.FirstOrDefault()) is { } r ? [r] : [];
            case "Look": return pad ? [new Glyph(BindKind.Axis, (int)JoyAxis.RightX, 0)] : [];
            case "Steer":
                var both = For("Steer left").Concat(For("Steer right")).ToArray();
                return both.Length == 2 && both[0].Kind == BindKind.Axis && both[0].Code == both[1].Code ? [both[0] with { To = 0 }] : both;
        }
        var all = Settings.Bindings[action].Where(b => b.IsKey || b.Device == "").ToArray();
        var pick = all.FirstOrDefault(b => b.IsKey != pad) ?? all.FirstOrDefault();
        return pick == null ? [] : [pick];
    }

    // --- Drawing ---

    static Font Face => ThemeDB.FallbackFont;

    static string KeyName(int code)
    {
        var key = (Key)code;
        if (DisplayServer.GetName() != "headless" && DisplayServer.KeyboardGetLabelFromPhysical(key) is var l and not Key.None) key = l; // follows the keyboard's language
        return key switch { Key.Escape => "Esc", Key.Delete => "Del", Key.Backspace => "Bksp", Key.Shift => "Shift", Key.Ctrl => "Ctrl", Key.Pageup => "PgUp", Key.Pagedown => "PgDn", Key.Space => "Space", Key.Enter => "Enter", _ => OS.GetKeycodeString(key) };
    }

    static string Shoulder(Glyph g, PadStyle s)
    {
        bool ps = s == PadStyle.PlayStation;
        if (g.Kind == BindKind.Axis) return (JoyAxis)g.Code == JoyAxis.TriggerLeft ? ps ? "L2" : "LT" : ps ? "R2" : "RT";
        return (JoyButton)g.Code switch { JoyButton.LeftShoulder => ps ? "L1" : "LB", JoyButton.RightShoulder => ps ? "R1" : "RB", JoyButton.LeftStick => ps ? "L3" : "LS", JoyButton.RightStick => ps ? "R3" : "RS", JoyButton.Guide => ps ? "PS" : "Home", JoyButton.Touchpad => "Pad", _ => $"B{g.Code + 1}" };
    }

    static bool IsFace(Glyph g) => g.Kind == BindKind.Button && g.Code <= 3;
    static bool IsDpad(Glyph g) => g.Kind == BindKind.Button && (JoyButton)g.Code is JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight;
    static bool IsStick(Glyph g) => g.Kind == BindKind.Axis && g.Code < 4;
    static bool IsMenuButton(Glyph g) => g.Kind == BindKind.Button && (JoyButton)g.Code is JoyButton.Back or JoyButton.Start;
    static bool IsArrow(Glyph g) => g.Kind == BindKind.Key && (Key)g.Code is Key.Up or Key.Down or Key.Left or Key.Right;

    public static float Width(Glyph g, float h, PadStyle style)
    {
        if (IsFace(g) || IsDpad(g) || IsStick(g) || IsArrow(g)) return h;
        if (IsMenuButton(g)) return h * 1.25f;
        string s = g.Kind == BindKind.Key ? KeyName(g.Code) : Shoulder(g, style);
        return Mathf.Max(h, Face.GetStringSize(s, HorizontalAlignment.Left, -1, (int)(h * 0.68f)).X + h * 0.5f);
    }

    /// <summary>Draws one icon with its top left corner at the given place. Returns its width.</summary>
    public static float Draw(CanvasItem c, Vector2 at, float h, Glyph g, PadStyle style)
    {
        float w = Width(g, h, style); Vector2 mid = at + new Vector2(w, h) / 2; float r = h / 2;
        void Cap(string s, Color fill, Color ink, float round)
        {
            Pill(c, new Rect2(at, new(w, h)), fill, round); int size = (int)(h * 0.68f);
            c.DrawString(Face, new(at.X, at.Y + h * 0.5f + size * 0.36f), s, HorizontalAlignment.Center, w, size, ink);
        }
        void Arrow(Vector2 centre, Vector2 dir, float size, Color col) { var side = new Vector2(-dir.Y, dir.X); c.DrawColoredPolygon([centre + dir * size, centre - dir * size * 0.6f + side * size * 0.9f, centre - dir * size * 0.6f - side * size * 0.9f], col); }

        if (IsArrow(g)) { Pill(c, new Rect2(at, new(w, h)), Light, h * 0.2f); Arrow(mid, (Key)g.Code switch { Key.Up => Vector2.Up, Key.Down => Vector2.Down, Key.Left => Vector2.Left, _ => Vector2.Right }, h * 0.24f, Dark); }
        else if (g.Kind == BindKind.Key) Cap(KeyName(g.Code), Light, Dark, h * 0.2f);
        else if (IsFace(g) && style == PadStyle.PlayStation)
        {
            c.DrawCircle(mid, r, Dark); c.DrawArc(mid, r - 0.5f, 0, Mathf.Tau, 24, new Color("565b66"), 1);
            float k = h * 0.23f, line = Mathf.Max(1.5f, h * 0.11f);
            switch ((JoyButton)g.Code)
            {
                case JoyButton.A: var blue = new Color("7fb2ff"); c.DrawLine(mid + new Vector2(-k, -k), mid + new Vector2(k, k), blue, line); c.DrawLine(mid + new Vector2(k, -k), mid + new Vector2(-k, k), blue, line); break;
                case JoyButton.B: c.DrawArc(mid, k * 1.15f, 0, Mathf.Tau, 20, new Color("ff6b6b"), line); break;
                case JoyButton.X: c.DrawRect(new Rect2(mid - Vector2.One * k, Vector2.One * 2 * k), new Color("f08ad0"), false, line); break;
                default: Vector2 a = mid + new Vector2(0, -k * 1.25f), b = mid + new Vector2(k * 1.15f, k * 0.8f), d = mid + new Vector2(-k * 1.15f, k * 0.8f); c.DrawPolyline([a, b, d, a, b], new Color("5fe0b0"), line); break;
            }
        }
        else if (IsFace(g))
        {
            var (s, col) = (JoyButton)g.Code switch { JoyButton.A => ("A", new Color("4fae3a")), JoyButton.B => ("B", new Color("d23b33")), JoyButton.X => ("X", new Color("2f74d0")), _ => ("Y", new Color("e3b01f")) };
            c.DrawCircle(mid, r, col); int size = (int)(h * 0.74f); c.DrawString(Face, new(at.X, at.Y + h * 0.5f + size * 0.36f), s, HorizontalAlignment.Center, w, size, Colors.White);
        }
        else if (IsDpad(g))
        {
            float t = h * 0.32f; foreach (var box in new[] { new Rect2(mid.X - t / 2, at.Y, t, h), new Rect2(at.X, mid.Y - t / 2, h, t) }) c.DrawRect(box, new Color("6a707c"));
            var dir = (JoyButton)g.Code switch { JoyButton.DpadUp => Vector2.Up, JoyButton.DpadDown => Vector2.Down, JoyButton.DpadLeft => Vector2.Left, _ => Vector2.Right };
            var tip = mid + dir * (h / 2 - h * 0.17f); c.DrawRect(new Rect2(tip - Vector2.One * h * 0.17f, Vector2.One * h * 0.34f), new Color("ffd54a"));
        }
        else if (IsStick(g))
        {
            bool vertical = g.Code % 2 == 1; var dir = g.To == 0 ? Vector2.Zero : (vertical ? Vector2.Down : Vector2.Right) * Mathf.Sign(g.To);
            c.DrawCircle(mid, r, Dark); c.DrawArc(mid, r - 0.5f, 0, Mathf.Tau, 24, Grey, 1); c.DrawCircle(mid, r * 0.52f, Grey);
            c.DrawString(Face, new(at.X, mid.Y + h * 0.17f), g.Code < 2 ? "L" : "R", HorizontalAlignment.Center, w, (int)(h * 0.5f), Dark);
            foreach (var a in g.To == 0 ? new[] { Vector2.Left, Vector2.Right } : [dir]) Arrow(mid + a * r * 0.78f, a, h * 0.13f, new Color("ffd54a"));
        }
        else if (IsMenuButton(g))
        {
            Pill(c, new Rect2(at + new Vector2(0, h * 0.10f), new(w, h * 0.80f)), Grey, h * 0.4f); Pill(c, new Rect2(at + new Vector2(1, h * 0.10f + 1), new(w - 2, h * 0.80f - 2)), Dark, h * 0.4f); bool start = (JoyButton)g.Code == JoyButton.Start;
            if (style == PadStyle.PlayStation && !start) { c.DrawRect(new Rect2(mid - new Vector2(h * 0.10f, h * 0.05f), new(h * 0.2f, h * 0.22f)), Light, false, 1); Arrow(mid - new Vector2(0, h * 0.10f), Vector2.Up, h * 0.13f, Light); } // Share
            else if (start) for (int i = -1; i <= 1; i++) c.DrawLine(mid + new Vector2(-h * 0.22f, i * h * 0.16f), mid + new Vector2(h * 0.22f, i * h * 0.16f), Light, 1.4f);     // Options, Menu
            else foreach (var o in new[] { new Vector2(-h * 0.2f, -h * 0.14f), new Vector2(-h * 0.06f, -h * 0.02f) }) c.DrawRect(new Rect2(mid + o, new(h * 0.24f, h * 0.18f)), Light, false, 1);   // View
        }
        else Cap(Shoulder(g, style), new Color("4a4f5b"), Light, h * 0.3f);
        return w;
    }

    static void Pill(CanvasItem c, Rect2 r, Color col, float round)
    {
        round = Mathf.Min(round, Mathf.Min(r.Size.X, r.Size.Y) / 2);
        c.DrawRect(new Rect2(r.Position + new Vector2(round, 0), r.Size - new Vector2(2 * round, 0)), col); c.DrawRect(new Rect2(r.Position + new Vector2(0, round), r.Size - new Vector2(0, 2 * round)), col);
        foreach (var p in new[] { new Vector2(round, round), new Vector2(r.Size.X - round, round), new Vector2(round, r.Size.Y - round), new Vector2(r.Size.X - round, r.Size.Y - round) }) c.DrawCircle(r.Position + p, round, col);
    }

    // --- Text with icons ---

    readonly record struct Piece(string? Word, Glyph Icon, float Width);

    /// <summary>Splits text into words and icons, and those into lines no wider than the space.</summary>
    static List<(List<Piece> pieces, float width)> Layout(string text, int size, float space)
    {
        var lines = new List<(List<Piece>, float)>(); float gap = size * 0.32f, icon = size * 1.42f;
        foreach (string paragraph in text.Split('\n'))
        {
            var line = new List<Piece>(); float x = 0;
            void Put(Piece p) { if (line.Count > 0 && x + gap + p.Width > space) { lines.Add((line, x)); line = []; x = 0; } x += (line.Count > 0 ? gap : 0) + p.Width; line.Add(p); }
            foreach (string part in System.Text.RegularExpressions.Regex.Split(paragraph, @"(\{[^}]+\})"))
            {
                if (part.StartsWith('{')) foreach (var g in For(part[1..^1])) Put(new(null, g, Width(g, icon, g.Kind == BindKind.Key ? PadStyle.Keyboard : Pad)));
                else foreach (string word in part.Replace("   ", " \u0001 ").Split(' ', StringSplitOptions.RemoveEmptyEntries)) if (word == "\u0001") Put(new("", default, size * 0.7f)); else Put(new(word, default, Face.GetStringSize(word, HorizontalAlignment.Left, -1, size).X));
            }
            lines.Add((line, x));
        }
        return lines;
    }

    public static float Height(string text, int size, float space) => Layout(text, size, space).Count * size * 1.75f;

    /// <summary>Draws text with icons inside a width. Top is the top of the first line.</summary>
    public static void Text(CanvasItem c, Vector2 top, string text, int size, Color colour, float space, bool centred = false, bool shadow = true)
    {
        float y = top.Y, gap = size * 0.32f, icon = size * 1.42f, row = size * 1.75f;
        foreach (var (pieces, width) in Layout(text, size, space))
        {
            float x = top.X + (centred ? (space - width) / 2 : 0);
            foreach (var p in pieces)
            {
                if (p.Word is { } word)
                {
                    var at = new Vector2(x, y + row / 2 + size * 0.36f);
                    if (shadow) c.DrawString(Face, at + Vector2.One, word, HorizontalAlignment.Left, -1, size, new Color(0, 0, 0, 0.7f));
                    c.DrawString(Face, at, word, HorizontalAlignment.Left, -1, size, colour);
                }
                else Draw(c, new(x, y + (row - icon) / 2), icon, p.Icon, Pad);
                x += p.Width + gap;
            }
            y += row;
        }
    }
}

/// <summary>A label that can show button icons, for menus. Wraps to its width.</summary>
public partial class PromptLabel(string text, int size = 13, bool centred = false) : Control
{
    int _seen = -1; float _width; string _text = text;
    public string Content { get => _text; set { if (_text == value) return; _text = value; _seen = -1; } }
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SizeFlagsHorizontal = SizeFlags.ExpandFill; ProcessMode = ProcessModeEnum.Always; CustomMinimumSize = new(0, size * 1.75f); }
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _seen == Prompts.Version && _width == Size.X) return;
        _seen = Prompts.Version; _width = Size.X;
        CustomMinimumSize = new(0, Prompts.Height(_text, size, Mathf.Max(50, Size.X)));
        QueueRedraw();
    }
    public override void _Draw() => Prompts.Text(this, Vector2.Zero, _text, size, new Color(1, 1, 1, 0.75f), Mathf.Max(50, Size.X), centred, false);
}
