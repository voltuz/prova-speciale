using Godot;

namespace RallyGame;

/// <summary>
/// The whole monitor or a window, as the settings say, and Alt+Enter, which switches between them at any moment. It has to see
/// that Enter before the menus and the replay do, or they would take it as accept: input goes to the last node first, so Main
/// adds this one behind all its other children.
/// </summary>
public partial class FullScreen(Settings settings) : Node
{
    /// <summary>The player pressed Alt+Enter.</summary>
    public Action Switched = () => { };
    static bool _taken;
    /// <summary>Whether this key is being held for Alt+Enter, so it must not count for anything it is bound to.</summary>
    public static bool Took(Key key) => _taken && key is (Key.Enter or Key.KpEnter);

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { PhysicalKeycode: Key.Enter or Key.KpEnter } k) return;
        bool first = k.Pressed && !k.Echo; if (first) _taken = k.AltPressed;
        if (!_taken) return; // repeats and letting go belong to the press before them, even if Alt is up again by then
        GetViewport().SetInputAsHandled();
        if (first) { settings.Fullscreen = !settings.Fullscreen; Fit(); Switched(); }
    }

    /// <summary>Makes the window fit the setting. Out of fullscreen it comes back as it was, maximized or not.</summary>
    public void Fit()
    {
        var window = GetWindow(); var mode = window.Mode; if (mode == Window.ModeEnum.Minimized || settings.Fullscreen == (mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen)) return;
        window.Mode = settings.Fullscreen ? Window.ModeEnum.ExclusiveFullscreen : settings.Maximized ? Window.ModeEnum.Maximized : Window.ModeEnum.Windowed;
    }
}
