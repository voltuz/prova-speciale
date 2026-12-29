using Godot;

namespace RallyGame;

/// <summary>
/// The 3D picture has 480 lines, whatever the monitor has; menus and text on top use all of its pixels. The layout is
/// measured in those 480 lines too, so a position means the same in both.
/// </summary>
public partial class Picture(ShaderMaterial post) : Node
{
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        GetViewport().SizeChanged += Fit;
        Fit();
    }
    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    /// <summary>Pixels of the monitor in one unit of the layout.</summary>
    public static float Sharp { get; private set; } = 2;

    void Fit()
    {
        var view = GetViewport(); var window = GetWindow().Size; var lines = view.GetVisibleRect().Size; if (window.Y < 1 || lines.Y < 1) return;
        view.Scaling3DMode = Viewport.Scaling3DModeEnum.Nearest;
        view.Scaling3DScale = Mathf.Min(1, lines.Y / window.Y);
        Sharp = window.Y / lines.Y;
        post.SetShaderParameter("grid", new Vector2(Mathf.Round(lines.X), Mathf.Round(lines.Y)));
    }

    /// <summary>The picture on screen in its 480 lines, for checks that measure it or keep it.</summary>
    public static Image Take(Viewport view)
    {
        var image = view.GetTexture().GetImage(); var size = (Vector2I)view.GetVisibleRect().Size.Round();
        if (image.GetSize() != size) image.Resize(size.X, size.Y, Image.Interpolation.Nearest);
        return image;
    }
}
