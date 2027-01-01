using Godot;

namespace RallyGame;

/// <summary>
/// Draws the spectators. Everyone is one of the different people in the library (People), in clothes of their own. The graphics card draws them all from a few
/// hundred meshes: those close by in full and with shadows, the others in a simpler version, and only around the camera.
/// </summary>
public partial class StageWorld
{
    /// <summary>Somebody in the landscape. Now is where they are while they move. Gone while they are awake and belong to RoadCrowd.</summary>
    public sealed class Person { public Transform3D At, Now; public int Model; public Vector4 Wear; public bool Gone, Runs, Left; internal float Shot = 999; }
    People.Library _people = null!; readonly Dictionary<(int, int), List<Person>> _tiles = [], _near = []; const float TileSize = 32, CloseBy = 46, CrowdSeen = 330, NearCell = 4;
    public People.Library Faces => _people;
    MultiMesh?[] _full = [], _simple = []; float[][] _fullData = [], _simpleData = []; Vector3 _crowdFrom = Vector3.Inf; bool _crowdChanged;

    /// <summary>An empty landscape, for as many different people as there are.</summary>
    void ClearPeople()
    {
        _tiles.Clear(); _near.Clear(); _photographers.Clear(); _fires.Clear(); _people = RallyGame.People.Of(Coast || Greece, Greece); int kinds = _people.All.Length; _crowdChanged = true;
        _full = new MultiMesh?[kinds]; _simple = new MultiMesh?[kinds]; _fullData = [.. Enumerable.Range(0, kinds).Select(_ => Array.Empty<float>())]; _simpleData = [.. Enumerable.Range(0, kinds).Select(_ => Array.Empty<float>())];
    }

    public Person AddPerson(Transform3D at, int model, int wear, bool runs = false)
    {
        var p = new Person { At = at, Model = model, Wear = RallyGame.People.Wear(wear), Runs = runs }; Put(_tiles, TileSize); if (!runs) Put(_near, NearCell); Keep(p); KeepFire(p); return p;
        void Put(Dictionary<(int, int), List<Person>> into, float size) { var key = (Mathf.FloorToInt(at.Origin.X / size), Mathf.FloorToInt(at.Origin.Z / size)); if (!into.TryGetValue(key, out var list)) into[key] = list = []; list.Add(p); }
    }
    /// <summary>Someone woke up or went back to sleep.</summary>
    public void CrowdChanged() => _crowdChanged = true;

    /// <summary>Those of the landscape who stand within this distance of a place and have not woken up yet.</summary>
    public IEnumerable<Person> Sleeping(Vector3 at, float within)
    {
        for (int x = Mathf.FloorToInt((at.X - within) / NearCell); x <= Mathf.FloorToInt((at.X + within) / NearCell); x++)
            for (int z = Mathf.FloorToInt((at.Z - within) / NearCell); z <= Mathf.FloorToInt((at.Z + within) / NearCell); z++)
                if (_near.TryGetValue((x, z), out var some)) foreach (var q in some) if (!q.Gone && new Vector2(q.At.Origin.X - at.X, q.At.Origin.Z - at.Z).LengthSquared() < within * within) yield return q;
    }

    /// <summary>Hands the graphics card everyone around the camera again whenever it has moved a few metres.</summary>
    void ShowCrowd()
    {
        if (_crowd == null || GetViewport()?.GetCamera3D() is not { } eye) return;
        var from = eye.GlobalPosition; if (!_crowdChanged && from.DistanceSquaredTo(_crowdFrom) < 36) return; _crowdFrom = from; _crowdChanged = false;
        int n = _people.All.Length; Span<int> full = stackalloc int[n], simple = stackalloc int[n]; full.Clear(); simple.Clear(); int reach = Mathf.CeilToInt(CrowdSeen / TileSize), cx = Mathf.FloorToInt(from.X / TileSize), cz = Mathf.FloorToInt(from.Z / TileSize);
        for (int x = cx - reach; x <= cx + reach; x++)
            for (int z = cz - reach; z <= cz + reach; z++)
            {
                if (!_tiles.TryGetValue((x, z), out var tile)) continue;
                foreach (var p in tile)
                {
                    if (p.Gone) continue; float dx = p.At.Origin.X - from.X, dz = p.At.Origin.Z - from.Z, d = dx * dx + dz * dz; if (d > CrowdSeen * CrowdSeen) continue;
                    bool close = d < CloseBy * CloseBy; var data = close ? _fullData : _simpleData; int slot = close ? full[p.Model]++ : simple[p.Model]++;
                    if (data[p.Model].Length < (slot + 1) * 16) Array.Resize(ref data[p.Model], Math.Max(128, data[p.Model].Length * 2));
                    var a = data[p.Model].AsSpan(slot * 16, 16); var b = p.At.Basis; var o = p.At.Origin;
                    a[0] = b.X.X; a[1] = b.Y.X; a[2] = b.Z.X; a[3] = o.X; a[4] = b.X.Y; a[5] = b.Y.Y; a[6] = b.Z.Y; a[7] = o.Y; a[8] = b.X.Z; a[9] = b.Y.Z; a[10] = b.Z.Z; a[11] = o.Z; a[12] = p.Wear.X; a[13] = p.Wear.Y; a[14] = p.Wear.Z; a[15] = p.Wear.W;
                }
            }
        for (int k = 0; k < n; k++) { Send(_full, _fullData[k], k, full[k], true); Send(_simple, _simpleData[k], k, simple[k], false); }

        void Send(MultiMesh?[] all, float[] data, int k, int count, bool close)
        {
            var m = all[k]; if (m == null && count == 0) return;
            if (m == null)
            {
                all[k] = m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = close ? _people.All[k].Own : _people.All[k].Far };
                // One of these covers everything around the camera, so nothing is gained by asking whether it is in the picture.
                _crowd!.AddChild(new MultiMeshInstance3D { Multimesh = m, CustomAabb = new Aabb(new(-20000, -3000, -20000), new(40000, 6000, 40000)), CastShadow = close ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off });
            }
            int room = data.Length / 16; if (m.InstanceCount != room) m.InstanceCount = room;
            if (count > 0) RenderingServer.MultimeshSetBuffer(m.GetRid(), data); if (m.VisibleInstanceCount != count) m.VisibleInstanceCount = count;
        }
    }

    /// <summary>Every pose twice, to look at up close. For the photo tour.</summary>
    public void LineUp(Vector3 at, bool summer)
    {
        var m = new MeshBuffer(); int k = 0;
        foreach (var pose in Enum.GetValues<Pose>()) for (int q = 0; q < 2 ; q++, k++) RallyGame.People.Build(m, new Transform3D(Basis.FromEuler(new(0, Mathf.Pi + 0.3f, 0)), new(k % 18 * 1.25f - 10.6f, k / 18 * 0.9f, -(k / 18) * 2.6f)), new Random(k * 31 + (summer ? 1000 : 5)), summer, pose);
        // In front of them those who carry something, running, cheering and standing.
        k = 0; foreach (var pose in new[] { Pose.Child, Pose.Flag, Pose.Scarf, Pose.Reflex, Pose.Flare }) foreach (var act in new[] { RallyGame.People.Act.RunA, RallyGame.People.Act.Cheer, RallyGame.People.Act.Stand }) RallyGame.People.Build(m, new Transform3D(Basis.FromEuler(new(0, Mathf.Pi + 0.9f, 0)), new(k++ * 1.05f - 7.3f, -1.5f, 3.4f)), new Random((int)pose), summer, pose, act);
        AddChild(new MeshInstance3D { Mesh = m.Mesh(Textures.Plain), Position = at });
    }
}
