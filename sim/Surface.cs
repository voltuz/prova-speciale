namespace RallySim;

public enum Surface { Tarmac, Gravel, Snow, Grass }

public static class SurfaceInfo
{
    static readonly float[] RollingTable = [0.014f, 0.032f, 0.040f, 0.070f];
    /// <summary>Rolling resistance coefficient of the ground itself.</summary>
    public static float Rolling(this Surface s) => RollingTable[(int)s];
}

/// <summary>One kind of tyre on one surface.</summary>
/// <param name="Mu">Peak friction coefficient.</param>
/// <param name="SlipPeak">Longitudinal slip where grip peaks. Loose surfaces peak later.</param>
/// <param name="AnglePeak">Tangent of the slip angle where grip peaks.</param>
/// <param name="Slide">Share of peak grip left in a full slide. High on gravel, where tyres dig in.</param>
public readonly record struct TyreGrip(float Mu, float SlipPeak, float AnglePeak, float Slide);
