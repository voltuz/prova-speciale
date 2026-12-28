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

    readonly List<MenuRow> _rows = [];
    readonly PromptLabel _help = new("", 13);
    string _tyres = "";
    public override IReadOnlyList<MenuRow> Rows => _rows;
    public BoardCard Board { get; } = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new(440, 276) };

    static string Placed(int place) => place switch { 0 => "Outside your ten best", 1 => "Your fastest ever", _ => $"Number {place} of your ten best" };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        OffsetLeft = 36; OffsetRight = -36; OffsetTop = 70; OffsetBottom = -70;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.07f, 0.08f, 0.11f, 0.90f), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 12, ContentMarginBottom = 8 });
        Theme = new Theme { DefaultFontSize = 14 };
        Deaf = 0.7; // buttons still pressed from driving do nothing

        var all = new HBoxContainer(); all.AddThemeConstantOverride("separation", 14); AddChild(all);
        var left = new VBoxContainer { CustomMinimumSize = new(290, 0) }; left.AddThemeConstantOverride("separation", 4); all.AddChild(left);
        void Line(string text, int size, Color c) { var l = new Label { Text = text, Modulate = c, AutowrapMode = TextServer.AutowrapMode.WordSmart }; l.AddThemeFontSizeOverride("font_size", size); left.AddChild(l); }
        Color gold = new("ffd54a"), green = new("5fe07a"), soft = new(1, 1, 1, 0.75f);
        bool over = Rally is { Next: null };

        Line(over ? "RALLY FINISHED" : Run.Place == 1 ? "NEW BEST TIME" : Run.NewBest ? $"BEST WITH THE {Run.Car.Info.Name.ToUpperInvariant()}" : "FINISH", 18, over || Run.NewBest || Run.Place == 1 ? green : Colors.White);
        if (over)
        {
            Line(StageRun.Format(Rally!.Total), 28, Colors.White);
            foreach (var (stage, r) in Rally.Route.Zip(Rally.Done)) Line($"{stage.Title}   {StageRun.Format(r.Time)}", 13, soft);
            Line(Placed(RallyPlace), 14, gold);
        }
        else
        {
            Line(StageRun.Format(Run.Clock) + (Run.PreviousBest is { } p ? $"   {Run.Clock - p:+0.00;-0.00}" : ""), 28, Colors.White);
            Line(string.Join("     ", Run.Splits.Select((s, i) => $"Split {i + 1}  {StageRun.Format(s)}")), 13, soft);
            Line(Placed(Run.Place), 14, gold);
            if (Rally != null) Line($"Rally: stage {Rally.Done.Count} of {Rally.Route.Length}, total {StageRun.Format(Rally.Total)}", 14, Colors.White);
        }
        left.AddChild(new Control { CustomMinimumSize = new(0, 6) });

        if (Rally?.Next is { } next)
        {
            _tyres = Run.Car.Setup;
            Add(new ButtonRow($"Next stage: {next.Title}", () => Next(_tyres)));
            Add(new ButtonRow("Watch the replay", () => Watch()));
            Add(new ChoiceRow("Tyres", [.. Setups.Select(s => s.Capitalize())], Array.IndexOf(Setups, _tyres), i => _tyres = Setups[i], 60));
            Add(new ButtonRow("Abandon the rally", () => Home(), confirm: "Really abandon it? Press again"));
        }
        else
        {
            Add(new ButtonRow(over ? "Drive the rally again" : "Drive it again", () => Again()));
            Add(new ButtonRow("Watch the replay", () => Watch()));
            Add(new ButtonRow("Main menu", () => Home()));
        }
        void Add(MenuRow row) { _rows.Add(row); left.AddChild(row); }
        left.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        left.AddChild(_help);

        all.AddChild(Board);
        if (over) Board.Show("Rally", $"all {Rally!.Route.Length} stages, total time", RallyBoard!.List, RallyPlace);
        else Board.Show(Stages.Find(Run.World.Id).Title, "your ten best", Run.Board.List, Run.Place);
        VisibilityChanged += () => { LetGo(); if (Visible) FocusFirst(); };
        FocusFirst();
    }

    /// <summary>Puts the focus on the row that starts with this text.</summary>
    public void Pick(string text) => _rows.FirstOrDefault(r => r.State.StartsWith(text))?.GrabFocus();

    protected override void Back() => Pause();
    public override void _Process(double delta) { base._Process(delta); _help.Content = (Focused?.Help ?? "{Accept} select") + "   {Menu} menu"; }
}
