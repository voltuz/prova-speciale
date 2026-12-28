using Godot;

namespace RallyGame;

/// <summary>Small painted textures, made in code so there are no image files to manage yet.</summary>
public static class Textures
{
    static readonly Shader Ps1 = GD.Load<Shader>("res://shaders/ps1.gdshader");

    public static ShaderMaterial Material(Color tint, Texture2D? tex = null)
    {
        var m = new ShaderMaterial { Shader = Ps1 };
        m.SetShaderParameter("tint", tint);
        if (tex != null) m.SetShaderParameter("tex", tex);
        return m;
    }

    /// <summary>No texture: meshes bring their own colours.</summary>
    public static readonly ShaderMaterial Plain = Material(Colors.White);

    static readonly Dictionary<string, ShaderMaterial> Cache = [];
    /// <summary>A texture from res://textures, one shared material each.</summary>
    public static ShaderMaterial Named(string name) =>
        Cache.TryGetValue(name, out var m) ? m : Cache[name] = Material(Colors.White, GD.Load<Texture2D>($"res://textures/{name}.png"));

    /// <summary>The same with holes where the picture is transparent, visible from both sides.</summary>
    public static ShaderMaterial Cutout(string name)
    {
        if (Cache.TryGetValue("cut:" + name, out var m)) return m;
        m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ps1_cutout.gdshader") };
        m.SetShaderParameter("tex", GD.Load<Texture2D>($"res://textures/{name}.png"));
        return Cache["cut:" + name] = m;
    }

    /// <summary>For small lettering such as gauges: filtered, so it stays readable when it is only a few pixels tall.</summary>
    public static ShaderMaterial SmoothMaterial(string path)
    {
        var image = GD.Load<Texture2D>(path).GetImage();
        image.GenerateMipmaps();
        var shader = new Shader { Code = Ps1.Code.Replace("filter_nearest", "filter_linear_mipmap") };
        var m = new ShaderMaterial { Shader = shader };
        m.SetShaderParameter("tex", ImageTexture.CreateFromImage(image));
        m.SetShaderParameter("tint", new Color(1.5f, 1.5f, 1.5f)); // lit from behind
        return m;
    }

    /// <summary>Speckled colour. Patches repeat seamlessly.</summary>
    public static ImageTexture Speckle(Color a, Color b, float grain, int seed, Func<int, int, Color, Color>? extra = null)
    {
        const int N = 64;
        var img = Image.CreateEmpty(N, N, false, Image.Format.Rgb8);
        var rng = new Random(seed);
        var coarse = new float[8, 8];
        for (int i = 0; i < 64; i++) coarse[i % 8, i / 8] = rng.NextSingle();
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float t = coarse[x / 8, y / 8] * 0.45f + rng.NextSingle() * 0.55f;
                Color c = a.Lerp(b, t);
                if (rng.NextSingle() < grain) c = c.Darkened(0.25f);
                img.SetPixel(x, y, extra?.Invoke(x, y, c) ?? c);
            }
        return ImageTexture.CreateFromImage(img);
    }
}
