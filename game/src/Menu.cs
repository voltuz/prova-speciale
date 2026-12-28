using Godot;

namespace RallyGame;

/// <summary>Pause menu: stages, driving help, control bindings, wheel, picture and sound. See MenuRows.cs for its lines.</summary>
public partial class Menu : PanelContainer
{
    public Settings Settings = null!;
    public ForceFeedback Ffb = null!;
    public Action Changed = () => { };
    public Action Resume = () => { };
    public Action<string> Fit = _ => { };
    public string[] Setups = [];
    public Action<string> Go = _ => { };

    public static readonly string[] LevelNames = ["Off", "Low", "Medium", "Full"];
    static readonly string[] OnOff = ["Off", "On"];

    TabContainer _tabs = null!;
    readonly List<List<MenuRow>> _pages = [];
    readonly List<MenuRow> _bottom = [];
    PromptLabel _help = null!;
    Label _ffbStatus = null!;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        OffsetLeft = 60; OffsetRight = -60; OffsetTop = 18; OffsetBottom = -18;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.07f, 0.08f, 0.11f, 0.94f), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 8, ContentMarginBottom = 8 });
        Theme = new Theme { DefaultFontSize = 13 };

        var root = new VBoxContainer();
        AddChild(root);
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill, TabFocusMode = FocusModeEnum.None };
        root.AddChild(_tabs);

        var stage = Page("Stage");
        foreach (var (track, title) in new[] { ("passo_del_falco", "Passo del Falco   3.9 km, tarmac, Alpine pass"), ("costa_dei_corvi", "Costa dei Corvi   4.0 km, tarmac, old coast road, very twisty"), ("test", "Test area   tarmac and gravel loop with a skidpad") })
            Row(stage, new ButtonRow((Settings.Track == track ? "Restart:  " : "") + title, () => Go(track)));
        Note(stage, "The clock starts after a five second countdown. {Reset car} puts you back on the road; the clock keeps running. Your best run is saved and drives along as a blue ghost.");

        var driving = Page("Driving");
        Toggle(driving, "Automatic gears", Settings.AutoGears, v => Settings.AutoGears = v);
        Toggle(driving, "Automatic clutch", Settings.AutoClutch, v => Settings.AutoClutch = v);
        Slider(driving, "Steering help (keyboard and gamepad)", 0, 1, Settings.SteeringHelp, v => Settings.SteeringHelp = v);
        Levels(driving, "ABS (keeps the wheels turning under braking)", Settings.Abs, v => Settings.Abs = v);
        Levels(driving, "Traction control (limits wheelspin)", Settings.Traction, v => Settings.Traction = v);
        Levels(driving, "Stability (catches slides and spins)", Settings.Stability, v => Settings.Stability = v);
        Note(driving, "Turn everything off for the full simulation. In the corner of the screen, ABS, TC and STAB show what is on and light up orange while it steps in.");

        var setup = Page("Setup");
        foreach (string name in Setups) Row(setup, new ButtonRow($"Fit {name} tyres", () => { Fit(name); Resume(); }));
        Slider(setup, "Brake balance (left = rear, right = front)", -0.15f, 0.15f, Settings.BrakeShift, v => Settings.BrakeShift = v, 0.01f);
        Note(setup, "Tyres also change springs, ride height and brakes, and put the car back on the road. More brake at the rear swings the tail, more at the front is safer.");

        var controls = Page("Controls");
        var head = new HBoxContainer(); controls.AddChild(head);
        foreach (var (h, w) in new[] { ("Action", 129), ("Keyboard", 0), ("Gamepad", 0), ("Wheel, pedals, shifter", 0) })
            head.AddChild(new Label { Text = h, Modulate = new Color("ffd54a"), CustomMinimumSize = new(w, 0), SizeFlagsHorizontal = w > 0 ? SizeFlags.Fill : SizeFlags.ExpandFill, HorizontalAlignment = w > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Center, ClipText = w == 0 });
        foreach (string action in Controls.Actions) Row(controls, new BindingRow(action, Settings, StartCapture, Changed0));
        Row(controls, new ButtonRow("Restore all default keys and buttons", () => { Settings.Bindings = Controls.Defaults(); Changed0(); }));

        var wheel = Page("Wheel");
        Note(wheel, "First set 'Wheel steering' and your pedals in the Controls tab, wheel column.");
        Slider(wheel, "Wheel rotation, degrees (as in your wheel's driver)", 180, 1080, Settings.WheelRotation, v => Settings.WheelRotation = v, 10);
        Slider(wheel, "Steering quickness (1 = the real 3.3 turns)", 0.7f, 3, Settings.WheelQuickness, v => Settings.WheelQuickness = v);
        Slider(wheel, "Force feedback strength", 0, 1.5f, Settings.ForceFeedback, v => Settings.ForceFeedback = v);
        Toggle(wheel, "Reverse the force (if it pulls away from centre)", Settings.InvertForce, v => Settings.InvertForce = v);
        wheel.AddChild(_ffbStatus = new Label { Modulate = new Color(1, 1, 1, 0.7f) });

        var picture = Page("Picture");
        string[] icons = ["Auto", "PlayStation", "Xbox"];
        Row(picture, new ChoiceRow("Button icons", icons, Array.IndexOf(icons, Settings.Icons), i => { Settings.Icons = icons[i]; Changed0(); }));
        Toggle(picture, "Speed and revs on screen in the driver's view", Settings.CockpitReadout, v => Settings.CockpitReadout = v);
        Row(picture, new ChoiceRow("Spectators beside the road", StageWorld.CrowdLevels, Settings.Crowd, i => { Settings.Crowd = i; Changed(); }));
        Row(picture, new ChoiceRow("Spectators standing in the road", RoadCrowd.Levels, Settings.InTheRoad, i => { Settings.InTheRoad = i; Changed(); }));
        Slider(picture, "Vertex wobble", 0, 1, Settings.Wobble, v => Settings.Wobble = v);
        Slider(picture, "Texture warping", 0, 1, Settings.Warp, v => Settings.Warp = v);
        Slider(picture, "Dithering", 0, 1, Settings.Dither, v => Settings.Dither = v);
        Slider(picture, "Fog", 0, 1, Settings.Fog, v => Settings.Fog = v);

        var sound = Page("Sound");
        Slider(sound, "Volume", 0, 1, Settings.Volume, v => Settings.Volume = v);
        Slider(sound, "Exhaust burble and pops when lifting off", 0, 1, Settings.Pops, v => Settings.Pops = v);

        var bottom = new HBoxContainer();
        root.AddChild(bottom);
        foreach (var (text, action) in new (string, Action)[] { ("Drive", () => Resume()), ("Quit", () => { Settings.Save(); GetTree().Quit(); }) })
        {
            var r = new ButtonRow(text, action, true) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _bottom.Add(r); bottom.AddChild(r);
        }
        bottom.AddChild(new Label { Text = $"  v{ProjectSettings.GetSetting("application/config/version")}", Modulate = new Color(1, 1, 1, 0.5f) });
        root.AddChild(_help = new PromptLabel("", 13, true));

        VisibilityChanged += () =>
        {
            StopCapture();
            _stick = Vector2.Zero; _dpad.Clear(); _held = Vector2I.Zero;
            if (Visible) FocusFirst();
        };
        _tabs.TabChanged += _ => { if (Visible) FocusFirst(); };
    }

    // --- Building ---

    VBoxContainer Page(string name)
    {
        var scroll = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 3);
        scroll.AddChild(box);
        _tabs.AddChild(scroll);
        _pages.Add([]);
        return box;
    }

    void Row(VBoxContainer page, MenuRow row) { page.AddChild(row); _pages[^1].Add(row); }
    static void Note(Control page, string text) => page.AddChild(new PromptLabel(text));
    void Toggle(VBoxContainer page, string text, bool value, Action<bool> set) => Row(page, new ChoiceRow(text, OnOff, value ? 1 : 0, i => { set(i == 1); Changed(); }));
    void Levels(VBoxContainer page, string text, float value, Action<float> set) => Row(page, new ChoiceRow(text, LevelNames, Mathf.RoundToInt(value * 3), i => { set(i / 3f); Changed(); }));
    void Slider(VBoxContainer page, string text, float min, float max, float value, Action<float> set, float step = 0.05f) => Row(page, new SliderRow(text, min, max, value, v => { set(v); Changed(); }, step));
    void Changed0() { Changed(); Prompts.Refresh(); }

    // --- Moving around ---

    public int Tab { get => _tabs.CurrentTab; set => _tabs.CurrentTab = value; }
    public int Tabs => _pages.Count;
    public IReadOnlyList<MenuRow> Rows => _pages[Tab];
    public MenuRow? Focused => GetViewport().GuiGetFocusOwner() as MenuRow;

    void FocusFirst() => _pages[Tab][0].GrabFocus();
    void Turn(int by) => Tab = Mathf.PosMod(Tab + by, Tabs);

    void Move(int by)
    {
        // The page's rows from top to bottom, then the buttons below, and round again.
        var at = Focused; var rows = _pages[Tab]; int n = rows.Count + 1;
        int i = at == null ? 0 : _bottom.Contains(at) ? rows.Count : Math.Max(0, rows.IndexOf(at));
        i = at == null ? 0 : Mathf.PosMod(i + by, n);
        (i == rows.Count ? _bottom[0] : rows[i]).GrabFocus();
    }

    void Sideways(int by)
    {
        if (Focused is not { } at) { FocusFirst(); return; }
        if (_bottom.Contains(at)) _bottom[Math.Clamp(_bottom.IndexOf(at) + by, 0, _bottom.Count - 1)].GrabFocus();
        else at.Adjust(by);
    }

    readonly HashSet<JoyButton> _dpad = [];
    Vector2 _stick;
    Vector2I _held;
    double _repeat;

    /// <summary>Direction held on the gamepad, one axis at a time.</summary>
    Vector2I Direction()
    {
        int x = (_dpad.Contains(JoyButton.DpadRight) ? 1 : 0) - (_dpad.Contains(JoyButton.DpadLeft) ? 1 : 0), y = (_dpad.Contains(JoyButton.DpadDown) ? 1 : 0) - (_dpad.Contains(JoyButton.DpadUp) ? 1 : 0);
        if (x == 0 && y == 0) { if (Mathf.Abs(_stick.Y) > 0.55f && Mathf.Abs(_stick.Y) >= Mathf.Abs(_stick.X)) y = Mathf.Sign(_stick.Y); else if (Mathf.Abs(_stick.X) > 0.55f) x = Mathf.Sign(_stick.X); }
        return y != 0 ? new(0, y) : new(x, 0);
    }

    void Step(Vector2I d) { if (d.Y != 0) Move(d.Y); else if (d.X != 0) Sideways(d.X); }

    void Steer()
    {
        var d = Direction();
        if (d == _held) return;
        _held = d; _repeat = 0.38; // held a little longer, it repeats
        Step(d);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _ffbStatus.Text = $"Force feedback: {Ffb.Status}";
        _help.Content = (_capture != null ? "" : "{Tabs} tabs   ") + (Focused?.Help ?? "{Accept} select") + (_capture != null ? "" : "   {Back} drive");
        if (_capture is { } cap)
        {
            _timeLeft -= delta;
            cap.row.Waiting = $"{(cap.slot == BindingRow.Slot.Keyboard ? "press a key" : cap.row.Action == Controls.Wheel ? "turn right" : "press or move")}  {Mathf.CeilToInt(_timeLeft)}";
            if (_timeLeft <= 0) StopCapture();
        }
        else if (_held != Vector2I.Zero && (_repeat -= delta) <= 0) { _repeat = 0.085; Step(_held); }
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (_capture != null) { Capture(e); return; }
        bool used = true;
        switch (e)
        {
            case InputEventKey { Pressed: true } k:
                switch (k.PhysicalKeycode)
                {
                    case Key.Up: Move(-1); break;
                    case Key.Down: Move(1); break;
                    case Key.Left: Sideways(-1); break;
                    case Key.Right: Sideways(1); break;
                    case Key.Enter or Key.KpEnter or Key.Space when !k.Echo: Focused?.Accept(); break;
                    case Key.Delete when !k.Echo: Focused?.Clear(); break;
                    case Key.Q or Key.Pageup when !k.Echo: Turn(-1); break;
                    case Key.E or Key.Pagedown when !k.Echo: Turn(1); break;
                    case Key.Tab when !k.Echo: Turn(k.ShiftPressed ? -1 : 1); break;
                    default: used = false; break;
                }
                break;
            case InputEventJoypadButton b when Prompts.IsGamepad(b.Device):
                if (b.ButtonIndex is JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight) { if (b.Pressed) _dpad.Add(b.ButtonIndex); else _dpad.Remove(b.ButtonIndex); Steer(); }
                else if (b.Pressed)
                    switch (b.ButtonIndex)
                    {
                        case JoyButton.A: Focused?.Accept(); break;
                        case JoyButton.B or JoyButton.Start: Resume(); break;
                        case JoyButton.Y: Focused?.Clear(); break;
                        case JoyButton.LeftShoulder: Turn(-1); break;
                        case JoyButton.RightShoulder: Turn(1); break;
                    }
                break;
            case InputEventJoypadMotion m when Prompts.IsGamepad(m.Device):
                if (m.Axis == JoyAxis.LeftX) _stick.X = m.AxisValue; else if (m.Axis == JoyAxis.LeftY) _stick.Y = m.AxisValue;
                Steer();
                break;
            default: used = false; break;
        }
        // Godot's own focus handling must not act on the same press again. (The scene may be gone after a stage change.)
        if (used && IsInsideTree()) { Prompts.Notice(e); GetViewport().SetInputAsHandled(); }
    }

    // --- Setting a new key or button ---

    (BindingRow row, BindingRow.Slot slot)? _capture;
    readonly Dictionary<(int, int), float> _rest = [];
    double _timeLeft;
    public bool Capturing => _capture != null;

    void StartCapture(BindingRow row, BindingRow.Slot slot)
    {
        StopCapture();
        _capture = (row, slot);
        row.WaitingSlot = slot;
        row.Waiting = "...";
        _timeLeft = 6; // gives up by itself, so nobody gets stuck without a keyboard
        _dpad.Clear(); _held = Vector2I.Zero; _stick = Vector2.Zero;
        _rest.Clear();
        foreach (int id in Input.GetConnectedJoypads())
            for (int a = 0; a < 10; a++) _rest[(id, a)] = Input.GetJoyAxis(id, (JoyAxis)a);
    }

    void StopCapture()
    {
        if (_capture is { } c) c.row.Waiting = null;
        _capture = null;
    }

    void Finish(Binding made)
    {
        var (row, slot) = _capture!.Value;
        Settings.Bindings[row.Action].RemoveAll(b => BindingRow.SlotOf(b) == slot);
        Settings.Bindings[row.Action].Add(made);
        StopCapture();
        Changed0();
    }

    void Capture(InputEvent e)
    {
        var (row, slot) = _capture!.Value;
        if (e is InputEventMouse) return;
        Prompts.Notice(e);
        GetViewport().SetInputAsHandled();
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.PhysicalKeycode == Key.Escape) StopCapture();
            else if (slot == BindingRow.Slot.Keyboard) Finish(new Binding { Kind = BindKind.Key, Code = (int)k.PhysicalKeycode });
            return;
        }
        bool pad = e is InputEventJoypadButton or InputEventJoypadMotion && Prompts.IsGamepad(e.Device);
        // Start always belongs to the menu, so it can always cancel.
        if (pad && e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start }) { StopCapture(); return; }
        if (slot == BindingRow.Slot.Keyboard || slot == BindingRow.Slot.Gamepad && !Prompts.IsGamepad(e.Device)) return;
        string Device() => slot == BindingRow.Slot.Gamepad ? "" : Input.GetJoyGuid(e.Device);
        bool steering = row.Action == Controls.Wheel;
        if (e is InputEventJoypadButton { Pressed: true } b && !steering) Finish(new Binding { Kind = BindKind.Button, Device = Device(), Code = (int)b.ButtonIndex });
        else if (e is InputEventJoypadMotion m)
        {
            float rest = _rest.GetValueOrDefault((m.Device, (int)m.Axis));
            if (Mathf.Abs(m.AxisValue - rest) < (steering ? 0.15f : 0.5f)) return;
            // Pedals rest at -1, 0 or 1 depending on the maker. A steering wheel always rests at 0.
            float from = steering ? 0 : Mathf.Round(rest);
            Finish(new Binding { Kind = BindKind.Axis, Device = Device(), Code = (int)m.Axis, From = from, To = m.AxisValue > rest ? 1 : -1 });
        }
    }
}
