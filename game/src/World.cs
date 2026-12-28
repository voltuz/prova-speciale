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

    // The road as a list of points, for the automatic driver.
    public abstract bool Closed { get; }
    public abstract int Count { get; }
    public abstract float Spacing { get; }
    public abstract Vector2 Point(int i);
    public abstract Vector2 Heading(int i);
    public abstract Surface SurfaceAt(int i);
    public abstract (int index, float distance) NearestRoad(Vector2 p);
}
