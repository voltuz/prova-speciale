using System.Numerics;

namespace RallySim;

/// <summary>
/// The sky over one place at one moment. Directions point from the ground to the sun and moon, in the game's axes; heights
/// are in degrees above the horizon. Colours are 0 to 1 as on screen (sRGB), except Scene, which is linear.
/// </summary>
public readonly record struct SkyState
{
    public Vector3 Sun { get; init; }
    public Vector3 Moon { get; init; }
    public float SunHeight { get; init; }
    public float MoonHeight { get; init; }
    /// <summary>Lit part of the moon's disc, 0 new to 1 full.</summary>
    public float MoonLit { get; init; }
    /// <summary>The one strong light: the sun, or after dusk the moon. Its strength is 0 at the moment they change places.</summary>
    public Vector3 Key { get; init; }
    public Vector3 KeyColour { get; init; }
    public float KeyEnergy { get; init; }
    public Vector3 AmbientColour { get; init; }
    public float AmbientEnergy { get; init; }
    public Vector3 Zenith { get; init; }
    public Vector3 Haze { get; init; }
    /// <summary>Colour of the horizon below the sun at dawn and dusk, and how strong it is.</summary>
    public Vector3 Glow { get; init; }
    public float GlowStrength { get; init; }
    /// <summary>How bright things look that no lamp reaches, against a clear midday = 1.</summary>
    public Vector3 Scene { get; init; }
    /// <summary>How well the stars show, 0 to 1, and the axes of the star sphere: spring point, a quarter turn east of it, pole.</summary>
    public float Stars { get; init; }
    public Vector3 StarX { get; init; }
    public Vector3 StarY { get; init; }
    public Vector3 StarZ { get; init; }
    /// <summary>0 by day, 1 when it is dark enough for street lamps and headlights.</summary>
    public float Dark { get; init; }
    /// <summary>Share of the windows with a light behind them.</summary>
    public float Windows { get; init; }
}

/// <summary>
/// Sun, moon and stars over a place on a date, and the light they give. Positions come from the short formulas of the
/// Astronomical Almanac, good to a minute or two for rise and set. No engine code, so it is tested against published tables.
/// </summary>
/// <param name="north">Where true north lies in the game, degrees clockwise from -Z. Turns the sky to fit an invented coast.</param>
/// <param name="zone">Hours the local clock is ahead of UTC. 2 is Italian summer time.</param>
public sealed class Daylight(DateOnly date, float latitude, float longitude, float north = 0, float zone = 2)
{
    /// <summary>A bright late morning, close to the only light the game had up to 0.8.2.</summary>
    public const float DefaultHour = 11;
    const double Rad = Math.PI / 180;
    readonly double _lat = latitude * Rad;
    readonly double _start = date.ToDateTime(TimeOnly.MinValue).Subtract(new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays - zone / 24.0;

    public static Daylight Of(StageFile f) => new(DateOnly.ParseExact(f.Date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), f.Latitude, f.Longitude, f.North, f.Zone);

    static double Sin(double deg) => Math.Sin(deg * Rad);
    static double Cos(double deg) => Math.Cos(deg * Rad);

    static (double ra, double dec, double longitude) SunAt(double d)
    {
        double g = 357.529 + 0.98560028 * d, l = 280.459 + 0.98564736 * d + 1.915 * Sin(g) + 0.020 * Sin(2 * g), e = 23.439 - 0.00000036 * d;
        return (Math.Atan2(Cos(e) * Sin(l), Cos(l)), Math.Asin(Sin(e) * Sin(l)), l);
    }

    static (double ra, double dec, double longitude, double latitude) MoonAt(double d)
    {
        double t = d / 36525, e = 23.439 - 0.00000036 * d;
        double l = 218.32 + 481267.881 * t + 6.29 * Sin(135.0 + 477198.87 * t) - 1.27 * Sin(259.3 - 413335.36 * t) + 0.66 * Sin(235.7 + 890534.22 * t)
                   + 0.21 * Sin(269.9 + 954397.74 * t) - 0.19 * Sin(357.5 + 35999.05 * t) - 0.11 * Sin(186.5 + 966404.03 * t);
        double b = 5.13 * Sin(93.3 + 483202.02 * t) + 0.28 * Sin(228.2 + 960400.89 * t) - 0.28 * Sin(318.3 + 6003.15 * t) - 0.17 * Sin(217.6 - 407332.21 * t);
        double x = Cos(b) * Cos(l), y = Cos(e) * Cos(b) * Sin(l) - Sin(e) * Sin(b), z = Sin(e) * Cos(b) * Sin(l) + Cos(e) * Sin(b);
        return (Math.Atan2(y, x), Math.Asin(z), l, b);
    }

    double Sidereal(double d) => (280.46061837 + 360.98564736629 * d + longitude) * Rad;

    /// <summary>A direction on the star sphere as seen from here, in the game's axes.</summary>
    Vector3 Seen(double ra, double dec, double sidereal)
    {
        double h = sidereal - ra;
        double up = Math.Sin(_lat) * Math.Sin(dec) + Math.Cos(_lat) * Math.Cos(dec) * Math.Cos(h);
        double toNorth = Math.Cos(_lat) * Math.Sin(dec) - Math.Sin(_lat) * Math.Cos(dec) * Math.Cos(h), toEast = -Math.Cos(dec) * Math.Sin(h);
        double n = north * Rad;
        return new((float)(toEast * Math.Cos(n) + toNorth * Math.Sin(n)), (float)up, (float)(toEast * Math.Sin(n) - toNorth * Math.Cos(n)));
    }

    static float Height(Vector3 v) => (float)(Math.Asin(Math.Clamp(v.Y, -1, 1)) / Rad);

    /// <summary>Heights of sun and moon in degrees. The moon is near enough that standing here instead of at the Earth's centre lowers it.</summary>
    (Vector3 sun, float sunHeight, Vector3 moon, float moonHeight, float lit, double sidereal) Bodies(double hour)
    {
        double d = _start + hour / 24, st = Sidereal(d); var s = SunAt(d); var m = MoonAt(d);
        Vector3 sun = Seen(s.ra, s.dec, st), moon = Seen(m.ra, m.dec, st); float mh = Height(moon); mh -= 0.95f * MathF.Cos(mh * (float)Rad);
        var flat = Vector3.Normalize(new Vector3(moon.X, 0, moon.Z)) * MathF.Cos(mh * (float)Rad); moon = flat with { Y = MathF.Sin(mh * (float)Rad) };
        double away = Math.Acos(Math.Clamp(Cos(m.latitude) * Cos(m.longitude - s.longitude), -1, 1));
        return (sun, Height(sun), moon, mh, (float)((1 - Math.Cos(away)) / 2), st);
    }

    // --- When things rise and set ---

    float? Crossing(Func<(float sun, float moon), float> height, float edge, bool rising)
    {
        float At(double h) { var b = Bodies(h); return height((b.sunHeight, b.moonHeight)) - edge; }
        for (int i = 0; i < 24 * 4; i++)
        {
            double a = i / 4.0, b = a + 0.25; float x = At(a), y = At(b); if (rising ? x >= 0 || y < 0 : x < 0 || y >= 0) continue;
            for (int k = 0; k < 16; k++) { double c = (a + b) / 2; if (At(c) >= 0 == rising) b = c; else a = c; }
            return (float)((a + b) / 2);
        }
        return null;
    }
    // Air bends light upward and the disc has an edge: both show a little before their centre is up.
    public float? Sunrise => Crossing(b => b.sun, -0.833f, true);
    public float? Sunset => Crossing(b => b.sun, -0.833f, false);
    public float? Moonrise => Crossing(b => b.moon, -0.833f, true);
    public float? Moonset => Crossing(b => b.moon, -0.833f, false);
    public string MoonName
    {
        get
        {
            float now = Bodies(12).lit; bool waxing = Bodies(36).lit > now;
            return now < 0.03f ? "new moon" : now > 0.97f ? "full moon" : now is > 0.4f and < 0.6f ? "half moon" : now < 0.5f ? (waxing ? "young crescent" : "old crescent") : waxing ? "waxing moon" : "waning moon";
        }
    }

    /// <summary>7.5 is 07:30. Hours past midnight start again at 0.</summary>
    public static string Clock(float hour) { int m = (int)MathF.Floor(hour * 60 + 0.001f); m = (m % 1440 + 1440) % 1440; return $"{m / 60:00}:{m % 60:00}"; }

    // --- The light ---

    static Vector3 C(int rgb) => new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    readonly record struct Look(float Height, Vector3 Sun, float Strength, Vector3 Ambient, float Soft, Vector3 Zenith, Vector3 Haze);
    // By height of the sun. The last line is exactly the light of 0.8.2. Night is brighter than a photograph would be: eyes get used to it.
    static readonly Look[] Looks =
    [
        new(-18, C(0xff7a3c), 0,     C(0x7488bc), 0.050f, C(0x05080f), C(0x0e1626)),
        new(-12, C(0xff7a3c), 0,     C(0x7488bc), 0.070f, C(0x0a1328), C(0x1a2742)),
        new(-6,  C(0xff7a3c), 0,     C(0x7e8cba), 0.160f, C(0x1f3460), C(0x5a6284)),
        new(-3,  C(0xff7a3c), 0,     C(0x8c95bb), 0.260f, C(0x345386), C(0x9a8796)),
        new(0,   C(0xff8448), 0.28f, C(0xa0a5c4), 0.380f, C(0x4a72a6), C(0xc7a596)),
        new(3,   C(0xffa964), 0.62f, C(0xadb3ce), 0.470f, C(0x5b8abf), C(0xccb9ac)),
        new(8,   C(0xffce98), 0.88f, C(0xb2bdd8), 0.550f, C(0x6b9fd2), C(0xb7c7d4)),
        new(20,  C(0xffeac8), 1.05f, C(0xb6c6df), 0.630f, C(0x78acdc), C(0xa3cae4)),
        new(45,  C(0xfff2d8), 1.10f, C(0xb8c8e0), 0.650f, C(0x7db1e0), C(0x9cc8e8)),
    ];

    static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    static Vector3 Linear(Vector3 c) { static float L(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f); return new(L(c.X), L(c.Y), L(c.Z)); }
    static Vector3 Lit(Vector3 sun, float energy, Vector3 soft, float amount) => Linear(sun) * energy * 0.75f + Linear(soft) * amount;
    static readonly Vector3 Midday = Lit(Looks[^1].Sun, Looks[^1].Strength, Looks[^1].Ambient, Looks[^1].Soft);

    static float WindowsLit(float hour)
    {
        // People go to bed between half past ten and one, and some get up before the sun.
        (float at, float share)[] day = [(0, 0.22f), (1, 0.06f), (5, 0.05f), (6.5f, 0.35f), (8, 0.45f), (17, 0.5f), (19, 0.75f), (22.3f, 0.75f), (24, 0.22f)];
        for (int i = 0; i + 1 < day.Length; i++) if (hour <= day[i + 1].at) return day[i].share + (day[i + 1].share - day[i].share) * (hour - day[i].at) / (day[i + 1].at - day[i].at);
        return day[^1].share;
    }

    /// <summary>The sky at an hour of the stage's date. Beyond 24 it is the next day.</summary>
    public SkyState At(double hour)
    {
        var (sun, h, moon, mh, lit, st) = Bodies(hour);
        int i = 0; while (i < Looks.Length - 2 && h > Looks[i + 1].Height) i++;
        Look a = Looks[i], b = Looks[i + 1]; float t = Math.Clamp((h - a.Height) / (b.Height - a.Height), 0, 1);
        Vector3 Mix(Vector3 x, Vector3 y) => Vector3.Lerp(x, y, t);
        // The moon takes over once the sun's last light is gone. A half moon gives far less than half the light of a full one.
        float glow = MathF.Pow(lit, 1.8f) * Smooth(-1, 14, mh) * Smooth(-4, -9, h), strength = a.Strength + (b.Strength - a.Strength) * t, soft = a.Soft + (b.Soft - a.Soft) * t;
        bool night = h < -3; Vector3 cool = C(0xb4c8ff), key = night ? cool : Mix(a.Sun, b.Sun); float energy = night ? 0.34f * glow : strength;
        Vector3 ambient = Mix(a.Ambient, b.Ambient); soft += 0.045f * glow;
        Vector3 haze = Mix(a.Haze, b.Haze) + new Vector3(0.035f, 0.05f, 0.08f) * glow, zenith = Mix(a.Zenith, b.Zenith) + new Vector3(0.012f, 0.022f, 0.05f) * glow;
        float clock = (float)(hour - Math.Floor(hour / 24) * 24), dark = 1 - Smooth(-4.5f, 0.5f, h); Vector3 all = Lit(key, energy, ambient, soft);
        return new()
        {
            Sun = sun, SunHeight = h, Moon = moon, MoonHeight = mh, MoonLit = lit, Key = night ? moon : sun, KeyColour = key, KeyEnergy = energy, AmbientColour = ambient, AmbientEnergy = soft,
            Zenith = zenith, Haze = haze, Glow = Vector3.Lerp(C(0xe0503a), C(0xffb060), Smooth(-7, 4, h)), GlowStrength = Smooth(-14, -3, h) * (1 - Smooth(2, 16, h)),
            Scene = new(all.X / Midday.X, all.Y / Midday.Y, all.Z / Midday.Z), Stars = Smooth(-6, -14, h) * (1 - 0.45f * glow),
            StarX = Seen(0, 0, st), StarY = Seen(Math.PI / 2, 0, st), StarZ = Seen(0, Math.PI / 2, st), Dark = dark, Windows = WindowsLit(clock) * dark,
        };
    }
}
