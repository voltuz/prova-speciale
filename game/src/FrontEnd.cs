using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The main menu: holds what the player has chosen. The first screen leads to a mode. Its own screen shows stage, car, and tyres
/// with the time, and starts the drive; each of the three has a screen of its own that leads straight back. The screens are in the folder Screens. Settings open the same tabs as the pause menu.
/// </summary>
public partial class FrontEnd : MenuBase
{
    public enum Screen { Home, Drive, Stages, Car, Ready, Boards, Showroom }

    public Settings Settings = null!;
    public Showroom Room = null!;
    public Action<Session> Go = _ => { };
    public Action OpenSettings = () => { };
    public Action OpenUpdates = () => { };
    public Action Quit = () => { };

    /// <summary>The pictures behind the screens.</summary>
    public readonly Slides Back0 = new();
    readonly Frame _frame = new();
    readonly PromptLabel _help = new("", 13);
    MenuScreen? _screen; MenuRow? _last;
    CarInfo _car = Cars.First; string _tyres = "";
    (string track, CarInfo car, string tyres) _before; // what Back returns to
    (CarInfo car, string tyres) _own; // the choice before a look round the showroom
    bool _viaShow; // the mode was opened by "Drive it" there, so Back leads there again
    /// <summary>Page and view the showroom was left with through "Drive it".</summary>
    public (int page, int look) Left;

    public Mode Mode { get; private set; }
    string _trial = "", _free = "";
    /// <summary>The chosen place. A free drive has its own, since it may be the test area.</summary>
    public string Track { get => Mode == Mode.Free ? _free : _trial; set { if (Mode == Mode.Free) _free = value; else _trial = value; } }
    public CarInfo Car { get => _car; set { _car = value; if (!_car.Setups.Contains(_tyres)) _tyres = Suited; Room.Fit(_car, _tyres); } }
    public string Tyres { get => _tyres; set { _tyres = value; Room.Fit(_car, _tyres); } }
    public Screen Now { get; private set; }
    public Session Choice => new(Mode, Track, _tyres, _car.Id, Settings.StartHour);
    public BoardCard BoardCard { get; } = new();
    public override IReadOnlyList<MenuRow> Rows => _screen?.Rows ?? [];

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); Theme = new Theme { DefaultFontSize = 15 };
        var canvas = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(canvas); canvas.AddChild(Back0);
        _hold.MouseFilter = MouseFilterEnum.Ignore; canvas.AddChild(_hold); _hold.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _frame.Pressed = Back; canvas.AddChild(_frame);
        _help.AnchorTop = _help.AnchorBottom = 1; _help.AnchorRight = 1; _help.OffsetLeft = 28; _help.OffsetTop = -31; _help.OffsetRight = -110; _help.OffsetBottom = -7; canvas.AddChild(_help);

        Mode = Settings.Mode; _trial = Stages.All.Any(s => s.Id == Settings.Track) ? Settings.Track : Stages.All[0].Id; _free = Settings.FreeTrack ?? Settings.Track; _car = Cars.Find(Settings.Car); Settle();
        VisibilityChanged += () => { LetGo(); if (Visible && Rows.Count > 0) (Rows.Contains(_last!) ? _last! : Rows[_screen!.First]).GrabFocus(); };
        Open(Screen.Home);
    }
    readonly Control _hold = new();

    /// <summary>Shows a screen. The player's last choice is preselected on each. A mode opens on the car, or on the card the player comes back from.</summary>
    public void Open(Screen screen, bool returning = false)
    {
        var from = Now; if (from == Screen.Drive) _before = (Track, _car, _tyres); if (screen == Screen.Showroom) _own = (_car, _tyres);
        Now = screen;
        if (_screen != null) { _hold.RemoveChild(_screen); _screen.QueueFree(); }
        (Back0.Want, Back0.Dark) = screen switch { Screen.Stages => (1f, 0f), Screen.Ready => (1f, 0.45f), Screen.Boards => (1f, 0.62f), _ => (0f, 0f) };
        Room.View = screen switch { Screen.Showroom => Showroom.Shot.Show, Screen.Car => Showroom.Shot.Car, Screen.Home or Screen.Drive => Showroom.Shot.Home, _ => Showroom.Shot.Far };
        _screen = screen switch { Screen.Home => new HomeScreen { From = from }, Screen.Drive => new DriveScreen { From = returning ? from : Screen.Home }, Screen.Stages => new StageScreen(), Screen.Car => new CarScreen(), Screen.Ready => new ReadyScreen(), Screen.Showroom => new ShowroomScreen { Returning = from == Screen.Drive }, _ => new BoardScreen() };
        _screen.F = this; _hold.AddChild(_screen);
        foreach (var row in Rows) Remember(row);
        string mode = ModeName(Mode), stage = Mode == Mode.Rally ? $"{Stages.All.Length} stages" : Stages.Find(Track).Name;
        _frame.Show(screen switch { Screen.Drive => mode.ToUpperInvariant(), Screen.Stages => "STAGE", Screen.Car => "CAR", Screen.Ready => "TYRES AND TIME", Screen.Boards => "LEADERBOARDS", Screen.Showroom => "SHOWROOM", _ => "" },
            screen switch { Screen.Stages => $"{mode}, {_car.Name}", Screen.Car or Screen.Ready => $"{mode}, {stage}", _ => "" });
        if (Visible) Rows[_screen.First].GrabFocus(); else _last = Rows[_screen.First];
    }

    /// <summary>The menu comes back to the row that had the focus last.</summary>
    public void Remember(MenuRow row) => row.FocusEntered += () => _last = row;

    public static string ModeName(Mode m) => m switch { Mode.Trial => "Time trial", Mode.Rally => "Rally", _ => "Free drive" };
    string Key => Mode == Mode.Rally ? "rally" : Track;
    public string Suited => Mode == Mode.Rally ? Stages.All[0].Tyres : Stages.Find(Track).Tyres;

    /// <summary>Each place has its own tyres. The car stays, whatever else changes.</summary>
    void Settle() { _tyres = Settings.Tyres.TryGetValue(Key, out var t) && _car.Setups.Contains(t) ? t : Suited; Room.Fit(_car, _tyres); }

    /// <summary>Opens the screen of a mode, with what was chosen there last.</summary>
    public void Enter(Mode mode) { if (Now == Screen.Home) _viaShow = false; Mode = Settings.Mode = mode; Settle(); Open(Screen.Drive); }

    /// <summary>From the showroom straight to a time trial with the car on the turntable.</summary>
    public void DriveThis() { Settings.Car = _car.Id; _viaShow = true; Enter(Mode.Trial); }
    protected override void Turn(int by) => _screen?.Turn(by);

    /// <summary>Chooses the stage for time trials from somewhere else, such as its leaderboard.</summary>
    public void PickStage(string id) => _trial = Settings.Track = id;

    /// <summary>Takes the stage or car chosen on a screen, remembers it and goes back to the card the player came from.</summary>
    public void Choose()
    {
        if (Track != _before.track) Settle();
        Settings.Track = _trial; Settings.FreeTrack = _free; Settings.Car = _car.Id; Open(Screen.Drive, true);
    }

    protected override void Back()
    {
        switch (Now)
        {
            case Screen.Home: if (Rows[^1] is CardRow tiles) { tiles.GrabFocus(); tiles.Choose(99); } break; // the way out, but never by accident
            case Screen.Ready: Settings.Tyres[Key] = _tyres; Open(Screen.Drive, true); break; // settings, which count at once
            case Screen.Drive: Open(_viaShow ? Screen.Showroom : Screen.Home); break;
            case Screen.Boards: Open(Screen.Drive, true); break;
            case Screen.Showroom: (_car, _tyres) = _own; Open(Screen.Home); Room.Fit(_car, _tyres); break; // only looked
            default: (Track, _car, _tyres) = _before; Room.Fit(_car, _tyres); Open(Screen.Drive, true); break; // only looked
        }
    }
    protected override void Start() => Focused?.Accept();

    protected override bool Hover => true;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Visible) _help.Content = (Focused?.Help ?? "{Accept} select") + (Now == Screen.Showroom ? "   {Rev} rev   " + (Prompts.Using == PadStyle.Keyboard ? "drag with the mouse to look round" : "{Look} look round") + "   {Tabs} cars" : "") + (Now == Screen.Home ? "" : "   {Back} back");
    }

    /// <summary>What is around every screen: stripes, arrow back, title, what else is chosen, version.</summary>
    sealed partial class Frame : Control
    {
        public Action Pressed = () => { };
        string _title = "", _note = ""; readonly BackArrow _arrow = new();
        readonly Texture2D _logo = GD.Load<Texture2D>("res://branding/logo.png"); readonly string _version = $"v{ProjectSettings.GetSetting("application/config/version")}";
        public void Show(string title, string note) { _title = title; _note = note; _arrow.Visible = title != ""; QueueRedraw(); }
        public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; _arrow.Visible = _title != ""; _arrow.Pressed = () => Pressed(); AddChild(_arrow); }
        public override void _Draw()
        {
            float x0 = Mathf.Max(28, (Size.X - 1240) / 2);
            if (_title == "") { Look.Stripes(this, 0, 0, Size.X); float h = 40; DrawTextureRect(_logo, new Rect2(x0, 34, h * _logo.GetWidth() / _logo.GetHeight(), h), false); }
            else
            {
                Look.Header(this, Size.X);
                Look.Title(this, x0 + BackArrow.Room, 42, _title, 28, Look.White); Look.Text(this, x0, 38, _note, 14, Look.Soft, HorizontalAlignment.Right, Size.X - 2 * x0);
            }
            DrawRect(new Rect2(0, Size.Y - 34, Size.X, 34), new Color(0.03f, 0.035f, 0.05f, 0.72f)); Look.Text(this, 0, Size.Y - 13, _version, 12, Look.Faint, HorizontalAlignment.Right, Size.X - 28);
        }
    }
}

/// <summary>The arrow back in front of a screen's title, for the mouse. Keyboard and gamepad have buttons of their own for it.</summary>
public partial class BackArrow : Control
{
    /// <summary>Where the title begins, measured from the arrow's left edge.</summary>
    public const float Room = 46;
    public Action Pressed = () => { };
    bool _over; Rect2 Place => new(Mathf.Max(28, (Size.X - 1240) / 2), 18, 34, 27);
    /// <summary>Its middle on screen. For the automatic check.</summary>
    public Vector2 Middle => GlobalPosition + Place.GetCenter();
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; VisibilityChanged += () => { _over = false; QueueRedraw(); }; }
    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree() || e is not InputEventMouse m) return;
        bool over = Place.HasPoint(m.Position); if (over != _over) { _over = over; QueueRedraw(); }
        if (over && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { GetViewport().SetInputAsHandled(); MenuSound.Play(MenuSound.Kind.Back); Pressed(); }
    }
    public override void _Draw() { Look.Slant(this, Place, _over ? Look.Gold : new Color(1, 1, 1, 0.12f)); Icons.Draw(this, "back", Place.GetCenter(), 17, _over ? Look.Ink : Look.White); }
}
