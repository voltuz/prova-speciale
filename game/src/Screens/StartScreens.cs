using Godot;
using RallySim;

namespace RallyGame;

/// <summary>The first screen: the garage, one press to go on where you left off, and the four ways into the game.</summary>
public partial class HomeScreen : MenuScreen
{
    static readonly (string name, string icon, string about)[] Tiles =
        [("Drive", "drive", "Time trial, rally, free drive"), ("Leaderboards", "boards", "Your ten best runs"), ("Settings", "settings", "Helps, controls, sound"), ("Quit", "quit", "Leave the game")];
    float BoardWide => Mathf.Clamp(W * 0.27f, 236, 300);
    (StageInfo stage, Result? best)[] _best = [];

    protected override void Build()
    {
        _best = [.. Stages.All.Select(s => (s, Boards.Stage(s.Id).List.FirstOrDefault()))];
        var last = F.Last;
        if (last != null) Add(new CardRow(["Continue"], 0, (c, _, r, _) => Continue(c, r, last), null, _ => F.Go(last), "{Accept} start right away") { Grow = 0 }, () => new(X0, 254, Mathf.Clamp(W * 0.32f, 270, 372), 74));
        Add(new CardRow([.. Tiles.Select(t => t.name)], 0, Tile, null, i => { switch (i) { case 0: F.Open(FrontEnd.Screen.Modes); break; case 1: F.Open(FrontEnd.Screen.Boards); break; case 2: F.OpenSettings(); break; default: F.Quit(); break; } }) { Dim = 0.25f }, () => new(X0, 340, Wide, 100));
        First = Rows.Count - 1;
    }

    static void Tile(CardRow c, int i, Rect2 r, float on)
    {
        var (name, icon, about) = Tiles[i]; c.DrawRect(r, Look.Panel.Lerp(new Color("1c2230"), on)); if (on > 0) Look.Blend(c, r, Look.Gold with { A = 0.02f * on }, Look.Gold with { A = 0.22f * on });
        float x = r.Position.X + 16; Icons.Draw(c, icon, new(x + 18, r.Position.Y + 33), 34 + 5 * on, Look.White.Lerp(Look.Gold, on));
        Look.Title(c, x, r.Position.Y + 73, name, Look.Fit(Look.Head, name, 21, r.Size.X - 24), Look.White); Look.Text(c, x, r.Position.Y + 88, about, 11, Look.Soft, HorizontalAlignment.Left, r.Size.X - 22);
    }

    static void Continue(CardRow c, Rect2 r, Session s)
    {
        var stage = Stages.Find(s.Track); bool rally = s.Mode == Mode.Rally; var photos = stage.Photos; c.DrawRect(r, Look.Ink);
        if (photos.Length > 0) Look.Cover(c, photos[stage.Sky.At(s.Hour).Dark > 0.5f ? ^1 : 0], r, Look.White); Look.Blend(c, r, new Color(0, 0, 0, 0.88f), new Color(0, 0, 0, 0.25f), false);
        Icons.Draw(c, "continue", new(r.Position.X + 26, r.Position.Y + r.Size.Y / 2), 30, Look.Gold); float x = r.Position.X + 50, wide = r.Size.X - 56;
        Look.Text(c, x, r.Position.Y + 19, $"CONTINUE   {(rally ? "rally" : s.Mode == Mode.Free ? "free drive" : "time trial")}", 11, Look.Gold);
        string name = rally ? $"All {Stages.All.Length} stages" : stage.Title; Look.Title(c, x, r.Position.Y + 42, name, Look.Fit(Look.Head, name, 20, wide), Look.White);
        Look.Text(c, x, r.Position.Y + 60, $"{Cars.Find(s.Car).Name}, {s.Tyres} tyres, {Daylight.Clock(s.Hour)}", 12, Look.Soft, HorizontalAlignment.Left, wide);
    }

    public override void _Draw()
    {
        Look.Blend(this, new Rect2(0, 0, W * 0.5f, H), new Color(0, 0, 0, 0.55f), new Color(0, 0, 0, 0), false); Look.Blend(this, new Rect2(0, H * 0.55f, W, H * 0.45f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.7f));
        // Best times, as they hang in the service park.
        var r = new Rect2(X1 - BoardWide, 66, BoardWide, 50 + 34 * _best.Length); Look.Board(this, r); Icons.Draw(this, "best", new(r.Position.X + 20, 87), 20, Look.Gold); Look.Title(this, r.Position.X + 36, 93, "YOUR BEST TIMES", 15, Look.White);
        float y = 106;
        foreach (var (stage, best) in _best)
        {
            Look.Sign(this, new Rect2(r.Position.X + 10, y, 38, 25), stage.Number); Look.Text(this, r.Position.X + 56, y + 11, stage.Name, 11, Look.Soft);
            Look.Title(this, r.Position.X + 56, y + 25, best != null ? StageRun.Format(best.Time) : "no time yet", 14, best != null ? Look.White : Look.Faint);
            if (best != null) { var p = Cars.Of(best).Picture; float wide = 28f * p.GetWidth() / p.GetHeight(); DrawTextureRect(p, new Rect2(r.End.X - wide - 8, y - 2, wide, 28), false); }
            y += 34;
        }
    }
}

/// <summary>Time trial, rally or free drive, as three tall pictures.</summary>
public partial class ModeScreen : MenuScreen
{
    static readonly (Mode mode, string name, string icon, string about)[] Modes =
    [
        (Mode.Trial, "Time trial", "trial", "One stage against the clock. Your best run drives along as a blue ghost, and the ten fastest go on the leaderboard."),
        (Mode.Rally, "Rally", "rally", "Every stage in a row, times added up. No restarts, and tyres can only be changed between stages."),
        (Mode.Free, "Free drive", "free", "Any stage, or the test area, without clock, ghost or pace notes. Stop, turn round, try things."),
    ];
    Result? _rally;

    protected override void Build()
    {
        _rally = Boards.Rally().List.FirstOrDefault();
        Add(new CardRow([.. Modes.Select(m => m.name)], Array.FindIndex(Modes, m => m.mode == F.Mode), Card, null, i => F.PickMode(Modes[i].mode)) { Grow = 0.42f, Gap = 14 }, () => new(X0, 70, Wide, 368));
    }

    void Card(CardRow c, int i, Rect2 r, float on)
    {
        var (mode, name, icon, about) = Modes[i]; var photo = mode switch { Mode.Trial => Stages.All[0].Photos.ElementAtOrDefault(1), Mode.Rally => Stages.All[^1].Photos.FirstOrDefault(), _ => Stages.All[1].Photos.ElementAtOrDefault(0) };
        c.DrawRect(r, Look.Ink); if (photo != null) Look.Cover(c, photo, r, Look.White, mode == Mode.Trial ? 0.56f : mode == Mode.Rally ? 0.52f : 0.5f, 1 + 0.05f * on);
        Look.Blend(c, new Rect2(r.Position.X, r.Position.Y + r.Size.Y * 0.25f, r.Size.X, r.Size.Y * 0.75f), new Color(0, 0, 0, 0), new Color(0.02f, 0.025f, 0.04f, 0.97f));
        float x = r.Position.X + 18, wide = r.Size.X - 36, y = r.Position.Y; Look.Slant(c, new Rect2(r.Position.X + 12, y + 14, 66, 46), Look.Gold.Lerp(new Color("20242e"), 1 - on)); Icons.Draw(c, icon, new(r.Position.X + 45, y + 37), 32, Look.White.Lerp(Look.Ink, on));
        float text = Look.Body.GetMultilineStringSize(about, HorizontalAlignment.Left, wide, 13).Y, bottom = y + r.Size.Y - 20 - 56 * on;
        Look.Title(c, x, bottom - text - 8, name.ToUpperInvariant(), Look.Fit(Look.Head, name.ToUpperInvariant(), 30, wide), Look.White); Look.Lines(c, x, bottom - text + 12, about, 13, Look.White with { A = 0.84f }, wide);
        if (on < 0.6f) return;
        float a = (on - 0.6f) / 0.4f, f = y + r.Size.Y - 34, step = wide / 3; c.DrawRect(new Rect2(x, f - 22, wide, 1), Look.White with { A = 0.25f * a });
        void Fact(int k, string pic, string value, string what) { if (a > 0.5f) Look.Fact(c, x + k * step, f, pic, value, what, 20); }
        float km = Stages.All.Sum(s => s.Route!.Length) / 1000;
        if (mode == Mode.Trial) { Fact(0, "flag", $"{Stages.All.Length}", "stages"); Fact(1, "best", $"{Stages.All.Sum(s => Boards.Stage(s.Id).List.Count)}", "times saved"); Fact(2, "ghost", "On", "your best run"); }
        else if (mode == Mode.Rally) { Fact(0, "flag", $"{Stages.All.Length}", "stages"); Fact(1, "length", $"{km:F1} km", "against the clock"); Fact(2, "best", _rally != null ? StageRun.Format(_rally.Time) : "none", "best total"); }
        else { Fact(0, "flag", $"{Stages.All.Length + 1}", "places"); Fact(1, "clock", "Off", "no clock"); Fact(2, "note", "Off", "no pace notes"); }
    }
}

/// <summary>The stages: the chosen one fills the screen, all of them stand along the bottom.</summary>
public partial class StageScreen : MenuScreen
{
    StageInfo[] _all = []; int _at; Result?[] _best = [];
    protected override void Build()
    {
        _all = F.Mode == Mode.Free ? [.. Stages.All, Stages.TestArea] : Stages.All; _at = Math.Max(0, Array.FindIndex(_all, s => s.Id == F.Track)); _best = [.. _all.Select(s => s.Route == null ? null : Boards.Stage(s.Id).List.FirstOrDefault())];
        Add(new CardRow([.. _all.Select(s => s.Title)], _at, Card, i => { _at = i; F.Track = _all[i].Id; F.Back0.Show(_all[i]); Renew(); }, _ => F.PickCar()) { Least = 176, Grow = 0.15f, Dim = 0.35f }, () => new(X0, 342, Wide, 98));
        F.Track = _all[_at].Id; F.Back0.Show(_all[_at]);
    }

    void Card(CardRow c, int i, Rect2 r, float on)
    {
        var s = _all[i]; c.DrawRect(r, Look.Ink); if (s.Photos.Length > 0) Look.Cover(c, s.Photos[0], r, Look.White, 0.55f);
        Look.Blend(c, new Rect2(r.Position.X, r.Position.Y + 24, r.Size.X, r.Size.Y - 24), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.92f)); Look.Sign(c, new Rect2(r.Position.X + 8, r.Position.Y + 8, 46, 28), s.Number);
        Look.Title(c, r.Position.X + 10, r.End.Y - 25, s.Name, Look.Fit(Look.Head, s.Name, 17, r.Size.X - 20), Look.White);
        Look.Text(c, r.Position.X + 10, r.End.Y - 11, $"{StageArt.Of(s).Length:F1} km", 11, Look.Soft); if (s.Route != null) Look.Text(c, r.Position.X, r.End.Y - 11, _best[i] is { } b ? StageRun.Format(b.Time) : "no time yet", 11, _best[i] != null ? Look.Gold : Look.Faint, HorizontalAlignment.Right, r.Size.X - 10);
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

        var box = new Rect2(X1 - Side, 70, Side, art.Loop ? 176 : 258); Look.Board(this, box, 0.78f); float x = box.Position.X; art.Map(this, new Rect2(x + 14, 86, 138, 144));
        float y = 92; void Fact(string icon, string value, string name) { Look.Fact(this, x + 168, y, icon, value, name, 20); y += 30; }
        Fact("length", $"{art.Length:F1} km", art.Loop ? "loop" : "long"); Fact("surface", art.Loop ? "Mixed" : art.Surface.Capitalize(), art.Loop ? "tarmac and gravel" : "surface");
        if (art.Loop) { Fact("clock", "No clock", "free drive only"); return; }
        Fact("bends", $"{art.Bends}", "bends"); Fact("climb", $"{art.Climb:F0} m", "climbed in all"); Fact("width", $"{art.Width:F1} m", "road, on average");
        art.Profile(this, new Rect2(x + 14, 250, Side - 28, 46)); Look.Text(this, x + 14, 313, $"{art.Low:F0} m lowest", 11, Look.Soft); Look.Text(this, x, 313, $"{art.High:F0} m highest", 11, Look.Soft, HorizontalAlignment.Right, Side - 14);
    }
}
