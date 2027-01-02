using Godot;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-pad". Works through the whole menu with a pretend gamepad and requires that every row reacts to
/// the accept button. With "--shots folder" it photographs every tab with PlayStation, Xbox and keyboard icons.
/// </summary>
public partial class PadCheck(Main main, Menu menu, Settings settings, Hud hud) : Node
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

        string file = System.IO.Path.Combine(Settings.Folder, "settings.json"); string Now() => File.Exists(file) ? $"{File.GetLastWriteTimeUtc(file).Ticks} {File.ReadAllText(file).GetHashCode()}" : "none"; string mine = Now(); settings.Save();
        Expect(settings.Temporary && Now() == mine, "the settings of a check can't be saved over the player's");
        var pause = main.Pausing; async Task ToSettings() { for (int i = 0; i < 6 && pause.Focused?.State != "Settings"; i++) await Tap(JoyButton.DpadDown); await Tap(JoyButton.A); }
        await Tap(JoyButton.Start); string lines = string.Join(", ", pause.Rows.Select(r => r.State)), order = "";
        Expect(pause.Visible && !menu.Visible && GetTree().Paused && Prompts.Using == PadStyle.PlayStation && lines == "Continue, Back to the start, Settings, Main menu", $"Options opens the pause menu, icons are {Prompts.Using}: {lines}");
        for (int i = 0; i <= pause.Rows.Count; i++) { if (pause.Focused != pause.Rows[Math.Min(i, pause.Rows.Count - 1)]) order += $" {i}"; await Tap(JoyButton.DpadDown); } for (int i = 0; i <= pause.Rows.Count; i++) await Tap(JoyButton.DpadUp); if (pause.Focused != pause.Rows[0]) order += " top"; await Tap(JoyButton.A); bool on = !pause.Visible && !GetTree().Paused; await Tap(JoyButton.Start); await Tap(JoyButton.B); on &= !GetTree().Paused; await Tap(JoyButton.Start); await Tap(JoyButton.Start); on &= !GetTree().Paused;
        Expect(order == "" && on, $"every line of it can be reached, up and down stop at the ends; Continue, Circle and Options all lead back to the car{order}"); await Tap(JoyButton.Start); await ToSettings(); Expect(menu.Visible && !pause.Visible && GetTree().Paused, "the settings open from it");
        // Three levels: the categories, the rows of one, and one setting. Accept goes in, Circle goes out, one step at a time.
        int rows = 0, resets = 0; var dead = new List<string>(); var lost = new List<string>(); var stuck = new List<string>(); bool InList(int t) => menu.Focused is { } f && !menu.Rows.Contains(f) && f.State == Names()[t] && menu.Tab == t; string[] Names() => [.. menu.FindChildren("*", "TabContainer", true, false).OfType<TabContainer>().First().GetChildren().Select(c => (string)c.Name)];
        for (int t = 0; t < menu.Tabs; t++)
        {
            if (!InList(t)) lost.Add($"category {Names()[t]}");
            await Tap(JoyButton.DpadRight); await Tap(JoyButton.DpadLeft); if (!InList(t)) stuck.Add($"left or right leaves category {Names()[t]}");
            await Tap(JoyButton.A);
            for (int i = 0; i < menu.Rows.Count; i++)
            {
                var row = menu.Rows[i]; rows++; string name = $"{Names()[t]} row {i + 1}";
                if (menu.Focused != row) lost.Add(name);
                if (!row.AtDefault) await Tap(JoyButton.X); // checks run without sound
                string before = row.State;
                if (row.Edits)
                {
                    await Tap(JoyButton.DpadRight); await Tap(JoyButton.DpadLeft); if (row.State != before || row.Editing) stuck.Add($"{name} changes before it is entered");
                    await Tap(JoyButton.A); if (!row.Editing) { dead.Add($"{name} enter"); continue; }
                    await Tap(JoyButton.DpadDown); await Tap(JoyButton.DpadUp); await Stick(JoyAxis.LeftY, 1); await Stick(JoyAxis.LeftY, 0); if (menu.Focused != row || !row.Editing) stuck.Add($"{name} is left by up or down");
                }
                switch (row)
                {
                    case BindingRow b:
                        await Tap(JoyButton.A);
                        if (!menu.Capturing) { dead.Add($"{name} {b.Action}"); break; }
                        if (b.Action is Controls.Wheel or Controls.MenuAccept or Controls.MenuBack) { await Tap(JoyButton.Start); if (menu.Capturing || !menu.Visible) dead.Add($"{name} cancel"); break; }
                        await Tap(JoyButton.Paddle1);
                        if (row.State == before || menu.Capturing || row.AtDefault) dead.Add($"{name} {b.Action}");
                        string set = row.State; await Tap(JoyButton.Y); if (row.State == set) dead.Add($"{name} {b.Action} clear");
                        await Tap(JoyButton.X); resets++; if (row.State != before || !row.AtDefault) dead.Add($"{name} {b.Action} reset");
                        break;
                    case ButtonRow when before.StartsWith("Restore"):
                        settings.Bindings["Handbrake"].Clear(); await Tap(JoyButton.A); if (settings.Bindings["Handbrake"].Count != 2) dead.Add(before);
                        break;
                    case ButtonRow: break; // these leave the menu; tried separately
                    default:
                        // Both ways, with the D-pad and with the stick, then back to the default.
                        if (!row.AtDefault || row.Standard != row.State && !(float.TryParse(row.Standard, out float d) && float.TryParse(row.State, out float v) && Mathf.Abs(d - v) < 0.006f)) dead.Add($"{name} default {row.Standard}, not {row.State}");
                        await Tap(JoyButton.DpadRight); if (row.State == before) await Tap(JoyButton.DpadLeft); string there = row.State; if (there == before || row.AtDefault) dead.Add($"{name} left/right");
                        await Tap(JoyButton.X); resets++; if (row.State != before || !row.AtDefault || !row.Editing) dead.Add($"{name} reset");
                        foreach (float way in new[] { 1f, -1 }) if (row.State == before) { await Stick(JoyAxis.LeftX, way); await Stick(JoyAxis.LeftX, 0); } if (row.State == before) dead.Add($"{name} stick");
                        // Accept is done with it too, and the button works from outside.
                        await Tap(JoyButton.A); if (row.Editing || row.State == before) dead.Add($"{name} accept again"); await Tap(JoyButton.X); if (row.State != before) dead.Add($"{name} reset from outside"); await Tap(JoyButton.A);
                        break;
                }
                if (row.Edits) { await Tap(JoyButton.B); if (row.Editing || menu.Focused != row) stuck.Add($"{name} is not left by Circle"); }
                await Tap(JoyButton.DpadDown);
            }
            if (menu.Focused != menu.Rows[^1]) lost.Add($"the end of {Names()[t]}"); menu.Rows[0].GrabFocus(); await Tap(JoyButton.DpadUp); if (menu.Focused != menu.Rows[0]) lost.Add($"the top of {Names()[t]}");
            await Tap(JoyButton.B); if (!InList(t)) stuck.Add($"Circle doesn't lead back to category {Names()[t]}");
            if (t < menu.Tabs - 1) await Tap(JoyButton.DpadDown);
        }
        settings.Volume = settings.CoDriver = 0;
        Expect(rows > 45 && lost.Count == 0, $"down reaches every one of {menu.Tabs} categories and {rows} rows in order{(lost.Count > 0 ? ", but not " + string.Join(", ", lost.Take(5)) : "")}");
        Expect(dead.Count == 0 && resets > 45, dead.Count == 0 ? $"every setting is entered with accept, changed with left and right or the stick, and goes back to its marked default with one button; {resets} tried" : "no reaction at: " + string.Join(", ", dead.Take(8)));
        Expect(stuck.Count == 0, stuck.Count == 0 ? "nothing changes before it is entered, and Circle goes out one step at a time" : string.Join(", ", stuck.Take(8)));
        await Tap(JoyButton.DpadDown); bool below = menu.Focused is ButtonRow { State: "Back" }; int clicks = MenuSound.Count; await Tap(JoyButton.DpadDown); below &= menu.Focused is ButtonRow { State: "Back" } && MenuSound.Count == clicks; for (int i = 0; i < menu.Tabs; i++) await Tap(JoyButton.DpadUp); clicks = MenuSound.Count; bool top = InList(0); await Tap(JoyButton.DpadUp); Expect(below && top && InList(0) && MenuSound.Count == clicks && !Names().Contains("Stage"), "below the categories is only Back, and up and down stop at the ends");
        await Tap(JoyButton.LeftShoulder); Expect(InList(menu.Tabs - 1), "L1 goes to the category before"); await Tap(JoyButton.RightShoulder); Expect(InList(0), "R1 to the next");

        while (menu.Tab != 2) await Tap(JoyButton.RightShoulder);
        await Tap(JoyButton.A); await Tap(JoyButton.RightShoulder); await Tap(JoyButton.LeftShoulder); Expect(menu.Focused == menu.Rows[0], "inside a category, L1 and R1 stay inside");
        var first = menu.Focused; Send(JoyButton.DpadDown, true); await Frames(60); Send(JoyButton.DpadDown, false); await Frames(2);
        int far = menu.Rows.ToList().IndexOf(menu.Focused!); Expect(menu.Focused != first && far > 4, $"holding down keeps moving, {far} rows in a second");
        first = menu.Focused; await Stick(JoyAxis.LeftY, -1); await Stick(JoyAxis.LeftY, -0.9f); await Stick(JoyAxis.LeftY, 0);
        Expect(far - menu.Rows.ToList().IndexOf(menu.Focused!) == 1, "one push of the stick moves exactly one row");
        await Tap(JoyButton.B); bool list = InList(2) && menu.Visible; await Tap(JoyButton.B); list &= !menu.Visible && pause.Visible && pause.Focused?.State == "Settings" && GetTree().Paused; await Tap(JoyButton.B); Expect(list && !pause.Visible && !GetTree().Paused, "Circle returns to the categories, then to the pause menu, then to the car");

        settings.Icons = "Auto"; Prompts.Pretend = PadStyle.Xbox; await Tap(JoyButton.DpadLeft); Expect(Prompts.Using == PadStyle.Xbox && Prompts.For("Accept")[0].Code == (int)JoyButton.A, "an Xbox pad shows Xbox icons");
        await Key(Godot.Key.Shift); Expect(Prompts.Using == PadStyle.Keyboard && Prompts.For("Handbrake")[0].Kind == BindKind.Key, "touching the keyboard shows keys again");
        await Key(Godot.Key.Escape); while (pause.Focused?.State != "Settings") await Key(Godot.Key.Down); await Key(Godot.Key.Enter); while (menu.Tab != 0) await Key(Godot.Key.Up);
        await Key(Godot.Key.Enter); string gears = menu.Focused!.State; await Key(Godot.Key.Enter); await Key(Godot.Key.Left); if (menu.Focused!.State == gears) await Key(Godot.Key.Right); bool typed = menu.Focused!.State != gears; await Key(Godot.Key.Backspace); await Key(Godot.Key.Escape); typed &= menu.Focused is { AtDefault: true, Editing: false } && menu.Visible; Expect(typed, "arrows, Enter, Backspace and Esc do the same on the keyboard");
        // Alt+Enter: only the window changes, whatever is selected, and its row shows it at once. Enter on its own still works afterwards.
        async Task AltEnter() { foreach (var (down, alt) in new[] { (true, true), (false, false) }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Godot.Key.Enter, Keycode = Godot.Key.Enter, AltPressed = alt, Pressed = down }); await Frames(2); } }
        menu.Tab = Array.IndexOf(Names(), "Picture"); var full = menu.Rows[0]; full.GrabFocus(); string was = full.State; await AltEnter(); bool window = settings.Fullscreen && was == "Off" && full.State == "On" && !full.Editing; await AltEnter(); window &= !settings.Fullscreen && full.State == "Off" && !full.Editing && menu.Visible;
        settings.Bindings["Handbrake"].Add(new() { Kind = BindKind.Key, Code = (int)Godot.Key.Enter }); var hand = settings.Bindings["Handbrake"][^1]; Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Godot.Key.Enter, Keycode = Godot.Key.Enter, AltPressed = true, Pressed = true }); await Frames(2); window &= hand.Read() == 0; await Key(Godot.Key.Enter); await AltEnter(); window &= !settings.Fullscreen && full.Editing;
        full.Editing = false; Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Godot.Key.Enter, Keycode = Godot.Key.Enter, Pressed = true }); await Frames(2); window &= hand.Read() == 1; Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Godot.Key.Enter, Keycode = Godot.Key.Enter }); await Frames(2); full.Editing = false; settings.Bindings["Handbrake"].Remove(hand);
        Expect(window, "Alt+Enter switches fullscreen and its setting, and neither the menu nor an action bound to Enter takes the key; Enter alone still does");
        await Tap(JoyButton.Start); Expect(!menu.Visible && !pause.Visible && !GetTree().Paused, "Options leads from the settings straight back to the car");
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
            if (hud.Run == null) hud.Say("{Throttle} {Brake} {Steer} drive   {Handbrake} handbrake   {Camera} camera\n{Next surface} next surface   {Reset car} reset   {Menu} menu", 9);
            await Shot($"{style}_hud");
            if (style == PadStyle.Keyboard) await Key(Godot.Key.Escape); else await Tap(JoyButton.Start);
            await Shot($"{style}_pause"); while (main.Pausing.Focused?.State != "Settings") if (style == PadStyle.Keyboard) await Key(Godot.Key.Down); else await Tap(JoyButton.DpadDown); if (style == PadStyle.Keyboard) await Key(Godot.Key.Enter); else await Tap(JoyButton.A);
            for (int t = 0; t < menu.Tabs; t++)
            {
                if (style == PadStyle.Keyboard) await Key(Godot.Key.Down); else await Tap(JoyButton.DpadDown);
                await Shot($"{style}_menu{t}");
                if (style == PadStyle.Keyboard) await Key(Godot.Key.E); else await Tap(JoyButton.RightShoulder);
            }
            while (GetTree().Paused) if (style == PadStyle.Keyboard) await Key(Godot.Key.Escape); else await Tap(JoyButton.B);
        }
    }
}
