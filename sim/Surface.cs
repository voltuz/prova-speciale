namespace RallySim;

public enum Surface { Tarmac, Gravel, Snow, Grass }

/// <param name="Mu">Peak friction coefficient.</param>
/// <param name="SlipPeak">Longitudinal slip where grip peaks. Loose surfaces peak later.</param>
/// <param name="AnglePeak">Tangent of the slip angle where grip peaks.</param>
/// <param name="Slide">Share of peak grip left in a full slide. High on gravel, where tyres dig in.</param>
/// <param name="Rolling">Rolling resistance coefficient.</param>
public readonly record struct SurfaceProps(float Mu, float SlipPeak, float AnglePeak, float Slide, float Rolling)
{
    static readonly SurfaceProps[] Table =
    [
        new(1.12f, 0.11f, 0.14f, 0.80f, 0.014f), // tarmac
        new(0.74f, 0.22f, 0.24f, 0.94f, 0.032f), // gravel
        new(0.42f, 0.20f, 0.24f, 0.88f, 0.040f), // packed snow, studded tyres
        new(0.52f, 0.22f, 0.25f, 0.90f, 0.070f), // grass
    ];

    public static SurfaceProps Of(Surface s) => Table[(int)s];
}
