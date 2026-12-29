using Godot;

namespace RallyGame;

/// <summary>Started with "-- --check-switch". Changes between stage and test area through the menu and looks for trouble.</summary>
public partial class SwitchCheck : Node
{
    public static Main? Current;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        bool ok = true;
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, true), SceneTreeTimer.SignalName.Timeout);
        var args = OS.GetCmdlineUserArgs(); string first = Array.IndexOf(args, "--track") is var a and >= 0 ? args[a + 1] : "passo_del_falco"; float limit = 12 * Math.Max(1, Stages.Find(first).Route!.Length / 4000);
        foreach (string track in new[] { first, "test", first })
        {
            var before = Current;
            GetTree().Paused = true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Current!.Go(track);
            while (Current == before || Current == null) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double load = watch.Elapsed.TotalSeconds;
            await Wait(1.5);
            var car = Current!.Car; var from = car.GlobalPosition; bool stage = track != "test";
            static void Hold(bool on) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Space, Keycode = Key.Space, Pressed = on });
            if (stage) { Hold(true); await Wait(0.8); Hold(false); from = car.GlobalPosition; } // the handbrake starts the countdown
            // On a stage the car must wait for the countdown even at full throttle.
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Up, Keycode = Key.Up, Pressed = true });
            await Wait(2);
            float held = car.GlobalPosition.DistanceTo(from);
            await Wait(stage ? 5.2 : 4);
            float driven = car.GlobalPosition.DistanceTo(from);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Up, Keycode = Key.Up, Pressed = false });
            bool good = (stage ? held < 0.1f : held > 1) && driven > 12 && !GetTree().Paused && Current.IsStage == stage && load < limit;
            ok &= good;
            GD.Print($"SWITCH {(good ? "PASS" : "FAIL")}: {track} loads in {load:F1} s, {held:F2} m during the countdown time, {driven:F0} m after");
        }
        GetTree().Quit(ok ? 0 : 1);
    }
}
