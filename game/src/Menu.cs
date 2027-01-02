using Godot;

namespace RallyGame;

/// <summary>
/// The settings, the same from the main menu and from the pause menu: driving help, control bindings, wheel, picture and sound. See MenuRows.cs
/// for its lines and MenuBase.cs for moving around. It has three levels: the categories on the left, the rows of one, and one
/// setting being changed. Accept goes in, Back goes out.
/// </summary>
public partial class Menu : MenuBase
{
    public Settings Settings = null!;
    public ForceFeedback Ffb = null!;
    public Action Changed = () => { };
    public Action Resume = () => { };
    /// <summary>Opened while driving. Then Options leads straight back to the car, and there are no updates, as the game restarts for them.</summary>
    public Action? Drive;

    public static readonly string[] LevelNames = ["Off", "Low", "Medium", "Full"];
    static readonly string[] OnOff = ["Off", "On"];
    public static readonly string[] GhostNames = ["Off", "This car", "Any car"];

    TabContainer _tabs = null!;
    readonly List<List<MenuRow>> _pages = [];
    readonly List<MenuRow> _bottom = [];
    PromptLabel _help = null!;
    Label _ffbStatus = null!;
    readonly Side _side = new(); readonly List<Category> _list = [];
    static readonly Dictionary<string, (string icon, string about)> Kinds = new()
    {
        ["Driving"] = ("helmet", "Gears, clutch, driving helps and the ghost."), ["Setup"] = ("wrench", "How the car is set up."), ["Controls"] = ("pad", "Keys, buttons, pedals and levers for every action."),
        ["Wheel"] = ("drive", "How a steering wheel turns and how strongly it pulls."), ["Picture"] = ("picture", "Hints, spectators, and how much it looks like a PlayStation."), ["Sound"] = ("sound", "How loud everything is, and when the co-driver speaks."), ["Updates"] = ("update", "Looks for a newer version of the game."),
    };
    const float NameWide = 128;
    /// <summary>How the game came.</summary>
    static readonly Settings Standard = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); Theme = new Theme { DefaultFontSize = 14 };
        var back = new Backdrop { Menu = this }; AddChild(back); back.AddChild(new BackArrow { Pressed = () => Resume() });
        _tabs = new TabContainer { TabFocusMode = FocusModeEnum.None, TabsVisible = false }; _tabs.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _side.Menu = this; var bottom = new HBoxContainer(); bottom.AddThemeConstantOverride("separation", 10); _help = new PromptLabel("", 13);
        foreach (var part in new Control[] { _tabs, _side, bottom, _help }) back.AddChild(part);
        void Arrange()
        {
            float w = Size.X, h = Size.Y, x0 = Mathf.Max(28, (w - 1240) / 2), x1 = w - x0, tabs = Mathf.Clamp(w * 0.17f, 138, 190), side = Mathf.Clamp(w * 0.25f, 204, 300);
            void Put(Control c, float x, float y, float wide, float high) { c.Position = new(x, y); c.Size = new(wide, high); }
            for (int i = 0; i < _list.Count; i++) Put(_list[i], x0, 68 + i * 44, tabs, 38); Put(_tabs, x0 + tabs + 14, 68, x1 - x0 - tabs - side - 28, 326); Put(bottom, x0 + tabs + 14, 404, x1 - x0 - tabs - side - 28, 34); Put(_side, x1 - side, 68, side, 370); Put(_help, 28, h - 31, w - 56, 24);
        }
        Resized += () => { Arrange(); back.QueueRedraw(); };

        var driving = Page("Driving");
        Toggle(driving, "Automatic gears", s => s.AutoGears, v => Settings.AutoGears = v, "auto", "The car changes gear by itself. Off, you change with the buttons, the paddles or an H-shifter.");
        Toggle(driving, "Automatic clutch", s => s.AutoClutch, v => Settings.AutoClutch = v, "clutch", "The clutch works by itself at the start and when changing gear. Off, you need a clutch pedal or button.");
        Slider(driving, "Steering help", 0, 1, s => s.SteeringHelp, v => Settings.SteeringHelp = v, 0.05f, "drive", "For keyboard and gamepad: turns the wheels only as far as the tyres can use, and steers against a slide, 0 not at all and 1 strongly. A real steering wheel is never touched.");
        Levels(driving, "ABS", s => s.Abs, v => Settings.Abs = v, "abs", "Keeps the wheels turning under braking, so you can still steer. The real cars had none.");
        Levels(driving, "Traction control", s => s.Traction, v => Settings.Traction = v, "traction", "Takes power away when the driven wheels spin. The real cars had none.");
        Levels(driving, "Stability", s => s.Stability, v => Settings.Stability = v, "stability", "Brakes single wheels to catch slides and spins. It also stops you from swinging the tail on purpose.");
        Choice(driving, "Ghost", GhostNames, s => s.Ghost, i => Settings.Ghost = i, "ghost", "Which best run the blue ghost and the gaps in the results come from: your fastest with this car, or with any car. Off, no ghost drives along, and the gaps are to your best with this car.");
        Note(driving, "Turn everything off for the full simulation. In the corner of the screen, ABS, TC and STAB show what is on and light up orange while it steps in.");

        var setup = Page("Setup");
        Slider(setup, "Brake balance", -0.15f, 0.15f, s => s.BrakeShift, v => Settings.BrakeShift = v, 0.01f, "balance", "In the middle is the balance of the real car, where both axles work equally hard when you brake into a bend. Left moves brake to the rear, which swings the tail; right is safer.");
        Note(setup, "Tyres are chosen before the start, on the screen \"Tyres and time\".");

        var controls = Page("Controls");
        var head = new HBoxContainer(); controls.AddChild(head);
        foreach (var (t, w) in new[] { ("Action", 129), ("Keyboard", 0), ("Gamepad", 0), ("Wheel", 0) })
            head.AddChild(new Label { Text = t, Modulate = Look.Gold, CustomMinimumSize = new(w, 0), SizeFlagsHorizontal = w > 0 ? SizeFlags.Fill : SizeFlags.ExpandFill, HorizontalAlignment = w > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Center, ClipText = w == 0 });
        head.AddChild(new Control { CustomMinimumSize = new(ResetButton.Wide + 9, 0) }); // above the reset buttons
        foreach (string action in Controls.Actions) Row(controls, new BindingRow(action, Settings, StartCapture, Changed0) { Icon = action is Controls.MenuAccept or Controls.MenuBack ? "drive" : "pad", About = action is Controls.MenuAccept or Controls.MenuBack ? "A button on your steering wheel for the menus. Its D-pad moves the selection by itself. Keyboard and gamepad have theirs built in." : "Every action can have a key, a button and something on your wheel, pedals, shifter or handbrake.\n\nPedals and levers: press them fully and let go again." });
        Row(controls, new ButtonRow("Restore all default keys and buttons", () => { Settings.Bindings = Controls.Defaults(); Changed0(); }) { Icon = "restart", About = "Sets keyboard, gamepad and wheel back to how the game came. Your own settings are lost." });

        var wheel = Page("Wheel");
        Slider(wheel, "Wheel rotation", 180, 1080, s => s.WheelRotation, v => Settings.WheelRotation = v, 10, "drive", "Degrees from one end to the other. Set the same number as in your wheel's own driver.");
        Slider(wheel, "Steering quickness", 0.7f, 3, s => s.WheelQuickness, v => Settings.WheelQuickness = v, 0.05f, "torque", "How far the front wheels turn for the same hand movement. 1 is the real car's 3.3 turns.");
        Slider(wheel, "Force feedback", 0, 1.5f, s => s.ForceFeedback, v => Settings.ForceFeedback = v, 0.05f, "force", "How strongly the wheel pulls. If you no longer feel the tyres in fast bends, it is too strong. 0 turns it off.");
        Toggle(wheel, "Reverse the force", s => s.InvertForce, v => Settings.InvertForce = v, "restart", "Only if your wheel pulls away from the centre instead of towards it.");
        Note(wheel, "First set \"Wheel steering\" and your pedals in the Controls tab, wheel column.");
        wheel.AddChild(_ffbStatus = new Label { Modulate = Look.Soft, AutowrapMode = TextServer.AutowrapMode.WordSmart });

        var picture = Page("Picture"); picture.AddThemeConstantOverride("separation", 2);
        Toggle(picture, "Fullscreen", s => s.Fullscreen, v => Settings.Fullscreen = v, "picture", "Fills the whole monitor. Off, the game runs in a window.");
        string[] icons = ["Auto", "PlayStation", "Xbox"];
        Choice(picture, "Button icons", icons, s => Array.IndexOf(icons, s.Icons), i => { Settings.Icons = icons[i]; Prompts.Refresh(); }, "pad", "Which buttons the hints show. Auto follows the gamepad you use.");
        Toggle(picture, "Speed on screen", s => s.CockpitReadout, v => Settings.CockpitReadout = v, "revs", "Shows speed, gear, revs and pedals in the driver's view too. Off, only the real dials tell you.");
        Toggle(picture, "Show FPS", s => s.ShowFps, v => Settings.ShowFps = v, "clock", "Shows in the top left corner how many pictures a second the game draws.");
        Choice(picture, "Spectators", StageWorld.CrowdLevels, s => s.Crowd, i => Settings.Crowd = i, "crowd", "How many people stand beside the road. Group B is as in the rallies of 1986: they line the whole stage, fill the road and open just in front of the car.");
        Choice(picture, "In the road", RoadCrowd.Levels, s => s.InTheRoad, i => Settings.InTheRoad = i, "crowd", "How many spectators stand on the road itself and run aside at the last moment. Nobody can be hit.");
        Slider(picture, "Sense of speed", 0, 1, s => s.Rush, v => Settings.Rush = v, 0.05f, "length", "From outside the view opens as you go faster. 0 keeps it as it is at walking pace.");
        Slider(picture, "Vertex wobble", 0, 1, s => s.Wobble, v => Settings.Wobble = v, 0.05f, "grid", "Corners jump from point to point, as on the first PlayStation. 0 keeps them still.");
        Slider(picture, "Texture warping", 0, 1, s => s.Warp, v => Settings.Warp = v, 0.05f, "picture", "Surfaces bend near the camera, as on the first PlayStation. 0 keeps them straight.");
        Slider(picture, "Dithering", 0, 1, s => s.Dither, v => Settings.Dither = v, 0.05f, "grid", "Fewer colours with a fine pattern between them. 0 shows all colours.");
        Slider(picture, "Fog", 0, 1, s => s.Fog, v => Settings.Fog = v, 0.05f, "fog", "How soon the distance fades into haze.");
        foreach (var row in _pages[^1]) row.CustomMinimumSize = new(0, 27); // a little lower than elsewhere, so that all of them fit without scrolling

        var sound = Page("Sound");
        Slider(sound, "Master audio", 0, 1, s => s.Volume, v => Settings.Volume = v, 0.05f, "sound", "How loud the whole game is: car, surroundings, co-driver and menus together. All the way down is silence.");
        Slider(sound, "Exhaust pops", 0, 1, s => s.Pops, v => Settings.Pops = v, 0.05f, "flame", "Burble and bangs from the exhaust when you lift off, and the flames that come with them. 0 turns both off.");
        Slider(sound, "Wind", 0, 1, s => s.Wind, v => Settings.Wind = v, 0.05f, "sound", "The wind at speed, and the swish of trees, posts and houses you go past.");
        Slider(sound, "Co-driver", 0, 1, s => s.CoDriver, v => Settings.CoDriver = v, 0.05f, "voice", "How loud he reads the pace notes, next to the rest of the game. All the way down turns him off.");
        Choice(sound, "Pace notes", ["Late", "Normal", "Early"], s => s.CallEarly, i => Settings.CallEarly = i, "note", "How long before a bend he calls it. He follows your speed in any case.");

        if (Drive == null)
        {
            var updates = Page("Updates");
            Row(updates, new UpdateRow(() => { Settings.Save(); GetTree().Quit(); })); updates.AddChild(new UpdateNews());
        }

        var leave = new ButtonRow("Back", () => Resume(), true) { SizeFlagsHorizontal = SizeFlags.ExpandFill, Icon = "back", About = "Your settings are saved." };
        _bottom.Add(leave); bottom.AddChild(leave);

        for (int i = 0; i < Tabs; i++) { var c = new Category(this, i, _tabs.GetTabTitle(i)); _list.Add(c); back.AddChild(c); }

        VisibilityChanged += () =>
        {
            StopCapture();
            LetGo();
            if (!Visible) return;
            (Inside ? Rows[0] : _list[Tab]).GrabFocus(); Inside = false;
        };
        _tabs.TabChanged += _ => { foreach (var c in _list) c.QueueRedraw(); };
        Arrange();
    }

    // --- What is drawn around the rows ---

    sealed partial class Backdrop : Control
    {
        public Menu Menu = null!;
        public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }
        public override void _Draw()
        {
            float w = Size.X, x0 = Mathf.Max(28, (w - 1240) / 2); DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.04f, 0.055f, Menu.Drive != null ? 0.72f : 0.62f)); Look.Header(this, w);
            var middle = new Rect2(Menu._tabs.Position, new(Menu._tabs.Size.X, 370)); DrawRect(middle.Grow(6), new Color(0.03f, 0.035f, 0.05f, 0.66f));
            Look.Title(this, x0 + BackArrow.Room, 42, "SETTINGS", 28, Look.White);
            DrawRect(new Rect2(0, Size.Y - 34, w, 34), new Color(0.03f, 0.035f, 0.05f, 0.8f)); Look.Text(this, 0, Size.Y - 13, $"v{ProjectSettings.GetSetting("application/config/version")}", 12, Look.Faint, HorizontalAlignment.Right, w - 28);
        }
    }

    /// <summary>One category on the left. Gold while the player is choosing one, only outlined while they are inside it.</summary>
    sealed partial class Category : MenuRow
    {
        public readonly int Number; readonly Menu _menu; bool _over;
        public Category(Menu menu, int number, string name) : base(name, bare: true)
        {
            _menu = menu; Number = number; (Icon, About) = Kinds[name];
            FocusEntered += QueueRedraw; FocusExited += QueueRedraw; Resized += QueueRedraw; MouseEntered += () => { _over = true; QueueRedraw(); }; MouseExited += () => { _over = false; QueueRedraw(); };
        }
        public override string State => Title;
        public override void Accept() => _menu.Rows[0].GrabFocus();
        public override void _GuiInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            _menu.StopCapture(); _menu.Tab = Number; GrabFocus(); MenuSound.Play(MenuSound.Kind.Move); AcceptEvent();
        }
        public override void _Draw()
        {
            bool open = Number == _menu.Tab, on = HasFocus(); var r = new Rect2(Vector2.Zero, Size); Color ink = on ? Look.Ink : open ? Look.Gold : Look.White;
            DrawRect(r, on ? Look.Gold : _over ? new Color(0.16f, 0.19f, 0.25f, 0.95f) : Look.Panel); if (!on) DrawRect(r.Grow(-0.75f), open ? Look.Gold : Look.Line, false, open ? 1.5f : 1);
            Icons.Draw(this, Icon, new(24, r.GetCenter().Y), 22, ink); Look.Title(this, 44, r.GetCenter().Y + 6, Title, 17, ink);
        }
    }

    /// <summary>Beside the rows: what the chosen one does. On the first tab of a drive, where you are on the stage.</summary>
    sealed partial class Side : Control
    {
        public Menu Menu = null!; MenuRow? _shown; int _tab = -1;
        public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; VisibilityChanged += QueueRedraw; }
        public override void _Process(double delta) { if (IsVisibleInTree() && (Menu.Focused != _shown || Menu.Tab != _tab)) { _shown = Menu.Focused; _tab = Menu.Tab; QueueRedraw(); } }
        public override void _Draw()
        {
            var all = new Rect2(Vector2.Zero, Size); Look.Board(this, all, 0.86f);
            if (_shown is not { } row || row.Icon == "") return;
            string name = row switch { BindingRow b => b.Action, ButtonRow b => b.State, _ => row.Title }; Look.Slant(this, new Rect2(16, 20, 84, 60), Look.Gold); Icons.Draw(this, row.Icon, new(58, 50), 42, Look.Ink);
            Look.Lines(this, 16, 108, name, Look.Fit(Look.Body, name, 17, Size.X * 1.7f), Look.White, Size.X - 32); float used = Look.Body.GetMultilineStringSize(name, HorizontalAlignment.Left, Size.X - 32, 17).Y;
            float y = 112 + used; y += Look.Lines(this, 16, y, row.About, 13, Look.White with { A = 0.82f }, Size.X - 32) + 12;
            if (row.Standard is { } standard) { Notch.Mark(this, new(21, y), Look.Gold); Look.Text(this, 32, y, $"Default: {standard}", 13, Look.Gold); }
            else if (row is BindingRow bound)
            {
                Notch.Mark(this, new(21, y), Look.Gold); Look.Text(this, 32, y, "Default:", 13, Look.Gold); float x = 90; const float h = 17;
                foreach (var b in Controls.Standard[bound.Action]) { var style = b.IsKey ? PadStyle.Keyboard : Prompts.Pad; Prompts.Draw(this, new(x, y - 13), h, b, style); x += Prompts.Width(b, h, style) + 5; }
                if (x == 90) Look.Text(this, x, y, "nothing", 13, Look.Gold);
            }
        }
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
    static void Note(Control page, string text) { page.AddChild(new Control { CustomMinimumSize = new(0, 4) }); page.AddChild(new PromptLabel(text)); }
    // Every setting is read the same way from the player's settings and from the defaults, so the marks always fit.
    void Choice(VBoxContainer page, string text, string[] options, Func<Settings, int> get, Action<int> set, string icon, string about) => Row(page, new ChoiceRow(text, options, get(Settings), i => { set(i); Changed(); }, NameWide, get(Standard)) { Read = () => get(Settings), Icon = icon, About = about });
    void Toggle(VBoxContainer page, string text, Func<Settings, bool> get, Action<bool> set, string icon, string about) => Choice(page, text, OnOff, s => get(s) ? 1 : 0, i => set(i == 1), icon, about);
    void Levels(VBoxContainer page, string text, Func<Settings, float> get, Action<float> set, string icon, string about) => Choice(page, text, LevelNames, s => Mathf.RoundToInt(get(s) * 3), i => set(i / 3f), icon, about);
    void Slider(VBoxContainer page, string text, float min, float max, Func<Settings, float> get, Action<float> set, float step, string icon, string about) => Row(page, new SliderRow(text, min, max, get(Settings), v => { set(v); Changed(); }, step, get(Standard), NameWide) { Read = () => get(Settings), Icon = icon, About = about });
    /// <summary>Something was changed from outside while the menu is open.</summary>
    public void Renew() { foreach (var row in _pages.SelectMany(p => p).OfType<ChoiceRow>()) row.Renew(); }
    void Changed0() { Changed(); Prompts.Refresh(); }

    // --- Moving around ---

    public int Tab { get => _tabs.CurrentTab; set => _tabs.CurrentTab = value; }
    public int Tabs => _pages.Count;
    public override IReadOnlyList<MenuRow> Rows => _pages[Tab];
    protected override IReadOnlyList<MenuRow> Bottom => _bottom;
    /// <summary>Set before showing the menu to open it inside the category instead of on it.</summary>
    public bool Inside;
    /// <summary>By how much the rows run under the panel beside them. For the automatic check; it must never be above 0.</summary>
    public float Overlap => _tabs.GetGlobalRect().End.X - _side.GetGlobalRect().Position.X;
    bool Within(MenuRow row) => Rows.Contains(row);
    protected override void FocusFirst() => _list[Tab].GrabFocus();

    protected override void Turn(int by) { bool within = Focused is { } at && Within(at); Tab = Mathf.PosMod(Tab + by, Tabs); (within ? Rows[0] : _list[Tab]).GrabFocus(); MenuSound.Play(MenuSound.Kind.Move); }

    protected override void Move(int by)
    {
        if (Focused is not { } at) { FocusFirst(); return; }
        if (at.Editing) return; // first out of the setting
        // At either end nothing happens, as in every menu.
        if (Within(at)) { int k = Rows.ToList().IndexOf(at), to = Math.Clamp(k + by, 0, Rows.Count - 1); if (to == k) return; Rows[to].GrabFocus(); }
        else
        {
            // The categories from top to bottom, then the button below.
            int was = at is Category c ? c.Number : Tabs, i = Math.Clamp(was + by, 0, Tabs); if (i == was) return;
            if (i < Tabs) { Tab = i; _list[i].GrabFocus(); } else _bottom[0].GrabFocus();
        }
        MenuSound.Play(MenuSound.Kind.Move);
    }

    protected override void Sideways(int by) { if (Focused is not { } at || at.Editing || _bottom.Contains(at)) base.Sideways(by); }

    protected override void Accept()
    {
        if (Focused is not { Edits: true } at || at is BindingRow { Editing: true }) { base.Accept(); return; }
        at.Editing = !at.Editing; MenuSound.Play(MenuSound.Kind.Accept);
    }

    protected override void Back()
    {
        if (Focused is { Editing: true } at) at.Editing = false;
        else if (Focused is { } row && Within(row)) _list[Tab].GrabFocus();
        else Resume();
    }
    protected override void Start() => (Drive ?? Resume)();

    /// <summary>The bottom line: what the buttons do here.</summary>
    string Hints()
    {
        if (_capture != null) return Focused?.Help ?? "";
        return Focused switch
        {
            Category => "{Accept} open   {Tabs} categories   {Back} back",
            { Editing: true } r => (r is BindingRow ? r.Help : "{Change} change   {Reset} default") + "   {Back} done",
            { Edits: true } => "{Accept} change   {Reset} default   {Tabs} categories   {Back} back",
            { } r when Within(r) => r.Help + "   {Tabs} categories   {Back} back",
            { } r => r.Help + "   {Back} back",
            _ => "{Accept} select",
        };
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _ffbStatus.Text = $"Force feedback: {Ffb.Status}";
        _help.Content = Hints();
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
