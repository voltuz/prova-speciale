using Godot;

namespace RallyGame;

/// <summary>
/// Flares and smoke in the crowd, once it is dark. Flames, sparks and smoke move by themselves on the graphics card; here is only decided who near the camera burns
/// what, and whose light falls on everything around. Always fewer than people with cameras.
/// </summary>
public partial class StageWorld
{
    readonly Dictionary<(int, int), List<Person>> _fires = []; readonly List<Person> _lit = [];
    MultiMesh? _flareMesh, _smokeMesh; ShaderMaterial _flareLook = null!, _smokeLook = null!; float[] _flareData = [], _smokeData = []; Vector3 _firesFrom = Vector3.Inf; float _burnt; bool _moving;
    const float SmokeSeen = 190; const int Sparks = 4, FlarePuffs = 7, CanPuffs = 15;
    static readonly Color[] FlareColours = [new("ff2a1c"), new("ff2a1c"), new("ff2a1c"), new("ff4a22"), new("3cff5a"), new("fff0dc")];
    static readonly Color[] SmokeColours = [new("2f9e4f"), new("e9e6df"), new("d5322c"), new("3f74d0"), new("e8c23a"), new("e07a2c")];

    /// <summary>How many carry a flare or a smoke can. For the check.</summary>
    public int Fires => _fires.Values.Sum(l => l.Count);

    void KeepFire(Person p)
    {
        if (_people.All[p.Model].Tip == null) return; var key = (Mathf.FloorToInt(p.At.Origin.X / TileSize), Mathf.FloorToInt(p.At.Origin.Z / TileSize)); if (!_fires.TryGetValue(key, out var list)) _fires[key] = list = []; list.Add(p);
    }

    void AddFires(Node3D crowd)
    {
        _lit.Clear(); _firesFrom = Vector3.Inf; _flareData = []; _smokeData = []; var all = new Aabb(new(-20000, -3000, -20000), new(40000, 6000, 40000));
        MultiMesh Mesh(string shader, out ShaderMaterial look)
        {
            look = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") }; var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = look } };
            crowd.AddChild(new MultiMeshInstance3D { Multimesh = m, CustomAabb = all, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }); return m;
        }
        _smokeMesh = Mesh("smoke", out _smokeLook); _flareMesh = Mesh("flare", out _flareLook);
    }

    static float Own(Person p) => Mathf.PosMod(p.At.Origin.X * 5.17f + p.At.Origin.Z * 9.73f, 1);
    Vector3 Tip(Person p) { var m = _people.All[p.Model]; return p.Gone ? p.Now * m.MovingTip : p.At * m.Tip!.Value; }

    void ShowFires(float dt)
    {
        if (_crowd == null || _flareMesh == null || _fires.Count == 0 || GetViewport()?.GetCamera3D() is not { } camera) { Douse(); return; }
        if (Dark < 0.3f) { if (_lit.Count > 0) { _lit.Clear(); _firesFrom = Vector3.Inf; _flareMesh.VisibleInstanceCount = _smokeMesh!.VisibleInstanceCount = 0; } Douse(); return; }
        _burnt += dt; _flareLook.SetShaderParameter("now", _burnt); _smokeLook.SetShaderParameter("now", _burnt);
        var eye = camera.GlobalPosition; bool fresh = eye.DistanceSquaredTo(_firesFrom) > 36;
        if (fresh)
        {
            _firesFrom = eye; _lit.Clear(); int reach = Mathf.CeilToInt(CrowdSeen / TileSize), cx = Mathf.FloorToInt(eye.X / TileSize), cz = Mathf.FloorToInt(eye.Z / TileSize);
            for (int x = cx - reach; x <= cx + reach; x++) for (int z = cz - reach; z <= cz + reach; z++) if (_fires.TryGetValue((x, z), out var some)) foreach (var p in some) if (p.At.Origin.DistanceSquaredTo(eye) < CrowdSeen * CrowdSeen && Dark > 0.3f + 0.2f * Own(p)) _lit.Add(p);
        }
        // Whoever runs takes the fire along; once more after the last one has stopped.
        bool moving = false; foreach (var p in _lit) if (p.Gone) { moving = true; break; }
        if (fresh || moving || _moving) Write(eye); _moving = moving; Shine(CarNow is { } now ? now() is var c ? c.at + c.velocity.LimitLength(10) : eye : eye);
    }

    void Write(Vector3 eye)
    {
        int flares = 0, puffs = 0;
        foreach (var p in _lit)
        {
            var model = _people.All[p.Model]; var tip = Tip(p); float own = Own(p); bool can = model.Pose == Pose.Smoke; var light = can ? default : FlareColours[(int)(own * 997) % FlareColours.Length].SrgbToLinear();
            if (!can) { Put(ref _flareData, flares++, tip, Vector3.Zero, Vector3.Zero, light, own, 0, 1.3f, 0); for (int k = 0; k < Sparks; k++) Put(ref _flareData, flares++, tip, Vector3.Zero, Vector3.Zero, light.Lerp(Colors.White, 0.4f), Mathf.PosMod(own + k * 0.27f, 1), 1, 0.035f, 0); }
            if (tip.DistanceSquaredTo(eye) > SmokeSeen * SmokeSeen) continue;
            // The wind takes it away from the road, so that it never stands in front of the driver like a wall.
            var away = (p.At.Basis.Z with { Y = 0 }).Normalized() * (can ? 2.6f : 1.6f) + new Vector3(0.5f, 0, -0.35f); var smoke = (can ? SmokeColours[(int)(own * 991) % SmokeColours.Length] : new Color("cfc4c0")).SrgbToLinear(); var glow = new Vector3(light.R, light.G, light.B) * 0.5f;
            int many = can ? CanPuffs : FlarePuffs; for (int k = 0; k < many; k++) Put(ref _smokeData, puffs++, tip, away, glow, smoke, Mathf.PosMod(own + k * 0.618f, 1), (k + own) / many, can ? 2.4f : 3.4f, can ? 0.50f : 0.26f);
        }
        Send(_flareMesh!, _flareData, flares); Send(_smokeMesh!, _smokeData, puffs);

        static void Put(ref float[] data, int slot, Vector3 at, Vector3 x, Vector3 y, Color c, float a, float b, float d, float e)
        {
            if (data.Length < (slot + 1) * 20) Array.Resize(ref data, Math.Max(20 * 256, data.Length * 2)); var q = data.AsSpan(slot * 20, 20);
            q[0] = x.X; q[1] = y.X; q[2] = 0; q[3] = at.X; q[4] = x.Y; q[5] = y.Y; q[6] = 0; q[7] = at.Y; q[8] = x.Z; q[9] = y.Z; q[10] = 1; q[11] = at.Z; q[12] = c.R; q[13] = c.G; q[14] = c.B; q[15] = 1; q[16] = a; q[17] = b; q[18] = d; q[19] = e;
        }
        static void Send(MultiMesh m, float[] data, int count) { int room = data.Length / 20; if (m.InstanceCount != room) m.InstanceCount = room; if (count > 0) RenderingServer.MultimeshSetBuffer(m.GetRid(), data); if (m.VisibleInstanceCount != count) m.VisibleInstanceCount = count; }
    }

    // --- Their light ---

    const int Spots = 24; const float Reach = 30, LitAround = 170;
    // One for the whole program run: the shaders hold on to it.
    static readonly float[] Light = new float[Spots * 8]; static readonly byte[] LightBytes = new byte[Spots * 32]; static Image? _lightImage; static ImageTexture? _lightPicture; static int _shining;

    static void Douse() { if (_shining == 0) return; _shining = 0; RenderingServer.GlobalShaderParameterSet("flare_count", 0); }

    /// <summary>
    /// Tells all shaders (flarelight.gdshaderinc) about the flares nearest to the car. Real lights wouldn't do: an object can have eight, and a crowd has far more flares.
    /// Whoever is next in line starts from nothing.
    /// </summary>
    void Shine(Vector3 centre)
    {
        Span<(float d, int k)> near = stackalloc (float, int)[Spots + 1]; near.Fill((LitAround, -1));
        for (int k = 0; k < _lit.Count; k++)
        {
            if (_people.All[_lit[k].Model].Pose != Pose.Flare) continue; var at = _lit[k].Gone ? _lit[k].Now.Origin : _lit[k].At.Origin; float d = at.DistanceTo(centre); if (d >= near[^1].d) continue;
            int i = near.Length - 1; while (i > 0 && near[i - 1].d > d) { near[i] = near[i - 1]; i--; } near[i] = (d, k);
        }
        int n = 0;
        for (; n < Spots && near[n].k >= 0; n++)
        {
            var p = _lit[near[n].k]; float own = Own(p), share = Mathf.Clamp((near[^1].d - near[n].d) / 15, 0, 1), power = share * (2.6f + 0.35f * Mathf.Sin(_burnt * 31 + own * 50) + 0.3f * Mathf.Sin(_burnt * 47 + own * 90)); var at = Tip(p) + Vector3.Up * 0.15f; var c = FlareColours[(int)(own * 997) % FlareColours.Length].SrgbToLinear();
            int a = n * 4, b = (Spots + n) * 4; Light[a] = at.X; Light[a + 1] = at.Y; Light[a + 2] = at.Z; Light[a + 3] = Reach; Light[b] = c.R * power; Light[b + 1] = c.G * power; Light[b + 2] = c.B * power; Light[b + 3] = 1;
        }
        if (n == 0) { Douse(); return; }
        Buffer.BlockCopy(Light, 0, LightBytes, 0, LightBytes.Length);
        if (_lightImage == null) { _lightImage = Image.CreateFromData(Spots, 2, false, Image.Format.Rgbaf, LightBytes); _lightPicture = ImageTexture.CreateFromImage(_lightImage); RenderingServer.GlobalShaderParameterSet("flare_spots", _lightPicture.GetRid()); }
        else { _lightImage.SetData(Spots, 2, false, Image.Format.Rgbaf, LightBytes); _lightPicture!.Update(_lightImage); }
        if (n != _shining) RenderingServer.GlobalShaderParameterSet("flare_count", _shining = n);
    }

    public override void _ExitTree() { base._ExitTree(); Douse(); }
}
