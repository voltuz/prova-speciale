using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// The showroom: walk round a car, sit in it, start and rev its engine, read about it. Nothing here changes what the player has chosen
/// to drive, except "Drive it".
/// </summary>
public partial class ShowroomScreen : MenuScreen
{
    /// <summary>The player went on with "Drive it" and comes back: everything as it was, on that card.</summary>
    public bool Returning;
    static readonly string[] Pages = ["Story", "Wins", "Machine", "You", "Hide"];
    static readonly (string name, string icon)[] Doing = [("Engine", "power"), ("Lights", "lamp_full"), ("View", "picture"), ("Tyres", "wrench"), ("Drive it", "flag")];
    CardRow _cars = null!, _pages = null!, _does = null!; Gauge _gauge = null!; int _at, _page; bool _held;
    (StageInfo stage, Result? best, int place)[] _times = []; CarSpec _spec = null!;
    float Panel => Mathf.Clamp(W * 0.37f, 306, 440);
    bool Reading => _page < Pages.Length - 1 && !F.Room.Inside;

    protected override void Build()
    {
        _at = Array.IndexOf(Cars.All, F.Car); int look = Returning ? F.Left.look : 0; _page = Returning ? F.Left.page : 0;
        _cars = Add(new CardRow([.. Cars.All.Select(c => c.Name)], _at, CarCard, Take, _ => { }, "{Change} another car") { Grow = 0.12f, Dim = 0.35f, Least = 90, Gap = 8 }, () => new(X0 + Panel + 16, 66, Wide - Panel - 16, 46));
        _pages = Add(new CardRow(Pages, _page, PageTab, i => { _page = i; Lay(); }, i => { }, "{Change} turn the page") { Grow = 0, Dim = 0, Least = 40, Gap = 4 }, () => new(X0, 66, Panel, 26));
        _does = Add(new CardRow([.. Doing.Select(d => d.name)], Returning ? Doing.Length - 1 : 0, Tile, null, Do, "{Accept} select") { Grow = 0.06f, Dim = 0.15f, Gap = 10, Least = 120, Quiet = true }, () => F.Room.Inside ? new(X0, 408, Wide, 32) : new(X0, 376, Wide, 62)); // low when seated, so that the dials stay in view
        Rows.Remove(_pages); Rows.Insert(0, _pages); // from top to bottom, as seen from the left
        First = 2; Put(_gauge = new Gauge { Room = F.Room }, () => new(Reading ? X0 + Panel + 16 + (Wide - Panel - 16) / 2 - 140 : W / 2 - 140, 316, 280, 52));
        F.Room.LookFrom(look); Learn(); F.Room.LookFrom(look); Lay();
    }
    void Learn()
    {
        _spec = CarSpec.Parse(F.Car.Data, F.Tyres); _times = [.. Stages.All.Select(s => { var list = Boards.Stage(s.Id).List; int i = list.ToList().FindIndex(r => Cars.Of(r) == F.Car); return (s, i < 0 ? null : list[i], i + 1); })];
        F.Room.Wake(F.Settings);
    }
    void Lay() { F.Room.Aside = Reading ? (X0 + Panel) / Mathf.Max(W, 1) : 0; Arrange(); Renew(); }
    void Take(int i) { _at = i; F.Car = Cars.All[i]; int look = F.Room.Look; Learn(); F.Room.LookFrom(look); Lay(); }
    public override void Turn(int by) => _cars.Choose(Mathf.PosMod(_at + by, Cars.All.Length));

    void Do(int i)
    {
        if (F.Room.Alive is not { } car) return;
        switch (i)
        {
            case 0: car.Key(); break;
            case 1: car.Lamps = (car.Lamps + 1) % 3; break;
            case 2: F.Room.LookFrom(F.Room.Look + 1); Lay(); break; // the row makes room for the cabin
            case 3: var setups = F.Car.Setups; F.Tyres = setups[(Array.IndexOf(setups, F.Tyres) + 1) % setups.Length]; int look = F.Room.Look; Learn(); F.Room.LookFrom(look); break;
            default: F.Left = (_page, F.Room.Look); F.DriveThis(); return;
        }
        _does.QueueRedraw();
    }

    string Says(int i) => F.Room.Alive is not { } car ? "" : i switch
    {
        0 => car.State is ShowCar.Run.Off or ShowCar.Run.Dying ? "Start engine" : "Stop engine", 1 => car.Lamps switch { 0 => "Lights off", 1 => "Dipped", _ => "Full beam" },
        2 => Showroom.Spots[F.Room.Look].Name, 3 => $"{F.Tyres.Capitalize()} tyres", _ => "Drive it",
    };
    void Tile(CardRow c, int i, Rect2 r, float on)
    {
        c.DrawRect(r, Look.Panel.Lerp(new Color("1c2230"), on) with { A = 0.9f }); if (on > 0) { Look.Blend(c, r, Look.Gold with { A = 0.02f * on }, Look.Gold with { A = 0.22f * on }); c.DrawRect(new Rect2(r.Position.X, r.End.Y - 3, r.Size.X, 3), Look.Gold with { A = on }); }
        string icon = i == 1 ? F.Room.Alive?.Lamps switch { 1 => "lamp_dipped", 2 => "lamp_full", _ => "lamp_off" } : i == 3 ? F.Tyres : Doing[i].icon; bool runs = i == 0 && F.Room.Alive is { State: ShowCar.Run.Running or ShowCar.Run.Cranking }; float mid = r.Position.Y + r.Size.Y / 2;
        Icons.Draw(c, icon, new(r.Position.X + 25, mid), Mathf.Min(24, r.Size.Y - 8), runs ? Look.Good : Look.White.Lerp(Look.Gold, on)); string text = Says(i); Look.Title(c, r.Position.X + 46, mid + 6, text, Look.Fit(Look.Head, text, 16, r.Size.X - 52), Look.White);
    }
    static void CarCard(CardRow c, int i, Rect2 r, float on)
    {
        var car = Cars.All[i]; c.DrawRect(r, new Color(0.055f, 0.065f, 0.09f, 0.88f)); if (on > 0) { Look.Blend(c, r, Look.Gold with { A = 0 }, Look.Gold with { A = 0.2f * on }); c.DrawRect(new Rect2(r.Position, new(r.Size.X, 3)), Look.Gold with { A = on }); }
        var p = car.Picture; float w = Mathf.Min(r.Size.X * 0.5f, 34f * p.GetWidth() / p.GetHeight()), h = w * p.GetHeight() / p.GetWidth(); c.DrawTextureRect(p, new Rect2(r.End.X - w - 4, r.Position.Y + 24 - h / 2, w, h), false);
        Look.Title(c, r.Position.X + 9, r.Position.Y + 23, car.Name, Look.Fit(Look.Head, car.Name, 16, r.Size.X - w - 16), Look.White); Look.Text(c, r.Position.X + 9, r.Position.Y + 38, $"{car.Year}", 11, Look.Soft);
    }
    void PageTab(CardRow c, int i, Rect2 r, float on)
    {
        bool here = i == _page; c.DrawRect(r, here ? _pages.HasFocus() ? Look.Gold : new Color("2a2f3a") : new Color(0.055f, 0.065f, 0.09f, 0.9f));
        Look.Text(c, r.Position.X, r.Position.Y + 18, Pages[i], 12, here && _pages.HasFocus() ? Look.Ink : here ? Look.Gold : Look.Soft, HorizontalAlignment.Center, r.Size.X);
    }

    public override void _Process(double delta)
    {
        base._Process(delta); if (!F.Visible || F.Room.Alive is not { } car) return;
        float dt = (float)delta, gas = Mathf.Max(Controls.Rev(F.Settings), _held ? 1 : 0); car.Throttle = gas;
        F.Room.Turn((Stick("Look right") - Stick("Look left")) * 130 * dt, (Stick("Look up") - Stick("Look down")) * 60 * dt);
        if (_says != Says(0) + Says(1)) { _says = Says(0) + Says(1); _does.QueueRedraw(); } // the engine changes by itself, too
    }
    string _says = "";
    float Stick(string action) { float best = 0; foreach (var b in F.Settings.Bindings[action]) best = Mathf.Max(best, b.Kind == BindKind.Axis ? Mathf.Clamp((b.Read() - 0.12f) / 0.85f, 0, 1) : b.Read()); return best; }

    /// <summary>The mouse: drag to turn the car, the wheel to come closer, the right button is the throttle.</summary>
    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree()) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right } gas) _held = gas.Pressed;
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel) F.Room.Zoom(wheel.ButtonIndex == MouseButton.WheelUp ? 0.93f : 1.07f);
        else if (e is InputEventMouseMotion m && m.ButtonMask.HasFlag(MouseButtonMask.Left)) F.Room.Turn(m.Relative.X * 0.35f, m.Relative.Y * 0.2f);
    }
    public override void _ExitTree() { F.Room.Aside = 0; F.Room.Wake(null); }

    public override void _Draw()
    {
        if (!Reading) return;
        var car = F.Car; var told = CarStory.Of(car); float x = X0 + 14, wide = Panel - 28, a = Fresh; Color ink = Look.White with { A = a }, soft = new(1, 1, 1, 0.80f * a);
        Look.Board(this, new Rect2(X0, 96, Panel, 270), 0.88f); Look.Text(this, x, 116, $"{car.Maker.ToUpperInvariant()}, {car.Group.ToUpperInvariant()}, {car.Year}", 11, Look.Gold with { A = a });
        string head = _page switch { 0 => told.Line, 1 => told.Tally, 2 => _spec.Name.Replace(car.Maker + " ", ""), _ => $"You and the {car.Name}" }; Look.Title(this, x, 137, head, Look.Fit(Look.Head, head, 20, wide), ink); float y = 158;
        switch (_page)
        {
            case 0:
                // As large as the story allows.
                int size = 14; float Tall(int s) => told.Story.Sum(t => Look.Body.GetMultilineStringSize(t, HorizontalAlignment.Left, wide, s).Y + 6); while (size > 10 && Tall(size) > 212) size--;
                foreach (string t in told.Story) y += Look.Lines(this, x, y, t, size, soft, wide) + 6;
                break;
            case 1:
                foreach (var (year, what, who) in told.Wins)
                {
                    Look.Slant(this, new Rect2(x, y - 6, 46, 20), new Color(1, 1, 1, 0.10f * a)); Look.Title(this, x, y + 9, year, 13, Look.Gold with { A = a }, HorizontalAlignment.Center, 46);
                    Look.Text(this, x + 56, y + 4, what, Look.Fit(Look.Body, what, 13, wide - 58), ink); Look.Text(this, x + 56, y + 19, who, 11, Look.Soft with { A = 0.66f * a }); y += 39;
                }
                break;
            case 2:
                var best = _spec.Torque.MaxBy(t => t[0] * t[1])!; float hp = best[0] * best[1] * Mathf.Tau / 60 / 745.7f, half = wide / 2; y = 164;
                foreach (var ((icon, value, name), k) in new[] { ("power", $"{hp:F0} hp", $"at {best[0]:N0} rpm"), ("torque", $"{_spec.PeakTorque:F0} Nm", "torque"), ("weight", $"{_spec.Mass:N0} kg", "with crew"), ("gearbox", $"{_spec.Gears.Length} gears", car.Sequential ? "sequential" : car.Gate[1].x < car.Gate[2].x ? "first left and back" : "H pattern") }.Select((f, k) => (f, k)))
                    Look.Fact(this, x + k % 2 * half, y + k / 2 * 34, icon, value, name, 22);
                y = 236; foreach (var (name, text) in new[] { ("ENGINE", told.Engine), ("DRIVE", told.Drive), ("LISTEN", told.Listen) }) { Look.Text(this, x, y, name, 10, Look.Gold with { A = a }); y += 14; y += Look.Lines(this, x, y, text, 12, soft, wide) + 5; }
                break;
            default:
                if (_times.All(t => t.best == null)) { Look.Lines(this, x, y + 6, $"You have not finished a stage in the {car.Name} yet. \"Drive it\" below takes you there.", 13, soft, wide); break; }
                float row = Mathf.Min(52, 206f / _times.Length);
                foreach (var (stage, time, place) in _times)
                {
                    Look.Sign(this, new Rect2(x, y - 6, 48, 31), stage.Number); Look.Text(this, x + 60, y + 4, stage.Name, 12, soft); Look.Title(this, x + 60, y + 24, time != null ? StageRun.Format(time.Time) : "no time yet", 18, time != null ? ink : Look.Faint);
                    if (time != null) { Look.Title(this, x, y + 14, place == 1 ? "YOUR FASTEST" : $"no. {place}", 12, place == 1 ? Look.Gold with { A = a } : Look.Soft, HorizontalAlignment.Right, wide); Look.Text(this, x, y + 27, $"{time.Date:d MMM yy}", 10, Look.Faint, HorizontalAlignment.Right, wide); } y += row;
                }
                break;
        }
    }

    /// <summary>Revs, and boost if there is a turbo, while the engine turns. Seen from inside, the car has its own.</summary>
    sealed partial class Gauge : Control
    {
        public Showroom Room = null!; float _shown;
        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
        public override void _Process(double delta)
        {
            bool on = Room.Alive is { State: not ShowCar.Run.Off } && !Room.Inside; float was = _shown; _shown = Mathf.MoveToward(_shown, on ? 1 : 0, (float)delta * 5); if (_shown > 0 || was > 0) QueueRedraw();
        }
        public override void _Draw()
        {
            if (_shown <= 0 || Room.Alive is not { } car) return;
            float a = _shown, top = Mathf.Ceil(car.Sim.Spec.LimiterRpm / 1000 + 0.4f) * 1000, limit = car.Sim.Spec.LimiterRpm, w = Size.X - 24; Look.Board(this, new Rect2(Vector2.Zero, Size), 0.78f * a); Look.Digits(this, 82, 30, $"{Mathf.RoundToInt(car.Rpm / 50) * 50}", 24, Look.White with { A = a }); Look.Text(this, 88, 29, "rpm", 12, Look.Soft with { A = 0.7f * a });
            if (car.Sim.Spec.Turbo) { Icons.Draw(this, "turbo", new(Size.X - 88, 21), 18, Look.Gold with { A = a }); Look.Title(this, 0, 28, $"{car.Sim.Boost * car.Sim.Spec.BoostBar:F1} bar", 15, Look.White with { A = a }, HorizontalAlignment.Right, Size.X - 14); }
            var bar = new Rect2(12, 38, w, 8); DrawRect(bar, new Color(1, 1, 1, 0.13f * a)); DrawRect(new Rect2(12 + w * limit / top, 38, w * (1 - limit / top), 8), Look.Red with { A = 0.7f * a }); DrawRect(new Rect2(12, 38, w * Mathf.Clamp(car.Rpm / top, 0, 1), 8), (car.Rpm > limit * 0.95f ? Look.Bad : Look.Gold) with { A = a });
            for (int k = 1; k * 1000 < top; k++) DrawRect(new Rect2(12 + w * k * 1000 / top, 38, 1, 8), new Color(0, 0, 0, 0.5f * a));
        }
    }
}
