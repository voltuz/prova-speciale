using Godot;
using RallySim;
using N = System.Numerics;

namespace RallyGame;

/// <summary>
/// The sky over the place being driven, its light, and the clock, which runs in real time. sim/Daylight.cs knows where sun and
/// moon stand; this puts it on screen. One light serves as sun and, once that has gone, as moon.
/// </summary>
public partial class SkyLight : Node3D
{
    public Daylight Day = null!;
    /// <summary>Local time in hours. Runs past 24 into the next day.</summary>
    public double Hour = Daylight.DefaultHour;
    public World World = null!;
    /// <summary>Where the light matters: near the car.</summary>
    public Func<Vector3> Here = () => Vector3.Zero;
    public Godot.Environment Env { get; private set; } = null!;
    public DirectionalLight3D Light { get; private set; } = null!;
    public SkyState Now { get; private set; }
    /// <summary>1 with a clear view of the sun or moon, 0 while a hill stands before it.</summary>
    public float Open { get; private set; } = 1;
    /// <summary>A replay shows its own hour, so the clock waits.</summary>
    public bool Waiting;
    /// <summary>A television camera, which turns up its sensitivity in the dark.</summary>
    public bool Television;
    readonly ShaderMaterial _sky = new() { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
    double _wait, _shown = double.NaN; float _want = 1;

    static Vector3 V(N.Vector3 v) => new(v.X, v.Y, v.Z);
    static Color C(N.Vector3 v) => new(v.X, v.Y, v.Z);
    static Vector3 Linear(N.Vector3 v) { var c = C(v).SrgbToLinear(); return new(c.R, c.G, c.B); }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        Env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size32, ProcessMode = Sky.ProcessModeEnum.Incremental },
            AmbientLightSource = Godot.Environment.AmbientSource.Color, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth, FogDepthBegin = 60, FogSkyAffect = 0,
        };
        AddChild(new WorldEnvironment { Environment = Env });
        AddChild(Light = new DirectionalLight3D { ShadowEnabled = true, DirectionalShadowMaxDistance = 95, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off });
        Set(Hour);
    }

    /// <summary>Sets the clock, and the light with it at once.</summary>
    public void Set(double hour) { Hour = hour; Show(); Open = _want; Shine(); }

    public override void _Process(double delta)
    {
        if (!Waiting) Hour += delta / 3600;
        if ((_wait -= delta) <= 0 || Math.Abs(Hour - _shown) > 0.02) Show();
        Open = Mathf.MoveToward(Open, _want, (float)delta * 0.5f); // driving out of the shadow of a hill takes a moment
        Shine();
    }

    void Shine()
    {
        float gain = Television ? 1 + 1.4f * Now.Dark : 1; Env.AmbientLightEnergy = Now.AmbientEnergy * gain;
        Light.LightEnergy = Now.KeyEnergy * Open * gain; Light.Visible = Light.LightEnergy > 0.002f;
    }

    void Show()
    {
        _wait = 0.5; _shown = Hour; var s = Now = Day.At(Hour);
        Vector3 key = V(s.Key);
        if (s.KeyEnergy > 0)
        {
            float height = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(key.Y, -1, 1))); _want = Mathf.SmoothStep(-0.5f, 0.9f, height - World.Horizon(Here(), key));
            Light.Basis = Basis.LookingAt(-key, Mathf.Abs(key.Y) > 0.98f ? Vector3.Forward : Vector3.Up);
        }
        Light.LightColor = C(s.KeyColour);
        Env.AmbientLightColor = C(s.AmbientColour); Env.FogLightColor = C(s.Haze);
        _sky.SetShaderParameter("zenith", C(s.Zenith)); _sky.SetShaderParameter("haze", C(s.Haze)); _sky.SetShaderParameter("glow", C(s.Glow)); _sky.SetShaderParameter("glow_strength", s.GlowStrength);
        _sky.SetShaderParameter("sun", V(s.Sun)); _sky.SetShaderParameter("sun_colour", C(s.SunHeight < -3 ? s.Glow : s.KeyColour)); _sky.SetShaderParameter("sun_shows", Mathf.SmoothStep(-2.5f, 0, s.SunHeight));
        _sky.SetShaderParameter("moon", V(s.Moon)); _sky.SetShaderParameter("moon_shows", s.MoonHeight < -1 ? 0 : Mathf.Lerp(0.25f, 1, Mathf.SmoothStep(6, -6, s.SunHeight)));
        _sky.SetShaderParameter("stars", s.Stars); _sky.SetShaderParameter("star_x", V(s.StarX)); _sky.SetShaderParameter("star_y", V(s.StarY)); _sky.SetShaderParameter("star_z", V(s.StarZ));
        void All(string name, Variant value) => RenderingServer.GlobalShaderParameterSet(name, value);
        All("scene_light", V(s.Scene)); All("haze_light", Linear(s.Haze)); All("key_dir", key); All("key_light", Linear(s.KeyColour) * s.KeyEnergy);
        All("windows_lit", s.Windows); All("lamps_lit", s.Dark);
        World.Dark = s.Dark;
    }
}
