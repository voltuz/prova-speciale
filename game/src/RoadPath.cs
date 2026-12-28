using Godot;

namespace RallyGame;

/// <summary>A closed smooth path through control points, sampled at even spacing.</summary>
public sealed class RoadPath
{
    public readonly Vector2[] Points; // x, z
    public readonly Vector2[] Dirs;
    public readonly float Spacing, Length;

    public RoadPath(Vector2[] control, float spacing)
    {
        var fine = new List<Vector2>();
        int n = control.Length;
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 100; k++)
                fine.Add(control[i].CubicInterpolate(control[(i + 1) % n], control[(i - 1 + n) % n], control[(i + 2) % n], k / 100f));

        float total = 0;
        for (int i = 0; i < fine.Count; i++) total += fine[i].DistanceTo(fine[(i + 1) % fine.Count]);
        int count = Mathf.RoundToInt(total / spacing);
        Length = total;
        Spacing = total / count;
        Points = new Vector2[count];
        Dirs = new Vector2[count];
        float walked = 0;
        int seg = 0;
        for (int i = 0; i < count; i++)
        {
            float target = i * Spacing;
            while (true)
            {
                float d = fine[seg].DistanceTo(fine[(seg + 1) % fine.Count]);
                if (walked + d >= target || seg == fine.Count - 1)
                {
                    Points[i] = fine[seg].Lerp(fine[(seg + 1) % fine.Count], d > 0 ? (target - walked) / d : 0);
                    break;
                }
                walked += d;
                seg++;
            }
        }
        for (int i = 0; i < count; i++) Dirs[i] = (Points[(i + 1) % count] - Points[(i - 1 + count) % count]).Normalized();
    }

    public (int index, float distance) Nearest(Vector2 p)
    {
        int best = 0; float d2 = float.MaxValue;
        for (int i = 0; i < Points.Length; i++)
        {
            float d = p.DistanceSquaredTo(Points[i]);
            if (d < d2) { d2 = d; best = i; }
        }
        return (best, Mathf.Sqrt(d2));
    }
}
