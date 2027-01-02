using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Everything the game needs to know about a car besides its physics, which is in its data file.</summary>
public sealed class CarInfo(string id, string name, string data)
{
    /// <summary>Id is used in saved files. Name is the short one for lists.</summary>
    public readonly string Id = id, Name = name;
    /// <summary>The numbers of the car, as text for CarSpec.</summary>
    public readonly string Data = Godot.FileAccess.GetFileAsString($"res://data/{data}.json");
    /// <summary>Models in res://models, without their ending. FrontWheel and GravelWheel only if they differ. Cover lies over the lamps while they are off.</summary>
    public string Body = "", Wheel = "", FrontWheel = "", GravelWheel = "", Cover = "", Livery = "", Cockpit = "", SteeringWheel = "", GearLever = "", Dials = "";
    /// <summary>Where gauges and controls sit: a file in res://data.</summary>
    public string Cabin = "";
    /// <summary>Collision boxes: size, and the height of the centre above the ground and its distance behind the centre of gravity.</summary>
    public (Vector3 size, float up, float back)[] Boxes = [];
    /// <summary>Headlamps in the coordinates of the body model, one side only, and the tail lamp.</summary>
    public Vector3[] Lamps = [];
    /// <summary>Lamps this far from the middle or further are the dipped ones. All of them burn on full beam.</summary>
    public float Dipped;
    /// <summary>More lamps at the front that burn on full beam only, made of the material "spot".</summary>
    public Vector3[] Spots = [];
    /// <summary>The engine lies lengthwise, so that a blip rolls the car instead of nodding it.</summary>
    public bool Along;
    /// <summary>How far out the tyres are drawn at most, front and rear, so that they end flush with the fenders as on the real car. Looks only: the physics keep the track.</summary>
    public Vector2 TyresTo = new(9, 9);
    /// <summary>The rubber behind the wheels.</summary>
    public FlapKind Flaps = null!;
    public Vector3 TailLamp;
    Vector3? _corner;
    /// <summary>Where the car's own side ends in its mirrors: just outside the tail lamps, unless the wings stand out further than the tail.</summary>
    public Vector3 Corner { get => _corner ?? TailLamp with { X = TailLamp.X + 0.12f }; init => _corner = value; }
    /// <summary>Where the eye is in the view close to the instruments, in the coordinates of the body model.</summary>
    public Vector3 CloseEye;
    /// <summary>Exhausts, left bank first, and what comes out of them when fuel goes off inside.</summary>
    public Pipe[] Pipes = [];
    public FlameLook Flames = null!;
    /// <summary>Where the lever stands in each gear: columns to the right, -1 forward and 1 back.</summary>
    public Dictionary<int, (int x, int z)> Gate = [];
    /// <summary>The lever is pulled for the next gear and pushed for the one below, instead of going round a gate.</summary>
    public bool Sequential;
    /// <summary>End of the rev bar on screen.</summary>
    public float RevScale = 9000;
    /// <summary>Colours that differ from CarModel's palette.</summary>
    public Dictionary<string, Color> Colours = [];

    public string Maker = "Lancia";
    /// <summary>For the menus: when the real car was homologated, its group, and the start number it carries there, empty if it has none.</summary>
    public int Year; public string Group = "", Number = "";
    /// <summary>How hard the car is to drive fast, 1 to 10. Judged by how often a driver who attacks leaves the road with it on all stages (GearCheck), then by hand.</summary>
    public int Grade;
    Texture2D? _picture;
    /// <summary>The car alone, on nothing.</summary>
    public Texture2D Picture => _picture ??= GD.Load<Texture2D>($"res://textures/car_{Id}.png");

    string[]? _setups;
    public string[] Setups => _setups ??= CarSpec.SetupNames(Data);
    string? _full;
    /// <summary>The full name in the data file, which the leaderboards store.</summary>
    public string FullName => _full ??= CarSpec.Parse(Data, Setups[0]).Name;
}

/// <summary>The one list of cars, oldest first: every menu follows it.</summary>
public static class Cars
{
    public static readonly CarInfo[] All =
    [
        new("gta", "GTA", "alfa_gta_gr2")
        {
            Maker = "Alfa Romeo", Year = 1969, Grade = 6, Group = "Group 2",
            Body = "gta", Wheel = "gta_wheel", Livery = "livery_gta", Cockpit = "gta_cockpit", SteeringWheel = "gta_steering_wheel", GearLever = "gta_gear_lever", Dials = "dials_gta", Cabin = "cockpit_gta",
            Boxes = [(new(1.62f, 0.50f, 3.86f), 0.48f, 0.20f), (new(1.08f, 0.38f, 1.5f), 1.00f, 0.52f)],
            Lamps = [new(0.435f, 0.533f, -0.62f)], Spots = [new(0.330f, 0.387f, -0.73f), new(0.540f, 0.393f, -0.72f)], TailLamp = new(0.466f, 0.545f, 3.27f), Corner = new(0.790f, 0.500f, 2.60f), CloseEye = new(-0.34f, 0.955f, 1.170f), Dipped = 0.30f, Flaps = new(new("1c1c20"), 0.45f),
            // Four carburettor throats go on feeding for a moment, and the pipe ends under the left door: short orange tongues, to the side. [E]
            Pipes = [new(new(-0.735f, 0.153f, 1.165f), new(-1, 0, 0.12f), 0.036f)],
            Flames = new(0.36f, 0.14f, 0.10f, new("ff9a40"), new("ffe39a"), new("ff6418"), 0.9f),
            // The usual H, reverse far right and back. A lever straight on the gearbox, photo H of the FIA form.
            Gate = new() { [1] = (-1, -1), [2] = (-1, 1), [3] = (0, -1), [4] = (0, 1), [5] = (1, -1), [-1] = (1, 1) },
            RevScale = 9500, Along = true,
            Colours = new() { ["rim"] = new("c4c6c8"), ["belt"] = new("c4202a"), ["tube"] = new("1c1c1f"), ["lining"] = new("a01418"), ["dash"] = new("232326"), ["pad"] = new("1f1f22"), ["cloth"] = new("26262a"), ["metal"] = new("a6a8ac"), ["alu"] = new("bfc1c2"), ["switch"] = new("19191c"), ["wood"] = new("4a281a") },
        },
        new("stratos", "Stratos", "stratos_gr4")
        {
            Year = 1974, Grade = 9, Group = "Group 4", Number = "10",
            Body = "stratos", Wheel = "wheel", FrontWheel = "wheel_front", Cover = "stratos_cover", Livery = "livery_alitalia", Cockpit = "cockpit", SteeringWheel = "steering_wheel", GearLever = "gear_lever", Dials = "dials", Cabin = "cockpit",
            Boxes = [(new(1.70f, 0.46f, 3.6f), 0.46f, 0), (new(1.15f, 0.42f, 1.4f), 0.88f, 0.05f)], // the low wedge body and the cabin
            Lamps = [new(0.557f, 0.588f, -0.66f), new(0.106f, 0.556f, -0.82f), new(0.322f, 0.556f, -0.80f)], TailLamp = new(0.668f, 0.642f, 2.88f), CloseEye = new(-0.33f, 0.865f, 1.090f), Dipped = 0.44f, Flaps = new(new("c6bb90"), 0.55f), // yellowish sheets, as in the photo of the Alitalia car
            // Carburettors go on feeding fuel when the throttle shuts, and a metre of open pipe is all there is behind each bank: soft, lazy, yellow and orange. [E]
            Pipes = [new(new(-0.405f, 0.279f, 2.735f), new(0, -0.02f, 1), 0.038f), new(new(0.405f, 0.279f, 2.735f), new(0, -0.02f, 1), 0.038f)],
            Flames = new(0.50f, 0.22f, 0.13f, new("ff9a30"), new("ffe08a"), new("ff5a12"), 1.0f),
            // Dog-leg gate: first is left and back, second to fifth form the H, reverse is left and forward.
            Gate = new() { [-1] = (-1, -1), [1] = (-1, 1), [2] = (0, -1), [3] = (0, 1), [4] = (1, -1), [5] = (1, 1) },
        },
        new("delta", "Delta", "delta_gra")
        {
            Year = 1992, Grade = 5, Group = "Group A", Number = "3",
            Body = "delta", Wheel = "delta_wheel", FrontWheel = "delta_wheel_front", Livery = "livery_martini", Cockpit = "delta_cockpit", SteeringWheel = "delta_steering_wheel", GearLever = "delta_gear_lever", Dials = "dials_delta", Cabin = "cockpit_delta",
            Boxes = [(new(1.72f, 0.56f, 3.85f), 0.54f, 0.09f), (new(1.22f, 0.42f, 1.9f), 1.10f, 0.66f)],
            Lamps = [new(0.470f, 0.656f, -0.69f), new(0.608f, 0.656f, -0.68f)], TailLamp = new(0.68f, 0.71f, 3.08f), CloseEye = new(-0.345f, 1.030f, 1.215f), Dipped = 0.54f, TyresTo = new(0.886f, 0.872f), Flaps = new(new("b01620"), 0.45f),
            // No anti-lag: the rich mixture under full boost burns in one large orange burst as the throttle shuts, and little after that. [E]
            Pipes = [new(new(0.400f, 0.258f, 3.120f), new(0, 0, 1), 0.035f)],
            Flames = new(0.85f, 0.28f, 0.16f, new("7f86ff"), new("ffd27a"), new("ff4a10"), 1.15f),
            // The six-speed gate on page 6 of the FIA form: odd gears forward, reverse far right and forward.
            Gate = new() { [1] = (-1, -1), [2] = (-1, 1), [3] = (0, -1), [4] = (0, 1), [5] = (1, -1), [6] = (1, 1), [-1] = (2, -1) },
            RevScale = 8000,
            Colours = new() { ["rim"] = new("ecebe4"), ["belt"] = new("b01c1c"), ["dash"] = new("313236"), ["pad"] = new("28292d"), ["lining"] = new("8b8e92"), ["cloth"] = new("7b7e79"), ["floor"] = new("514b38"), ["metal"] = new("a2a3a6"), ["switch"] = new("1c1c1f"), ["tube"] = new("303136") },
        },
        new("106", "106", "peugeot_106_gra")
        {
            Maker = "Peugeot", Year = 1994, Grade = 3, Group = "Group A", Number = "27",
            Body = "106", Wheel = "106_wheel", Livery = "livery_106", Cockpit = "106_cockpit", SteeringWheel = "106_steering_wheel", GearLever = "106_gear_lever", Dials = "dials_106", Cabin = "cockpit_106",
            Boxes = [(new(1.58f, 0.52f, 3.46f), 0.50f, 0.22f), (new(1.10f, 0.44f, 1.6f), 1.08f, 0.69f)],
            Lamps = [new(0.470f, 0.610f, -0.560f), new(0.560f, 0.322f, -0.610f)], TailLamp = new(0.67f, 0.638f, 2.76f), CloseEye = new(-0.34f, 0.985f, 1.080f), Dipped = 0.30f, Flaps = new(new("1c1c20"), 0.45f),
            // No turbo and little fuel to burn: small, quick licks of orange while the engine brakes. [E]
            Pipes = [new(new(-0.220f, 0.188f, 2.925f), new(0, 0, 1), 0.027f)],
            Flames = new(0.30f, 0.10f, 0.085f, new("7f9bff"), new("ffe0a0"), new("ff7a2a"), 0.8f),
            // Six-speed box, extension 07/06 VO of the FIA form: odd gears forward, reverse far right and back.
            Gate = new() { [1] = (-1, -1), [2] = (-1, 1), [3] = (0, -1), [4] = (0, 1), [5] = (1, -1), [6] = (1, 1), [-1] = (2, 1) },
            Colours = new() { ["rim"] = new("ecebe6"), ["belt"] = new("c4202a"), ["tube"] = new("d6d6d0"), ["lining"] = new("b9bab6"), ["floor"] = new("7d7e7c"), ["dash"] = new("3d3e42"), ["pad"] = new("2d2e32"), ["cloth"] = new("22346e"), ["metal"] = new("9a9ba0"), ["switch"] = new("1c1c1f") },
        },
        new("impreza", "Impreza", "impreza_wrc98")
        {
            Maker = "Subaru", Year = 1998, Grade = 4, Group = "WRC", Number = "3", Along = true,
            Body = "impreza", Wheel = "impreza_wheel", GravelWheel = "impreza_wheel_gravel", Livery = "livery_555", Cockpit = "impreza_cockpit", SteeringWheel = "impreza_steering_wheel", GearLever = "impreza_gear_lever", Dials = "dials_impreza", Cabin = "cockpit_impreza",
            Boxes = [(new(1.74f, 0.58f, 4.20f), 0.53f, 0.13f), (new(1.24f, 0.42f, 1.9f), 1.08f, 0.60f)],
            Lamps = [new(0.440f, 0.578f, -0.775f), new(0.565f, 0.584f, -0.740f)], TailLamp = new(0.60f, 0.71f, 3.34f), CloseEye = new(-0.36f, 0.985f, 1.220f), Dipped = 0.50f, Flaps = new(new("1c1c20"), 0.45f),
            // Anti-lag burns with extra air, so hot and quick: short, sharp flashes, white with a blue root, one after the other. [E]
            Pipes = [new(new(0.344f, 0.252f, 3.465f), new(0.15f, 0, 1), 0.037f)],
            Flames = new(0.70f, 0.40f, 0.075f, new("4f78ff"), new("fff2d8"), new("ff8a2c"), 1.45f),
            // The gate in extension 06/04 VO of the FIA form: reverse far left and forward, odd gears forward.
            Gate = new() { [-1] = (-1, -1), [1] = (0, -1), [2] = (0, 1), [3] = (1, -1), [4] = (1, 1), [5] = (2, -1), [6] = (2, 1) },
            RevScale = 8000,
            Colours = new() { ["seam"] = new("0b1230"), ["rim"] = new("c39a3f"), ["tube"] = new("1c3796"), ["floor"] = new("1a3288"), ["dash"] = new("57534f"), ["pad"] = new("3b3836"), ["cloth"] = new("27272b"), ["lining"] = new("242427"), ["belt"] = new("d02a24"), ["gold"] = new("eebc2c"), ["switch"] = new("1a1a1d"), ["fan"] = new("2b2c30"), ["alu"] = new("b9b9b6"), ["metal"] = new("8d8d92"), ["tape"] = new("3aa79c") },
        },
        new("xsara", "Xsara", "xsara_kit")
        {
            Maker = "Citroën", Year = 1999, Grade = 4, Group = "Kit Car", Number = "16",
            Body = "xsara", Wheel = "xsara_wheel", Livery = "livery_xsara", Cockpit = "xsara_cockpit", SteeringWheel = "xsara_steering_wheel", GearLever = "xsara_gear_lever", Dials = "dials_xsara", Cabin = "cockpit_xsara",
            Boxes = [(new(1.80f, 0.52f, 4.10f), 0.46f, 0.25f), (new(1.12f, 0.42f, 1.7f), 1.10f, 0.76f)],
            Lamps = [new(0.420f, 0.505f, -0.745f), new(0.560f, 0.518f, -0.690f)], TailLamp = new(0.66f, 0.770f, 3.16f), Corner = new(0.925f, 0.740f, 2.55f), CloseEye = new(-0.37f, 0.955f, 1.060f), Dipped = 0.50f, TyresTo = new(0.918f, 0.918f), Flaps = new(new("1c1c20"), 0.45f),
            // No turbo, but eight injectors, much valve overlap and an ignition that is cut for every change of gear: short, sharp licks, blue at the root. [E]
            Pipes = [new(new(-0.490f, 0.326f, 3.318f), new(0, 0, 1), 0.040f)],
            Flames = new(0.42f, 0.14f, 0.075f, new("6f8dff"), new("ffe6b0"), new("ff7a2a"), 1.0f),
            Sequential = true, RevScale = 9500,
            Colours = new() { ["rim"] = new("ecebe8"), ["white"] = new("e6e5e2"), ["belt"] = new("c4161e"), ["tube"] = new("b4b8be"), ["lining"] = new("a3a7ac"), ["floor"] = new("7f8388"), ["dash"] = new("36373b"), ["pad"] = new("2a2b2f"), ["cloth"] = new("242428"), ["suede"] = new("2a292b"), ["metal"] = new("a8aaae"), ["alu"] = new("d4d6da"), ["switch"] = new("1b1b1e"), ["seam"] = new("3c0a0d"), ["gold"] = new("f0b820"), ["black"] = new("19191c") },
        },
    ];
    /// <summary>The Stratos, with which the game began. It owns the oldest names of saved files, wherever it stands in the list, and is the car to start with.</summary>
    public static readonly CarInfo First = All.First(c => c.Id == "stratos");
    /// <summary>The car with this id. Unknown ones give the Stratos.</summary>
    public static CarInfo Find(string? id) => All.FirstOrDefault(c => c.Id == id) ?? First;
    /// <summary>The car a saved result names. Results from before there were two cars were all driven with the Stratos.</summary>
    public static CarInfo Of(Result r) => All.FirstOrDefault(c => c.FullName == r.Car) ?? First;
}
