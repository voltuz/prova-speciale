using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The first screen: the three ways to drive as pictures, and below them the showroom, settings and the way out.</summary>
public partial class HomeScreen : MenuScreen
{
    /// <summary>The screen the player comes back from.</summary>
    public FrontEnd.Screen From;
    static readonly (Mode mode, string icon, string about)[] Modes = [(Mode.Trial, "trial", "One stage against the clock"), (Mode.Rally, "rally", "Every stage in a row"), (Mode.Free, "free", "No clock, no rush")];
    static readonly (string name, string icon)[] Tiles = [("Showroom", "car"), ("Settings", "settings"), ("Quit", "quit")];
    float BoardWide => Mathf.Clamp(W * 0.27f, 236, 300);
    (StageInfo stage, Result? best)[] _best = [];

    protected override void Build()
    {
        _best = [.. Stages.All.Select(s => (s, Boards.Stage(s.Id).List.FirstOrDefault()))];
        Add(new CardRow([.. Modes.Select(m => FrontEnd.ModeName(m.mode))], Array.FindIndex(Modes, m => m.mode == F.Mode), Card, null, i => F.Enter(Modes[i].mode)) { Grow = 0.22f, Dim = 0.4f, Gap = 12, Quiet = true }, () => new(X0, 230, Wide, 128));
        Add(new CardRow([.. Tiles.Select(t => t.name)], 0, Tile, null, i => { switch (i) { case 0: F.Open(FrontEnd.Screen.Showroom); break; case 1: F.OpenSettings(); break; default: F.Quit(); break; } }) { Dim = 0.2f, Grow = 0.08f, Gap = 12, Quiet = true }, () => new(X0, 370, Wide, 70));
        First = From == FrontEnd.Screen.Showroom ? 1 : 0;
        Tell();
    }

    bool _told;
    /// <summary>A newer version was found, perhaps while this screen was already up. What has the focus keeps it.</summary>
    void Tell()
    {
        if (_told || Updater.Shared.Now is not { Step: Updater.Step.Available or Updater.Step.Loading or Updater.Step.Ready, Found: { } found }) return;
        _told = true; var sign = Add(new UpdateSign(found.Name, F.OpenUpdates), () => new(X0, 180, 236, 28)); Rows.Remove(sign); Rows.Insert(0, sign); First++;
    }
    public override void _Process(double delta) { base._Process(delta); if (!_told && F.Visible) { Tell(); if (_told) { Arrange(); F.Remember(Rows[0]); } } }

    static void Card(CardRow c, int i, Rect2 r, float on)
    {
        var (mode, icon, about) = Modes[i]; var photo = mode switch { Mode.Trial => Stages.All[0].Photos.ElementAtOrDefault(1), Mode.Rally => Stages.All[^1].Photos.FirstOrDefault(), _ => Stages.All[1].Photos.FirstOrDefault() };
        c.DrawRect(r, Look.Ink); if (photo != null) Look.Cover(c, photo, r, Look.White, 0.6f, 1 + 0.04f * on); Look.Blend(c, r, new Color(0.02f, 0.025f, 0.04f, 0.9f), new Color(0.02f, 0.025f, 0.04f, 0.05f), false); Look.Blend(c, new Rect2(r.Position.X, r.Position.Y + r.Size.Y * 0.4f, r.Size.X, r.Size.Y * 0.6f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.7f));
        Look.Slant(c, new Rect2(r.Position.X + 12, r.Position.Y + 12, 58, 42), Look.Gold.Lerp(new Color("20242e"), 1 - on)); Icons.Draw(c, icon, new(r.Position.X + 41, r.Position.Y + 33), 29, Look.White.Lerp(Look.Ink, on));
        string name = FrontEnd.ModeName(mode).ToUpperInvariant(); Look.Title(c, r.Position.X + 16, r.End.Y - 31, name, Look.Fit(Look.Head, name, 28, r.Size.X - 32), Look.White); Look.Text(c, r.Position.X + 17, r.End.Y - 13, about, 12, Look.White with { A = 0.82f }, HorizontalAlignment.Left, r.Size.X - 30);
    }

    static void Tile(CardRow c, int i, Rect2 r, float on)
    {
        var (name, icon) = Tiles[i]; c.DrawRect(r, Look.Panel.Lerp(new Color("1c2230"), on)); if (on > 0) Look.Blend(c, r, Look.Gold with { A = 0.02f * on }, Look.Gold with { A = 0.22f * on });
        float mid = r.Position.Y + r.Size.Y / 2; Icons.Draw(c, icon, new(r.Position.X + 38, mid), 32 + 4 * on, Look.White.Lerp(Look.Gold, on)); Look.Title(c, r.Position.X + 68, mid + 8, name, Look.Fit(Look.Head, name, 21, r.Size.X - 78), Look.White);
    }

    public override void _Draw()
    {
        Look.Blend(this, new Rect2(0, 0, W * 0.5f, H), new Color(0, 0, 0, 0.55f), new Color(0, 0, 0, 0), false); Look.Blend(this, new Rect2(0, H * 0.55f, W, H * 0.45f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.7f));
        // Best times, as they hang in the service park.
        var r = new Rect2(X1 - BoardWide, 62, BoardWide, 44 + Row * _best.Length); Look.Board(this, r); Icons.Draw(this, "best", new(r.Position.X + 20, 83), 20, Look.Gold); Look.Title(this, r.Position.X + 36, 89, "YOUR BEST TIMES", 15, Look.White); float y = 102;
        foreach (var (stage, best) in _best) { Best(stage, best, r, y); y += Row; }
    }

    /// <summary>The list ends above the cards; from five stages on, each has a single line.</summary>
    float Row => Mathf.Min(34, 120f / _best.Length);

    void Best(StageInfo stage, Result? best, Rect2 r, float y)
    {
        if (Row < 30)
        {
            float mid = y + Row / 2 - 2; Look.Sign(this, new Rect2(r.Position.X + 10, y, 32, Row - 5), stage.Number); float car = 0; if (best != null) { var q = Cars.Of(best).Picture; float high = Row - 3; car = high * q.GetWidth() / q.GetHeight(); DrawTextureRect(q, new Rect2(r.End.X - car - 8, y - 2, car, high), false); }
            Look.Title(this, r.Position.X, mid + 5, best != null ? StageRun.Format(best.Time) : "no time yet", 13, best != null ? Look.White : Look.Faint, HorizontalAlignment.Right, r.Size.X - car - 14); Look.Text(this, r.Position.X + 48, mid + 4, stage.Name, Look.Fit(Look.Body, stage.Name, 11, r.Size.X - 164), Look.Soft); return;
        }
        Look.Sign(this, new Rect2(r.Position.X + 10, y, 38, 25), stage.Number); Look.Text(this, r.Position.X + 56, y + 11, stage.Name, 11, Look.Soft);
        Look.Title(this, r.Position.X + 56, y + 25, best != null ? StageRun.Format(best.Time) : "no time yet", 14, best != null ? Look.White : Look.Faint); if (best == null) return;
        var p = Cars.Of(best).Picture; float wide = 28f * p.GetWidth() / p.GetHeight(); DrawTextureRect(p, new Rect2(r.End.X - wide - 8, y - 2, wide, 28), false);
    }
}

/// <summary>One mode: stage, car, and tyres with the start time on cards, each the door to its own menu, and Start, which drives exactly that.</summary>
public partial class DriveScreen : MenuScreen
{
    /// <summary>The screen the player comes back from without choosing. Home for any other way here.</summary>
    public FrontEnd.Screen From;
    static readonly (FrontEnd.Screen door, string name)[] All = [(FrontEnd.Screen.Stages, "Stage"), (FrontEnd.Screen.Car, "Car"), (FrontEnd.Screen.Ready, "Tyres and time")];
    (FrontEnd.Screen door, string name)[] _doors = []; IReadOnlyList<Result> _times = [];
    float Side => Mathf.Clamp(W * 0.31f, 262, 340);

    protected override void Build()
    {
        bool rally = F.Mode == Mode.Rally; _times = rally ? Boards.Rally().List : F.Mode == Mode.Trial ? Boards.Stage(F.Track).List : [];
        _doors = rally ? All[1..] : All; int door = Array.FindIndex(_doors, d => d.door == From); // a rally drives every stage, so there is none to choose
        Add(new CardRow([.. _doors.Select(d => d.name)], door >= 0 ? door : Array.FindIndex(_doors, d => d.door == FrontEnd.Screen.Car), Card, null, i => F.Open(_doors[i].door), "{Change} choose   {Accept} change it") { Grow = 0.08f, Dim = 0.12f, Gap = 12, Quiet = true }, () => new(X0, 250, Wide, 92));
        Add(new BigRow("Start", "flag", () => F.Go(F.Choice), "{Accept} start"), () => new(X0, 354, Wide, 86)); First = 0; // a mode opens on the car, or on the card the player comes back from, never on Start
        if (F.Mode == Mode.Free) return; // nothing is timed there
        var boards = Add(new TileRow("Leaderboards", "boards", () => F.Open(FrontEnd.Screen.Boards)), () => new(X0, 206, 176, 34)); Rows.Remove(boards); Rows.Insert(0, boards); First = From == FrontEnd.Screen.Boards ? 0 : First + 1;
    }

    void Card(CardRow c, int i, Rect2 r, float on)
    {
        var stage = Stages.Find(F.Track); bool rally = F.Mode == Mode.Rally; float x = r.Position.X + 14, wide = r.Size.X - 26; c.DrawRect(r, new Color("12161f")); string icon, head, title, about; float room = wide;
        if (_doors[i].door == FrontEnd.Screen.Stages)
        {
            if (stage.Photos.Length > 0) Look.Cover(c, stage.Photos[0], r, Look.White, 0.55f); Look.Blend(c, r, new Color(0.02f, 0.025f, 0.04f, 0.93f), new Color(0.02f, 0.025f, 0.04f, 0.1f), false);
            icon = "pin"; head = $"STAGE  {stage.Number}"; title = stage.Name; about = $"{StageArt.Of(stage).Length:F1} km, {(stage.Route == null ? "tarmac and gravel" : stage.Route.File.Surface)}";
        }
        else if (_doors[i].door == FrontEnd.Screen.Car)
        {
            icon = "car"; head = "CAR"; title = F.Car.Name; about = $"{F.Car.Group}, {F.Car.Year}"; room = wide * 0.52f; var p = F.Car.Picture; float w = Mathf.Min(r.Size.X * 0.47f, 80f * p.GetWidth() / p.GetHeight()), h = w * p.GetHeight() / p.GetWidth(); c.DrawTextureRect(p, new Rect2(r.End.X - w - 6, r.Position.Y + r.Size.Y / 2 - h / 2, w, h), false);
        }
        else
        {
            float hour = F.Settings.StartHour; var light = SkyRow.Light(rally ? Stages.All[0].Sky : stage.Sky, hour); icon = "wrench"; head = "TYRES AND TIME"; title = $"{F.Tyres.Capitalize()}, {Daylight.Clock(hour)}";
            about = light.word + (F.Mode == Mode.Free ? "" : F.Settings.Ghost switch { 0 => ", no ghost", 1 => ", ghost of this car", _ => ", ghost of any car" }); Icons.Draw(c, light.icon, new(r.End.X - 34, r.Position.Y + r.Size.Y / 2), 48, Look.White with { A = 0.13f });
        }
        if (on > 0) Look.Blend(c, r, Look.Gold with { A = 0 }, Look.Gold with { A = 0.13f * on });
        Icons.Draw(c, icon, new(x + 8, r.Position.Y + 20), 16, Look.Gold); Look.Text(c, x + 22, r.Position.Y + 24, head, 11, Look.Gold);
        Look.Title(c, x, r.Position.Y + 55, title, Look.Fit(Look.Head, title, 23, room), Look.White); Look.Text(c, x, r.Position.Y + 75, about, Look.Fit(Look.Body, about, 12, room), Look.Soft);
    }

    public override void _Draw()
    {
        Look.Blend(this, new Rect2(0, 0, W * 0.4f, H), new Color(0, 0, 0, 0.45f), new Color(0, 0, 0, 0), false); Look.Blend(this, new Rect2(0, H * 0.55f, W, H * 0.45f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.7f));
        var r = new Rect2(X1 - Side, 68, Side, 170); Look.Board(this, r); float x = r.Position.X, right = Side - 14;
        if (F.Mode == Mode.Rally)
        {
            float step = Mathf.Min(36, 110f / Stages.All.Length), ry = 78, sign = Mathf.Min(26, step - 3);
            foreach (var s in Stages.All) { var art = StageArt.Of(s); Look.Sign(this, new Rect2(x + 12, ry, 40, sign), s.Number); Look.Title(this, x + 60, ry + sign / 2 + 5, s.Name, Look.Fit(Look.Head, s.Name, 15, Side - 130), Look.White); Look.Text(this, x, ry + sign / 2 + 4, $"{art.Length:F1} km", 12, Look.Soft, HorizontalAlignment.Right, right); ry += step; }
            DrawRect(new Rect2(x + 12, 193, Side - 24, 1), Look.Line); Icons.Draw(this, "best", new(x + 22, 215), 20, Look.Gold); Look.Title(this, x + 40, 221, _times.Count > 0 ? StageRun.Format(_times[0].Time) : "no total yet", 18, _times.Count > 0 ? Look.White : Look.Faint); Look.Text(this, x, 220, $"{Stages.All.Sum(s => s.Route!.Length) / 1000:F1} km in all", 12, Look.Soft, HorizontalAlignment.Right, right); return;
        }
        var stage = Stages.Find(F.Track); var road = StageArt.Of(stage); road.Map(this, new Rect2(x + 14, 84, Side * 0.38f, 138), 2.4f); float tx = x + Side * 0.38f + 32, wide = r.End.X - tx - 12;
        if (F.Mode == Mode.Free) { float y = 96; foreach (var (icon, value, name) in new[] { ("length", $"{road.Length:F1} km", road.Loop ? "loop" : "long"), ("surface", road.Loop ? "Mixed" : road.Surface.Capitalize(), "surface"), ("clock", "No clock", "no ghost, no pace notes") }) { Look.Fact(this, tx, y, icon, value, name, 22); y += 42; } return; }
        Look.Title(this, tx, 98, "YOUR FASTEST", Look.Fit(Look.Head, "YOUR FASTEST", 14, wide), Look.White); if (_times.Count == 0) { Look.Lines(this, tx, 122, "No time yet. The first run sets it.", 12, Look.Soft, wide); return; }
        for (int i = 0; i < Math.Min(3, _times.Count); i++)
        {
            float y = 112 + i * 38; var p = Cars.Of(_times[i]).Picture; float w = Mathf.Min(wide * 0.45f, 30f * p.GetWidth() / p.GetHeight()), h = w * p.GetHeight() / p.GetWidth(); Look.Title(this, tx, y + 20, $"{i + 1}", 14, Look.Gold); Look.Title(this, tx + 16, y + 20, StageRun.Format(_times[i].Time), 16, i == 0 ? Look.White : Look.Soft); DrawTextureRect(p, new Rect2(r.End.X - w - 8, y + 14 - h / 2, w, h), false);
        }
    }
}

/// <summary>The stages: the chosen one fills the screen, all of them stand along the bottom.</summary>
public partial class StageScreen : MenuScreen
{
    StageInfo[] _all = []; int _at; Result?[] _best = [];
    protected override void Build()
    {
        _all = F.Mode == Mode.Free ? [.. Stages.All, Stages.TestArea] : Stages.All; _at = Math.Max(0, Array.FindIndex(_all, s => s.Id == F.Track)); _best = [.. _all.Select(s => s.Route == null ? null : Boards.Stage(s.Id).List.FirstOrDefault())];
        Add(new CardRow([.. _all.Select(s => s.Title)], _at, Card, i => { _at = i; F.Track = _all[i].Id; F.Back0.Show(_all[i]); Renew(); }, _ => F.Choose(), "{Change} look   {Accept} take it") { Least = 176, Grow = 0.15f, Dim = 0.35f }, () => new(X0, 342, Wide, 98));
        F.Track = _all[_at].Id; F.Back0.Show(_all[_at]);
    }

    void Card(CardRow c, int i, Rect2 r, float on)
    {
        var s = _all[i]; c.DrawRect(r, Look.Ink); if (s.Photos.Length > 0) Look.Cover(c, s.Photos[0], r, Look.White, 0.55f);
        Look.Blend(c, new Rect2(r.Position.X, r.Position.Y + 24, r.Size.X, r.Size.Y - 24), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.92f)); Look.Sign(c, new Rect2(r.Position.X + 8, r.Position.Y + 8, 46, 28), s.Number);
        Look.Title(c, r.Position.X + 10, r.End.Y - 25, s.Name, Look.Fit(Look.Head, s.Name, 17, r.Size.X - 20), Look.White);
        Look.Text(c, r.Position.X + 10, r.End.Y - 11, $"{StageArt.Of(s).Length:F1} km", 11, Look.Soft); if (s.Route != null) Look.Text(c, r.Position.X, r.End.Y - 11, _best[i] is { } b ? StageRun.Format(b.Time) : "no time yet", 11, _best[i] != null ? Look.Gold : Look.Faint, HorizontalAlignment.Right, r.Size.X - 10);
        Look.Grade(c, r.End.X - 102, r.Position.Y + 12, 96, s.Grade);
    }

    public override void _Draw()
    {
        var s = _all[_at]; var art = StageArt.Of(s); float a = Fresh, slide = (1 - a) * 18;
        Look.Blend(this, new Rect2(0, 0, W * 0.6f, H), new Color(0, 0, 0, 0.5f), new Color(0, 0, 0, 0), false); Look.Blend(this, new Rect2(0, H * 0.5f, W, H * 0.5f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.8f));
        const float Side = 300; float room = Wide - Side - 24; Look.Sign(this, new Rect2(X0 - slide, 78, 92, 56), s.Number);
        int size = Look.Fit(Look.Head, s.Name, 40, room - 108); Look.Title(this, X0 + 106 - slide, 119, s.Name, size, Look.White with { A = a });
        Look.Lines(this, X0 + 2, 164, s.About, 15, Look.White with { A = 0.9f * a }, Mathf.Min(room, 430));
        if (_best[_at] is { } best)
        {
            Icons.Draw(this, "best", new(X0 + 17, 252), 32, Look.Gold with { A = a }); Look.Title(this, X0 + 42, 256, StageRun.Format(best.Time), 26, Look.White with { A = a }); Look.Text(this, X0 + 42, 271, $"your best, {best.Date:d MMM yyyy}", 11, Look.Soft);
            var p = Cars.Of(best).Picture; DrawTextureRect(p, new Rect2(X0 + 168, 224, 54f * p.GetWidth() / p.GetHeight(), 54), false, new Color(1, 1, 1, a));
        }
        else if (s.Route != null) { Icons.Draw(this, "trial", new(X0 + 17, 252), 30, Look.Soft); Look.Title(this, X0 + 42, 258, "No time yet", 20, Look.Soft); }
        Look.Grade(this, X0 + 2, 302, 250, s.Grade, "Difficulty", a);

        var box = new Rect2(X1 - Side, 70, Side, art.Loop ? 176 : 258); Look.Board(this, box, 0.78f); float x = box.Position.X; art.Map(this, new Rect2(x + 14, 86, 138, 144));
        float y = 92; void Fact(string icon, string value, string name) { Look.Fact(this, x + 168, y, icon, value, name, 20); y += 30; }
        Fact("length", $"{art.Length:F1} km", art.Loop ? "loop" : "long"); Fact("surface", art.Loop ? "Mixed" : art.Surface.Capitalize(), art.Loop ? "tarmac and gravel" : "surface");
        if (art.Loop) { Fact("clock", "No clock", "free drive only"); return; }
        Fact("bends", $"{art.Bends}", "bends"); Fact("climb", $"{art.Climb:F0} m", "climbed in all"); Fact("width", $"{art.Width:F1} m", "road, on average");
        art.Profile(this, new Rect2(x + 14, 250, Side - 28, 46)); Look.Text(this, x + 14, 313, $"{art.Low:F0} m lowest", 11, Look.Soft); Look.Text(this, x, 313, $"{art.High:F0} m highest", 11, Look.Soft, HorizontalAlignment.Right, Side - 14);
    }
}
