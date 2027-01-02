using Godot;
using RallySim;

namespace RallyGame;

public enum BindKind { Key, Button, Axis }

/// <summary>One input assigned to one action. Pedals and wheels keep their resting value, since many rest at an end stop.</summary>
public sealed class Binding
{
    public BindKind Kind { get; set; }
    public string Device { get; set; } = "";  // joystick GUID, empty = any gamepad
    public int Code { get; set; }             // physical key, button or axis number
    public float From { get; set; }           // axis value at rest
    public float To { get; set; } = 1;        // axis value when fully applied
    public bool IsKey => Kind == BindKind.Key;
    public bool Same(Binding b) => Kind == b.Kind && Device == b.Device && Code == b.Code && (Kind != BindKind.Axis || From == b.From && To == b.To);

    public float Read()
    {
        if (Kind == BindKind.Key) return Input.IsPhysicalKeyPressed((Key)Code) && !FullScreen.Took((Key)Code) ? 1 : 0;
        float best = 0;
        foreach (int id in Joysticks)
        {
            if (Device == "" ? !Input.IsJoyKnown(id) : GuidOf(id) != Device) continue;
            if (Kind == BindKind.Axis && !Awake(id, Code)) continue;
            float v = Kind == BindKind.Button
                ? (Input.IsJoyButtonPressed(id, (JoyButton)Code) ? 1 : 0)
                : (Input.GetJoyAxis(id, (JoyAxis)Code) - From) / (To - From);
            if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
        }
        return best;
    }

    // Until an axis moves for the first time it reads 0, wherever it really is. A pedal that rests at an end stop
    // would count as half pressed, so an axis is worth nothing until it has reported a position.
    static readonly HashSet<(int device, int axis)> _awake = [];
    public static bool Awake(int device, int axis)
    {
        if (!Unmoved(Input.GetJoyAxis(device, (JoyAxis)axis))) _awake.Add((device, axis));
        return _awake.Contains((device, axis));
    }
    public static bool Unmoved(float value) => Mathf.Abs(value) < 0.001f;
    /// <summary>For a device that was plugged in or out: its axes start again at 0.</summary>
    public static void Forget(int device) => _awake.RemoveWhere(a => a.device == device);

    /// <summary>A steering wheel that isn't there, for the automatic checks.</summary>
    public static int? PretendWheel;
    public static IEnumerable<int> Joysticks => PretendWheel is { } id ? [id] : Input.GetConnectedJoypads();
    public static string GuidOf(int device) => device == PretendWheel ? "pretend" : Input.GetJoyGuid(device);

    public string Label => Kind switch
    {
        BindKind.Key => OS.GetKeycodeString((Key)Code),
        BindKind.Button => Device == "" ? ((JoyButton)Code).ToString() : $"Button {Code + 1}",
        _ => $"Axis {Code + 1}{(To > From ? "+" : "-")}",
    };
}

/// <summary>
/// Watches one pedal or lever while it is being set. Where it comes to rest after being let go is its resting value, whatever
/// it said before: some devices only wake up halfway through the first pull, so where a movement starts proves nothing.
/// </summary>
public sealed class Travel(float first)
{
    const float Turn = 0.1f, Enough = 0.5f;
    float _peak = first, _before = first; int _way; bool _turned; double _still;
    public float Last { get; private set; } = first;
    /// <summary>Has clearly been moved, one way or the other.</summary>
    public bool Moved { get; private set; }

    public void To(float value)
    {
        if (Mathf.Abs(value - Last) > 0.01f) _still = 0;
        Last = value;
        if (_way == 0) { if (Mathf.Abs(value - _peak) > Turn) { _way = Mathf.Sign(value - _peak); _peak = value; } }
        else if ((value - _peak) * _way > 0) _peak = value;
        else if ((_peak - value) * _way > Turn) { _before = _peak; _peak = value; _way = -_way; _turned = true; }
        Moved |= Mathf.Abs(value - _before) > Enough;
    }

    /// <summary>True once it was pressed, let go, and has come to rest.</summary>
    public bool Released(double delta) => (_still += delta) > 0.25 && _turned && Mathf.Abs(Last - _before) > Enough;

    public (float from, float to) Ends()
    {
        float rest = Mathf.Round(Last);
        return (rest, rest != 0 ? -rest : _before > Last ? 1 : -1);
    }
}

/// <summary>Reads keyboard, gamepad and steering wheel and turns them into car input.</summary>
public sealed class Controls(Settings settings)
{
    public const string Wheel = "Wheel steering";
    /// <summary>Buttons of a steering wheel for the menus. Keyboard and gamepad have theirs built in, and no two wheels number their buttons alike.</summary>
    public const string MenuAccept = "Menu accept", MenuBack = "Menu back";
    public static readonly string[] Actions =
    [
        "Throttle", "Brake", "Steer left", "Steer right", Wheel, "Handbrake", "Clutch", "Shift up", "Shift down",
        "Gear 1", "Gear 2", "Gear 3", "Gear 4", "Gear 5", "Gear 6", "Gear R", "Camera", "Look back", "Look left", "Look right", "Look up", "Look down", "Headlights", "Reset car", "Next surface", "Telemetry", MenuAccept, MenuBack,
    ];

    /// <summary>To compare with. Defaults() makes new ones for the player to change.</summary>
    public static readonly Dictionary<string, List<Binding>> Standard = Defaults();
    public static Dictionary<string, List<Binding>> Defaults()
    {
        static Binding K(Key k) => new() { Kind = BindKind.Key, Code = (int)k };
        static Binding B(JoyButton b) => new() { Kind = BindKind.Button, Code = (int)b };
        static Binding A(JoyAxis a, float to) => new() { Kind = BindKind.Axis, Code = (int)a, To = to };
        var d = new Dictionary<string, List<Binding>>
        {
            ["Throttle"] = [K(Key.Up), K(Key.W), A(JoyAxis.TriggerRight, 1)],
            ["Brake"] = [K(Key.Down), K(Key.S), A(JoyAxis.TriggerLeft, 1)],
            ["Steer left"] = [K(Key.Left), K(Key.A), A(JoyAxis.LeftX, -1)],
            ["Steer right"] = [K(Key.Right), K(Key.D), A(JoyAxis.LeftX, 1)],
            ["Handbrake"] = [K(Key.Space), B(JoyButton.A)],
            ["Clutch"] = [K(Key.Shift), B(JoyButton.LeftStick)],
            ["Shift up"] = [K(Key.E), B(JoyButton.RightShoulder)],
            ["Shift down"] = [K(Key.Q), B(JoyButton.LeftShoulder)],
            ["Camera"] = [K(Key.C), B(JoyButton.Y)],
            ["Look left"] = [A(JoyAxis.RightX, -1)], ["Look right"] = [A(JoyAxis.RightX, 1)], ["Look up"] = [A(JoyAxis.RightY, -1)], ["Look down"] = [A(JoyAxis.RightY, 1)],
            ["Look back"] = [K(Key.B), B(JoyButton.X)],
            ["Headlights"] = [K(Key.L), B(JoyButton.DpadDown)],
            ["Reset car"] = [K(Key.R), B(JoyButton.Back)],
            ["Next surface"] = [K(Key.N), B(JoyButton.DpadUp)],
            ["Telemetry"] = [K(Key.T)],
        };
        foreach (string a in Actions) d.TryAdd(a, []);
        return d;
    }

    readonly Dictionary<string, bool> _down = [];
    readonly SteeringFilter _filter = new();
    /// <summary>When set, replaces the player. Used by the automatic check run.</summary>
    public Func<Vehicle, CarInput>? AutoDriver;
    /// <summary>Drives the car after the finish, while the player looks at the result.</summary>
    public Func<Vehicle, CarInput>? Takeover;
    /// <summary>Keeps the car on the start line. The throttle still works, so you can hold the revs.</summary>
    public bool Held;
    /// <summary>True while a real steering wheel is steering, so the one in the cabin should follow it exactly.</summary>
    public bool RealWheel { get; private set; }
    public string? WheelDevice => settings.Bindings[Wheel].FirstOrDefault()?.Device;

    public float Value(string action)
    {
        if (Deaf) return 0;
        float best = 0;
        foreach (var b in settings.Bindings[action])
        {
            float v = b.Read();
            if (action != Wheel && b.Kind == BindKind.Axis) v = Mathf.Clamp((v - 0.08f) / 0.90f, 0, 1); // dead zone
            if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
        }
        return Mathf.Clamp(best, -1, 1);
    }

    /// <summary>Keys that move around in the menus. They must not rev an engine there as well.</summary>
    static bool MovesMenus(Binding b) => b.IsKey && (Key)b.Code is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.KpEnter or Key.Space or Key.Escape or Key.Tab or Key.Q or Key.E or Key.Backspace or Key.Delete;
    /// <summary>What revs the engine in the showroom: the throttle, without the keys the menu needs.</summary>
    public static IEnumerable<Binding> RevBindings(Settings s) => s.Bindings["Throttle"].Where(b => !(b.IsKey && MovesMenus(b)));
    public static float Rev(Settings s) { float best = 0; foreach (var b in RevBindings(s)) best = Mathf.Max(best, b.Kind == BindKind.Axis ? Mathf.Clamp((b.Read() - 0.08f) / 0.90f, 0, 1) : b.Read()); return best; }

    /// <summary>Whether an action has anything to press that is there: a key, or a button or pedal of something plugged in.</summary>
    public bool Usable(string action) => settings.Bindings[action].Any(b => b.IsKey || Binding.Joysticks.Any(id => b.Device == "" ? Input.IsJoyKnown(id) : Binding.GuidOf(id) == b.Device));
    /// <summary>What has to be held on the start line. The clutch only if the player works it, and nothing that can't be pressed.</summary>
    public bool NeededAtTheStart(string action) => Usable(action) && (action != "Clutch" || !settings.AutoClutch);
    public bool AtTheStart(string action) => !NeededAtTheStart(action) || Value(action) > 0.5f;

    /// <summary>How far the real steering wheel is turned, in degrees to the right. Null without one.</summary>
    public float? WheelAngle => RealWheel && Usable(Wheel) ? Value(Wheel) * settings.WheelRotation / 2 : null;
    /// <summary>A wheel says nothing until it is moved for the first time, so it could stand anywhere.</summary>
    public bool WheelSilent => RealWheel && Usable(Wheel) && !settings.Bindings[Wheel].Any(b => Binding.Joysticks.Any(id => Binding.GuidOf(id) == b.Device && Binding.Awake(id, b.Code)));
    /// <summary>Degrees from the middle up to which a wheel counts as straight.</summary>
    public const float Straight = 20;

    /// <summary>For photographs: whoever touches a wheel or gamepad meanwhile changes nothing.</summary>
    public bool Deaf;

    /// <summary>True once per press. Call exactly once per tick for each action.</summary>
    public bool Pressed(string action)
    {
        bool now = Value(action) > 0.5f, before = _down.GetValueOrDefault(action);
        _down[action] = now;
        return now && !before;
    }

    /// <summary>Treats everything held right now as already pressed, so the button that closed the menu doesn't also act on the car.</summary>
    public void Settle() { foreach (string a in Actions) _down[a] = Value(a) > 0.5f; }

    public void ResetSteering() { _filter.Reset(); _gas = _brake = 0; }

    float _gas, _brake;
    /// <summary>Keys are all or nothing, so they press the pedal over a short time. Tapping gives part pressure.</summary>
    float Pedal(string action, ref float state, float dt, float pressTime)
    {
        float v = Value(action);
        bool key = v > 0 && settings.Bindings[action].Any(b => b.IsKey && b.Read() > 0);
        state = !key || v < state ? (v < state ? Mathf.MoveToward(state, v, dt / 0.08f) : v) : Mathf.MoveToward(state, v, dt / pressTime);
        return state;
    }

    /// <summary>Throttle, brake and clutch as they are pressed, also while the car is held at the start.</summary>
    public System.Numerics.Vector3 Pedals { get; private set; }

    public CarInput Read(float dt, Vehicle car)
    {
        var input = ReadFree(dt, car); Pedals = new(input.Throttle, input.Brake, input.ClutchPedal);
        if (Held) { input.Handbrake = 1; input.Brake = 1; input.ClutchPedal = 1; } // clutch down, so the engine can idle or be revved
        return input;
    }

    CarInput ReadFree(float dt, Vehicle car)
    {
        car.Assists.AutoGears = settings.AutoGears;
        car.Assists.AutoClutch = settings.AutoClutch;
        car.Assists.Abs = settings.Abs;
        car.Assists.Traction = settings.Traction;
        car.Assists.Stability = settings.Stability;
        car.Assists.BrakeShift = settings.BrakeShift;
        _filter.Help = settings.SteeringHelp;
        if (AutoDriver != null) return AutoDriver(car);
        if (Takeover != null) { RealWheel = false; return Takeover(car); }

        if (Pressed("Shift up")) car.ShiftUp();
        if (Pressed("Shift down")) car.ShiftDown();
        HShifter(car);

        var input = new CarInput
        {
            Throttle = Pedal("Throttle", ref _gas, dt, 0.15f), Brake = Pedal("Brake", ref _brake, dt, 0.35f), Handbrake = Value("Handbrake"), ClutchPedal = Value("Clutch"),
        };

        float left = Value("Steer left"), right = Value("Steer right");
        RealWheel = settings.Bindings[Wheel].Count > 0 && left < 0.05f && right < 0.05f;
        if (RealWheel)
        {
            // A steering wheel drives the front wheels directly through the car's own steering ratio.
            float handDeg = Value(Wheel) * settings.WheelRotation / 2;
            float ratio = car.Spec.SteerTurns * 180 / car.Spec.MaxSteerDeg / settings.WheelQuickness;
            input.Steer = Mathf.Clamp(Mathf.DegToRad(handDeg / ratio), -car.Spec.MaxSteer, car.Spec.MaxSteer);
        }
        else
        {
            bool digital = settings.Bindings["Steer left"].Concat(settings.Bindings["Steer right"]).Any(b => b.IsKey && b.Read() > 0);
            float stick = right - left;
            if (!digital) stick = Mathf.Sign(stick) * Mathf.Pow(Mathf.Abs(stick), 1.5f); // finer control near the centre
            input.Steer = _filter.Update(dt, stick, digital, car);
        }
        return input;
    }

    int _lever;
    void HShifter(Vehicle car)
    {
        int lever = 0; bool bound = false;
        for (int g = 1; g <= 7; g++)
        {
            string name = g == 7 ? "Gear R" : $"Gear {g}";
            if (settings.Bindings[name].Count == 0) continue;
            bound = true;
            if (Value(name) > 0.5f) lever = g == 7 ? -1 : g;
        }
        if (bound && lever != _lever) { _lever = lever; car.RequestGear(lever); }
    }
}
