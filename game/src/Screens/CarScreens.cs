using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The cars in the garage, with their figures side by side.</summary>
public partial class CarScreen : MenuScreen
{
    CarSpec[] _specs = []; int _at; float[] _bar = new float[5], _want = new float[5];

    static float Power(CarSpec s) { var p = s.Torque.MaxBy(t => t[0] * t[1])!; return p[0] * p[1] * Mathf.Tau / 60 / 745.7f; }
    static readonly (string icon, string name, string unit, Func<CarSpec, float> value, bool less)[] Figures =
    [
        ("power", "Power", "hp", Power, false), ("torque", "Torque", "Nm", s => s.PeakTorque, false), ("weight", "Weight with crew", "kg", s => s.Mass, true),
        ("ratio", "Power to weight", "hp/t", s => Power(s) / s.Mass * 1000, false), ("revs", "Rev limit", "rpm", s => s.LimiterRpm, false),
    ];

    protected override void Build()
    {
        _specs = [.. Cars.All.Select(c => CarSpec.Parse(c.Data, c.Setups.Contains("tarmac") ? "tarmac" : c.Setups[0]))]; _at = Array.IndexOf(Cars.All, F.Car);
        Add(new CardRow([.. Cars.All.Select(c => c.Name)], _at, Card, i => { _at = i; F.Car = Cars.All[i]; Aim(); Renew(); }, _ => F.Choose(), "{Change} look   {Accept} take it") { Least = 210, Grow = 0.1f, Dim = 0.3f }, () => { float w = Mathf.Min(Wide, 300 * Cars.All.Length); return new(X0 + (Wide - w) / 2, 356, w, 84); });
        Aim(); _want.CopyTo(_bar, 0);
    }
    void Aim() { for (int k = 0; k < Figures.Length; k++) _want[k] = Figures[k].value(_specs[_at]) / _specs.Max(Figures[k].value); }

    static void Card(CardRow c, int i, Rect2 r, float on)
    {
        var car = Cars.All[i]; c.DrawRect(r, new Color(0.055f, 0.065f, 0.09f, 0.94f)); Look.Slant(c, new Rect2(r.Position.X + r.Size.X * 0.5f, r.Position.Y, 34, r.Size.Y), Look.Green with { A = 0.75f }, 0.35f); Look.Slant(c, new Rect2(r.Position.X + r.Size.X * 0.5f + 12, r.Position.Y, 38, r.Size.Y), Look.Red with { A = 0.75f }, 0.35f);
        var p = car.Picture; float h = r.Size.Y * (0.86f + 0.1f * on), w = h * p.GetWidth() / p.GetHeight(); c.DrawTextureRect(p, new Rect2(r.End.X - w - 4, r.Position.Y + (r.Size.Y - h) / 2, w, h), false);
        Look.Title(c, r.Position.X + 14, r.Position.Y + 31, car.Name, 22, Look.White); Look.Text(c, r.Position.X + 14, r.Position.Y + 49, $"{car.Group}, {car.Year}", 12, Look.Soft); Look.Grade(c, r.Position.X + 16, r.Position.Y + 67, 92, car.Grade);
    }

    public override void _Process(double delta)
    {
        base._Process(delta); bool moving = false; for (int k = 0; k < _bar.Length; k++) { if (Mathf.Abs(_bar[k] - _want[k]) > 0.001f) { _bar[k] = Mathf.Lerp(_bar[k], _want[k], 1 - Mathf.Exp((float)delta * -9)); moving = true; } }
        if (moving) QueueRedraw();
    }

    public override void _Draw()
    {
        var car = Cars.All[_at]; var spec = _specs[_at]; float a = Fresh, slide = (1 - a) * 16;
        Look.Blend(this, new Rect2(0, H * 0.6f, W, H * 0.4f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.7f));
        // Left: number plate, name and how it is built.
        float left = Mathf.Clamp(W * 0.26f, 226, 280); var box = new Rect2(X0, 70, left, 268); Look.Board(this, box, 0.8f); float name = X0 + 14; if (car.Number != "") { Look.Plate(this, new Rect2(X0 + 14 - slide, 86, 84, 66), car.Number); name += 96; }
        Look.Text(this, name, 104, car.Maker.ToUpperInvariant(), 12, Look.Gold); Look.Title(this, name, 130, car.Name, 26, Look.White with { A = a }); Look.Text(this, name, 149, $"{car.Group}, {car.Year}", 12, Look.Soft);
        string full = spec.Name.Replace(car.Maker + " ", ""); Look.Text(this, X0 + 14, 174, full, Look.Fit(Look.Body, full, 13, left - 28), Look.White); Look.Grade(this, X0 + 14, 193, left - 28, car.Grade, "Difficulty", a);
        Chassis(new Rect2(X0 + 22, 220, 62, 108), spec); float x = X0 + 104; Look.Title(this, x, 230, spec.AllWheelDrive ? "ALL-WHEEL DRIVE" : spec.FrontWheelDrive ? "FRONT-WHEEL DRIVE" : "REAR-WHEEL DRIVE", Look.Fit(Look.Head, "FRONT-WHEEL DRIVE", 14, left - 112), Look.White);
        Look.Text(this, x, 244, spec.DrivesFront || spec.Rear!.Solid ? "engine in front" : "engine in the middle", 11, Look.Soft); Gate(new Rect2(x + 4, 262, 74, 48), car); Look.Text(this, x, 331, $"{spec.Gears.Length} gears{(car.Sequential ? ", sequential" : "")}", 11, Look.Soft);
        if (spec.Turbo) { Icons.Draw(this, "turbo", new(X0 + left - 26, 276), 26, Look.Gold); Look.Text(this, X0 + left - 52, 302, "turbo", 11, Look.Soft, HorizontalAlignment.Center, 52); }

        // Right: figures against the other cars.
        float side = Mathf.Clamp(W * 0.29f, 246, 320); box = new Rect2(X1 - side, 70, side, 268); Look.Board(this, box, 0.8f); float y = 90, bx = box.Position.X + 14, wide = side - 28;
        for (int k = 0; k < Figures.Length; k++)
        {
            var f = Figures[k]; Icons.Draw(this, f.icon, new(bx + 9, y + 5), 18, Look.Gold); Look.Text(this, bx + 26, y + 10, f.name, 12, Look.Soft); Look.Title(this, bx, y + 11, $"{f.value(spec):N0} {f.unit}", 14, Look.White, HorizontalAlignment.Right, wide);
            var bar = new Rect2(bx, y + 20, wide, 7); DrawRect(bar, new Color(1, 1, 1, 0.12f)); Look.Slant(this, new Rect2(bx, y + 20, wide * _bar[k], 7), Look.Gold, 0.5f);
            for (int o = 0; o < _specs.Length; o++) if (o != _at) DrawRect(new Rect2(bx + wide * f.value(_specs[o]) / _specs.Max(f.value) - 2, y + 17, 2, 13), Look.White);
            y += 45;
        }
        string marks = $"white marks: {string.Join(", ", Cars.All.Where(c => c != car).Select(c => c.Name))}"; Look.Text(this, bx, 330, marks, Look.Fit(Look.Body, marks, 11, wide), Look.Faint);
    }

    /// <summary>The car from above without its body: driven wheels in gold, engine and shafts where they are.</summary>
    void Chassis(Rect2 r, CarSpec s)
    {
        float cx = r.Position.X + r.Size.X / 2, front = r.Position.Y + 24, rear = r.End.Y - 24; bool all = s.AllWheelDrive, ahead = s.DrivesFront, behind = !s.FrontWheelDrive; Color driven = Look.Gold, idle = new(1, 1, 1, 0.35f), body = new(1, 1, 1, 0.10f);
        DrawColoredPolygon([new(cx - 17, r.Position.Y), new(cx + 17, r.Position.Y), new(cx + 25, front), new(cx + 25, rear), new(cx + 20, r.End.Y), new(cx - 20, r.End.Y), new(cx - 25, rear), new(cx - 25, front)], body);
        DrawLine(new(cx - 27, front), new(cx + 27, front), ahead ? driven : idle, 2.5f); DrawLine(new(cx - 27, rear), new(cx + 27, rear), behind ? driven : idle, 2.5f); if (all) DrawLine(new(cx, front), new(cx, rear), driven, 2.5f);
        foreach (float side in new[] { -1f, 1f }) { DrawRect(new Rect2(cx + side * 28 - 5, front - 13, 10, 26), ahead ? driven : idle); DrawRect(new Rect2(cx + side * 28 - 5, rear - 13, 10, 26), behind ? driven : idle); }
        bool long_ = s.Rear!.Solid; if (long_) DrawLine(new(cx, front), new(cx, rear), driven, 2.5f); float e = ahead ? front - 9 : long_ ? front + 6 : rear - 26; DrawRect(new Rect2(cx - 13, e - 9, 26, 18), Look.Red); for (int i = 0; i < 3; i++) DrawCircle(new(cx - 7 + i * 7, e), 2, Look.Cream, true, -1, true);
    }

    /// <summary>The pattern of the gear lever.</summary>
    void Gate(Rect2 r, CarInfo car)
    {
        if (car.Sequential)
        {
            // One slot: pull for the next gear, push for the one below.
            float cx = r.Position.X + 10, top = r.Position.Y, low = r.End.Y; DrawLine(new(cx, top), new(cx, low), Look.Soft, 2);
            foreach (var (y, sign, what) in new[] { (top, "-", "push"), (low, "+", "pull") }) { DrawCircle(new(cx, y), 8, new Color("1a1e27"), true, -1, true); Look.Title(this, cx - 10, y + 4.5f, sign, 14, Look.White, HorizontalAlignment.Center, 20); Look.Text(this, cx + 15, y + 4, what, 11, Look.Soft); }
            DrawCircle(new(cx, (top + low) / 2), 3.5f, Look.Gold, true, -1, true); return;
        }
        int lo = car.Gate.Values.Min(g => g.x), hi = car.Gate.Values.Max(g => g.x); Vector2 P(int x, int z) => new(r.Position.X + r.Size.X * (x - lo) / (hi - lo), r.Position.Y + r.Size.Y * (z + 1) / 2f);
        DrawLine(P(lo, 0), P(hi, 0), Look.Soft, 2); foreach (var (x, z) in car.Gate.Values) DrawLine(P(x, 0), P(x, z), Look.Soft, 2);
        foreach (var (gear, (x, z)) in car.Gate) { DrawCircle(P(x, z), 8, new Color("1a1e27"), true, -1, true); Look.Title(this, P(x, z).X - 10, P(x, z).Y + 4.5f, gear < 0 ? "R" : $"{gear}", 12, gear < 0 ? Look.Bad : Look.White, HorizontalAlignment.Center, 20); }
    }
}

/// <summary>Tyres, start time and ghost, beside a time card with everything that is chosen.</summary>
public partial class ReadyScreen : MenuScreen
{
    Result? _best; string _suited = "";
    float CardWide => Mathf.Clamp(Wide * 0.40f, 312, 430);
    float Rx => X0 + CardWide + 18;
    float Rw => X1 - Rx;

    protected override void Build()
    {
        bool rally = F.Mode == Mode.Rally, free = F.Mode == Mode.Free; var stage = Stages.Find(F.Track); var setups = F.Car.Setups; _suited = F.Suited; _best = free ? null : rally ? Boards.Rally().List.FirstOrDefault() : Boards.Stage(F.Track).List.FirstOrDefault();
        F.Back0.Show(rally ? Stages.All[0] : stage);
        Add(new CardRow([.. setups.Select(s => s.Capitalize())], Array.IndexOf(setups, F.Tyres), (c, i, r, on) => Tyre(c, setups[i], r, on), i => { F.Tyres = setups[i]; Renew(); }, _ => { }, "{Change} change tyres") { Setting = true, Grow = 0.12f, Dim = 0.3f }, () => new(Rx, 70, Rw, free ? 108 : 92));
        Add(new SkyRow(rally ? Stages.All[0].Sky : stage.Sky, F.Settings.Hour < 0 ? 0 : 1 + Mathf.RoundToInt(F.Settings.Hour * 2) % 48, () => F.Settings.StartHour, i => { F.Settings.Hour = i == 0 ? Settings.Clock : (i - 1) / 2f; Renew(); }, rally ? [.. Stages.All.Select((_, i) => i * Rally.Apart)] : null), () => new(Rx, free ? 192 : 172, Rw, free ? 136 : 118));
        if (!free) Add(new ChoiceRow("Ghost", Menu.GhostNames, F.Settings.Ghost, i => { F.Settings.Ghost = i; Renew(); }, 90), () => new(Rx, 302, Rw, 34));
        Add(new BigRow("Start", "flag", () => F.Go(F.Choice), "{Accept} start the engine"), () => new(Rx, 352, Rw, 86));
    }

    void Tyre(CardRow c, string setup, Rect2 r, float on)
    {
        c.DrawRect(r, new Color(0.075f, 0.085f, 0.11f, 0.95f)); if (on > 0) Look.Blend(c, r, Look.Gold with { A = 0.18f * on }, Look.Gold with { A = 0.03f * on }, false); bool suits = setup == _suited;
        float mid = r.Position.Y + r.Size.Y / 2; Icons.Draw(c, setup, new(r.Position.X + 40, mid), r.Size.Y * 0.68f, Look.White.Lerp(Look.Gold, on)); float x = r.Position.X + 78, wide = r.End.X - x - 8;
        Look.Title(c, x, mid - 8, setup.Capitalize(), 20, Look.White); Look.Text(c, x, mid + 9, setup == "tarmac" ? "wide and low, for dry roads" : "narrow, soft springs", 11, Look.Soft, HorizontalAlignment.Left, wide);
        if (suits) { Icons.Draw(c, "help", new(x + 7, mid + 24), 14, Look.Good); Look.Text(c, x + 19, mid + 28, F.Mode == Mode.Rally ? "suits this rally" : "suits this stage", 11, Look.Good, HorizontalAlignment.Left, wide); }
    }

    public override void _Draw()
    {
        bool rally = F.Mode == Mode.Rally; var stage = Stages.Find(F.Track); float x = X0, y = 70, w = CardWide; var card = new Rect2(x, y, w, 368); Color print = Look.Print, pale = new(print, 0.62f), rule = new(print, 0.28f);
        DrawRect(new Rect2(card.Position + new Vector2(4, 5), card.Size), new Color(0, 0, 0, 0.45f)); DrawRect(card, Look.Cream); Look.Stripes(this, x, y, w, 0.7f);
        Look.Title(this, x + 16, y + 34, "TABELLA DI MARCIA", 18, print); Look.Text(this, x, y + 32, rally ? "Rally" : F.Mode == Mode.Free ? "Free drive" : "Time trial", 13, pale, HorizontalAlignment.Right, w - 16); DrawRect(new Rect2(x + 16, y + 42, w - 32, 1.5f), print);
        void Cell(float cx, float cy, float cw, string head, string value, int size = 17) { Look.Text(this, cx, cy, head, 10, pale); Look.Title(this, cx, cy + 5 + size * 0.75f, value, Look.Fit(Look.Head, value, size, cw), print); }
        float hour = F.Settings.StartHour, ly = y + 52;
        if (rally)
        {
            Look.Text(this, x + 16, ly + 8, "Stage", 10, pale); Look.Text(this, x, ly + 8, "km", 10, pale, HorizontalAlignment.Right, w - 124); Look.Text(this, x, ly + 8, "Start", 10, pale, HorizontalAlignment.Right, w - 40); ly += 14;
            float row = Mathf.Min(33, 132f / Stages.All.Length), sign = Mathf.Min(26, row - 6);
            foreach (var (s, i) in Stages.All.Select((s, i) => (s, i)))
            {
                float at = Rally.HourOf(hour, i); Look.Sign(this, new Rect2(x + 16, ly, 40, sign), s.Number); Look.Title(this, x + 64, ly + sign / 2 + 5, s.Name, Look.Fit(Look.Head, s.Name, 15, w - 218), print);
                Look.Text(this, x, ly + sign / 2 + 4, $"{s.Route!.Length / 1000:F1}", 13, print, HorizontalAlignment.Right, w - 124); Look.Title(this, x, ly + sign / 2 + 5, Daylight.Clock(at), 17, print, HorizontalAlignment.Right, w - 40); Icons.Draw(this, SkyRow.Light(s.Sky, at).icon, new(x + w - 25, ly + sign / 2), 15, Look.Red);
                ly += row; DrawRect(new Rect2(x + 16, ly - 3.5f, w - 32, 1), rule);
            }
        }
        else
        {
            var art = StageArt.Of(stage); Look.Sign(this, new Rect2(x + 16, ly + 4, 74, 46), stage.Number); Look.Title(this, x + 102, ly + 26, stage.Name, Look.Fit(Look.Head, stage.Name, 24, w - 118), print);
            Look.Text(this, x + 102, ly + 44, $"{art.Length:F1} km, {(art.Loop ? "tarmac and gravel" : art.Surface)}", 12, pale); ly += 62; DrawRect(new Rect2(x + 16, ly, w - 32, 1), rule);
            var light = SkyRow.Light(stage.Sky, hour); Cell(x + 16, ly + 14, 90, "Start", Daylight.Clock(hour), 24); Icons.Draw(this, light.icon, new(x + 100, ly + 27), 20, Look.Red); Look.Text(this, x + 114, ly + 31, light.word, 12, pale);
            var sky = stage.Sky; static string T(float? h) => h is { } t ? Daylight.Clock(t) : "none"; Look.Text(this, x, ly + 18, $"sun {T(sky.Sunrise)} to {T(sky.Sunset)}", 11, pale, HorizontalAlignment.Right, w - 16); Look.Text(this, x, ly + 33, sky.MoonName, 11, pale, HorizontalAlignment.Right, w - 16);
            ly += 46; DrawRect(new Rect2(x + 16, ly, w - 32, 1), rule); ly += 4;
        }
        // The car, on its tyres.
        float foot = card.End.Y - 58; var p = F.Car.Picture; float k = Mathf.Min(Mathf.Min(foot - ly - 6, 108) * p.GetWidth() / p.GetHeight(), w - 124), h = k * p.GetHeight() / p.GetWidth(); DrawTextureRect(p, new Rect2(x + w - k - 6, ly + (foot - ly - h) / 2, k, h), false);
        float named = ly + 46; if (F.Car.Number != "") { Look.Plate(this, new Rect2(x + 16, ly + 8, 58, 44), F.Car.Number); named += 28; }
        Look.Title(this, x + 16, named, F.Car.Name, 20, print); Icons.Draw(this, F.Tyres, new(x + 24, named + 14), 15, pale); Look.Text(this, x + 36, named + 18, $"{F.Tyres} tyres", 12, pale);
        DrawRect(new Rect2(x + 16, foot, w - 32, 1.5f), print);
        if (F.Mode == Mode.Free) { Icons.Draw(this, "free", new(x + 30, foot + 28), 26, print); Look.Text(this, x + 52, foot + 32, "No clock, no ghost, no pace notes", 13, print); }
        else { Cell(x + 16, foot + 17, 130, rally ? "Best total" : "Time to beat", _best != null ? StageRun.Format(_best.Time) : "none yet", 22); if (_best != null) Look.Text(this, x, foot + 35, $"{Cars.Of(_best).Name}, {_best.Date:d MMM yyyy}", 12, pale, HorizontalAlignment.Right, w - 16); }
    }
}

/// <summary>The leaderboards: a tab for each stage and the rally.</summary>
public partial class BoardScreen : MenuScreen
{
    int _at; float Side => Mathf.Clamp(W * 0.25f, 210, 300);
    protected override void Build()
    {
        _at = F.Mode == Mode.Rally ? Stages.All.Length : Math.Max(0, Array.FindIndex(Stages.All, s => s.Id == F.Track)); string[] names = [.. Stages.All.Select(s => s.Title), "Rally"];
        Add(new CardRow(names, _at, Tab, i => { _at = i; Fill(); Renew(); }, i => { if (i < Stages.All.Length) { F.PickStage(Stages.All[i].Id); F.Enter(Mode.Trial); } else F.Enter(Mode.Rally); }, "{Change} choose   {Accept} drive it") { Least = 150, Grow = 0.1f, Dim = 0.3f }, () => new(X0, 68, Wide, 44));
        Put(F.BoardCard, () => new(X0, 122, Wide - Side - 14, 316)); Fill();
    }
    void Fill()
    {
        if (_at < Stages.All.Length) { var s = Stages.All[_at]; F.Back0.Show(s); F.BoardCard.Show(s.Name, $"{s.Route!.Length / 1000:F1} km, {s.Route.File.Surface}", Boards.Stage(s.Id).List); }
        else F.BoardCard.Show("Rally", $"all {Stages.All.Length} stages, total time", Boards.Rally().List);
    }
    void Tab(CardRow c, int i, Rect2 r, float on)
    {
        c.DrawRect(r, new Color(0.055f, 0.065f, 0.09f, 0.94f)); bool stage = i < Stages.All.Length; string name = stage ? Stages.All[i].Name : "Rally"; float x = r.Position.X + 8;
        if (stage) { Look.Sign(c, new Rect2(x, r.Position.Y + 9, 40, 25), Stages.All[i].Number); x += 48; } else { Icons.Draw(c, "rally", new(x + 14, r.Position.Y + 21), 24, Look.Gold); x += 34; }
        Look.Title(c, x, r.Position.Y + 28, name, Look.Fit(Look.Head, name, 16, r.End.X - x - 6), Look.White);
    }
    public override void _ExitTree() { if (F.BoardCard.GetParent() == this) RemoveChild(F.BoardCard); }

    public override void _Draw()
    {
        var box = new Rect2(X1 - Side, 122, Side, 316); Look.Board(this, box, 0.84f); float x = box.Position.X, a = Fresh;
        if (_at == Stages.All.Length)
        {
            // A rally is its stages, one below the other.
            float ry = 134, row = Mathf.Min(72, 274f / Stages.All.Length); foreach (var s in Stages.All) { var art = StageArt.Of(s); Look.Sign(this, new Rect2(x + 12, ry, 44, 28), s.Number); Look.Title(this, x + 64, ry + 13, s.Name, Look.Fit(Look.Head, s.Name, 14, Side - 76), Look.White); Look.Text(this, x + 64, ry + 27, $"{art.Length:F1} km, {art.Bends} bends", 11, Look.Soft); art.Profile(this, new Rect2(x + 12, ry + 31, Side - 24, Mathf.Min(24, row - 37))); ry += row; }
            Look.Fact(this, x + 12, 418, "length", $"{Stages.All.Sum(s => s.Route!.Length) / 1000:F1} km", "in all"); return;
        }
        var stage = Stages.All[_at]; var road = StageArt.Of(stage); if (stage.Photos.Length > 0) Look.Cover(this, stage.Photos[0], new Rect2(x + 3, 126, Side - 6, 104), new Color(1, 1, 1, a), 0.55f);
        road.Map(this, new Rect2(x + 16, 246, Side * 0.42f, 130), 2.2f); float y = 252, fx = x + Side * 0.42f + 34; foreach (var (icon, value, name) in new[] { ("length", $"{road.Length:F1} km", "long"), ("bends", $"{road.Bends}", "bends"), ("climb", $"{road.Climb:F0} m", "climbed"), ("width", $"{road.Width:F1} m", "wide") }) { Look.Fact(this, fx, y, icon, value, name, 20); y += 33; }
        road.Profile(this, new Rect2(x + 14, 390, Side - 28, 38));
    }
}
