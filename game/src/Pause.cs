using Godot;

namespace RallyGame;

/// <summary>A large line with an icon, a heading and a few words, as on the first screen.</summary>
public partial class TileRow : MenuRow
{
    readonly Action _do; readonly bool _centred; readonly Color _colour; float _on;
    /// <param name="danger">Something is lost: red instead of gold.</param>
    public TileRow(string text, string icon, Action act, string about = "", bool danger = false, bool centred = false) : base(text, bare: true) { Icon = icon; About = about; _do = act; _centred = centred; _colour = danger ? Look.Bad : Look.Gold; }
    public override string State => Title;
    public override string Help => "{Accept} select";
    public override void Accept() => _do();
    public override void _Ready() { ProcessMode = ProcessModeEnum.Always; Resized += QueueRedraw; }
    public override void _Process(double delta)
    {
        float want = HasFocus() ? 1 : 0; if (_on == want || !IsVisibleInTree()) return;
        _on = Mathf.MoveToward(_on, want, (float)delta * 7); QueueRedraw();
    }
    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size); float on = Look.Ease(_on), mid = Size.Y / 2; DrawRect(r, Look.Panel.Lerp(new Color("1c2230"), on) with { A = 0.94f }); if (on > 0) Look.Blend(this, r, _colour with { A = 0.05f * on }, _colour with { A = 0.24f * on });
        DrawRect(r.Grow(-0.75f), Look.White with { A = 0.16f }, false, 1); if (on > 0) { DrawRect(r.Grow(-1), _colour with { A = on }, false, 2); DrawRect(new Rect2(0, Size.Y - 4, Size.X, 4), _colour with { A = on }); }
        int size = Look.Fit(Look.Head, Title, _centred ? 18 : 21, Size.X - (_centred ? 58 : 76)); float x = _centred ? (Size.X - Look.Wide(Look.Head, Title, size) - 30) / 2 + 30 : 64;
        Icons.Draw(this, Icon, new(_centred ? x - 18 : 33, mid), _centred ? 20 : 27 + 3 * on, Look.White.Lerp(_colour, on)); bool words = About != "" && Size.Y > 46;
        Look.Title(this, x, mid + (words ? 0 : size * 0.36f), Title, size, Look.White); if (words) Look.Text(this, x, mid + 16, About, Look.Fit(Look.Body, About, 12, Size.X - 74), Look.Soft);
    }
}

/// <summary>What Esc or Options opens while driving: go on, start again, settings, leave. Beside it, where the player is.</summary>
public partial class PauseMenu : MenuBase
{
    /// <summary>Draws the place, how far along and what is being driven.</summary>
    public Action<CanvasItem, Rect2> Place = (_, _) => { };
    public Action Resume = () => { };
    readonly List<MenuRow> _rows = []; readonly Card _card = new(); readonly PromptLabel _help = new("", 13), _note = new("", 12); MenuRow? _last;
    public override IReadOnlyList<MenuRow> Rows => _rows;
    protected override bool Hover => true;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _card.Menu = this; AddChild(_card); _card.AddChild(_help); _card.AddChild(_note); Resized += Arrange;
        VisibilityChanged += () => { LetGo(); if (Visible && _rows.Count > 0) { (_last ?? _rows[0]).GrabFocus(); _card.QueueRedraw(); } };
    }

    /// <summary>Fills it for this moment. It opens on the first line; coming back from the settings, the selection is where it was.</summary>
    public void Fill(string note, params TileRow[] rows)
    {
        foreach (var old in _rows) { _card.RemoveChild(old); old.QueueFree(); }
        _rows.Clear(); _last = null; _note.Content = note;
        foreach (var row in rows) { row.FocusEntered += () => _last = row; _rows.Add(row); _card.AddChild(row); }
        Arrange();
    }

    Rect2 Panel { get { float w = Size.X, x0 = Mathf.Max(28, (w - 1240) / 2), left = Mathf.Clamp(w * 0.36f, 300, 420); return new(x0 + left + 16, 70, w - 2 * x0 - left - 16, 366); } }
    void Arrange()
    {
        var p = Panel; float x0 = Mathf.Max(28, (Size.X - 1240) / 2); const float Gap = 9; float high = Mathf.Min(66, (366 - Gap * (_rows.Count - 1)) / Math.Max(1, _rows.Count));
        for (int i = 0; i < _rows.Count; i++) { _rows[i].Position = new(x0, 70 + i * (high + Gap)); _rows[i].Size = new(p.Position.X - 16 - x0, high); }
        _note.Position = new(p.Position.X + 14, p.End.Y - 52); _note.Size = new(p.Size.X - 28, 48); _help.Position = new(28, Size.Y - 31); _help.Size = new(Size.X - 140, 24); _card.QueueRedraw();
    }

    public override void _Process(double delta) { base._Process(delta); if (Visible) _help.Content = "{Accept} select   {Back} drive"; }
    protected override void Back() => Resume();

    sealed partial class Card : Control
    {
        public PauseMenu Menu = null!;
        public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            float w = Size.X, x0 = Mathf.Max(28, (w - 1240) / 2); DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.04f, 0.055f, 0.66f)); DrawRect(new Rect2(0, 0, w, 56), new Color(0.047f, 0.055f, 0.075f, 0.9f)); Look.Stripes(this, 0, 0, w, 0.8f);
            for (int i = 0; i < 2; i++) DrawRect(new Rect2(x0 + 5 + i * 13, 21, 8, 24), Look.Gold); Look.Title(this, x0 + 40, 42, "PAUSED", 28, Look.White);
            Look.Board(this, Menu.Panel, 0.86f); Menu.Place(this, Menu.Panel); DrawRect(new Rect2(0, Size.Y - 34, w, 34), new Color(0.03f, 0.035f, 0.05f, 0.8f));
        }
    }
}

/// <summary>A question over any screen before something is lost. Nothing below it reacts meanwhile, and the safe answer is the one selected.</summary>
public partial class Dialog : MenuBase
{
    readonly List<MenuRow> _rows = []; readonly Card _card = new(); readonly string _title, _text, _icon; Control? _before; readonly PromptLabel _help = new("{Change} choose   {Accept} select   {Back} cancel", 13, true);
    public override IReadOnlyList<MenuRow> Rows => _rows;
    protected override bool Hover => true;

    /// <param name="yes">The answer that does it, in words: "Restart the stage", not "Yes".</param>
    public Dialog(string title, string text, string yes, string icon, Action act)
    {
        _title = title; _text = text; _icon = icon;
        _rows.Add(new TileRow("Cancel", "back", Close, centred: true)); _rows.Add(new TileRow(yes, icon, () => { Close(); act(); }, danger: true, centred: true));
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _card.Dialog = this; AddChild(_card); foreach (var row in _rows) _card.AddChild(row); _card.AddChild(_help); Resized += Arrange; Arrange();
        _before = GetViewport().GuiGetFocusOwner(); Modal = this; _rows[0].GrabFocus();
    }
    public override void _ExitTree() { if (Modal == this) Modal = null; }

    Rect2 Box => new((Size.X - 480) / 2, (Size.Y - 206) / 2, 480, 206);
    void Arrange()
    {
        var b = Box; for (int i = 0; i < 2; i++) { _rows[i].Position = new(b.Position.X + 16 + i * 228, b.End.Y - 62); _rows[i].Size = new(220, 46); }
        _help.Position = new(b.Position.X, b.End.Y + 8); _help.Size = new(b.Size.X, 24); _card.QueueRedraw();
    }

    void Close()
    {
        if (Modal == this) Modal = null; Visible = false; QueueFree();
        if (IsInstanceValid(_before) && _before!.IsVisibleInTree()) _before.GrabFocus();
    }
    protected override void Back() => Close();
    protected override void Sideways(int by) => Move(by);
    protected override void Move(int by) { if (Focused is { } at && _rows[Math.Clamp(_rows.IndexOf(at) + by, 0, 1)] is var to && to != at) { to.GrabFocus(); MenuSound.Play(MenuSound.Kind.Move); } }

    sealed partial class Card : Control
    {
        public Dialog Dialog = null!;
        public override void _Ready() => MouseFilter = MouseFilterEnum.Stop; // the mouse reaches nothing below
        public override void _Draw()
        {
            var b = Dialog.Box; DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.02f, 0.025f, 0.04f, 0.72f)); DrawRect(b, new Color("12161f")); Look.Board(this, b, 0.4f); DrawRect(b, Look.Line, false, 1);
            Look.Slant(this, new Rect2(b.Position + new Vector2(18, 22), new(64, 46)), Look.Bad); Icons.Draw(this, Dialog._icon, b.Position + new Vector2(50, 45), 32, Look.Ink);
            Look.Title(this, b.Position.X + 98, b.Position.Y + 53, Dialog._title, Look.Fit(Look.Head, Dialog._title, 24, b.Size.X - 114), Look.White); Look.Lines(this, b.Position.X + 20, b.Position.Y + 94, Dialog._text, 14, Look.Soft, b.Size.X - 40);
        }
    }
}
