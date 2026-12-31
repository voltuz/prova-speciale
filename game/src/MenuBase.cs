using Godot;

namespace RallyGame;

/// <summary>
/// What every menu screen shares: moving between rows with keyboard, gamepad or mouse, repeating while a direction is held,
/// accept, back and clear. A screen only says which rows it has.
/// </summary>
public abstract partial class MenuBase : PanelContainer
{
    public abstract IReadOnlyList<MenuRow> Rows { get; }
    /// <summary>Buttons side by side below the rows.</summary>
    protected virtual IReadOnlyList<MenuRow> Bottom => [];
    protected abstract void Back();
    /// <summary>False for a screen that leads back to nowhere: then the button does nothing, without a click.</summary>
    protected virtual bool HasBack => true;
    /// <summary>The key is back and the menu button in one.</summary>
    protected virtual void Escape() => GoBack();
    /// <summary>L1 and R1, or Q and E.</summary>
    protected virtual void Turn(int by) { }
    protected virtual void Start() => Back();
    /// <summary>A screen that needs every press for itself, such as while setting a control, returns true.</summary>
    protected virtual bool Takes(InputEvent e) => false;
    /// <summary>A question that has to be answered first. No other menu reacts while it is there.</summary>
    protected static MenuBase? Modal;
    bool Blocked => Modal != null && Modal != this;
    /// <summary>The mouse selects rows by pointing. Only when it moves, so what appears under a resting mouse changes nothing.</summary>
    protected virtual bool Hover => false;
    /// <summary>Seconds without reactions after the screen appears, for screens that pop up while driving.</summary>
    protected double Deaf;

    public MenuRow? Focused => GetViewport().GuiGetFocusOwner() as MenuRow;
    protected virtual void FocusFirst() => Rows[0].GrabFocus();

    protected virtual void Move(int by)
    {
        // The rows from top to bottom, then the buttons below. Both ends are ends: the player doesn't want it to go round.
        var at = Focused; var rows = Rows.ToList(); int n = rows.Count + (Bottom.Count > 0 ? 1 : 0);
        int i = at == null ? 0 : Bottom.Contains(at) ? rows.Count : Math.Max(0, rows.IndexOf(at));
        int next = at == null ? 0 : Math.Clamp(i + by, 0, n - 1); if (at != null && next == i) return; i = next;
        var to = i == rows.Count ? Bottom[0] : rows[i];
        // From one line of cards to another it goes straight up or down, not to the card chosen there last.
        if (at is CardRow { Quiet: true } from && to is CardRow { Quiet: true } line && from != line) line.Choose(line.Below(from.GlobalPosition.X + from.Place(from.Index).GetCenter().X));
        to.GrabFocus();
        MenuSound.Play(MenuSound.Kind.Move);
    }

    protected virtual void Sideways(int by)
    {
        if (Focused is not { } at) { FocusFirst(); return; }
        string before = at.State;
        if (Bottom.Contains(at)) Bottom[Math.Clamp(Bottom.ToList().IndexOf(at) + by, 0, Bottom.Count - 1)].GrabFocus();
        else at.Adjust(by);
        if (Focused != at || at.State != before) MenuSound.Play(MenuSound.Kind.Move);
    }

    protected virtual void Accept() { if (Focused is not { } at) return; MenuSound.Play(MenuSound.Kind.Accept); at.Accept(); }
    /// <summary>Puts a setting back to how the game came.</summary>
    void Reset() { if (Focused is not { AtDefault: false } at) return; MenuSound.Play(MenuSound.Kind.Back); at.Reset(); }
    void GoBack() { if (!HasBack) return; MenuSound.Play(MenuSound.Kind.Back); Back(); }

    readonly HashSet<JoyButton> _dpad = [];
    readonly HashSet<Key> _keys = [];
    Vector2 _stick;
    Vector2I _held;
    double _repeat;

    /// <summary>Forgets every held direction, so nothing moves by itself when a screen opens.</summary>
    protected void LetGo() { _stick = Vector2.Zero; _dpad.Clear(); _keys.Clear(); _held = Vector2I.Zero; }

    /// <summary>Direction held on the gamepad, one axis at a time.</summary>
    Vector2I Direction()
    {
        int x = (_dpad.Contains(JoyButton.DpadRight) ? 1 : 0) - (_dpad.Contains(JoyButton.DpadLeft) ? 1 : 0), y = (_dpad.Contains(JoyButton.DpadDown) ? 1 : 0) - (_dpad.Contains(JoyButton.DpadUp) ? 1 : 0);
        if (x == 0 && y == 0) { if (Mathf.Abs(_stick.Y) > 0.55f && Mathf.Abs(_stick.Y) >= Mathf.Abs(_stick.X)) y = Mathf.Sign(_stick.Y); else if (Mathf.Abs(_stick.X) > 0.55f) x = Mathf.Sign(_stick.X); }
        return y != 0 ? new(0, y) : new(x, 0);
    }

    void Step(Vector2I d) { if (d.Y != 0) Move(d.Y); else if (d.X != 0) Sideways(d.X); }

    void Steer()
    {
        var d = Direction();
        if (d == _held) return;
        _held = d; _repeat = 0.38; // held a little longer, it repeats
        Step(d);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (Blocked) { LetGo(); return; }
        if (Deaf > 0) { Deaf -= delta; return; }
        if (_held != Vector2I.Zero && (_repeat -= delta) <= 0) { _repeat = 0.085; Step(_held); }
    }

    static bool IsDpad(InputEventJoypadButton b) => b.ButtonIndex is JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight;
    static bool OnWheel(string action, InputEventJoypadButton b) => Prompts.Settings.Bindings[action].Any(k => k.Kind == BindKind.Button && k.Code == (int)b.ButtonIndex && k.Device == Binding.GuidOf(b.Device));

    public override void _Input(InputEvent e)
    {
        if (!Visible || Blocked || Deaf <= 0 && Takes(e)) return;
        if (Hover && Deaf <= 0 && e is InputEventMouseMotion { ButtonMask: 0 } mouse && Rows.FirstOrDefault(r => r.GetGlobalRect().HasPoint(mouse.Position)) is { } under)
        {
            if (under != Focused) under.GrabFocus();
            if (under.Point(mouse.Position - under.GlobalPosition)) MenuSound.Play(MenuSound.Kind.Move);
        }
        // Wheels, pedals and levers never move a menu. Left alone, Godot would take a brake pedal for a stick and scroll with it.
        if (e is InputEventJoypadMotion a && (Deaf > 0 || !Prompts.IsGamepad(a.Device))) { GetViewport().SetInputAsHandled(); return; }
        if (Deaf > 0) return;
        bool used = true;
        switch (e)
        {
            case InputEventKey { Pressed: true } k:
                // A key that was already down when the screen opened, such as the throttle, doesn't move anything.
                if (!k.Echo) _keys.Add(k.PhysicalKeycode); else if (!_keys.Contains(k.PhysicalKeycode)) break;
                switch (k.PhysicalKeycode)
                {
                    case Key.Up: Move(-1); break;
                    case Key.Down: Move(1); break;
                    case Key.Left: Sideways(-1); break;
                    case Key.Right: Sideways(1); break;
                    case Key.Enter or Key.KpEnter or Key.Space when !k.Echo: Accept(); break;
                    case Key.Escape when !k.Echo: Escape(); break;
                    case Key.Delete when !k.Echo: Focused?.Clear(); break;
                    case Key.Backspace when !k.Echo: Reset(); break;
                    case Key.Q or Key.Pageup when !k.Echo: Turn(-1); break;
                    case Key.E or Key.Pagedown when !k.Echo: Turn(1); break;
                    case Key.Tab when !k.Echo: Turn(k.ShiftPressed ? -1 : 1); break;
                    default: used = false; break;
                }
                break;
            case InputEventJoypadButton b when Prompts.IsGamepad(b.Device) || IsDpad(b):
                if (b.ButtonIndex is JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight) { if (b.Pressed) _dpad.Add(b.ButtonIndex); else _dpad.Remove(b.ButtonIndex); Steer(); }
                else if (b.Pressed)
                    switch (b.ButtonIndex)
                    {
                        case JoyButton.A: Accept(); break;
                        case JoyButton.B: GoBack(); break;
                        case JoyButton.Start: MenuSound.Play(MenuSound.Kind.Back); Start(); break;
                        case JoyButton.Y: Focused?.Clear(); break;
                        case JoyButton.X: Reset(); break;
                        case JoyButton.LeftShoulder: Turn(-1); break;
                        case JoyButton.RightShoulder: Turn(1); break;
                    }
                break;
            case InputEventJoypadButton { Pressed: true } b when OnWheel(Controls.MenuAccept, b): Accept(); break;
            case InputEventJoypadButton { Pressed: true } b when OnWheel(Controls.MenuBack, b): GoBack(); break;
            case InputEventJoypadMotion m when Prompts.IsGamepad(m.Device):
                if (m.Axis == JoyAxis.LeftX) _stick.X = m.AxisValue; else if (m.Axis == JoyAxis.LeftY) _stick.Y = m.AxisValue;
                Steer();
                break;
            default: used = false; break;
        }
        // Godot's own focus handling must not act on the same press again. (The scene may be gone after a stage change.)
        if (used && IsInsideTree()) { Prompts.Notice(e); GetViewport().SetInputAsHandled(); }
    }
}

/// <summary>Small clicks for the menus, made in code. One node serves every screen.</summary>
public partial class MenuSound : AudioStreamPlayer
{
    public enum Kind { Move, Accept, Back }
    static MenuSound? _now;
    readonly AudioStreamWav[] _clicks = [Make(1500, 1500, 0.022f, 0.16f), Make(880, 1320, 0.075f, 0.26f), Make(760, 520, 0.065f, 0.22f)];
    /// <summary>How many were asked for. For the automatic check.</summary>
    public static int Count { get; private set; }

    public override void _Ready() { ProcessMode = ProcessModeEnum.Always; _now = this; }
    public override void _ExitTree() { if (_now == this) _now = null; }

    public static void Play(Kind kind)
    {
        Count++;
        if (_now is not { } p || Prompts.Settings.Volume < 0.01f) return;
        p.Stream = p._clicks[(int)kind];
        p.Play();
    }

    /// <summary>A short tick that jumps from one pitch to another halfway and dies away.</summary>
    static AudioStreamWav Make(float first, float second, float seconds, float loud)
    {
        const int Rate = 22050; int n = (int)(Rate * seconds); var data = new byte[n * 2]; float phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n; phase += Mathf.Tau * (t < 0.45f ? first : second) / Rate;
            float shape = Mathf.Min(1, i / 20f) * Mathf.Pow(1 - t, 2); // no hard edges, or it crackles
            short v = (short)(Mathf.Sign(Mathf.Sin(phase)) * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(phase))) * shape * loud * 32767);
            data[i * 2] = (byte)v; data[i * 2 + 1] = (byte)(v >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
    }
}
