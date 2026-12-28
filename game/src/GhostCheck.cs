using Godot;

namespace RallyGame;

/// <summary>
/// Added by "-- --check-ghost" to an automatic stage run. Drives a little, then again with that drive as a ghost just ahead,
/// and requires that the ghost never flickers or shakes. With "--shots folder" it photographs a few frames in a row.
/// </summary>
public partial class GhostCheck(StageRun run, PlayerCar car, CarCamera camera) : Node
{
    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--shots"); string? shots = at >= 0 ? args[at + 1] : null;
        while (run.State != StageRun.Phase.Running || run.Clock < 14) await Frame();
        run.RaceThisRun(0.35f); // the ghost starts a third of a second ahead, so the gap grows and shrinks with speed
        while (run.State != StageRun.Phase.Running) await Frame();
        float last = 0, biggest = 0, near = 99, far = 0, most = 0, shake = 0, gapBefore = 0, stepBefore = 0; int switches = 0, frames = 0, shot = 0; bool shown = false;
        while (run.Clock < 11)
        {
            await Frame(); frames++;
            float s = run.GhostShown, gap = run.GhostGap;
            if (run.Clock > 1) { biggest = Mathf.Max(biggest, Mathf.Abs(s - last)); if (s > 0.031f != shown) switches++; near = Mathf.Min(near, gap); far = Mathf.Max(far, gap); most = Mathf.Max(most, s); if (frames > 80) shake = Mathf.Max(shake, Mathf.Abs(gap - gapBefore - stepBefore)); }
            stepBefore = gap - gapBefore; gapBefore = gap; last = s; shown = s > 0.031f;
            if (shots != null && run.Clock > 7 && shot < 4) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{shots}/ghost{shot++}.png"); }
        }
        bool ok = biggest < 0.03f && switches <= 2 && shake < 0.08f && most > 0.15f;
        GD.Print($"GHOST {(ok ? "PASS" : "FAIL")}: {frames} frames, gap {near:F1} to {far:F1} m, strongest {most:F2}, biggest change in one frame {biggest:F3}, switched on or off {switches} times, shaking {shake * 100:F1} cm");
        GetTree().Quit(ok ? 0 : 1);
    }
}
