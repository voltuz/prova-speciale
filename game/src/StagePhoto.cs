using Godot;

namespace RallyGame;

/// <summary>
/// Started with "-- --photo file.png --track name --at metres". Takes the picture of a stage for the main menu: the car on
/// the road at that place, seen from behind. Needs a window.
/// </summary>
public partial class StagePhoto(World world, CarCamera camera, PlayerCar car, Hud hud, string file) : Node
{
    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var args = OS.GetCmdlineUserArgs(); float at = float.Parse(args[Array.IndexOf(args, "--at") + 1]);
        int i = world is StageWorld s ? s.Route.IndexAt(at) : (int)(at / world.Spacing) % world.Count;
        hud.Visible = false; camera.SetProcess(false);
        car.Teleport(world.ResetPose(new(world.Point(i).X, 0, world.Point(i).Y)));
        await ToSignal(GetTree().CreateTimer(2), SceneTreeTimer.SignalName.Timeout); // the car settles on its springs
        var t = car.GlobalTransform; Vector3 ahead = -t.Basis.Z, right = t.Basis.X;
        camera.Fov = 52; camera.LookAtFromPosition(t.Origin - ahead * 6.2f - right * 1.1f + Vector3.Up * 1.9f, t.Origin + ahead * 9 + right * 0.8f + Vector3.Up * 0.5f, Vector3.Up);
        for (int k = 0; k < 4; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        int w = Math.Min(image.GetWidth(), image.GetHeight() * 16 / 9); image = image.GetRegion(new((image.GetWidth() - w) / 2, 0, w, image.GetHeight()));
        image.Resize(320, 180, Image.Interpolation.Lanczos); image.SavePng(file);
        GetTree().Quit();
    }
}
