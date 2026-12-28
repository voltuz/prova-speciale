using Godot;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-remember settings-file", several times in a row. Each start must come up the way the one before
/// was left; then it changes the camera and the window again. The file tells it which round this is. Needs a real window.
/// </summary>
public partial class RememberCheck(Main main) : Node
{
    // Camera and window at the end of each round.
    static readonly (int view, bool max)[] Rounds = [(2, true), (1, false), (0, true)];

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
        string counter = Settings.FileOverride + ".round"; int round = File.Exists(counter) ? int.Parse(File.ReadAllText(counter)) : 0;
        bool Max() => GetWindow().Mode == Window.ModeEnum.Maximized;
        await Wait(1.2);
        var want = round == 0 ? (view: 0, max: false) : Rounds[round - 1];
        bool ok = main.Camera.View == want.view && Max() == want.max;
        GD.Print($"REMEMBER {(ok ? "PASS" : "FAIL")}: start {round + 1} has camera {main.Camera.View} and {(Max() ? "a maximized" : "a normal")} window, {GetWindow().Size}");
        if (round < Rounds.Length)
        {
            while (main.Camera.View != Rounds[round].view)
                foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.C, Keycode = Key.C, Pressed = down }); await Wait(0.1); }
            GetWindow().Mode = Rounds[round].max ? Window.ModeEnum.Maximized : Window.ModeEnum.Windowed;
            await Wait(0.6);
            File.WriteAllText(counter, $"{round + 1}");
        }
        GetTree().Quit(ok ? 0 : 1); // no tidy goodbye: the choices must already be on disk
    }
}
