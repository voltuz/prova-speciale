using Godot;

namespace RallyGame;

/// <summary>
/// One screen of the main menu. It draws its own signs and panels and holds its rows, which are placed again whenever the
/// window changes. X0 and X1 are the edges to stay within: on a very wide monitor the outermost sides stay free.
/// </summary>
public abstract partial class MenuScreen : Control
{
    public FrontEnd F = null!;
    public readonly List<MenuRow> Rows = [];
    /// <summary>The row that has the focus when the screen opens.</summary>
    public int First;
    readonly List<(Control what, Func<Rect2> place)> _placed = [];
    protected float W => Size.X;
    protected float H => Size.Y;
    protected float X0 => Mathf.Max(28, (W - 1240) / 2);
    protected float X1 => W - X0;
    protected float Wide => X1 - X0;
    float _age, _since = 1;
    /// <summary>Settles from 0 to 1 after the choice changed, for what fades in anew.</summary>
    protected float Fresh => Look.Ease(_since / 0.25f);

    /// <summary>L1 and R1.</summary>
    public virtual void Turn(int by) { }

    /// <summary>Makes the rows.</summary>
    protected abstract void Build();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore;
        Build(); Resized += Arrange; Arrange(); Modulate = Colors.Transparent;
    }

    protected T Add<T>(T row, Func<Rect2> place) where T : MenuRow { Rows.Add(row); Put(row, place); return row; }
    protected void Put(Control what, Func<Rect2> place) { _placed.Add((what, place)); AddChild(what); }
    protected void Arrange() { foreach (var (what, place) in _placed) { var r = place(); what.Position = r.Position; what.Size = r.Size; } QueueRedraw(); }
    /// <summary>Something else was chosen: draw it, fading in.</summary>
    protected void Renew() { _since = 0; QueueRedraw(); }

    public override void _Process(double delta)
    {
        if (!F.Visible) return;
        if (_age < 0.25f) { _age += (float)delta; float k = Look.Ease(_age / 0.22f); Modulate = new(1, 1, 1, k); foreach (var (what, place) in _placed) what.Position = place().Position + new Vector2(0, (1 - k) * 16); }
        if (_since < 0.3f) { _since += (float)delta; QueueRedraw(); }
    }
}

/// <summary>Pictures of a stage behind a screen: they drift slowly and fade from one to the next.</summary>
public partial class Slides : Control
{
    const float Each = 7, Fade = 1.1f;
    StageInfo? _stage; int _at; float _t; Texture2D? _before; float _oldT;
    /// <summary>1 shows them fully, 0 lets the garage through.</summary>
    public float Want; float _shown;
    /// <summary>Set for a screen that has a lot to read.</summary>
    public float Dark; float _dark;
    public bool Night;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Linear;
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/photo.gdshader") };
    }

    public void Show(StageInfo stage)
    {
        if (stage == _stage) return;
        Leave(); _stage = stage; _at = 0;
    }
    void Leave() { _before = Now; _oldT = _t; _t = 0; }
    Texture2D? Now => _stage is { Photos.Length: > 0 } s ? s.Photos[_at % s.Photos.Length] : null;

    public override void _Process(double delta)
    {
        float d = (float)delta; _shown = Mathf.MoveToward(_shown, Want, d * 3.5f); _dark = Mathf.MoveToward(_dark, Dark, d * 2.5f); Visible = _shown > 0; if (!Visible) return;
        _t += d; _oldT += d; if (_t > Each) { Leave(); _at++; }
        QueueRedraw();
    }

    void One(Texture2D t, float time, int way, float alpha)
    {
        var size = t.GetSize(); float k = Mathf.Max(Size.X / size.X, Size.Y / size.Y) * 1.07f; var shown = size * k; float move = Mathf.Clamp(time / (Each + Fade), 0, 1);
        DrawTextureRect(t, new Rect2((Size.X - shown.X) * (way % 2 == 0 ? move : 1 - move), (Size.Y - shown.Y) / 2, shown), false, new Color(1, 1, 1, alpha));
    }

    public override void _Draw()
    {
        if (Now is not { } now) return;
        float fade = _before == null ? 1 : Mathf.SmoothStep(0, 1, _t / (_at == 0 ? 0.35f : Fade)); if (fade < 1 && _before != null) One(_before, _oldT, _at + 1, _shown); One(now, _t, _at, _shown * fade);
        if (_dark > 0) DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.04f, 0.06f, _dark * _shown));
    }
}
