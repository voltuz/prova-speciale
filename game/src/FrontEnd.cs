using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The main menu: holds what the player has chosen and leads from one screen to the next. The screens themselves are in the
/// folder Screens. Settings open the same tabs as the pause menu.
/// </summary>
public partial class FrontEnd : MenuBase
{
    public enum Screen { Home, Modes, Stages, Car, Ready, Boards }

    public Settings Settings = null!;
    public Showroom Room = null!;
    public Action<Session> Go = _ => { };
    public Action OpenSettings = () => { };
    public Action Quit = () => { };

    /// <summary>The pictures behind the screens.</summary>
    public readonly Slides Back0 = new();
    readonly Frame _frame = new();
    readonly PromptLabel _help = new("", 13);
    MenuScreen? _screen; MenuRow? _last;
    CarInfo _car = Cars.All[0]; string _tyres = "";
    bool _straight; // came from the leaderboards, so Back returns there

    public Mode Mode { get; private set; }
    public string Track = "";
    public CarInfo Car { get => _car; set { _car = value; _tyres = TyresFor(Mode, Track); Room.Fit(_car, _tyres); } }
    public string Tyres { get => _tyres; set { _tyres = value; Room.Fit(_car, _tyres); } }
    public Screen Now { get; private set; }
    public Session Choice => new(Mode, Track, _tyres, _car.Id, Settings.StartHour);
    /// <summary>What was driven last, ready to be driven again. Null before the first drive.</summary>
    public Session? Last { get; private set; }
    public BoardCard BoardCard { get; } = new();
    public override IReadOnlyList<MenuRow> Rows => _screen?.Rows ?? [];

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); Theme = new Theme { DefaultFontSize = 15 };
        var canvas = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(canvas); canvas.AddChild(Back0);
        _hold.MouseFilter = MouseFilterEnum.Ignore; canvas.AddChild(_hold); _hold.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _frame.Pressed = i => { MenuSound.Play(MenuSound.Kind.Back); if (i < 0) Back(); else Open(Steps[i].screen); }; canvas.AddChild(_frame);
        _help.AnchorTop = _help.AnchorBottom = 1; _help.AnchorRight = 1; _help.OffsetLeft = 28; _help.OffsetTop = -31; _help.OffsetRight = -110; _help.OffsetBottom = -7; canvas.AddChild(_help);

        Mode = Settings.Mode; Track = Settings.Track; _car = CarFor(Mode, Track); _tyres = TyresFor(Mode, Track); Room.Fit(_car, _tyres);
        if (Settings.Cars.Count > 0) Last = Choice with { Track = Mode == Mode.Rally ? Stages.All[0].Id : Track };
        VisibilityChanged += () => { LetGo(); if (Visible && Rows.Count > 0) (Rows.Contains(_last!) ? _last! : Rows[_screen!.First]).GrabFocus(); };
        Open(Screen.Home);
    }
    readonly Control _hold = new();

    /// <summary>Shows a screen. The player's last choice is preselected on each.</summary>
    public void Open(Screen screen)
    {
        if (screen == Screen.Home) { _straight = false; if (Last != null) { Mode = Last.Mode; Track = Settings.Track; _car = Cars.Find(Last.Car); _tyres = Last.Tyres!; Room.Fit(_car, _tyres); } }
        Now = screen;
        if (_screen != null) { _hold.RemoveChild(_screen); _screen.QueueFree(); }
        (Back0.Want, Back0.Dark) = screen switch { Screen.Stages => (1f, 0f), Screen.Ready => (1f, 0.45f), Screen.Boards => (1f, 0.62f), Screen.Modes => (0f, 0f), _ => (0f, 0f) };
        Room.View = screen switch { Screen.Car => Showroom.Shot.Car, Screen.Home => Showroom.Shot.Home, _ => Showroom.Shot.Far };
        _screen = screen switch { Screen.Home => new HomeScreen(), Screen.Modes => new ModeScreen(), Screen.Stages => new StageScreen(), Screen.Car => new CarScreen(), Screen.Ready => new ReadyScreen(), _ => new BoardScreen() };
        _screen.F = this; _hold.AddChild(_screen);
        foreach (var row in Rows) row.FocusEntered += () => _last = row;
        _frame.Show(screen switch { Screen.Modes => "DRIVE", Screen.Stages => "STAGE", Screen.Car => "CAR", Screen.Ready => "READY", Screen.Boards => "LEADERBOARDS", _ => "" }, _straight || screen is Screen.Home or Screen.Boards ? [] : [.. Steps.Select(s => s.name)], Array.FindIndex(Steps, s => s.screen == screen));
        if (Visible) Rows[_screen.First].GrabFocus(); else _last = Rows[_screen.First];
    }

    /// <summary>The way to the start line, for the line at the top.</summary>
    (string name, Screen screen)[] Steps => Mode == Mode.Rally ? [("Mode", Screen.Modes), ("Car", Screen.Car), ("Ready", Screen.Ready)] : [("Mode", Screen.Modes), ("Stage", Screen.Stages), ("Car", Screen.Car), ("Ready", Screen.Ready)];

    static string Key(Mode mode, string track) => mode == Mode.Rally ? "rally" : track;
    public string Suited => Mode == Mode.Rally ? Stages.All[0].Tyres : Stages.Find(Track).Tyres;
    string TyresFor(Mode mode, string track) => Settings.Tyres.TryGetValue(Key(mode, track), out var t) && _car.Setups.Contains(t) ? t : Suited;
    CarInfo CarFor(Mode mode, string track) => Cars.Find(Settings.Cars.GetValueOrDefault(Key(mode, track), Settings.Car));

    public void PickMode(Mode mode, bool straight = false) { Mode = mode; _straight = straight; if (mode == Mode.Rally) PickCar(); else if (!straight) Open(Screen.Stages); }
    public void PickCar() { Car = CarFor(Mode, Track); Open(Screen.Car); }

    protected override void Back()
    {
        switch (Now)
        {
            case Screen.Home: if (Rows[^1] is CardRow tiles) { tiles.GrabFocus(); tiles.Choose(99); } break; // the way out, but never by accident
            case Screen.Ready: Open(Screen.Car); break;
            case Screen.Car: Open(_straight ? Screen.Boards : Mode == Mode.Rally ? Screen.Modes : Screen.Stages); break;
            case Screen.Stages: Open(Screen.Modes); break;
            default: Open(Screen.Home); break;
        }
    }
    protected override void Start() => Focused?.Accept();

    public override void _Input(InputEvent e)
    {
        // The mouse picks rows and cards by pointing. Only when it moves, so what appears under a resting mouse changes nothing.
        if (Visible && e is InputEventMouseMotion { ButtonMask: 0 } m && Rows.FirstOrDefault(r => r.GetGlobalRect().HasPoint(m.Position)) is { } under)
        {
            if (under != Focused) under.GrabFocus();
            if (under.Point(m.Position - under.GlobalPosition)) MenuSound.Play(MenuSound.Kind.Move);
        }
        base._Input(e);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Visible) _help.Content = (Focused?.Help ?? "{Accept} select") + (Now == Screen.Home ? "" : "   {Back} back");
    }

    /// <summary>What is around every screen: stripes, title, the way so far, version. The way back and the steps react to the mouse.</summary>
    sealed partial class Frame : Control
    {
        public Action<int> Pressed = _ => { };
        string _title = ""; string[] _steps = []; int _at; readonly List<(Rect2 box, int what)> _spots = []; int _over = -2;
        readonly Texture2D _logo = GD.Load<Texture2D>("res://branding/logo.png"); readonly string _version = $"v{ProjectSettings.GetSetting("application/config/version")}";
        public void Show(string title, string[] steps, int at) { _title = title; _steps = steps; _at = at; _over = -2; QueueRedraw(); }
        public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }
        public override void _Input(InputEvent e)
        {
            if (!IsVisibleInTree() || e is not InputEventMouse m) return;
            int over = -2; foreach (var (box, what) in _spots) if (box.HasPoint(m.Position)) over = what;
            if (over != _over) { _over = over; QueueRedraw(); }
            if (over > -2 && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { GetViewport().SetInputAsHandled(); Pressed(over); }
        }
        public override void _Draw()
        {
            _spots.Clear(); float x0 = Mathf.Max(28, (Size.X - 1240) / 2), x1 = Size.X - x0;
            if (_title == "") { Look.Stripes(this, 0, 0, Size.X); float h = 40; DrawTextureRect(_logo, new Rect2(x0, 34, h * _logo.GetWidth() / _logo.GetHeight(), h), false); }
            else
            {
                DrawRect(new Rect2(0, 0, Size.X, 56), new Color(0.047f, 0.055f, 0.075f, 0.88f)); Look.Stripes(this, 0, 0, Size.X, 0.8f);
                var back = new Rect2(x0, 18, 34, 27); Look.Slant(this, back, _over == -1 ? Look.Gold : new Color(1, 1, 1, 0.12f)); Icons.Draw(this, "back", back.GetCenter(), 17, _over == -1 ? Look.Ink : Look.White); _spots.Add((back, -1));
                Look.Title(this, x0 + 46, 42, _title, 28, Look.White); float x = x1;
                for (int i = _steps.Length - 1; i >= 0; i--)
                {
                    bool here = i == _at, been = i < _at; float w = Look.Wide(Look.Head, _steps[i], 13) + 42; x -= w; var box = new Rect2(x, 20, w - 2, 23); if (been) _spots.Add((box, i));
                    Look.Slant(this, box, here ? Look.Gold : been ? _over == i ? new Color("4a5568") : new Color("2b3342") : new Color(1, 1, 1, 0.07f), 0.35f); Look.Title(this, x + 13, 36, $"{i + 1}  {_steps[i]}", 13, here ? Look.Ink : been ? Look.White : Look.Faint);
                }
            }
            DrawRect(new Rect2(0, Size.Y - 34, Size.X, 34), new Color(0.03f, 0.035f, 0.05f, 0.72f)); Look.Text(this, 0, Size.Y - 13, _version, 12, Look.Faint, HorizontalAlignment.Right, Size.X - 28);
        }
    }
}
