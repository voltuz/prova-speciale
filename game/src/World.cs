using Godot;
using RallySim;

namespace RallyGame;

/// <summary>A place to drive: the test area or a stage.</summary>
public abstract partial class World : Node3D
{
    public readonly Dictionary<Rid, Surface> Surfaces = [];
    /// <summary>Tyres and setup that suit this place.</summary>
    public abstract string BestSetup { get; }
    public abstract Transform3D StartPose { get; }
    /// <summary>Where to put the car back on the road.</summary>
    public abstract Transform3D ResetPose(Vector3 at);
    /// <summary>Adds what the collision shape can't hold, such as small bumps and dirt.</summary>
    public virtual void Refine(ref GroundHit hit) { }
    public virtual float FogScale => 1;
    /// <summary>Walls and rails that the body slides along. They have shapes too, on a layer of their own: for rays, not for the car.</summary>
    public virtual Barriers? Walls => null;
    public const uint WallLayer = 1 << 4;
    /// <summary>Tells of everything beside the road that the car passed between two places: how large it is, 0 to 1, and the side, -1 left to 1 right.</summary>
    public virtual void Passing(Vector3 from, Vector3 to, Action<float, float> tell) { }
    /// <summary>How much of a wall runs along the road to the left and right, 0 to 1.</summary>
    public virtual (float Left, float Right) WallsBeside(Vector3 at) => (0, 0);
    /// <summary>Colour of the dust at a place, and how much of it wheels throw up, 0 to 1. Below 0 they are in water.</summary>
    public virtual (Color Colour, float Much) DustAt(Vector3 at, Surface ground) => (new("cdb082"), ground == Surface.Gravel ? 0.8f : 0.12f);
    /// <summary>0 by day, 1 in the dark. SkyLight keeps it up to date.</summary>
    public float Dark;
    /// <summary>How high hills reach in a direction, seen from a point: degrees above level. Below that the sun is hidden.</summary>
    public virtual float Horizon(Vector3 from, Vector3 toward) => -90;

    // The road as a list of points, for the automatic driver.
    public abstract bool Closed { get; }
    public abstract int Count { get; }
    public abstract float Spacing { get; }
    public abstract Vector2 Point(int i);
    public abstract Vector2 Heading(int i);
    public abstract Surface SurfaceAt(int i);
    public abstract (int index, float distance) NearestRoad(Vector2 p);
}
