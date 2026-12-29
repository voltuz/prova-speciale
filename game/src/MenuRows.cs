using Godot;

namespace RallyGame;

/// <summary>
/// One line of the menu. The whole line takes the focus, so keyboard, gamepad and mouse all work the same way everywhere:
/// Accept always does something, left and right change the value.
/// </summary>
public abstract partial class MenuRow : PanelContainer
{
    static readonly StyleBoxFlat Idle = Box(new Color(1, 1, 1, 0.03f), Colors.Transparent), Lit = Box(new Color(1, 0.835f, 0.29f, 0.16f), new Color("ffd54a"));
    protected readonly HBoxContainer Line = new();

    static StyleBoxFlat Box(Color fill, Color edge)
    {
        var s = new StyleBoxFlat { BgColor = fill, BorderColor = edge, ContentMarginLeft = 9, ContentMarginRight = 9, ContentMarginTop = 2, ContentMarginBottom = 2, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        s.SetBorderWidthAll(1);
        return s;
    }

    protected MenuRow(string text, float nameWidth = 330)
    {
        FocusMode = FocusModeEnum.All;
        CustomMinimumSize = new(0, 27);
        AddThemeStyleboxOverride("panel", Idle);
        AddChild(Line);
        if (text != "") Line.AddChild(new Label { Text = text, CustomMinimumSize = new(nameWidth, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        FocusEntered += () => AddThemeStyleboxOverride("panel", Lit);
        FocusExited += () => AddThemeStyleboxOverride("panel", Idle);
    }

    /// <summary>What the row shows now, as text. The automatic check compares it before and after.</summary>
    public abstract string State { get; }
    public abstract void Accept();
    public virtual void Adjust(int direction) { }
    public virtual void Clear() { }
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
    public ButtonRow(string text, Action action, bool centred = false, string? confirm = null, string help = "{Accept} select") : base("")
    {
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

/// <summary>A choice out of a few, shown side by side: on and off, or the strength of a driving help.</summary>
public partial class ChoiceRow : MenuRow
{
    readonly Button[] _buttons;
    readonly Action<int> _set;
    int _index;
    public ChoiceRow(string text, string[] options, int index, Action<int> set, float nameWidth = 330) : base(text, nameWidth)
    {
        _set = set; _index = Math.Clamp(index, 0, options.Length - 1);
        var chosen = new StyleBoxFlat { BgColor = new Color("ffd54a"), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 1, ContentMarginBottom = 1 };
        var other = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.06f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 1, ContentMarginBottom = 1 };
        _buttons = options.Select((o, i) =>
        {
            var b = new Button { Text = o, ToggleMode = true, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            foreach (string s in new[] { "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(s, chosen);
            foreach (string s in new[] { "normal", "hover" }) b.AddThemeStyleboxOverride(s, other);
            foreach (string s in new[] { "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(s, new Color("1a1a1e"));
            b.Pressed += () => { GrabFocus(); Choose(i); };
            Line.AddChild(b);
            return b;
        }).ToArray();
        Show(_index);
    }
    void Show(int index) { for (int i = 0; i < _buttons.Length; i++) _buttons[i].SetPressedNoSignal(i == index); }
    void Choose(int i) { _index = i; Show(i); _set(i); }
    public override string State => _buttons[_index].Text;
    public override void Accept() => Choose((_index + 1) % _buttons.Length);
    public override void Adjust(int direction) { int i = Math.Clamp(_index + direction, 0, _buttons.Length - 1); if (i != _index) Choose(i); }
}

/// <summary>One of many values, shown one at a time between two arrows. Goes round at the ends, as a clock does.</summary>
public partial class WheelRow : MenuRow
{
    readonly string[] _options; readonly Action<int> _set; readonly Label _shown; int _index;
    public WheelRow(string text, string[] options, int index, Action<int> set, float nameWidth = 330) : base(text, nameWidth)
    {
        _options = options; _set = set; _index = Math.Clamp(index, 0, options.Length - 1);
        Button Arrow(string s, int by) { var b = new Button { Text = s, FocusMode = FocusModeEnum.None, CustomMinimumSize = new(30, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter }; b.Pressed += () => { GrabFocus(); Adjust(by); }; return b; }
        Line.AddChild(Arrow("<", -1));
        Line.AddChild(_shown = new Label { Text = options[_index], HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, Modulate = new Color("ffd54a") });
        Line.AddChild(Arrow(">", 1));
    }
    public override string State => _options[_index];
    public override void Accept() => Adjust(1);
    public override void Adjust(int direction) { _index = (_index + direction + _options.Length) % _options.Length; _shown.Text = _options[_index]; _set(_index); }
}

public partial class SliderRow : MenuRow
{
    readonly HSlider _slider;
    readonly int _steps;
    public SliderRow(string text, float min, float max, float value, Action<float> set, float step) : base(text)
    {
        _slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var shown = new Label { Text = value.ToString("0.##"), CustomMinimumSize = new(46, 0), HorizontalAlignment = HorizontalAlignment.Right };
        _slider.ValueChanged += v => { shown.Text = v.ToString("0.##"); set((float)v); };
        _slider.DragStarted += () => GrabFocus();
        _steps = Math.Max(1, Mathf.RoundToInt((max - min) / step / 5)); // Accept moves a fifth of the range
        Line.AddChild(_slider);
        Line.AddChild(shown);
    }
    public override string State => _slider.Value.ToString("0.###");
    /// <summary>Goes up in five steps and starts again from the bottom.</summary>
    public override void Accept() => _slider.Value = _slider.Value >= _slider.MaxValue - _slider.Step / 2 ? _slider.MinValue : _slider.Value + _slider.Step * _steps;
    public override void Adjust(int direction) => _slider.Value += _slider.Step * direction;
    public override string Help => "{Change} adjust   {Accept} bigger step";
    // Only the slider itself reacts to the mouse, or a click beside it would change the value.
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { GrabFocus(); AcceptEvent(); } }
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
            bool wheelOnly = action == Controls.Wheel, notWheel = action is "Steer left" or "Steer right";
            if (slot == Slot.Wheel ? notWheel : wheelOnly) { Line.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill }); continue; }
            var c = new Cell(this, slot); _cells[(int)slot] = c; Line.AddChild(c);
        }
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
    void Mark() { foreach (var c in _cells) c?.QueueRedraw(); }
    public override string State => string.Join(" | ", Enum.GetValues<Slot>().Select(s => string.Join("/", In(s).Select(b => $"{b.Kind}{b.Code}{(b.To > b.From ? "+" : "-")}"))));
    public override void Accept() => _capture(this, Chosen);
    public override void Adjust(int direction)
    {
        for (int c = (int)Chosen + direction; c is >= 0 and < 3; c += direction) if (_cells[c] != null) { _column = c; break; }
        Mark();
    }
    public override void Clear() { _settings.Bindings[Action].RemoveAll(b => SlotOf(b) == Chosen); _changed(); Mark(); }
    public override string Help => Waiting != null ? "Press the new button or key.   {Menu} cancel" : "{Accept} set   {Change} choose device   {Clear} clear";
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
            bool on = row.HasFocus() && row.Chosen == slot;
            DrawRect(new Rect2(2, 0, Size.X - 4, Size.Y), new Color(1, 1, 1, 0.06f)); if (on) DrawRect(new Rect2(2, 0, Size.X - 4, Size.Y), new Color("ffd54a"), false, 1);
            var font = ThemeDB.FallbackFont; float mid = Size.Y / 2 + 4.5f;
            if (_wait != null) { DrawString(font, new(0, mid), _wait, HorizontalAlignment.Center, Size.X, 12, new Color("ffd54a")); return; }
            var list = row.In(slot).ToArray();
            if (list.Length == 0) { DrawString(font, new(0, mid), "-", HorizontalAlignment.Center, Size.X, 12, new Color(1, 1, 1, 0.4f)); return; }
            if (slot == Slot.Wheel) { DrawString(font, new(0, mid), string.Join(" / ", list.Select(b => b.Label)), HorizontalAlignment.Center, Size.X, 12); return; }
            var style = slot == Slot.Keyboard ? PadStyle.Keyboard : Prompts.Pad; const float h = 17; float w = list.Sum(b => Prompts.Width(b, h, style)) + 6 * (list.Length - 1), x = (Size.X - w) / 2;
            foreach (var b in list) x += Prompts.Draw(this, new(x, (Size.Y - h) / 2), h, b, style) + 6;
        }
    }
}
