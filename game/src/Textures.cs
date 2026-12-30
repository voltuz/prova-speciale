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

    /// <summary>Car paint: like any other surface, but sky, horizon and ground show in it, and the sun as a highlight. That is what makes curves readable.</summary>
    public static ShaderMaterial Paint(Color tint, Texture2D? tex) { var m = Material(tint, tex); m.SetShaderParameter("gloss", 1f); return m; }

    // A mud flap: UV.y runs from its bolts, 0, to its lower edge, 1. Each vertex goes to its place on a sheet that bends evenly from one angle to the other.
    const string Bend = """
        uniform vec4 hinge[4]; // for each wheel: middle, height and depth of the line it hangs from, and the length below it
        uniform vec4 swing[4]; // angle at the bolts, angle at the lower edge, to the right, twist
        uniform vec4 rests;    // angle at which each was built
        uniform float halfway; // between front and rear, along the car

        void bend(inout vec3 p, inout vec3 n, float s) {
            int k = (p.x > 0.0 ? 1 : 0) + (p.z > halfway ? 2 : 0); vec4 h = hinge[k], g = swing[k]; if (s <= 0.0 || h.w <= 0.0) return;
            float off = p.z - (h.z + h.w * s * tan(rests[k])), a = g.x, d = g.y - g.x + g.w * (p.x - h.x) * 6.0; if (abs(d) < 0.001) d = 0.001; float e = a + d * s, len = h.w / cos(rests[k]);
            p.y = h.y - len * (sin(e) - sin(a)) / d + off * sin(e); p.z = h.z + len * (cos(a) - cos(e)) / d + off * cos(e); p.x += len * s * sin(g.z);
            float t = e - rests[k]; n = vec3(n.x, n.y * cos(t) - n.z * sin(-t), n.y * sin(-t) + n.z * cos(t));
        }

        void vertex() {
            bend(VERTEX, NORMAL, UV.y);
        """;
    static Shader? _flap;
    public static ShaderMaterial Flap(Color tint)
    {
        var m = new ShaderMaterial { Shader = _flap ??= new Shader { Code = Ps1.Code.Replace("void vertex() {", Bend) } }; m.SetShaderParameter("tint", tint); return m;
    }

    /// <summary>No texture: meshes bring their own colours.</summary>
    public static readonly ShaderMaterial Plain = Material(Colors.White);

    /// <summary>The same for the glass of street lamps: glows when they are on.</summary>
    public static readonly ShaderMaterial StreetLamp = Glowing("street", 3);
    static ShaderMaterial Glowing(string what, float strength) { var m = Material(Colors.White); m.SetShaderParameter(what, strength); return m; }

    static readonly Dictionary<string, ShaderMaterial> Cache = [];
    /// <summary>A texture from res://textures, one shared material each.</summary>
    public static ShaderMaterial Named(string name) =>
        Cache.TryGetValue(name, out var m) ? m : Cache[name] = Material(Colors.White, GD.Load<Texture2D>($"res://textures/{name}.png"));

    /// <summary>A house front with a second picture of its lit windows.</summary>
    public static ShaderMaterial House(string name) { var m = Named(name); m.SetShaderParameter("lit", GD.Load<Texture2D>($"res://textures/{name}_lit.png")); return m; }

    // Road signs throw light back to where it comes from: in the headlights they are the brightest thing around.
    const string Plainly = "/ PI; // throws back", Brightly = "/ PI; if (!LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += 1.6 * pow(max(dot(VIEW, LIGHT), 0.0), 60.0) * ATTENUATION * LIGHT_COLOR / PI;";
    static readonly Dictionary<string, Shader> Signs = [];
    /// <summary>A road sign. With holes, its picture has transparent parts.</summary>
    public static ShaderMaterial Sign(string name, bool holes = false)
    {
        if (Cache.TryGetValue("sign:" + name, out var m)) return m;
        string file = holes ? "ps1_cutout" : "ps1"; if (!Signs.TryGetValue(file, out var shader)) Signs[file] = shader = new Shader { Code = GD.Load<Shader>($"res://shaders/{file}.gdshader").Code.Replace(Plainly, Brightly) };
        m = new ShaderMaterial { Shader = shader }; m.SetShaderParameter("tex", GD.Load<Texture2D>($"res://textures/{name}.png")); return Cache["sign:" + name] = m;
    }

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
