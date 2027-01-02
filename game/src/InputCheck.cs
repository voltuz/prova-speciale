using Godot;

namespace RallyGame;

/// <summary>Started with "-- --check-input". Presses real keys and confirms the game reacts.</summary>
public partial class InputCheck(PlayerCar car, CarCamera camera, Menu menu, Settings settings, ForceFeedback ffb, TestArea area) : Node
{
    int _failed;
    Action? _eachFrame; // after the camera has moved
    public override void _Process(double delta) => _eachFrame?.Invoke();

    static void Key(Key k, bool down) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = down });

    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, true), SceneTreeTimer.SignalName.Timeout);
    async Task Tap(Key k) { Key(k, true); await Wait(0.1); Key(k, false); await Wait(0.1); }

    async Task Click(Vector2 at)
    {
        Vector2 p = GetViewport().GetScreenTransform() * at;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p });
        await Wait(0.05);
        foreach (bool down in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = down, ButtonMask = down ? MouseButtonMask.Left : 0 });
            await Wait(0.05);
        }
    }

    void Expect(bool ok, string what)
    {
        if (!ok) _failed++;
        GD.Print($"INPUT {(ok ? "PASS" : "FAIL")}: {what}");
    }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; ProcessPriority = 100;
        ffb.Use("check");
        for (int i = 0; i < 100 && ffb.Status == "Off"; i++) await Task.Delay(50); // real time, it runs on its own thread
        Expect(ffb.Status.StartsWith("No force") || ffb.Status.StartsWith("Active"), $"force feedback library loads: {ffb.Status}");
        string first = ffb.Status;
        ffb.Use(null);
        for (int i = 0; i < 100 && ffb.Status != "Off"; i++) await Task.Delay(50);
        bool released = ffb.Status == "Off"; ffb.Use("check");
        for (int i = 0; i < 100 && ffb.Status == "Off"; i++) await Task.Delay(50);
        Expect(released && ffb.Status == first, $"force feedback can be switched off and on again: {ffb.Status}");
        ffb.Use(null);
        var audio = (CarAudio)GetTree().Root.FindChild("CarAudio", true, false);
        Expect(audio.Running, "the sound thread is running");
        if (OS.GetCmdlineUserArgs().Contains("--realtime")) { await Task.Delay(3000); 
            var level = audio.Levels; float early = level.Take(6).Max(), jump = level.Zip(level.Skip(1), (a, b) => b - a).Max(), later = level.TakeLast(10).Max();
            Expect(early < 0.01f && jump < 0.06f && later > 0.05f, $"the sound starts silent and fades in: {early:F3} at first, biggest jump {jump:F3}, then {later:F2}");
        }
        car.Teleport(area.StartPose); // while waiting for the wheel, in real time, the car may have rolled down onto the grass
        await Wait(1);
        int startGaps = audio.Gaps; // the first moments don't count
        Key(Godot.Key.Up, true);
        await Wait(3);
        var gas = car.Pedals; Expect(car.Sim.ForwardSpeed > 8, $"Up accelerates, {car.Sim.ForwardSpeed * 3.6f:F0} km/h");
        Key(Godot.Key.D, true);
        await Wait(0.4);
        Expect(car.Sim.YawRate > 0.1f && car.LastInput.Steer > 0, $"D turns right, {car.Sim.YawRate:F2} rad/s");
        Key(Godot.Key.D, false);
        Key(Godot.Key.Up, false);
        Key(Godot.Key.Space, true);
        await Wait(0.3);
        Expect(car.Sim.Wheels[2].Omega == 0, "Space locks the rear wheels");
        Key(Godot.Key.Space, false);
        // The bars of the pedals. The automatic clutch presses its own; with the player's, only the player does.
        car.Teleport(area.StartPose, 25); await Wait(0.3); Key(Godot.Key.Down, true); await Wait(0.15); float part = car.Pedals.Y; await Wait(0.4); var braking = car.Pedals; Key(Godot.Key.Down, false); await Wait(0.3); var off0 = car.Pedals;
        Key(Godot.Key.Space, true); await Wait(0.2); float byItself = car.Pedals.Z; settings.AutoClutch = false; await Wait(0.1); float up = car.Pedals.Z; Key(Godot.Key.Shift, true); await Wait(0.1); float down = car.Pedals.Z; Key(Godot.Key.Shift, false); Key(Godot.Key.Space, false); settings.AutoClutch = true; await Wait(0.1);
        Expect(gas is { X: 1, Y: 0 } && part is > 0.2f and < 0.8f && braking is { X: 0, Y: 1 } && off0 is { X: 0, Y: 0 } && byItself == 1 && up == 0 && down == 1, $"the bars show the pedals: throttle {gas.X:F2}, brake {part:F2} and then {braking.Y:F2}, let go {off0.X:F2} and {off0.Y:F2}, clutch {byItself:F2} by itself, {up:F2} and {down:F2} by the player");
        int view = camera.View;
        await Tap(Godot.Key.C);
        Expect(camera.View == view + 1, "C changes the camera once");

        await Tap(Godot.Key.C);
        Key(Godot.Key.Up, true);
        Key(Godot.Key.Right, true);
        await Wait(1.2);
        float off = Mathf.Abs(car.Cockpit.ShownRpm - car.Sim.Rpm);
        Expect(camera.View == 2 && car.Cockpit.Visible && off < 900 && car.Cockpit.WheelTurn > 5 && (car.Cockpit.ShownSpeed < 0 || Mathf.Abs(car.Cockpit.ShownSpeed - car.LinearVelocity.Length() * 3.6f) < 6), $"the cabin works:{(car.Cockpit.ShownSpeed < 0 ? "" : $" display {car.Cockpit.ShownSpeed} for {car.LinearVelocity.Length() * 3.6f:F0} km/h,")} rev counter {car.Cockpit.ShownRpm:F0} for {car.Sim.Rpm:F0} rpm, wheel turned {car.Cockpit.WheelTurn:F0} deg");
        Key(Godot.Key.Right, false);
        car.Teleport(area.StartPose, 20); await Wait(0.5); // straight ahead, at speed
        float moved = 0, nod = 0, wide = 0, narrow = 180, pull = 0, brake = 0;
        _eachFrame = () =>
        {
            var seen = car.GetGlobalTransformInterpolated().AffineInverse() * camera.GlobalTransform;
            moved = Mathf.Max(moved, Mathf.Abs(seen.Origin.Z - car.Cockpit.Eye.Z)); nod = Mathf.Max(nod, Mathf.Abs(Mathf.RadToDeg(Mathf.Asin(-seen.Basis.Z.Y)) + 6.6f));
            wide = Mathf.Max(wide, camera.Fov); narrow = Mathf.Min(narrow, camera.Fov); pull = Mathf.Max(pull, car.Push.Y); brake = Mathf.Min(brake, car.Push.Y);
        };
        await Wait(1); Key(Godot.Key.Up, false); Key(Godot.Key.Down, true); await Wait(1);
        Key(Godot.Key.Down, false); _eachFrame = null;
        Expect(moved is > 0.003f and < 0.008f && nod is > 0.1f and < 1 && wide - narrow < 0.5f && pull > 0.2f && brake < -0.5f, $"the driver's view moves just a touch: {moved * 100:F1} cm, nods {nod:F1} deg, zooms {wide - narrow:F1} deg, with the car between {brake:F1} and {pull:F1}");
        // Once more: close to the instruments, without the steering wheel. Then outside again.
        await Tap(Godot.Key.C); car.Teleport(area.StartPose); await Wait(1.5); var near = car.GetGlobalTransformInterpolated().AffineInverse() * camera.GlobalPosition;
        Expect(camera.View == CarCamera.Close && camera.Inside && car.Cockpit.Visible && !car.Cockpit.WheelShown && near.Z < car.Cockpit.Eye.Z - 0.12f && near.DistanceTo(car.Cockpit.Close) < 0.06f && Mathf.Abs(car.Cockpit.ShownRpm - car.Sim.Rpm) < 900, $"the cockpit view is {(car.Cockpit.Eye.Z - near.Z) * 100:F0} cm closer to the instruments, which work, and has no steering wheel");
        await Tap(Godot.Key.C); await Wait(0.3); Expect(camera.View == 0 && !car.Cockpit.Visible, "and then the camera is outside again");
        car.Teleport(area.StartPose); await Wait(3); float still0 = camera.Fov, behind = camera.GlobalPosition.DistanceTo(car.GetGlobalTransformInterpolated().Origin); car.Teleport(area.StartPose, 34); float closer = 9; _eachFrame = () => closer = camera.GlobalPosition.DistanceTo(car.GetGlobalTransformInterpolated().Origin); await Wait(1.8); _eachFrame = null; float rushing = camera.Fov, pace = car.LinearVelocity.Length() * 3.6f;
        camera.Rush = 0; await Wait(2.5); float calm = camera.Fov; camera.Rush = 1; Expect(Mathf.Abs(still0 - 62) < 0.5f && rushing > 70 && closer < behind - 0.3f && Mathf.Abs(calm - 62) < 1, $"from outside the view opens with speed, from {still0:F0} to {rushing:F0} degrees at {pace:F0} km/h, while the camera moves up from {behind:F1} to {closer:F1} m; with the sense of speed at 0 it stays at {calm:F0}");

        // Looking around from outside. The keys stand in for the right stick.
        car.Teleport(area.StartPose); foreach (var (action, key) in new[] { ("Look right", Godot.Key.F5), ("Look left", Godot.Key.F6), ("Look up", Godot.Key.F7), ("Look down", Godot.Key.F8) }) settings.Bindings[action].Add(new() { Kind = BindKind.Key, Code = (int)key });
        await Wait(1.5); string astray = "", round = ""; Vector3 Seen() => camera.GlobalPosition - car.GlobalPosition; float Ground(Vector3 p) => car.GetWorld3D().DirectSpaceState.IntersectRay(new PhysicsRayQueryParameters3D { From = p + Vector3.Up * 4, To = p + Vector3.Down * 20, Exclude = [car.GetRid()] }) is { Count: > 0 } hit ? ((Vector3)hit["position"]).Y : -99; var usual = Seen();
        foreach (int v in new[] { 0, 1 })
        {
            camera.View = v; await Wait(0.8); usual = Seen(); float flat = Mathf.Atan2(usual.X, usual.Z);
            foreach (var (key, name) in new[] { (Godot.Key.F5, "right"), (Godot.Key.F6, "left"), (Godot.Key.F7, "up"), (Godot.Key.F8, "down") })
            {
                Key(key, true); await Wait(1); var there = Seen(); float turned = Mathf.RadToDeg(Mathf.AngleDifference(flat, Mathf.Atan2(there.X, there.Z))), rise = there.Y - usual.Y; bool sees = camera.IsPositionInFrustum(car.GlobalPosition), above = Ground(camera.GlobalPosition) < camera.GlobalPosition.Y - 0.12f;
                bool went = name switch { "right" => turned < -120, "left" => turned > 120, "up" => rise < -0.5f, _ => rise > 1 }; if (!went || !sees || !above || there.Length() > usual.Length() * 1.25f) astray += $" {name} in view {v}: turned {turned:F0}, {rise:F1} m up, {(sees ? "" : "car lost, ")}{(above ? "" : "in the ground, ")}{there.Length():F1} m away;";
                if (v == 0) round += $" {name} {(name is "up" or "down" ? $"{rise:F1} m" : $"{turned:F0} deg")}"; Key(key, false); await Wait(1.2); if (Seen().DistanceTo(usual) > 0.05f) astray += $" {name} in view {v} doesn't swing back;";
            }
        }
        camera.View = 0; Expect(astray == "", $"from outside the right stick turns the camera round the car, and it swings back:{round}{astray}");
        foreach (string action in new[] { "Look right", "Look left", "Look up", "Look down" }) settings.Bindings[action].RemoveAt(settings.Bindings[action].Count - 1);
        string tyres = car.Setup;
        var from = car.Sim.Wheels[2].Surface; await Tap(Godot.Key.F); await Wait(0.5); bool kept = car.Setup == tyres; await Tap(Godot.Key.N);
        await Wait(1.5);
        Expect(kept && car.Setup == tyres && car.Sim.Wheels[2].Surface != from && car.Sim.GroundedWheels == 4 && !settings.Bindings.ContainsKey("Change tyres"), $"N moves from {from} to {car.Sim.Wheels[2].Surface}, and no key changes the {car.Setup} tyres");

        // Brake while turning, on gravel: the nose must dive, load must move forward and the tail must step out.
        car.Teleport(area.PoseAt(area.Road.Points.Length * 42 / 100), 21);
        Key(Godot.Key.Up, true);
        await Wait(0.9);
        Key(Godot.Key.Up, false);
        await Wait(0.1);
        float Front() => car.Sim.Wheels[0].Load + car.Sim.Wheels[1].Load;
        float before = Front(), most = 0, dive = 0, slide = 0, kmh = car.Sim.ForwardSpeed * 3.6f;
        Key(Godot.Key.Right, true);
        await Wait(0.25);
        Key(Godot.Key.Down, true);
        for (int i = 0; i < 9; i++)
        {
            await Wait(0.1);
            most = Mathf.Max(most, Front());
            dive = Mathf.Max(dive, Mathf.RadToDeg(Mathf.Asin(car.GlobalBasis.Z.Y)) );
            slide = Mathf.Max(slide, Mathf.Abs(Mathf.RadToDeg(car.Sim.SlipAngle)));
        }
        Key(Godot.Key.Down, false);
        Key(Godot.Key.Right, false);
        Expect(most > before * 1.2f && slide > 15, $"brake and turn from {kmh:F0} km/h: front load {before / 9.81f:F0} to {most / 9.81f:F0} kg, nose down {dive:F1} deg, slide {slide:F0} deg");

        // Clock and lamps
        var sky = GetTree().Root.FindChildren("*", "", true, false).OfType<SkyLight>().First(); double hour = sky.Hour; await Wait(3); double passed = (sky.Hour - hour) * 3600;
        Expect(passed is > 2.9 and < 3.2, $"the clock runs in real time: {passed:F2} s in 3");
        async Task<int> Lit(double at) { sky.Set(at); await Wait(0.1); return car.Lights.Mode; }
        int noon = await Lit(12), dusk = await Lit(sky.Day.Sunset!.Value + 0.6), midnight = await Lit(24); var turns = new List<int>(); string beams = "";
        for (int i = 0; i < 4; i++) { await Tap(Godot.Key.L); turns.Add(car.Lights.Mode); var spots = car.Lights.GetChildren().OfType<SpotLight3D>().ToArray(); int lit = spots.Count(l => l.Visible), want = car.Lights.Mode; if (lit != want) beams += $" {lit} beams in mode {want};"; }
        int still = await Lit(36); await Tap(Godot.Key.L);
        Expect(noon == 0 && dusk == 2 && midnight == 2 && turns.SequenceEqual([0, 1, 2, 0]) && beams == "" && still == 0 && car.Lights.Mode == 1, $"headlights: off at noon, full beam by themselves at dusk and midnight; the L key goes through off, dipped and full beam, and they stay as chosen: {string.Join(" ", turns)}, {still}{beams}");
        car.Lights.Auto(); sky.Set(hour);

        await Tap(Godot.Key.Escape);
        var at = car.GlobalPosition;
        await Wait(0.3);
        Expect(!menu.Visible && GetTree().Paused && car.GlobalPosition.IsEqualApprox(at), "Esc opens the pause menu and freezes the car");
        for (int i = 0; i < 6 && menu.Focused?.State != "Settings"; i++) await Tap(Godot.Key.Down); await Tap(Godot.Key.Enter);

        // Click every level of every driving help with the mouse; the car must get exactly that value.
        menu.Tab = 0;
        await Wait(0.1);
        var levels = menu.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => Menu.LevelNames.Contains(b.Text) && b.GetParent().GetChildren().OfType<Button>().Count() == 4).ToList();
        bool stuck = levels.Count != 12; string seen = "";
        for (int i = 0; i < levels.Count; i++)
        {
            await Click(levels[i].GetGlobalRect().GetCenter());
            float set = (i / 4) switch { 0 => settings.Abs, 1 => settings.Traction, _ => settings.Stability };
            stuck |= Mathf.Abs(set - i % 4 / 3f) > 0.01f || !levels[i].ButtonPressed;
            seen += $"{set:F2} ";
        }
        Expect(!stuck, $"ABS, traction and stability each switch through off, low, medium and full: {seen}");

        // The arrow beside the title leads out of the settings, as the button below does.
        await Click(menu.FindChildren("*", "", true, false).OfType<BackArrow>().First().Middle); bool left = !menu.Visible && GetTree().Paused && GetViewport().GuiGetFocusOwner() is MenuRow { State: "Settings" }; await Tap(Godot.Key.Enter);
        Expect(left && menu.Visible, "a click on the arrow in front of the title leads from the settings back to the pause menu");

        menu.Tab = 2;
        await Wait(0.1);
        menu.Rows.OfType<BindingRow>().First(r => r.Action == "Handbrake").GrabFocus();
        await Tap(Godot.Key.Enter);
        await Tap(Godot.Key.Left);
        await Tap(Godot.Key.Enter);
        await Tap(Godot.Key.H);
        Expect(settings.Bindings["Handbrake"].Any(b => b.IsKey && b.Code == (int)Godot.Key.H) && !settings.Bindings["Handbrake"].Any(b => b.Code == (int)Godot.Key.Space),
               "the handbrake can be moved to another key");

        // Pedals of a real wheel: silent until touched, then they jump from 0 to where they rest, at either end or at 0.
        const int wheel = 7; Binding.PretendWheel = wheel;
        async Task Axis(int axis, params float[] values) { foreach (float v in values) { Input.ParseInputEvent(new InputEventJoypadMotion { Device = wheel, Axis = (JoyAxis)axis, AxisValue = v }); await Wait(0.05); } }
        // Pressing them must leave the menu alone, whatever Godot thinks of their axes.
        menu.Rows[menu.Rows.Count / 2].GrabFocus(); await Wait(0.05);
        var here = menu.Focused; string stays = here!.State, strayed = "";
        for (int axis = 0; axis < 6; axis++)
            foreach (float v in new[] { 1f, 0, -1, 1, 0 }) { await Axis(axis, v); if (menu.Focused != here || here.State != stays) { strayed += $" axis {axis + 1} at {v};"; here.GrabFocus(); } }
        Expect(strayed == "", $"pedals and steering wheel don't move the menu{strayed}");
        foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { Device = wheel, ButtonIndex = JoyButton.DpadDown, Pressed = d }); await Wait(0.05); }
        Expect(menu.Focused != null && menu.Focused != here, "the D-pad of a steering wheel does");
        Binding.Forget(wheel);

        var pedals = new Controls(settings); int pedal = 1; string wrong = "";
        // The last one wakes up halfway through a short pull, as the player's handbrake did.
        foreach (var (rest, end, wakes) in new[] { (1f, -1f, 0.02f), (-1f, 1f, 0.02f), (0f, 1f, 0.02f), (0f, -1f, 0.02f), (-1f, 1f, 0.45f) })
        {
            float On(float part) => Mathf.Lerp(rest, end, part);
            menu.Rows.OfType<BindingRow>().First(r => r.Action == "Throttle").GrabFocus(); if (!menu.Focused!.Editing) await Tap(Godot.Key.Enter);
            await Tap(Godot.Key.Right); await Tap(Godot.Key.Right); await Tap(Godot.Key.Enter);
            float pulled = wakes > 0.1f ? 0.7f : 1;
            await Axis(pedal, 0, On(wakes), On(Mathf.Lerp(wakes, pulled, 0.5f)), On(pulled)); await Wait(0.5);
            if (!menu.Capturing) wrong += $" resting at {rest}: set before it was let go;";
            await Axis(pedal, On(0.4f), On(0.1f), rest); await Wait(0.4);
            var made = settings.Bindings["Throttle"].FirstOrDefault(b => b.Device == "pretend");
            await Axis(pedal, end); float full = pedals.Value("Throttle"); await Axis(pedal, On(0.5f)); float half = pedals.Value("Throttle"); await Axis(pedal, rest); float idle = pedals.Value("Throttle");
            await Axis(pedal, 0); Binding.Forget(wheel); float untouched = pedals.Value("Throttle"); // as after starting the game again
            if (menu.Capturing || made?.Code != pedal || full < 0.99f || Mathf.Abs(half - 0.5f) > 0.06f || idle > 0 || untouched > 0)
                wrong += $" resting at {rest}: {made?.From} to {made?.To}, full {full:F2}, half {half:F2}, off {idle:F2}, untouched {untouched:F2};";
            pedal++;
        }
        settings.Bindings["Throttle"].RemoveAll(b => b.Device == "pretend"); Binding.PretendWheel = null;
        Expect(wrong == "", $"wheel pedals work whichever way they report{wrong}");
        int outs = 0; while (GetTree().Paused && outs < 9) { await Tap(Godot.Key.Escape); outs++; }
        Expect(outs == 4 && !GetTree().Paused, $"Esc leaves the setting, the category, the settings and the pause menu: {outs} presses");
        await Wait(0.1);
        var help = car.Sim.Assists;
        Expect(help.Abs == 1 && help.Traction == 1 && help.Stability == 1, "the car uses the new settings straight away");

        car.Teleport(new Transform3D(Basis.FromEuler(new Vector3(0, 0, 3)), car.GlobalPosition + Vector3.Up * 2));
        await Wait(2);
        await Tap(Godot.Key.R);
        await Wait(1.5);
        var p = car.GlobalPosition;
        Expect(car.GlobalBasis.Y.Y > 0.95f && area.Road.Nearest(new(p.X, p.Z)).distance < 1, "R puts an overturned car back on the road");
        if (OS.GetCmdlineUserArgs().Contains("--realtime")) Expect(audio.Gaps == startGaps, $"no gaps in the sound, {audio.Gaps - startGaps} counted");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
