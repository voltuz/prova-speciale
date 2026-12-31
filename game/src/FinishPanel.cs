using Godot;
using RallySim;

namespace RallyGame;

/// <summary>What comes up after the finish: time, splits, place on the leaderboard, and where to go next. The car stops by itself meanwhile.</summary>
public partial class FinishPanel : MenuBase
{
    public StageRun Run = null!;
    public Rally? Rally;
    /// <summary>Place of the finished rally on its leaderboard.</summary>
    public int RallyPlace;
    public Leaderboard? RallyBoard;
    public string[] Setups = [];
    public Action Again = () => { }, Home = () => { }, Pause = () => { }, Watch = () => { };
    public Action<string> Next = _ => { };

    readonly List<MenuRow> _rows = []; readonly VBoxContainer _list = new(); readonly Card _card = new();
    readonly PromptLabel _help = new("", 13);
    string _tyres = ""; MenuRow? _last;
    public override IReadOnlyList<MenuRow> Rows => _rows;
    public BoardCard Board { get; } = new();

    static string Placed(int place) => place switch { 0 => "Outside your ten best", 1 => "Your fastest ever", _ => $"Number {place} of your ten best" };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); Theme = new Theme { DefaultFontSize = 15 };
        Deaf = 0.7; // buttons still pressed from driving do nothing
        _card.Panel = this; AddChild(_card); _list.AddThemeConstantOverride("separation", 6); foreach (var part in new Control[] { _list, Board, _help }) _card.AddChild(part);
        void Arrange()
        {
            float w = Size.X, x0 = Mathf.Max(28, (w - 1240) / 2), left = Card.Wide(w); void Put(Control c, float x, float y, float wide, float high) { c.Position = new(x, y); c.Size = new(wide, high); }
            Put(_list, x0, 296, left, 140); Put(Board, x0 + left + 14, 68, w - 2 * x0 - left - 14, 370); Put(_help, 28, Size.Y - 31, w - 56, 24);
        }
        Resized += Arrange; bool over = Rally is { Next: null };

        if (Rally?.Next is { } next)
        {
            // The same tyres again, unless the road changes from asphalt to gravel or back.
            _tyres = next.Tyres != Stages.Find(Run.World.Id).Tyres && Setups.Contains(next.Tyres) ? next.Tyres : Run.Car.Setup;
            Add(new ButtonRow($"Next stage: {next.Title}", () => Next(_tyres), mark: "flag"));
            Add(new ButtonRow("Watch the replay", () => Watch(), mark: "replay"));
            Add(new ChoiceRow("Tyres", [.. Setups.Select(s => s.Capitalize())], Array.IndexOf(Setups, _tyres), i => _tyres = Setups[i], 60));
            Add(new ButtonRow("Abandon the rally", () => Home(), mark: "home"));
        }
        else
        {
            Add(new ButtonRow(over ? "Drive the rally again" : "Drive it again", () => Again(), mark: "restart"));
            Add(new ButtonRow("Watch the replay", () => Watch(), mark: "replay"));
            Add(new ButtonRow("Main menu", () => Home(), mark: "home"));
        }
        void Add(MenuRow row) { row.FocusEntered += () => _last = row; _rows.Add(row); _list.AddChild(row); }
        if (over) Board.Show("Rally", $"all {Rally!.Route.Length} stages, total time", RallyBoard!.List, RallyPlace);
        else Board.Show(Stages.Find(Run.World.Id).Title, "your ten best", Run.Board.List, Run.Place);
        VisibilityChanged += () => { LetGo(); if (Visible) (_last ?? _rows[0]).GrabFocus(); }; // the pause menu was over it
        Arrange(); FocusFirst();
    }

    /// <summary>Everything around the rows: title, the way of the rally, and the time card.</summary>
    sealed partial class Card : Control
    {
        public FinishPanel Panel = null!;
        public static float Wide(float w) => Mathf.Clamp(w * 0.34f, 306, 400);
        public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }

        public override void _Draw()
        {
            var run = Panel.Run; var rally = Panel.Rally; bool over = rally is { Next: null }, best = over ? Panel.RallyPlace == 1 : run.Place == 1; float w = Size.X, x = Mathf.Max(28, (w - 1240) / 2), wide = Wide(w); var stage = Stages.Find(run.World.Id);
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.04f, 0.055f, 0.45f)); DrawRect(new Rect2(0, 0, w, 56), new Color(0.047f, 0.055f, 0.075f, 0.9f)); Look.Stripes(this, 0, 0, w, 0.8f); DrawRect(new Rect2(0, Size.Y - 34, w, 34), new Color(0.03f, 0.035f, 0.05f, 0.8f));
            string title = over ? "RALLY FINISHED" : run.Place == 1 ? "NEW BEST TIME" : run.NewBest ? $"BEST WITH THE {run.Car.Info.Name.ToUpperInvariant()}" : "FINISH";
            Icons.Draw(this, best ? "boards" : "flag", new(x + 15, 33), 28, Look.Gold); Look.Title(this, x + 40, 42, title, 28, best || over || run.NewBest ? Look.Good : Look.White);
            if (rally != null)
            {
                // From stage to stage, with the times so far.
                float each = Mathf.Min(150, (w - 2 * x - 330) / rally.Route.Length), at = w - x - each * rally.Route.Length;
                foreach (var (s, i) in rally.Route.Select((s, i) => (s, i)))
                {
                    bool done = i < rally.Done.Count, next = i == rally.Done.Count; var box = new Rect2(at + i * each, 18, each - 3, 27); Look.Slant(this, box, done ? new Color("22503a") : next ? Look.Gold : new Color(1, 1, 1, 0.08f), 0.3f);
                    bool tight = each < 100; float inset = tight ? 8 : 13; // five stages on a 16:9 monitor
                    Look.Title(this, box.Position.X + inset, 37, s.Number, tight ? 12 : 14, next ? Look.Ink : done ? Look.White : Look.Faint); Look.Text(this, box.Position.X, 36, done ? StageRun.Format(rally.Done[i].Time) : next ? "next" : "", tight ? 11 : 12, next ? Look.Ink : Look.White, HorizontalAlignment.Right, box.Size.X - inset);
                }
            }

            var card = new Rect2(x, 68, wide, 218); Color print = Look.Print, pale = new(print, 0.62f), rule = new(print, 0.28f), good = new("0a7a45"), bad = new("c3261f"); DrawRect(new Rect2(card.Position + new Vector2(4, 5), card.Size), new Color(0, 0, 0, 0.45f)); DrawRect(card, Look.Cream); Look.Stripes(this, x, 68, wide, 0.7f);
            float left = x + 16, right = wide - 16, y = 86; string Gap(float g) => $"{(g > 0 ? "+" : "-")}{Mathf.Abs(g):F2}";
            if (over)
            {
                Look.Title(this, left, y + 14, $"ALL {rally!.Route.Length} STAGES", 16, pale); Look.Title(this, left, y + 56, StageRun.Format(rally.Total), 42, print); y += 72; DrawRect(new Rect2(left, y, wide - 32, 1.5f), print); y += 6;
                float row = Mathf.Min(26, 74f / rally.Route.Length); foreach (var (s, d) in rally.Route.Zip(rally.Done)) { Look.Title(this, left, y + row * 0.7f, s.Number, 13, print); Look.Text(this, left + 40, y + row * 0.7f, s.Name, 13, print); Look.Title(this, x, y + row * 0.7f, StageRun.Format(d.Time), 14, print, HorizontalAlignment.Right, right); y += row; }
            }
            else
            {
                Look.Sign(this, new Rect2(left, y, 52, 33), stage.Number); Look.Title(this, left + 64, y + 17, stage.Name, Look.Fit(Look.Head, stage.Name, 18, wide - 96), print); Look.Text(this, left + 64, y + 32, $"{run.Car.Info.Name}, {run.Car.Setup} tyres, {RallySim.Daylight.Clock(run.Hour)}", 11, pale);
                Look.Title(this, left, y + 80, StageRun.Format(run.Clock), 42, print); if (run.PreviousBest is { } p) { float g = run.Clock - p; Look.Title(this, x, y + 78, Gap(g), 20, g <= 0 ? good : bad, HorizontalAlignment.Right, right); }
                y += 92; DrawRect(new Rect2(left, y, wide - 32, 1.5f), print); int n = run.Splits.Count; float each = (wide - 32) / Mathf.Max(3, n);
                for (int i = 0; i < n; i++)
                {
                    float at = left + i * each; Look.Text(this, at, y + 15, $"Split {i + 1}", 10, pale); Look.Title(this, at, y + 32, StageRun.Format(run.Splits[i]), 15, print);
                    if (i < run.PreviousSplits.Length) { float g = run.Splits[i] - run.PreviousSplits[i]; Look.Title(this, at, y + 47, Gap(g), 12, g <= 0 ? good : bad); }
                }
            }
            DrawRect(new Rect2(left, card.End.Y - 33, wide - 32, 1), rule); int place = over ? Panel.RallyPlace : run.Place; if (place > 0) Icons.Draw(this, "best", new(left + 9, card.End.Y - 16), 19, bad); Look.Title(this, left + (place > 0 ? 25 : 0), card.End.Y - 11, Placed(place), 13, print);
            if (rally != null && !over) Look.Title(this, x, card.End.Y - 11, $"total {StageRun.Format(rally.Total)}", 13, print, HorizontalAlignment.Right, right);
        }
    }

    /// <summary>Puts the focus on the row that starts with this text.</summary>
    public void Pick(string text) => _rows.FirstOrDefault(r => r.State.StartsWith(text))?.GrabFocus();

    // Nothing to go back to. The menu opens with Options, or Esc on the keyboard.
    protected override bool HasBack => false;
    protected override void Back() { }
    protected override void Start() => Pause();
    protected override void Escape() => Start();
    public override void _Process(double delta) { base._Process(delta); _help.Content = (Focused?.Help ?? "{Accept} select") + "   {Menu} menu"; }
}
