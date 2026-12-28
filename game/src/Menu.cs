using Godot;

namespace RallyGame;

/// <summary>
/// Pause menu, and the settings of the main menu: driving help, control bindings, wheel, picture and sound. See MenuRows.cs
/// for its lines and MenuBase.cs for moving around.
/// </summary>
public partial class Menu : MenuBase
{
    public Settings Settings = null!;
    public ForceFeedback Ffb = null!;
    public Action Changed = () => { };
    public Action Resume = () => { };
    public Action<string> Fit = _ => { };
    /// <summary>Tyres that can be fitted now. None in the main menu and during a rally.</summary>
    public string[] Setups = [];
    /// <summary>First tab: what to do with the drive that is going on. Empty in the main menu.</summary>
    public MenuRow[] Stage = [];
    public string StageNote = "";

    public static readonly string[] LevelNames = ["Off", "Low", "Medium", "Full"];
    static readonly string[] OnOff = ["Off", "On"];
    public const string GhostLabel = "Ghost and split gaps: your fastest run";
    public static readonly string[] GhostNames = ["With this car", "With any car"];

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

        bool driven = Stage.Length > 0;
        if (driven)
        {
            var stage = Page("Stage");
            foreach (var row in Stage) Row(stage, row);
            Note(stage, StageNote);
        }

        var driving = Page("Driving");
        Toggle(driving, "Automatic gears", Settings.AutoGears, v => Settings.AutoGears = v);
        Toggle(driving, "Automatic clutch", Settings.AutoClutch, v => Settings.AutoClutch = v);
        Slider(driving, "Steering help (keyboard and gamepad)", 0, 1, Settings.SteeringHelp, v => Settings.SteeringHelp = v);
        Levels(driving, "ABS (keeps the wheels turning under braking)", Settings.Abs, v => Settings.Abs = v);
        Levels(driving, "Traction control (limits wheelspin)", Settings.Traction, v => Settings.Traction = v);
        Levels(driving, "Stability (catches slides and spins)", Settings.Stability, v => Settings.Stability = v);
        Row(driving, new ChoiceRow(GhostLabel, GhostNames, Settings.GhostEver ? 1 : 0, i => { Settings.GhostEver = i == 1; Changed(); }));
        Note(driving, "Turn everything off for the full simulation. In the corner of the screen, ABS, TC and STAB show what is on and light up orange while it steps in.");

        var setup = Page("Setup");
        foreach (string name in Setups) Row(setup, new ButtonRow($"Fit {name} tyres", () => { Fit(name); Resume(); }));
        Slider(setup, "Brake balance (left = rear, right = front)", -0.15f, 0.15f, Settings.BrakeShift, v => Settings.BrakeShift = v, 0.01f);
        Note(setup, (Setups.Length > 0 ? "Tyres also change springs, ride height and brakes, and put the car back on the road. " : driven ? "During a rally, tyres can only be changed between stages. " : "") + "More brake at the rear swings the tail, more at the front is safer.");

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
        Slider(sound, "Co-driver's voice (all the way down = off)", 0, 1, Settings.CoDriver, v => Settings.CoDriver = v);
        Row(sound, new ChoiceRow("Pace notes are called", ["Late", "Normal", "Early"], Settings.CallEarly, i => { Settings.CallEarly = i; Changed(); }));

        var bottom = new HBoxContainer();
        root.AddChild(bottom);
        foreach (var (text, action) in driven ? new (string, Action)[] { ("Drive", () => Resume()), ("Quit", () => { Settings.Save(); GetTree().Quit(); }) } : [("Back", () => Resume())])
        {
            var r = new ButtonRow(text, action, true) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _bottom.Add(r); bottom.AddChild(r);
        }
        bottom.AddChild(new Label { Text = $"  v{ProjectSettings.GetSetting("application/config/version")}", Modulate = new Color(1, 1, 1, 0.5f) });
        root.AddChild(_help = new PromptLabel("", 13, true));

        VisibilityChanged += () =>
        {
            StopCapture();
            LetGo();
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
    public override IReadOnlyList<MenuRow> Rows => _pages[Tab];
    protected override IReadOnlyList<MenuRow> Bottom => _bottom;
    protected override void Turn(int by) { Tab = Mathf.PosMod(Tab + by, Tabs); MenuSound.Play(MenuSound.Kind.Move); }
    protected override void Back() => Resume();

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _ffbStatus.Text = $"Force feedback: {Ffb.Status}";
        _help.Content = (_capture != null ? "" : "{Tabs} tabs   ") + (Focused?.Help ?? "{Accept} select") + (_capture != null ? "" : Stage.Length > 0 ? "   {Back} drive" : "   {Back} back");
        if (_capture is { } cap)
        {
            _timeLeft -= delta;
            cap.row.Waiting = $"{(cap.slot == BindingRow.Slot.Keyboard ? "press a key" : cap.row.Action == Controls.Wheel ? "turn right" : cap.slot != BindingRow.Slot.Wheel ? "press or move" : _travel.Values.Any(t => t.Moved) ? "now let go" : "press, let go")}  {Mathf.CeilToInt(_timeLeft)}";
            foreach (var ((device, axis), t) in _travel)
                if (t.Released(delta) || _timeLeft <= 0 && t.Moved)
                {
                    var (from, to) = t.Ends();
                    Finish(new Binding { Kind = BindKind.Axis, Device = Binding.GuidOf(device), Code = axis, From = from, To = to });
                    return;
                }
            if (_timeLeft <= 0) StopCapture();
        }
        else base._Process(delta);
    }

    protected override bool Takes(InputEvent e) { if (_capture == null) return false; Capture(e); return true; }

    // --- Setting a new key or button ---

    (BindingRow row, BindingRow.Slot slot)? _capture;
    readonly Dictionary<(int, int), float> _rest = [];
    readonly Dictionary<(int device, int axis), Travel> _travel = [];
    double _timeLeft;
    public bool Capturing => _capture != null;

    void StartCapture(BindingRow row, BindingRow.Slot slot)
    {
        StopCapture();
        _capture = (row, slot);
        row.WaitingSlot = slot;
        row.Waiting = "...";
        _timeLeft = 6; // gives up by itself, so nobody gets stuck without a keyboard
        LetGo();
        _rest.Clear(); _travel.Clear();
        foreach (int id in Binding.Joysticks)
            for (int a = 0; a < 10; a++) if (Binding.Awake(id, a)) _rest[(id, a)] = Input.GetJoyAxis(id, (JoyAxis)a);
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
        string Device() => slot == BindingRow.Slot.Gamepad ? "" : Binding.GuidOf(e.Device);
        bool steering = row.Action == Controls.Wheel;
        if (e is InputEventJoypadButton { Pressed: true } b && !steering) Finish(new Binding { Kind = BindKind.Button, Device = Device(), Code = (int)b.ButtonIndex });
        else if (e is InputEventJoypadMotion m)
        {
            if (!_rest.TryGetValue((m.Device, (int)m.Axis), out float rest) && !Prompts.IsGamepad(m.Device))
            {
                // Never moved before: it jumps from 0 to where it really rests, which must not count as being pressed.
                if (!Binding.Unmoved(m.AxisValue)) _rest[(m.Device, (int)m.Axis)] = m.AxisValue;
                return;
            }
            if (slot == BindingRow.Slot.Wheel && !steering)
            {
                var key = (m.Device, (int)m.Axis);
                if (!_travel.TryGetValue(key, out var t)) _travel[key] = t = new Travel(rest);
                bool before = t.Moved; t.To(m.AxisValue);
                if (t.Moved && !before) _timeLeft = Math.Max(_timeLeft, 4); // time to let go
                return;
            }
            if (Mathf.Abs(m.AxisValue - rest) < (steering ? 0.15f : 0.5f)) return;
            // Sticks, triggers and steering wheels rest at 0.
            float from = steering ? 0 : Mathf.Round(rest);
            Finish(new Binding { Kind = BindKind.Axis, Device = Device(), Code = (int)m.Axis, From = from, To = m.AxisValue > rest ? 1 : -1 });
        }
    }
}
