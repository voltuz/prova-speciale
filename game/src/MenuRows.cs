using Godot;

namespace RallyGame;

/// <summary>
/// One line of the menu. The whole line takes the focus, so keyboard, gamepad and mouse all work the same way everywhere:
/// Accept always does something, left and right change the value.
/// </summary>
public abstract partial class MenuRow : PanelContainer
{
    static readonly StyleBoxFlat Idle = Box(new Color(0.075f, 0.087f, 0.115f, 0.92f), Look.Line), Lit = Box(new Color(0.17f, 0.165f, 0.13f, 0.96f), Look.Gold), Open = Box(new Color(0.36f, 0.31f, 0.13f, 0.98f), Look.Gold, 2);
    /// <summary>For a row that draws itself.</summary>
    protected static readonly StyleBoxEmpty Bare = new();
    /// <summary>The name in front of the row.</summary>
    public string Title { get; private set; } = "";
    /// <summary>What the setting does, and its icon, for the panel beside the settings.</summary>
    public string About = "", Icon = "";
    protected readonly HBoxContainer Line = new();

    static StyleBoxFlat Box(Color fill, Color edge, int wide = 1)
    {
        var s = new StyleBoxFlat { BgColor = fill, BorderColor = edge, ContentMarginLeft = 9, ContentMarginRight = 9, ContentMarginTop = 2, ContentMarginBottom = 2, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        s.SetBorderWidthAll(wide);
        return s;
    }

    protected MenuRow(string text, float nameWidth = 168, bool bare = false)
    {
        FocusMode = FocusModeEnum.All; Title = text;
        CustomMinimumSize = new(0, bare ? 0 : 29);
        AddThemeStyleboxOverride("panel", bare ? Bare : Idle);
        if (bare) { AddThemeStyleboxOverride("focus", Bare); return; }
        AddChild(Line);
        if (text != "") Line.AddChild(new Label { Text = text, CustomMinimumSize = new(nameWidth, 0), ClipText = true, SizeFlagsVertical = SizeFlags.ShrinkCenter });
        FocusEntered += () => AddThemeStyleboxOverride("panel", Lit);
        FocusExited += () => { Editing = false; AddThemeStyleboxOverride("panel", Idle); };
    }

    // --- Settings: the player enters a row to change it, and can put it back to how the game came ---

    /// <summary>Holds a value. In the settings it has to be entered before left and right change it.</summary>
    public virtual bool Edits => false;
    bool _editing;
    /// <summary>The player is inside this row and left and right change it.</summary>
    public bool Editing { get => _editing; set { if (_editing == value) return; _editing = value; AddThemeStyleboxOverride("panel", value ? Open : HasFocus() ? Lit : Idle); Mark(); } }
    protected virtual void Mark() { }
    /// <summary>Whether it is how the game came. Always so for rows that aren't settings.</summary>
    public virtual bool AtDefault => true;
    /// <summary>The default as text. Null for rows that aren't settings.</summary>
    public virtual string? Standard => null;
    public virtual void Reset() { }

    /// <summary>What the row shows now, as text. The automatic check compares it before and after.</summary>
    public abstract string State { get; }
    public abstract void Accept();
    public virtual void Adjust(int direction) { }
    public virtual void Clear() { }
    /// <summary>The mouse moves over the row, at a place measured from its corner. Returns true if that changed something.</summary>
    public virtual bool Point(Vector2 at) => false;
    /// <summary>What the bottom line of the menu says while this row has the focus.</summary>
    public virtual string Help => "{Accept} change   {Change} adjust";

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { GrabFocus(); AcceptEvent(); MenuSound.Play(MenuSound.Kind.Accept); Accept(); }
    }
}

public partial class ButtonRow : MenuRow
{
    readonly Action _do;
    readonly string _text;
    readonly string? _confirm;
    readonly string _help;
    readonly Label _label;
    bool _asked;
    /// <param name="confirm">When given, the first press only shows this text and the second one acts.</param>
    public ButtonRow(string text, Action action, bool centred = false, string? confirm = null, string help = "{Accept} select", string mark = "") : base("")
    {
        if (mark != "") Line.AddChild(new Mark(mark));
        _do = action; _text = text; _confirm = confirm; _help = help;
        Line.AddChild(_label = new Label { Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = centred ? HorizontalAlignment.Center : HorizontalAlignment.Left });
        FocusExited += () => { _asked = false; _label.Text = _text; };
    }
    public override string State => _label.Text;
    public override void Accept()
    {
        if (_confirm != null && !_asked) { _asked = true; _label.Text = _confirm; return; }
        _do();
    }
    public override string Help => _help;
}

/// <summary>An icon in front of a row.</summary>
public partial class Mark(string icon) : Control
{
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; CustomMinimumSize = new(26, 0); }
    public override void _Draw() => Icons.Draw(this, icon, new(10, Size.Y / 2), 18, Look.Gold);
}

/// <summary>A choice out of a few, shown side by side: on and off, or the strength of a driving help.</summary>
public partial class ChoiceRow : MenuRow
{
    readonly Button[] _buttons;
    readonly Action<int> _set;
    int _index;
    readonly int? _standard;
    /// <param name="standard">The option the game came with. It gets a mark, and the row a button that goes back to it.</param>
    public ChoiceRow(string text, string[] options, int index, Action<int> set, float nameWidth = 168, int? standard = null) : base(text, nameWidth)
    {
        _standard = standard; bool many = options.Length > 4; if (many) Line.AddThemeConstantOverride("separation", 3); float side = many ? 3 : standard != null ? 5 : 8;
        _set = set; _index = Math.Clamp(index, 0, options.Length - 1);
        var chosen = new StyleBoxFlat { BgColor = Look.Gold, ContentMarginLeft = side, ContentMarginRight = side, ContentMarginTop = 1, ContentMarginBottom = 1 };
        var other = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.06f), ContentMarginLeft = side, ContentMarginRight = side, ContentMarginTop = 1, ContentMarginBottom = 1 };
        _buttons = options.Select((o, i) =>
        {
            var b = new Button { Text = o, ToggleMode = true, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            foreach (string s in new[] { "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(s, chosen);
            foreach (string s in new[] { "normal", "hover" }) b.AddThemeStyleboxOverride(s, other);
            foreach (string s in new[] { "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(s, Look.Ink);
            b.Pressed += () => { GrabFocus(); Choose(i); };
            if (many) b.AddThemeFontSizeOverride("font_size", 13);
            if (i == standard) b.AddChild(new Notch(() => b.Size.X / 2, () => b.ButtonPressed ? Look.Ink : Look.Gold));
            Line.AddChild(b);
            return b;
        }).ToArray();
        Show(_index); if (standard != null) Line.AddChild(new ResetButton(this));
        VisibilityChanged += () => { if (Read != null && IsVisibleInTree()) Show(_index = Read()); };
    }
    /// <summary>For a setting that can also be changed on another screen: looks it up again whenever the menu opens.</summary>
    public Func<int>? Read { get; init; }
    void Show(int index) { for (int i = 0; i < _buttons.Length; i++) _buttons[i].SetPressedNoSignal(i == index); }
    void Choose(int i) { _index = i; Show(i); _set(i); }
    public override bool Edits => true;
    public override bool AtDefault => _standard is not { } s || s == _index;
    public override string? Standard => _standard is { } s ? _buttons[s].Text : null;
    public override void Reset() { if (_standard is { } s) Choose(s); }
    public override string State => _buttons[_index].Text;
    public override void Accept() => Choose((_index + 1) % _buttons.Length);
    public override void Adjust(int direction) { int i = Math.Clamp(_index + direction, 0, _buttons.Length - 1); if (i != _index) Choose(i); }
}

public partial class SliderRow : MenuRow
{
    readonly HSlider _slider;
    readonly float _standard; readonly Label _shown;
    /// <summary>For a setting that can also be changed elsewhere: looks it up again whenever the menu opens.</summary>
    public Func<float>? Read { get; init; }
    public SliderRow(string text, float min, float max, float value, Action<float> set, float step, float standard, float nameWidth) : base(text, nameWidth)
    {
        _standard = standard;
        _slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _shown = new Label { Text = Text(value), CustomMinimumSize = new(38, 0), HorizontalAlignment = HorizontalAlignment.Right };
        _slider.ValueChanged += v => { _shown.Text = Text(v); set((float)v); };
        _slider.DragStarted += () => GrabFocus();
        // The knob stops half its width before either end.
        _slider.AddChild(new Notch(() => { float knob = _slider.GetThemeIcon("grabber").GetWidth(); return knob / 2 + (_slider.Size.X - knob) * (standard - min) / (max - min); }, () => Look.Gold));
        foreach (var part in new Control[] { _slider, _shown, new ResetButton(this) }) Line.AddChild(part);
        VisibilityChanged += () => { if (Read == null || !IsVisibleInTree()) return; _slider.SetValueNoSignal(Read()); _shown.Text = Text(_slider.Value); };
    }
    static string Text(double v) => v.ToString("0.##");
    public override string State => _slider.Value.ToString("0.###");
    public override bool Edits => true;
    public override bool AtDefault => Mathf.Abs(_slider.Value - _standard) < _slider.Step / 2;
    public override string? Standard => Text(_standard);
    public override void Reset() => _slider.Value = _standard;
    public override void Accept() { } // the menu enters and leaves the row
    ulong _last; int _held;
    /// <summary>One step. Long scales go faster while the direction is held.</summary>
    public override void Adjust(int direction)
    {
        ulong now = Time.GetTicksMsec(); _held = now - _last < 160 ? _held + 1 : 0; _last = now;
        _slider.Value += _slider.Step * direction * (_held > 8 && (_slider.MaxValue - _slider.MinValue) / _slider.Step > 40 ? 4 : 1);
    }
    // Only the slider itself reacts to the mouse, or a click beside it would change the value.
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { GrabFocus(); AcceptEvent(); } }
}

/// <summary>A small mark on a setting that shows its default: a line with a triangle below it.</summary>
public partial class Notch(Func<float> at, Func<Color> colour) : Control
{
    (float, Color) _seen;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }
    public override void _Process(double delta) { if (IsVisibleInTree() && _seen != (at(), colour())) { _seen = (at(), colour()); QueueRedraw(); } }
    public override void _Draw() => Mark(this, new(at(), Size.Y), colour());
    /// <summary>The mark with its lower end at a place.</summary>
    public static void Mark(CanvasItem c, Vector2 foot, Color col) => c.DrawColoredPolygon([foot + new Vector2(0, -5), foot + new Vector2(4, 0), foot + new Vector2(-4, 0)], col);
}

/// <summary>At the end of every setting: puts it back to the default. Bright once there is something to put back.</summary>
public partial class ResetButton(MenuRow row) : Control
{
    public const float Wide = 24;
    bool _over, _lit;
    public override void _Ready()
    {
        CustomMinimumSize = new(Wide, 22); SizeFlagsVertical = SizeFlags.ShrinkCenter; ProcessMode = ProcessModeEnum.Always;
        MouseEntered += () => { _over = true; QueueRedraw(); }; MouseExited += () => { _over = false; QueueRedraw(); };
    }
    public override void _Process(double delta) { if (IsVisibleInTree() && _lit == row.AtDefault) { _lit = !row.AtDefault; QueueRedraw(); } }
    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        row.GrabFocus(); AcceptEvent(); if (row.AtDefault) return;
        MenuSound.Play(MenuSound.Kind.Back); row.Reset();
    }
    public override void _Draw()
    {
        if (_lit) DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), new Color(1, 1, 1, _over ? 0.22f : 0.10f));
        Icons.Draw(this, "restart", Size / 2, 14, _lit ? _over ? Look.Gold : Look.White : new Color(1, 1, 1, 0.32f));
    }
}

/// <summary>The keys and buttons of one action: keyboard, gamepad and wheel side by side.</summary>
public partial class BindingRow : MenuRow
{
    public enum Slot { Keyboard, Gamepad, Wheel }
    public readonly string Action;
    readonly Settings _settings;
    readonly Cell?[] _cells = new Cell?[3];
    readonly Action<BindingRow, Slot> _capture;
    readonly System.Action _changed;
    static int _column = 1; // stays the same while moving up and down
    public string? Waiting;  // text shown in the chosen cell while it waits for a press
    public Slot WaitingSlot;

    public static Slot SlotOf(Binding b) => b.IsKey ? Slot.Keyboard : b.Device == "" ? Slot.Gamepad : Slot.Wheel;
    public IEnumerable<Binding> In(Slot s) => _settings.Bindings[Action].Where(b => SlotOf(b) == s);

    public BindingRow(string action, Settings settings, Action<BindingRow, Slot> capture, System.Action changed) : base(action, 120)
    {
        Action = action; _settings = settings; _capture = capture; _changed = changed;
        foreach (Slot slot in Enum.GetValues<Slot>())
        {
            bool wheelOnly = action is Controls.Wheel or Controls.MenuAccept or Controls.MenuBack, notWheel = action is "Steer left" or "Steer right";
            if (slot == Slot.Wheel ? notWheel : wheelOnly) { Line.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill }); continue; }
            var c = new Cell(this, slot); _cells[(int)slot] = c; Line.AddChild(c);
        }
        Line.AddChild(new ResetButton(this));
        FocusEntered += Mark; FocusExited += Mark;
    }

    public Slot Chosen
    {
        get
        {
            if (_cells[_column] != null) return (Slot)_column;
            return (Slot)Array.FindIndex(_cells, c => c != null);
        }
    }
    protected override void Mark() { foreach (var c in _cells) c?.QueueRedraw(); }
    public override string State => string.Join(" | ", Enum.GetValues<Slot>().Select(s => string.Join("/", In(s).Select(b => $"{b.Kind}{b.Code}{(b.To > b.From ? "+" : "-")}"))));
    public override bool Edits => true;
    static bool Alike(IEnumerable<Binding> a, IEnumerable<Binding> b) => a.Count() == b.Count() && a.All(x => b.Any(x.Same));
    public override bool AtDefault => Alike(_settings.Bindings[Action], Controls.Standard[Action]);
    /// <summary>Inside the row only the chosen device, otherwise all three.</summary>
    public override void Reset()
    {
        var mine = _settings.Bindings[Action]; bool one = Editing; var slot = Chosen;
        mine.RemoveAll(b => !one || SlotOf(b) == slot); mine.AddRange(Controls.Defaults()[Action].Where(b => !one || SlotOf(b) == slot)); _changed(); Mark();
    }
    public override void Accept() => _capture(this, Chosen);
    public override void Adjust(int direction)
    {
        for (int c = (int)Chosen + direction; c is >= 0 and < 3; c += direction) if (_cells[c] != null) { _column = c; break; }
        Mark();
    }
    public override void Clear() { if (!Editing) return; _settings.Bindings[Action].RemoveAll(b => SlotOf(b) == Chosen); _changed(); Mark(); }
    public override string Help => Waiting != null ? "Press the new button or key.   {Menu} cancel" : "{Change} device   {Accept} set   {Clear} clear   {Reset} default";
    public override void _GuiInput(InputEvent e) { }

    sealed partial class Cell(BindingRow row, Slot slot) : Control
    {
        int _seen = -1; string? _wait;
        public override void _Ready() { SizeFlagsHorizontal = SizeFlags.ExpandFill; CustomMinimumSize = new(0, 21); ProcessMode = ProcessModeEnum.Always; }
        public override void _Process(double delta)
        {
            string? wait = row.WaitingSlot == slot ? row.Waiting : null;
            if (IsVisibleInTree() && (_seen != Prompts.Version || wait != _wait)) { _seen = Prompts.Version; _wait = wait; QueueRedraw(); }
        }
        public override void _GuiInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            _column = (int)slot; row.GrabFocus(); row.Mark(); row.Accept(); AcceptEvent();
        }
        public override void _Draw()
        {
            bool on = row.Editing && row.Chosen == slot;
            DrawRect(new Rect2(2, 0, Size.X - 4, Size.Y), new Color(1, 1, 1, 0.06f)); if (on) DrawRect(new Rect2(2, 0, Size.X - 4, Size.Y), Look.Gold, false, 1);
            var font = ThemeDB.FallbackFont; float mid = Size.Y / 2 + 4.5f;
            if (_wait != null) { DrawString(font, new(0, mid), _wait, HorizontalAlignment.Center, Size.X, 12, Look.Gold); return; }
            var list = row.In(slot).ToArray();
            if (list.Length == 0) { DrawString(font, new(0, mid), "-", HorizontalAlignment.Center, Size.X, 12, new Color(1, 1, 1, 0.4f)); return; }
            if (slot == Slot.Wheel) { DrawString(font, new(0, mid), string.Join(" / ", list.Select(b => b.Label)), HorizontalAlignment.Center, Size.X, 12); return; }
            var style = slot == Slot.Keyboard ? PadStyle.Keyboard : Prompts.Pad; const float h = 17; float w = list.Sum(b => Prompts.Width(b, h, style)) + 6 * (list.Length - 1), x = (Size.X - w) / 2;
            foreach (var b in list) x += Prompts.Draw(this, new(x, (Size.Y - h) / 2), h, b, style) + 6;
        }
    }
}
