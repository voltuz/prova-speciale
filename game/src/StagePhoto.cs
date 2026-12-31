using Godot;

namespace RallyGame;

/// <summary>
/// Started with "-- --photo folder --track name --at 330/12/a,2500/20.5/b". Takes the pictures of a stage for the menus, each
/// given as metres, hour and view: a from behind the car, b from the front, c from high behind. Needs a window; its shape is
/// the shape of the pictures.
/// </summary>
public partial class StagePhoto(World world, CarCamera camera, PlayerCar car, Hud hud, SkyLight sky, string folder) : Node
{
    public override void _Input(InputEvent e) => GetViewport().SetInputAsHandled();

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var args = OS.GetCmdlineUserArgs(); string id = args[Array.IndexOf(args, "--track") + 1]; int n = 0;
        hud.Visible = false; camera.SetProcess(false); car.Controls.Deaf = true; car.Controls.AutoDriver = _ => new RallySim.CarInput { Brake = 0.04f }; // whoever touches a wheel or gamepad meanwhile must not steer the picture
        foreach (string shot in args[Array.IndexOf(args, "--at") + 1].Split(','))
        {
            var part = shot.Split('/'); float at = float.Parse(part[0]); sky.Set(float.Parse(part[1])); string view = part[2]; float side = view.EndsWith('-') ? -1 : 1;
            int i = world is StageWorld s ? s.Route.IndexAt(at) : (int)(at / world.Spacing) % world.Count;
            car.Teleport(world.ResetPose(new(world.Point(i).X, 0, world.Point(i).Y)));
            await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout); // the car settles on its springs
            var t = car.GlobalTransform; Vector3 ahead = -t.Basis.Z, right = t.Basis.X * side;
            var (from, to, fov) = view[0] switch
            {
                'b' => (t.Origin + ahead * 6.6f + right * 1.9f + Vector3.Up * 0.55f, t.Origin - ahead * 3 - right * 0.4f + Vector3.Up * 0.75f, 46f),
                'c' => (t.Origin - ahead * 13 - right * 1.5f + Vector3.Up * 5.5f, t.Origin + ahead * 22 + right * 1.5f, 50f),
                _ => (t.Origin - ahead * 6.2f - right * 1.1f + Vector3.Up * 1.9f, t.Origin + ahead * 9 + right * 0.8f + Vector3.Up * 0.5f, 50f),
            };
            camera.Fov = fov; camera.LookAtFromPosition(from, to, Vector3.Up);
            for (int k = 0; k < 6; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Picture.Take(GetViewport()).SavePng($"{folder}/stage_{id}_{++n}.png");
        }
        GetTree().Quit();
    }
}
