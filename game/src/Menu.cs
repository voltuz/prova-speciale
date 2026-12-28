using Godot;

namespace RallyGame;

/// <summary>Pause menu: driving help, control bindings, wheel and picture options.</summary>
public partial class Menu : PanelContainer
{
    public Settings Settings = null!;
    public ForceFeedback Ffb = null!;
    public Action Changed = () => { };
    public Action Resume = () => { };
    public Action<string> Fit = _ => { };
    public string[] Setups = [];
    public Action<string> Go = _ => { };

    enum Slot { Keyboard, Gamepad, Wheel }
    (string action, Slot slot, Button button)? _capture;
    readonly Dictionary<(int, int), float> _rest = [];
    Label _ffbStatus = null!;
    Button _resume = null!;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        OffsetLeft = 60; OffsetRight = -60; OffsetTop = 24; OffsetBottom = -24;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.07f, 0.08f, 0.11f, 0.94f), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10 });
        Theme = new Theme { DefaultFontSize = 13 };

        var root = new VBoxContainer();
        AddChild(root);
        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(tabs);

        var stages = Page(tabs, "Stage");
        foreach (var (track, title) in new[] { ("passo_del_falco", "Passo del Falco   3.9 km, tarmac, Alpine pass"), ("test", "Test area   tarmac and gravel loop with a skidpad") })
        {
            var b = new Button { Text = (Settings.Track == track ? "Restart:  " : "") + title, CustomMinimumSize = new(0, 34), Alignment = HorizontalAlignment.Left };
            b.Pressed += () => Go(track);
            stages.AddChild(b);
        }
        Note(stages, "The clock starts after a five second countdown. R puts you back on the road; the clock keeps running. Your best run is saved and drives along as a blue ghost.");

        var driving = Page(tabs, "Driving");
        Toggle(driving, "Automatic gears", Settings.AutoGears, v => Settings.AutoGears = v);
        Toggle(driving, "Automatic clutch", Settings.AutoClutch, v => Settings.AutoClutch = v);
        Slider(driving, "Steering help (keyboard and gamepad)", 0, 1, Settings.SteeringHelp, v => Settings.SteeringHelp = v);
        Levels(driving, "ABS (keeps the wheels turning under braking)", Settings.Abs, v => Settings.Abs = v);
        Levels(driving, "Traction control (limits wheelspin)", Settings.Traction, v => Settings.Traction = v);
        Levels(driving, "Stability (catches slides and spins)", Settings.Stability, v => Settings.Stability = v);
        Note(driving, "Turn everything off for the full simulation. In the corner of the screen, ABS, TC and STAB show what is on and light up orange while it steps in.");

        var setup = Page(tabs, "Setup");
        Note(setup, "Tyres (this also changes springs, ride height and brakes). The car is set down again on the road.");
        var row = new HBoxContainer();
        setup.AddChild(row);
        foreach (string name in Setups)
        {
            var b = new Button { Text = name.Capitalize(), CustomMinimumSize = new(110, 28) };
            b.Pressed += () => { Fit(name); Resume(); };
            row.AddChild(b);
        }
        Slider(setup, "Brake balance (left = rear, swings the tail; right = front, safer)", -0.15f, 0.15f, Settings.BrakeShift, v => Settings.BrakeShift = v, 0.01f);

        BuildBindings(Page(tabs, "Controls"));

        var wheel = Page(tabs, "Wheel");
        Note(wheel, "First bind 'Wheel steering' and your pedals in the Controls tab, wheel column.");
        Slider(wheel, "Wheel rotation, degrees (match your wheel's driver)", 180, 1080, Settings.WheelRotation, v => Settings.WheelRotation = v, 10);
        Slider(wheel, "Steering quickness (1 = the real 3.3 turns)", 0.7f, 3, Settings.WheelQuickness, v => Settings.WheelQuickness = v);
        Slider(wheel, "Force feedback strength", 0, 1.5f, Settings.ForceFeedback, v => Settings.ForceFeedback = v);
        Toggle(wheel, "Reverse the force (use if the wheel pulls away from centre)", Settings.InvertForce, v => Settings.InvertForce = v);
        _ffbStatus = Note(wheel, "");

        var picture = Page(tabs, "Picture");
        Slider(picture, "Vertex wobble", 0, 1, Settings.Wobble, v => Settings.Wobble = v);
        Slider(picture, "Texture warping", 0, 1, Settings.Warp, v => Settings.Warp = v);
        Slider(picture, "Dithering", 0, 1, Settings.Dither, v => Settings.Dither = v);
        Slider(picture, "Fog", 0, 1, Settings.Fog, v => Settings.Fog = v);
        Toggle(picture, "Show speed and revs on screen in the driver's view", Settings.CockpitReadout, v => Settings.CockpitReadout = v);

        var sound = Page(tabs, "Sound");
        Slider(sound, "Volume", 0, 1, Settings.Volume, v => Settings.Volume = v);
        Slider(sound, "Exhaust burble and pops when lifting off (0 = none)", 0, 1, Settings.Pops, v => Settings.Pops = v);

        var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        root.AddChild(bottom);
        _resume = new Button { Text = "Drive", CustomMinimumSize = new(120, 28) };
        _resume.Pressed += () => Resume();
        var quit = new Button { Text = "Quit", CustomMinimumSize = new(120, 28) };
        quit.Pressed += () => { Settings.Save(); GetTree().Quit(); };
        bottom.AddChild(_resume);
        bottom.AddChild(quit);
        bottom.AddChild(new Label { Text = $"  v{ProjectSettings.GetSetting("application/config/version")}", Modulate = new Color(1, 1, 1, 0.5f) });
        VisibilityChanged += () => { if (Visible) _resume.GrabFocus(); else _capture = null; };
        SetProcessInput(true);
    }

    public bool Capturing => _capture != null;

    static VBoxContainer Page(TabContainer tabs, string name)
    {
        var scroll = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(box);
        tabs.AddChild(scroll);
        return box;
    }

    static Label Note(Control page, string text)
    {
        var l = new Label { Text = text, Modulate = new Color(1, 1, 1, 0.7f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        page.AddChild(l);
        return l;
    }

    void Toggle(Control page, string text, bool value, Action<bool> set)
    {
        var c = new CheckButton { Text = text, ButtonPressed = value };
        c.Toggled += v => { set(v); Changed(); };
        page.AddChild(c);
    }

    public static readonly string[] LevelNames = ["Off", "Low", "Medium", "Full"];

    void Levels(Control page, string text, float value, Action<float> set)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = text, CustomMinimumSize = new(340, 0) });
        var group = new ButtonGroup();
        var chosen = new StyleBoxFlat { BgColor = new Color("ffd54a"), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 2, ContentMarginBottom = 2 };
        for (int i = 0; i < LevelNames.Length; i++)
        {
            float level = i / 3f;
            var b = new Button { Text = LevelNames[i], ToggleMode = true, ButtonGroup = group, SizeFlagsHorizontal = SizeFlags.ExpandFill, ButtonPressed = Mathf.RoundToInt(value * 3) == i };
            foreach (string s in new[] { "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(s, chosen);
            foreach (string s in new[] { "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(s, new Color("1a1a1e"));
            b.Pressed += () => { set(level); Changed(); };
            row.AddChild(b);
        }
        page.AddChild(row);
    }

    void Slider(Control page, string text, float min, float max, float value, Action<float> set, float step = 0.05f)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = text, CustomMinimumSize = new(340, 0) });
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var shown = new Label { Text = value.ToString("0.##"), CustomMinimumSize = new(48, 0), HorizontalAlignment = HorizontalAlignment.Right };
        s.ValueChanged += v => { shown.Text = v.ToString("0.##"); set((float)v); Changed(); };
        row.AddChild(s);
        row.AddChild(shown);
        page.AddChild(row);
    }

    static Slot SlotOf(Binding b) => b.IsKey ? Slot.Keyboard : b.Device == "" ? Slot.Gamepad : Slot.Wheel;

    string Shown(string action, Slot slot)
    {
        string s = string.Join(" / ", Settings.Bindings[action].Where(b => SlotOf(b) == slot).Select(b => b.Label));
        return s == "" ? "-" : s;
    }

    void BuildBindings(Control page)
    {
        Note(page, "Pick a cell, then press a key, button, pedal or turn the wheel right. Esc cancels, Delete clears.");
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddChild(grid);
        foreach (string h in new[] { "Action", "Keyboard", "Gamepad", "Wheel, pedals, shifter" }) grid.AddChild(new Label { Text = h, Modulate = new Color("ffd54a") });
        foreach (string action in Controls.Actions)
        {
            grid.AddChild(new Label { Text = action });
            foreach (Slot slot in Enum.GetValues<Slot>())
            {
                bool wheelOnly = action == Controls.Wheel, notWheel = action is "Steer left" or "Steer right";
                if (slot == Slot.Wheel ? notWheel : wheelOnly)
                { grid.AddChild(new Label { Text = "" }); continue; }
                var b = new Button { Text = Shown(action, slot), SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
                b.Pressed += () => StartCapture(action, slot, b);
                grid.AddChild(b);
            }
        }
    }

    void StartCapture(string action, Slot slot, Button b)
    {
        if (_capture is { } old) old.button.Text = Shown(old.action, old.slot);
        _capture = (action, slot, b);
        b.Text = slot == Slot.Keyboard ? "press a key" : action == Controls.Wheel ? "turn right" : "press or move";
        _rest.Clear();
        foreach (int id in Input.GetConnectedJoypads())
            for (int a = 0; a < 10; a++) _rest[(id, a)] = Input.GetJoyAxis(id, (JoyAxis)a);
    }

    void Finish(Binding? made)
    {
        var (action, slot, button) = _capture!.Value;
        if (made != null)
        {
            Settings.Bindings[action].RemoveAll(b => SlotOf(b) == slot);
            Settings.Bindings[action].Add(made);
            Changed();
        }
        button.Text = Shown(action, slot);
        _capture = null;
        GetViewport().SetInputAsHandled();
    }

    public override void _Input(InputEvent e)
    {
        if (_capture is not { } cap) return;
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.PhysicalKeycode == Key.Escape) Finish(null);
            else if (k.PhysicalKeycode == Key.Delete)
            {
                Settings.Bindings[cap.action].RemoveAll(b => SlotOf(b) == cap.slot);
                Changed();
                Finish(null);
            }
            else if (cap.slot == Slot.Keyboard) Finish(new Binding { Kind = BindKind.Key, Code = (int)k.PhysicalKeycode });
            else GetViewport().SetInputAsHandled();
            return;
        }
        if (cap.slot == Slot.Keyboard) return;
        string device = cap.slot == Slot.Gamepad ? "" : Input.GetJoyGuid(e.Device);
        if (cap.slot == Slot.Gamepad && !Input.IsJoyKnown(e.Device)) return;
        if (e is InputEventJoypadButton { Pressed: true } jb && cap.action != Controls.Wheel)
            Finish(new Binding { Kind = BindKind.Button, Device = device, Code = (int)jb.ButtonIndex });
        else if (e is InputEventJoypadMotion m)
        {
            float rest = _rest.GetValueOrDefault((m.Device, (int)m.Axis));
            bool steering = cap.action == Controls.Wheel;
            if (Mathf.Abs(m.AxisValue - rest) < (steering ? 0.15f : 0.5f)) return;
            // Pedals rest at -1, 0 or 1 depending on the maker. A steering wheel always rests at 0.
            float from = steering ? 0 : Mathf.Round(rest);
            Finish(new Binding { Kind = BindKind.Axis, Device = device, Code = (int)m.Axis, From = from, To = m.AxisValue > rest ? 1 : -1 });
        }
    }

    public override void _Process(double delta)
    {
        if (Visible) _ffbStatus.Text = $"Force feedback: {Ffb.Status}";
    }
}
