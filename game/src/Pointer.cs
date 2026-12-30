using Godot;

namespace RallyGame;

/// <summary>
/// Hides the mouse as soon as a gamepad or a steering wheel is used, and while driving once it has been still for two seconds.
/// Moving it brings it back.
/// </summary>
public partial class Pointer : Node
{
    /// <summary>Whether the player is driving or watching, with no menu open.</summary>
    public Func<bool> Driving = () => false;
    /// <summary>Stays as it is from one scene to the next.</summary>
    public static bool Hidden { get; private set; }

    const double Still = 2;
    /// <summary>Pixels the mouse has to move, and how far an axis. Force feedback shakes the desk, and pedals are never quite still.</summary>
    const float Moved = 6, Turned = 0.25f;
    double _still; Vector2? _at;
    readonly Dictionary<(int device, JoyAxis axis), float> _axes = [];

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;
    // From the window itself: the menus keep what they use, so it would never get as far as _Input here.
    public override void _EnterTree() => GetWindow().WindowInput += Look;
    public override void _ExitTree() => GetWindow().WindowInput -= Look;

    void Look(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseMotion m:
                // Measured from where it last came to rest, so shaking on the spot never adds up.
                _at ??= m.Position; if (m.Position.DistanceTo(_at.Value) < Moved) return;
                _at = m.Position; Show(true); break;
            case InputEventMouseButton: Show(true); break;
            case InputEventJoypadButton { Pressed: true }: Show(false); break;
            case InputEventJoypadMotion a:
                if (Mathf.Abs(a.AxisValue - _axes.GetValueOrDefault((a.Device, a.Axis))) < Turned) return;
                _axes[(a.Device, a.Axis)] = a.AxisValue; Show(false); break;
        }
    }

    void Show(bool on)
    {
        _still = 0; if (Hidden == !on) return;
        Hidden = !on; Input.MouseMode = on ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Hidden;
    }

    public override void _Process(double delta)
    {
        if (!Driving()) { _still = 0; return; }
        if ((_still += delta) > Still) Show(false);
    }
}

/// <summary>Frames per second in the top left corner, over everything else.</summary>
public partial class FpsMeter : CanvasLayer
{
    public Settings Settings = null!;
    /// <summary>What it shows now, 0 while it is off.</summary>
    public int Shown { get; private set; }
    readonly Plate _plate = new(); int _frames; ulong _since;

    public override void _Ready() { ProcessMode = ProcessModeEnum.Always; Layer = 10; Visible = false; _plate.Meter = this; AddChild(_plate); }

    public override void _Process(double delta)
    {
        if (!Settings.ShowFps) { Visible = false; Shown = 0; _since = 0; return; }
        ulong now = Time.GetTicksUsec(); if (_since == 0) { _since = now; _frames = 0; return; }
        // Counted over half a second, or nobody could read it.
        _frames++; if (now - _since < 500_000) return;
        Shown = Mathf.RoundToInt(_frames * 1e6 / (now - _since)); _since = now; _frames = 0; Visible = true; _plate.QueueRedraw();
    }

    sealed partial class Plate : Node2D
    {
        public FpsMeter Meter = null!;
        public override void _Draw()
        {
            string s = $"{Meter.Shown} fps"; DrawRect(new Rect2(0, 0, Look.Wide(Look.Body, s, 12) + 12, 17), new Color(0.03f, 0.035f, 0.05f, 0.8f)); Look.Text(this, 6, 13, s, 12, Look.Good);
        }
    }
}
