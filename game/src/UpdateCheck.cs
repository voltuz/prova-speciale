using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-update 0.13.1". The finished game takes itself for that version, asks the real GitHub, and if there is a newer
/// one updates itself the way a player would. The new version then does a check of its own, with its output in "restarted.log" beside
/// the exe, so run this only with a copy of the game. With its own version it only looks.
/// </summary>
public partial class UpdateCheck(Main main, string version) : Node
{
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, true), SceneTreeTimer.SignalName.Timeout);
    static void Say(bool ok, string what) => GD.Print($"UPDATE {(ok ? "PASS" : "FAIL")}: {what}");

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; await Wait(0.3);
        var u = Updater.Shared; u.Current = GameRelease.Number(version); u.StartWith = ["--headless", "--fixed-fps", "60", "--log-file", Path.Combine(Path.GetDirectoryName(u.Exe ?? "") ?? "", "restarted.log"), "--", "--check"];
        u.Look(); var watch = System.Diagnostics.Stopwatch.StartNew(); while (u.Now.Step is Updater.Step.Unknown or Updater.Step.Looking && watch.Elapsed.TotalSeconds < 40) await Wait(0.05);
        bool found = u.Now.Step is Updater.Step.Available or Updater.Step.Newest; Say(found, $"version {version} asks GitHub: {u.Now.Step} {u.Now.Found?.Name} {u.Now.Problem} after {watch.Elapsed.TotalSeconds:F1} s");
        if (u.Now.Step != Updater.Step.Available) { GetTree().Quit(found ? 0 : 1); return; }
        await Wait(0.3); main.Front!.OpenUpdates(); await Wait(0.2);
        var row = main.Menu.Focused as UpdateRow; Say(row != null, $"the row says \"{row?.State}\""); if (row == null) { GetTree().Quit(1); return; }
        watch.Restart(); row.Accept(); int steps = 0; string shown = "";
        while (u.Now.Step == Updater.Step.Loading && watch.Elapsed.TotalSeconds < 300) { if (row.State != shown) { shown = row.State; steps++; } await Wait(0.02); }
        // From here on the row has closed the game by itself, unless something went wrong.
        Say(u.Now.Step == Updater.Step.Ready && steps > 5, $"loaded and unpacked in {watch.Elapsed.TotalSeconds:F1} s, {steps} steps shown {u.Now.Problem}");
        await Wait(1); Say(false, $"the game is still running: {u.Now.Step} {u.Now.Problem}"); GetTree().Quit(1);
    }
}
