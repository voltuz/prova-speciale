using Godot;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-pad". Works through the whole menu with a pretend gamepad and requires that every row reacts to
/// the accept button. With "--shots folder" it photographs every tab with PlayStation, Xbox and keyboard icons.
/// </summary>
public partial class PadCheck(Menu menu, Settings settings, Hud hud) : Node
{
    int _failed;
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    static void Send(JoyButton b, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = down });
    async Task Tap(JoyButton b) { Send(b, true); await Frames(2); Send(b, false); await Frames(2); }
    async Task Stick(JoyAxis a, float v) { Input.ParseInputEvent(new InputEventJoypadMotion { Axis = a, AxisValue = v }); await Frames(2); }
    async Task Key(Key k) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = d }); await Frames(2); } }
    void Expect(bool ok, string what) { if (!ok) _failed++; GD.Print($"PAD {(ok ? "PASS" : "FAIL")}: {what}"); }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Prompts.Pretend = PadStyle.PlayStation;
        await Frames(10);
        var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--shots");
        if (at >= 0) { await Photograph(args[at + 1]); GetTree().Quit(); return; }

        await Tap(JoyButton.Start);
        Expect(menu.Visible && GetTree().Paused && Prompts.Using == PadStyle.PlayStation, $"Options opens the menu, icons are {Prompts.Using}");
        int rows = 0; var dead = new List<string>(); var lost = new List<string>();
        for (int t = 0; t < menu.Tabs; t++)
        {
            for (int i = 0; i < menu.Rows.Count; i++)
            {
                var row = menu.Rows[i]; rows++; string name = $"tab {t + 1} row {i + 1}";
                if (menu.Focused != row) lost.Add(name);
                string before = row.State;
                switch (row)
                {
                    case BindingRow b:
                        await Tap(JoyButton.A);
                        if (!menu.Capturing) { dead.Add($"{name} {b.Action}"); break; }
                        if (b.Action is Controls.Wheel or Controls.MenuAccept or Controls.MenuBack) { await Tap(JoyButton.Start); if (menu.Capturing || !menu.Visible) dead.Add($"{name} cancel"); break; }
                        await Tap(JoyButton.Paddle1);
                        if (row.State == before || menu.Capturing) dead.Add($"{name} {b.Action}");
                        string set = row.State; await Tap(JoyButton.Y); if (row.State == set) dead.Add($"{name} {b.Action} clear");
                        break;
                    case ButtonRow when before.StartsWith("Restore"):
                        await Tap(JoyButton.A); if (settings.Bindings["Handbrake"].Count != 2) dead.Add(before);
                        break;
                    case ButtonRow: break; // these leave the menu; tried separately
                    default:
                        await Tap(JoyButton.A); string after = row.State; if (after == before) dead.Add(name);
                        await Tap(JoyButton.DpadLeft); string left = row.State; await Tap(JoyButton.DpadRight); if (left == after && row.State == after) dead.Add($"{name} left/right");
                        break;
                }
                await Tap(JoyButton.DpadDown);
            }
            await Tap(JoyButton.RightShoulder);
        }
        Expect(rows > 45 && lost.Count == 0, $"down reaches every one of {rows} rows in order{(lost.Count > 0 ? ", but not " + string.Join(", ", lost.Take(5)) : "")}");
        Expect(dead.Count == 0, dead.Count == 0 ? "the accept button works on every row" : "no reaction at: " + string.Join(", ", dead.Take(8)));
        Expect(menu.Tab == 0, "R1 goes round all tabs and back to the first");
        await Tap(JoyButton.LeftShoulder); Expect(menu.Tab == menu.Tabs - 1, "L1 goes the other way");

        while (menu.Tab != 3) await Tap(JoyButton.RightShoulder);
        var first = menu.Focused; Send(JoyButton.DpadDown, true); await Frames(60); Send(JoyButton.DpadDown, false); await Frames(2);
        int far = menu.Rows.ToList().IndexOf(menu.Focused!); Expect(menu.Focused != first && far > 4, $"holding down keeps moving, {far} rows in a second");
        first = menu.Focused; await Stick(JoyAxis.LeftY, -1); await Stick(JoyAxis.LeftY, -0.9f); await Stick(JoyAxis.LeftY, 0);
        Expect(far - menu.Rows.ToList().IndexOf(menu.Focused!) == 1, "one push of the stick moves exactly one row");
        await Tap(JoyButton.B); Expect(!menu.Visible && !GetTree().Paused, "Circle returns to the car");

        settings.Icons = "Auto"; Prompts.Pretend = PadStyle.Xbox; await Tap(JoyButton.DpadLeft); Expect(Prompts.Using == PadStyle.Xbox && Prompts.For("Accept")[0].Code == (int)JoyButton.A, "an Xbox pad shows Xbox icons");
        await Key(Godot.Key.Shift); Expect(Prompts.Using == PadStyle.Keyboard && Prompts.For("Handbrake")[0].Kind == BindKind.Key, "touching the keyboard shows keys again");
        await Key(Godot.Key.Escape); while (menu.Focused != menu.Rows[^1] && menu.Tab == 0) { await Key(Godot.Key.Down); if (menu.Focused == menu.Rows[^1]) break; }
        await Key(Godot.Key.E); await Key(Godot.Key.Down); string gears = menu.Focused!.State; await Key(Godot.Key.Enter); Expect(menu.Focused!.State != gears, "Enter works on the keyboard too");
        await Tap(JoyButton.Start); Expect(!menu.Visible, "Start closes the menu");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    async Task Photograph(string folder)
    {
        async Task Shot(string name)
        {
            await Frames(4);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
        }
        settings.AutoGears = settings.AutoClutch = false; // the longest hints
        foreach (var style in new[] { PadStyle.PlayStation, PadStyle.Xbox, PadStyle.Keyboard })
        {
            Prompts.Pretend = style == PadStyle.Keyboard ? PadStyle.Xbox : style;
            await Tap(JoyButton.DpadLeft); if (style == PadStyle.Keyboard) await Key(Godot.Key.Shift);
            if (hud.Run == null) hud.Say("{Throttle} {Brake} {Steer} drive   {Handbrake} handbrake   {Camera} camera\n{Change tyres} change tyres   {Next surface} next surface   {Reset car} reset   {Menu} menu", 9);
            await Shot($"{style}_hud");
            if (style == PadStyle.Keyboard) await Key(Godot.Key.Escape); else await Tap(JoyButton.Start);
            for (int t = 0; t < menu.Tabs; t++)
            {
                if (style == PadStyle.Keyboard) await Key(Godot.Key.Down); else await Tap(JoyButton.DpadDown);
                await Shot($"{style}_menu{t}");
                if (style == PadStyle.Keyboard) await Key(Godot.Key.E); else await Tap(JoyButton.RightShoulder);
            }
            if (style == PadStyle.Keyboard) await Key(Godot.Key.Escape); else await Tap(JoyButton.B);
        }
    }
}
