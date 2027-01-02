using Godot;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-remember settings-file", several times in a row. Each start must come up the way the one before
/// was left; then it changes the camera and the window again. The file tells it which round this is. Needs a real window.
/// </summary>
public partial class RememberCheck(Main main) : Node
{
    // Camera and window at the end of each round. One start more than there are rounds shows them all.
    static readonly (int view, Window.ModeEnum window)[] Rounds = [(2, Window.ModeEnum.Maximized), (1, Window.ModeEnum.Windowed), (0, Window.ModeEnum.Maximized), (0, Full), (1, Window.ModeEnum.Maximized)];
    const Window.ModeEnum Full = Window.ModeEnum.ExclusiveFullscreen;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
        string counter = Settings.FileOverride + ".round"; int round = File.Exists(counter) ? int.Parse(File.ReadAllText(counter)) : 0;
        await Wait(1.2);
        var want = round == 0 ? (view: 0, window: Window.ModeEnum.Windowed) : Rounds[round - 1];
        bool ok = main.Camera.View == want.view && GetWindow().Mode == want.window;
        GD.Print($"REMEMBER {(ok ? "PASS" : "FAIL")}: start {round + 1} has camera {main.Camera.View} and window {GetWindow().Mode}, {GetWindow().Size}");
        if (round < Rounds.Length)
        {
            while (main.Camera.View != Rounds[round].view)
                foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.C, Keycode = Key.C, Pressed = down }); await Wait(0.1); }
            // Into fullscreen and out of it with Alt+Enter, which has to bring back the window from before by itself.
            if ((Rounds[round].window == Full) != (GetWindow().Mode == Full)) foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Enter, Keycode = Key.Enter, AltPressed = true, Pressed = down }); await Wait(0.1); }
            else GetWindow().Mode = Rounds[round].window;
            await Wait(0.6);
            File.WriteAllText(counter, $"{round + 1}");
        }
        GetTree().Quit(ok ? 0 : 1); // no tidy goodbye: the choices must already be on disk
    }
}
