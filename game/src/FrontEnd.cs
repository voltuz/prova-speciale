using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The main menu: mode, stage, car, leaderboards. Settings open the same tabs as the pause menu.</summary>
public partial class FrontEnd : MenuBase
{
    public enum Screen { Home, Modes, Stages, Car, Boards }

    public Settings Settings = null!;
    public Showroom Room = null!;
    public Action<Session> Go = _ => { };
    public Action OpenSettings = () => { };
    public Action Quit = () => { };

    readonly List<MenuRow> _rows = [];
    readonly Control _canvas = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly VBoxContainer _list = new();
    readonly Label _title = new(), _path = new();
    readonly TextureRect _logo = new() { Position = new(26, 28), MouseFilter = MouseFilterEnum.Ignore };
    readonly PromptLabel _help = new("", 13);
    readonly StageCard _stageCard = new();
    readonly BoardCard _boardCard = new();
    readonly TextCard _textCard = new();
    Mode _mode;
    string _track = "", _tyres = "";
    CarInfo _car = Cars.All[0];
    bool _straight; // came from the leaderboards, so Back returns there

    public Screen Now { get; private set; }
    public Session Choice => new(_mode, _track, _tyres, _car.Id, Settings.StartHour);
    public StageCard StageCard => _stageCard;
    public BoardCard BoardCard => _boardCard;
    public override IReadOnlyList<MenuRow> Rows => _rows;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        Theme = new Theme { DefaultFontSize = 15 };
        AddChild(_canvas);

        _canvas.AddChild(new Stripes { AnchorRight = 1 });
        _title.Position = new(28, 14); _title.AddThemeFontSizeOverride("font_size", 26); _title.AddThemeFontOverride("font", new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.9f });
        _path.AddThemeFontSizeOverride("font_size", 13); _path.Modulate = new Color("ffd54a"); _path.Position = new(30, 58);
        _logo.Texture = GD.Load<Texture2D>("res://branding/logo.png");
        _canvas.AddChild(_logo); _canvas.AddChild(_title); _canvas.AddChild(_path);

        var left = new VBoxContainer { Position = new(28, 86), CustomMinimumSize = new(276, 0), Size = new(276, 0) };
        left.AddThemeConstantOverride("separation", 10); _list.AddThemeConstantOverride("separation", 5);
        left.AddChild(_list);
        _canvas.AddChild(left);

        foreach (var (card, height) in new (Card, float)[] { (_stageCard, 308), (_boardCard, 276), (_textCard, 150) })
        {
            // Right side, as wide as the window leaves.
            card.AnchorLeft = card.AnchorRight = 1; card.OffsetLeft = -510; card.OffsetRight = -24; card.OffsetTop = 86; card.OffsetBottom = 86 + height;
            _canvas.AddChild(card);
        }
        // Below the rows, so the car stays in view.
        _textCard.AnchorLeft = _textCard.AnchorRight = 0; _textCard.OffsetLeft = 28; _textCard.OffsetRight = 304; _textCard.AnchorTop = _textCard.AnchorBottom = 1; _textCard.OffsetTop = -232; _textCard.OffsetBottom = -44;

        _help.AnchorTop = _help.AnchorBottom = 1; _help.AnchorRight = 1; _help.OffsetLeft = 28; _help.OffsetTop = -32; _help.OffsetRight = -110; _help.OffsetBottom = -8;
        _canvas.AddChild(_help);
        var version = new Label { Text = $"v{ProjectSettings.GetSetting("application/config/version")}", Modulate = new Color(1, 1, 1, 0.5f), AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -100, OffsetRight = -24, OffsetTop = -31, OffsetBottom = -8, HorizontalAlignment = HorizontalAlignment.Right };
        version.AddThemeFontSizeOverride("font_size", 13); _canvas.AddChild(version);

        _mode = Settings.Mode; _track = Settings.Track;
        VisibilityChanged += () => { LetGo(); if (Visible && _rows.Count > 0) (_rows.Contains(_last!) ? _last! : _rows[0]).GrabFocus(); };
        _car = CarFor(_mode, _track); Room.Fit(_car, TyresFor(_mode, _track));
        Open(Screen.Home);
    }

    MenuRow? _last;

    // --- Screens ---

    /// <summary>Fills the left side with a screen's rows. The row to start on is the player's last choice.</summary>
    public void Open(Screen screen)
    {
        Now = screen;
        foreach (var r in _rows) { _list.RemoveChild(r); r.QueueFree(); }
        _rows.Clear();
        foreach (var c in new Card[] { _stageCard, _boardCard, _textCard }) c.Visible = false;
        int at = 0; bool full = screen == Screen.Car; // six rows and a card with a lot to say
        _list.AddThemeConstantOverride("separation", full ? 1 : 5); _textCard.OffsetTop = full ? -211 : -232; _textCard.Line = full ? 16 : 19;
        switch (screen)
        {
            case Screen.Home:
                Head("", ""); _logo.Visible = true;
                Row("Drive", () => Open(Screen.Modes));
                Row("Leaderboards", () => Open(Screen.Boards));
                Row("Settings", () => OpenSettings());
                Row("Quit", () => Quit());
                break;

            case Screen.Modes:
                Head("DRIVE", "Choose a mode");
                foreach (var (mode, name, show) in new (Mode, string, Action)[]
                {
                    (Mode.Trial, "Time trial", () => _textCard.Show("Time trial", "One stage against the clock. Your best run drives along as a blue ghost, and the ten fastest go on the leaderboard.")),
                    (Mode.Rally, "Rally", () => _textCard.Show("Rally", "Every stage in a row, times added up. No restarts, and tyres can only be changed between stages.", [.. Stages.All.Select(s => (s.Title, $"{s.Route!.Length / 1000:F1} km")), ("Best total", Boards.Rally().List.FirstOrDefault() is { } b ? StageRun.Format(b.Time) : "none yet")])),
                    (Mode.Free, "Free drive", () => _textCard.Show("Free drive", "Any stage, or the test area, without clock, ghost or pace notes. Stop, turn round, try things.")),
                })
                {
                    if (mode == Settings.Mode) at = _rows.Count;
                    Row(name, () => { _mode = mode; _straight = false; if (mode == Mode.Rally) PickCar(); else Open(Screen.Stages); }, show);
                }
                Row("Back", Back);
                _textCard.Visible = true;
                break;

            case Screen.Stages:
                Head("STAGE", _mode == Mode.Free ? "Free drive" : "Time trial");
                foreach (var s in _mode == Mode.Free ? Stages.All.Append(Stages.TestArea) : Stages.All)
                {
                    if (s.Id == _track) at = _rows.Count;
                    Row(s.Title, () => { _track = s.Id; PickCar(); }, () => _stageCard.Stage = s);
                }
                Row("Back", Back);
                _stageCard.Visible = true;
                break;

            case Screen.Car:
                Head("CAR", _mode == Mode.Rally ? $"Rally, {Stages.All.Length} stages" : $"{(_mode == Mode.Free ? "Free drive" : "Time trial")}, {Stages.Find(_track).Title}");
                Row("Start", () => Go(Choice));
                Add(new ChoiceRow("Car", [.. Cars.All.Select(c => c.Name)], Array.IndexOf(Cars.All, _car), i => { _car = Cars.All[i]; Room.Fit(_car, _tyres); DescribeCar(); }, 60));
                var setups = _car.Setups;
                Add(new ChoiceRow("Tyres", [.. setups.Select(s => s.Capitalize())], Array.IndexOf(setups, _tyres), i => { _tyres = setups[i]; Room.Fit(_car, _tyres); DescribeCar(); }, 60));
                var hour = new WheelRow("Start time", Hours, Settings.Hour < 0 ? 0 : 1 + Mathf.RoundToInt(Settings.Hour * 2) % 48, i => { Settings.Hour = i == 0 ? Settings.Clock : (i - 1) / 2f; DescribeSky(); }, 60);
                hour.FocusEntered += DescribeSky; hour.FocusExited += DescribeCar; Add(hour);
                if (_mode != Mode.Free) Add(new ChoiceRow("Ghost", ["This car", "Any car"], Settings.GhostEver ? 1 : 0, i => Settings.GhostEver = i == 1, 60));
                Row("Back", Back);
                DescribeCar();
                _textCard.Visible = true;
                break;

            case Screen.Boards:
                Head("LEADERBOARDS", "Your ten best runs on this PC");
                foreach (var s in Stages.All)
                {
                    if (s.Id == _track) at = _rows.Count;
                    Row(s.Title, () => { _mode = Mode.Trial; _track = s.Id; _straight = true; PickCar(); }, () => _boardCard.Show(s.Title, $"{s.Route!.Length / 1000:F1} km, {s.Route.File.Surface}", Boards.Stage(s.Id).List), "{Accept} drive this stage");
                }
                Row("Rally", () => { _mode = Mode.Rally; _straight = true; PickCar(); }, () => _boardCard.Show("Rally", $"all {Stages.All.Length} stages, total time", Boards.Rally().List), "{Accept} drive the rally");
                Row("Back", Back);
                _boardCard.Visible = true;
                break;
        }
        _rows[at].GrabFocus();
    }

    void Head(string title, string path) { _logo.Visible = false; _title.Text = title; _path.Text = path; }
    void Row(string text, Action act, Action? show = null, string help = "{Accept} select")
    {
        var row = new ButtonRow(text, act, help: help);
        if (show != null) row.FocusEntered += show;
        Add(row);
    }
    void Add(MenuRow row)
    {
        row.FocusEntered += () => _last = row;
        _rows.Add(row); _list.AddChild(row);
    }

    static readonly string[] Hours = ["Now", .. Enumerable.Range(0, 48).Select(i => Daylight.Clock(i / 2f))];

    /// <summary>What the chosen hour means: light or dark, sunrise and sunset, the moon, and for a rally every stage's own hour.</summary>
    void DescribeSky()
    {
        float start = Settings.StartHour; 
        static string Light(Daylight sky, float hour) { var s = sky.At(hour); return s.SunHeight > 10 ? "day" : s.SunHeight > -0.8f ? "low sun" : s.SunHeight > -7 ? "twilight" : s.MoonHeight > 4 && s.MoonLit > 0.25f ? "moonlight" : "night"; }
        static string Time(float? h) => h is { } x ? Daylight.Clock(x) : "none";
        if (_mode == Mode.Rally)
        {
            _textCard.Show($"Start time: {Daylight.Clock(start)}", "PS1 starts then, each following stage two and a half hours later.",
                [.. Stages.All.Select((s, i) => (s.Title, $"{Daylight.Clock(Rally.HourOf(start, i))}, {Light(s.Sky, Rally.HourOf(start, i))}"))]);
            return;
        }
        var sky = Stages.Find(_track).Sky;
        _textCard.Show($"Start time: {Daylight.Clock(start)}, {Light(sky, start)}", "The clock runs in real time. Headlights come on by themselves.", ("Sunrise, sunset", $"{Time(sky.Sunrise)}, {Time(sky.Sunset)}"), ("Moonrise, moonset", $"{Time(sky.Moonrise)}, {Time(sky.Moonset)}"), ("Moon", sky.MoonName));
    }

    static string Key(Mode mode, string track) => mode == Mode.Rally ? "rally" : track;
    static string Suited(Mode mode, string track) => mode == Mode.Rally ? Stages.All[0].Tyres : Stages.Find(track).Tyres;
    string TyresFor(Mode mode, string track) => Settings.Tyres.TryGetValue(Key(mode, track), out var t) && _car.Setups.Contains(t) ? t : Suited(mode, track);
    CarInfo CarFor(Mode mode, string track) => Cars.Find(Settings.Cars.GetValueOrDefault(Key(mode, track), Settings.Car));
    void PickCar() { _car = CarFor(_mode, _track); _tyres = TyresFor(_mode, _track); Room.Fit(_car, _tyres); Open(Screen.Car); }
    void DescribeCar()
    {
        var spec = CarSpec.Parse(_car.Data, _tyres); var peak = spec.Torque.MaxBy(t => t[0] * t[1])!;
        string where = _mode == Mode.Rally ? "this rally" : Stages.Find(_track).Name, best = Suited(_mode, _track);
        _textCard.Show(spec.Name, (_tyres == best ? $"{best.Capitalize()} tyres suit {where}." : $"{best.Capitalize()} tyres would suit {where} better."),
            ("Power", $"{peak[0] * peak[1] * Mathf.Tau / 60 / 745.7f:F0} hp at {peak[0]:N0} rpm"), ("Torque", $"{spec.PeakTorque:F0} Nm{(spec.Turbo ? ", turbo" : "")}"), ("Rev limit", $"{spec.LimiterRpm:N0} rpm"), ("With crew and fuel", $"{spec.Mass:N0} kg"), ("Gears, drive", $"{spec.Gears.Length}, {(spec.AllWheelDrive ? "all four wheels" : "rear wheels")}"));
    }

    protected override void Back()
    {
        switch (Now)
        {
            case Screen.Home: _rows[^1].GrabFocus(); break; // the way out, but never by accident
            case Screen.Car: Open(_straight ? Screen.Boards : _mode == Mode.Rally ? Screen.Modes : Screen.Stages); break;
            case Screen.Stages: Open(Screen.Modes); break;
            default: Open(Screen.Home); break;
        }
    }
    protected override void Start() => Focused?.Accept();

    public override void _Input(InputEvent e)
    {
        // The mouse picks rows by pointing. Only when it moves, so a row that appears under a resting mouse changes nothing.
        if (Visible && e is InputEventMouseMotion m && _rows.Find(r => r.GetGlobalRect().HasPoint(m.Position)) is { } under && under != Focused) under.GrabFocus();
        base._Input(e);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Visible) _help.Content = (Focused?.Help ?? "{Accept} select") + (Now == Screen.Home ? "" : "   {Back} back");
    }

    /// <summary>The three stripes of the start screen, across the top.</summary>
    sealed partial class Stripes : Control
    {
        public override void _Draw()
        {
            DrawRect(new Rect2(0, 0, Size.X, 80), new Color(0.05f, 0.055f, 0.07f, 0.75f));
            DrawRect(new Rect2(0, 0, Size.X, 4), new Color("00703f")); DrawRect(new Rect2(0, 5, Size.X, 1), Colors.White); DrawRect(new Rect2(0, 7, Size.X, 4), new Color("cf2027"));
        }
        public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }
    }
}
