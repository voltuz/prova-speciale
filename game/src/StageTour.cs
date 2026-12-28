using Godot;

namespace RallyGame;

/// <summary>Started with "-- --tour folder --track name". Photographs a stage along the way, without driving it.</summary>
public partial class StageTour(StageWorld world, CarCamera camera, PlayerCar car, Hud hud, string folder) : Node
{
    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        camera.SetProcess(false);
        hud.Visible = false;
        var r = world.Route; int n = 0;
        async Task Shot(string name)
        {
            for (int k = 0; k < 3; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
        }
        var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--at");
        if (Array.IndexOf(args, "--crowd") is var c and >= 0) world.BuildCrowd(int.Parse(args[c + 1]));
        float[] places = at >= 0 ? [.. args[at + 1].Split(',').Select(float.Parse)] : [10, 330, 560, 690, 790, 925, 1010, 1250, 1540, 1830, 1960, 2215, 2480, 2640, 2800, 2960, 3230, 3480, 3700, 3870];
        foreach (float m in places)
        {
            int i = r.IndexAt(m); var d = new Vector3(r.Dir[i].X, 0, r.Dir[i].Y);
            car.Teleport(world.PoseAt(i + 4));
            var p = new Vector3(r.Pos[i].X, r.Pos[i].Y, r.Pos[i].Z);
            camera.Fov = 64;
            camera.LookAtFromPosition(p + Vector3.Up * 2.1f, p + d * 12 + Vector3.Up * (1.0f + 12 * (r.Pos[Math.Min(i + 8, r.Count - 1)].Y - r.Pos[i].Y) / 16), Vector3.Up);
            await Shot($"tour{n++:00}");
        }
        if (world.Id == "passo_del_falco") foreach (var (name, m, up, back, side) in new[] { ("air_village", 760f, 75f, 95f, 60f), ("air_hairpins", 2150f, 120f, 170f, -90f), ("air_gorge", 2812f, 26f, 48f, 58f), ("air_bridge", 940f, 14f, 6f, 52f) })
        {
            int i = r.IndexAt(m); var d = new Vector3(r.Dir[i].X, 0, r.Dir[i].Y); var p = new Vector3(r.Pos[i].X, r.Pos[i].Y, r.Pos[i].Z);
            camera.LookAtFromPosition(p - d * back + d.Cross(Vector3.Up) * side + Vector3.Up * up, p, Vector3.Up);
            await Shot(name);
        }
        // A close look at the people, high above everything else.
        foreach (bool summer in new[] { false, true })
        {
            var spot = new Vector3(0, summer ? 700 : 600, 0); world.LineUp(spot, summer);
            camera.Fov = 30; camera.LookAtFromPosition(spot + new Vector3(0, 1.7f, 9.6f), spot + new Vector3(0, 1.25f, 0), Vector3.Up);
            await Shot(summer ? "people_summer" : "people_alps");
        }
        // Real frame times at the heaviest places, chase camera height.
        string speeds = "";
        foreach (float m in new[] { 330f, 790f, 1250f, 2215f, 3480f })
        {
            int i = r.IndexAt(m); var p = world.PoseAt(i); camera.GlobalTransform = p.Translated(Vector3.Up * 1.6f); car.Teleport(world.PoseAt(i + 4));
            for (int k = 0; k < 15; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var watch = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 120; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            speeds += $"{m:F0} m: {120 / watch.Elapsed.TotalSeconds:F0} fps  ";
        }
        GD.Print($"TOUR frame rate {speeds}");
        GD.Print($"TOUR {n} pictures, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000}k triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draw calls");
        GetTree().Quit();
    }
}
