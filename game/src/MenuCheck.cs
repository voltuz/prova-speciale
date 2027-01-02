using System.Text.Json;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Started with "-- --check-menu folder", where the folder is empty and takes all saved files. Plays through the main menu with
/// a pretend gamepad: every screen, every mode, a finished stage and rally, and back. With "--shots folder" it only photographs
/// the screens, in each icon style.
/// </summary>
public partial class MenuCheck : Node
{
    public static Main? Current;
    int _failed;
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, true), SceneTreeTimer.SignalName.Timeout);
    static void Send(JoyButton b, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = down });
    async Task Tap(JoyButton b) { Send(b, true); await Frames(2); Send(b, false); await Frames(2); }
    async Task Key(Key k) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = d }); await Frames(2); } }
    void Expect(bool ok, string what) { if (!ok) _failed++; GD.Print($"MENU {(ok ? "PASS" : "FAIL")}: {what}"); }
    MenuRow? Focused => GetViewport().GuiGetFocusOwner() as MenuRow;

    /// <summary>Moves to the row or card that starts with this text, like a player would, and presses accept.</summary>
    async Task Pick(string text, bool accept = true)
    {
        if (Current?.Menu is { Visible: true } menu && Focused is { } on && !menu.Rows.Contains(on) && !on.State.StartsWith(text)) await Tap(JoyButton.A); // into the category
        var way = JoyButton.DpadDown; // down to the last row, then up
        for (int i = 0; i < 24; i++)
        {
            if (Focused is CardRow cards && cards.Names.ToList().FindIndex(n => n.StartsWith(text)) is var to and >= 0)
                for (int k = 0; k < 12 && cards.Index != to; k++) await Tap(cards.Index < to ? JoyButton.DpadRight : JoyButton.DpadLeft);
            if (Focused?.State.StartsWith(text) == true) break;
            var stood = Focused; await Tap(way); if (Focused == stood) way = JoyButton.DpadUp;
        }
        if (Focused?.State.StartsWith(text) != true) { Expect(false, $"no row \"{text}\", stopped at \"{Focused?.State}\""); return; }
        if (accept) await Tap(JoyButton.A);
    }

    string _asked = "";
    /// <summary>Picks a row that asks first: turns the question down once, then agrees. Whatever the agreement leads to is up to the caller.</summary>
    async Task Asked(string row, string yes)
    {
        await Pick(row); string from = $"{Current!.Driving?.Mode} {row}"; if (Focused?.State != "Cancel") { _asked += $" {from}: {Focused?.State} instead of a question;"; return; }
        await Tap(JoyButton.DpadLeft); await Tap(JoyButton.A); if (Focused?.State.StartsWith(row) != true) _asked += $" {from}: back to {Focused?.State} after Cancel;";
        await Tap(JoyButton.A); await Tap(JoyButton.B); if (Focused?.State.StartsWith(row) != true) _asked += $" {from}: back to {Focused?.State} after Circle;";
        await Tap(JoyButton.A); await Tap(JoyButton.DpadRight); if (Focused?.State != yes) _asked += $" {from}: {Focused?.State} instead of {yes};";
    }

    /// <summary>Out of a drive through the pause menu and its question.</summary>
    async Task Out(string row = "Main menu", string yes = "Leave") { if (!GetTree().Paused) await Tap(JoyButton.Start); await Asked(row, yes); await Leave(yes); }

    /// <summary>Picks a row that loads something and waits until it is there.</summary>
    async Task<double> Leave(string text)
    {
        var before = Current; var watch = System.Diagnostics.Stopwatch.StartNew();
        await Pick(text);
        while ((Current == before || Current == null) && watch.Elapsed.TotalSeconds < 30) await Frames(1);
        await Frames(6);
        return watch.Elapsed.TotalSeconds;
    }

    static void Hold(Key k, bool on) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = on });
    /// <summary>Pulls the handbrake on the start line until the countdown begins.</summary>
    async Task Begin() { if (Current!.Run!.State != StageRun.Phase.Waiting) return; Hold(Godot.Key.Space, true); await Wait(0.8); Hold(Godot.Key.Space, false); if (Current.Run.State != StageRun.Phase.Countdown) Expect(false, $"the handbrake starts no countdown, still {Current.Run.State}"); }

    /// <summary>Beside the posts on either side, and backwards through them, the finish doesn't count. Resetting puts the car before the line.</summary>
    async Task PastTheFinish()
    {
        var run = Current!.Run!; var car = Current.Car; var route = run.World.Route; int line = route.FinishIndex; string bad = "";
        await Begin(); for (int i = 0; i < 160 && run.State == StageRun.Phase.Countdown; i++) await Wait(0.05);
        foreach (int side in new[] { -1, 1 })
        {
            car.Teleport(run.World.PoseAt(line - 30)); await Wait(0.2); // so that every split is counted
            var beside = run.World.PoseAt(line - 4); beside.Origin += beside.Basis.X * side * (route.Width[line] / 2 + StageRoute.GatePost + 2) + Vector3.Up * 3; // over whatever stands there
            car.Teleport(beside, 30); await Wait(0.5); var at = car.GlobalPosition; float over = (at.X - route.Pos[line].X) * route.Dir[line].X + (at.Z - route.Pos[line].Z) * route.Dir[line].Y;
            if (run.State != StageRun.Phase.Running || !run.Missed || over < 4) bad += $" {(side < 0 ? "left" : "right")}: {run.State}, {over:F0} m past, missed {run.Missed};";
        }
        var back = run.World.PoseAt(line + 6); back.Basis = back.Basis.Rotated(Vector3.Up, Mathf.Pi); car.Teleport(back, 15); await Wait(1.2); if (run.State != StageRun.Phase.Running || run.Missed) bad += $" backwards: {run.State}, missed {run.Missed};";
        car.Teleport(run.World.PoseAt(line + 20)); await Wait(0.3); await Key(Godot.Key.R); await Wait(0.3); int put = route.Nearest(car.GlobalPosition.X, car.GlobalPosition.Z); if (put >= line - 5 || run.Missed) bad += $" reset to {(put - line) * StageRoute.Step:F0} m from the line;";
        Expect(bad == "", bad == "" ? "the finish counts only when the line is crossed: not beside the posts, not from behind; reset puts the car before it" : "the finish line:" + bad);
    }

    /// <summary>Sets the car down shortly before the finish at speed. Returns once the finish panel can be used.</summary>
    async Task DriveToFinish()
    {
        var run = Current!.Run!; var car = Current.Car;
        await Begin(); for (int i = 0; i < 160 && run.State == StageRun.Phase.Countdown; i++) await Wait(0.05);
        car.Teleport(run.World.PoseAt(run.World.Route.FinishIndex - 10), 30); // nobody steers, so from further away it would miss the line in a bend
        float before = 0, after = 0; int calm = 0; // the force on the player's steering wheel, before and after the finish
        for (int i = 0; i < 900 && Current.Finish == null; i++) { await Frames(1); float f = Mathf.Abs(ForceFeedback.Shared.Force); if (run.State == StageRun.Phase.Finished) { if (++calm > 24) after = Mathf.Max(after, f); } else before = Mathf.Max(before, f); }
        for (int i = 0; i < 20; i++) { await Wait(0.05); after = Mathf.Max(after, Mathf.Abs(ForceFeedback.Shared.Force)); }
        _pushed = (before, after);
    }

    (float before, float after) _pushed;

    static string Saved() => string.Join("|", new DirectoryInfo(ProjectSettings.GlobalizePath("user://")).GetFiles("*.json").OrderBy(f => f.Name).Select(f => $"{f.Name} {f.LastWriteTimeUtc.Ticks}"));

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Prompts.Pretend = PadStyle.PlayStation;
        string folder = Settings.Folder, player = Saved(), falco = Stages.All[0].Id; var day = new DateTime(2026, 3, 5, 12, 0, 0);
        // A best time as version 0.1.2 left it.
        File.WriteAllText(Boards.BestFile(falco, Cars.First), JsonSerializer.Serialize(new StageRun.Record { Time = 171.25f, Splits = [61, 118] })); File.SetLastWriteTime(Boards.BestFile(falco, Cars.First), day);
        await Frames(10);
        var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--shots");
        if (at >= 0) { await Photograph(args[at + 1]); GetTree().Quit(); return; }

        // --- Saved data from the folders of older versions ---
        string at0 = Path.Combine(folder, "move"), older = Path.Combine(at0, "godot"), old = Path.Combine(at0, "old"), to = Path.Combine(at0, "new");
        foreach (string f in new[] { older, old, to }) Directory.CreateDirectory(f);
        foreach (string f in new[] { "settings.json", "best_a.json", "best_a_delta.json", "times_a.json" }) { File.WriteAllText(Path.Combine(old, f), "old " + f); File.SetLastWriteTime(Path.Combine(old, f), day); }
        File.WriteAllText(Path.Combine(older, "settings.json"), "older");
        Settings.MoveIn(to, old, older); bool all = Directory.GetFiles(old).All(f => Path.Combine(to, Path.GetFileName(f)) is var c && File.Exists(c) && File.ReadAllText(c) == File.ReadAllText(f) && File.GetLastWriteTime(c) == day);
        File.WriteAllText(Path.Combine(to, "best_a.json"), "newer"); File.Delete(Path.Combine(to, "times_a.json")); Settings.MoveIn(to, old, older);
        Expect(all && Directory.GetFiles(old).Length == 4 && File.ReadAllText(Path.Combine(to, "best_a.json")) == "newer" && !File.Exists(Path.Combine(to, "times_a.json")), "settings, best times and leaderboards move in from the old folder once, with their dates, and stay there too");

        // A new version keeps a copy of the settings before it changes anything.
        {
            string own = Path.Combine(folder, "settings.json"), copy = Path.Combine(folder, "settings_0.1.0.json"); var mine = Prompts.Settings; string then = mine.Version; float loud = mine.Pops; mine.Version = "0.1.0"; mine.Pops = 0.15f; mine.Save(); string left = File.ReadAllText(own);
            var next = Settings.Load(); next.Pops = 0.9f; next.Save(); bool copied = File.Exists(copy) && File.ReadAllText(copy) == left && Settings.Load() is { Pops: 0.9f } again && again.Version == next.Version && next.Version != "0.1.0" && !File.Exists(own + ".new");
            mine.Version = then; mine.Pops = loud; mine.Save(); Expect(copied, "the first start of a new version keeps a copy of the settings as they were");
        }

        Expect(new Settings() is { Abs: var brakes } && Mathf.RoundToInt(brakes * 3) == Array.IndexOf(Menu.LevelNames, "Medium"), $"whoever starts the game for the first time has ABS at {Menu.LevelNames[Mathf.RoundToInt(new Settings().Abs * 3)]}");

        // --- Screens ---
        var front = Current!.Front;
        Expect(front is { Visible: true, Now: FrontEnd.Screen.Home } && Current.Driving == null && !GetTree().Paused, "the game starts in the main menu with no stage loaded");
        if (front == null) { GetTree().Quit(1); return; }
        string lost = ""; int rows = 0, cards = 0;
        foreach (var screen in Enum.GetValues<FrontEnd.Screen>())
        {
            front.Open(FrontEnd.Screen.Home); front.Enter(Mode.Trial); if (screen is FrontEnd.Screen.Home or FrontEnd.Screen.Showroom) front.Open(FrontEnd.Screen.Home); front.Open(screen);
            await Frames(2);
            for (int i = 0; i < front.Rows.Count; i++) await Tap(JoyButton.DpadUp);
            for (int i = 0; i < front.Rows.Count; i++) { rows++; if (Focused != front.Rows[i]) lost += $" {screen} row {i + 1}"; if (i + 1 < front.Rows.Count) await Tap(JoyButton.DpadDown); }
            // Both ends are ends: no move and no click.
            int ticks = MenuSound.Count; await Tap(JoyButton.DpadDown); await Key(Godot.Key.Down); if (Focused != front.Rows[^1] || MenuSound.Count != ticks) lost += $" {screen} goes on below its last row";
            front.Rows[0].GrabFocus(); ticks = MenuSound.Count; await Tap(JoyButton.DpadUp); await Key(Godot.Key.Up); if (Focused != front.Rows[0] || MenuSound.Count != ticks) lost += $" {screen} goes on above its first row";
            foreach (var row in front.Rows.OfType<CardRow>().ToArray())
            {
                row.GrabFocus(); for (int i = 0; i < row.Names.Count; i++) await Tap(JoyButton.DpadLeft);
                for (int i = 0; i < row.Names.Count; i++) { cards++; if (Focused != row || row.State != row.Names[i]) lost += $" {screen} card {row.Names[i]}"; await Tap(JoyButton.DpadRight); }
            }
            await Tap(JoyButton.B); if (front.Now != (screen is FrontEnd.Screen.Home or FrontEnd.Screen.Drive or FrontEnd.Screen.Showroom ? FrontEnd.Screen.Home : FrontEnd.Screen.Drive)) lost += $" {screen} back";
        }
        Expect(lost == "" && rows == 15 && cards == 3 + 3 + 3 + Stages.All.Length + Cars.All.Length + 2 + Stages.All.Length + 1 + 5 + Cars.All.Length + 5, $"every one of {rows} rows and {cards} cards can be reached, up and down stop at the ends, and Circle goes back one step on every screen{lost}");

        Prompts.Settings.Tyres.Clear(); front.Open(FrontEnd.Screen.Home); // forget what was tried on the way
        int clicks = MenuSound.Count; await Pick("Settings");
        Expect(Current.Menu.Visible && !front.Visible && Current.Menu.Tabs == 7, $"Settings opens the {Current.Menu.Tabs} settings tabs"); bool list = Focused?.State == "Driving"; await Tap(JoyButton.A); string gears = Focused!.State;
        await Tap(JoyButton.A); await Tap(gears == "On" ? JoyButton.DpadLeft : JoyButton.DpadRight); await Tap(JoyButton.B); await Tap(JoyButton.B); list &= Current.Menu.Visible && Focused?.State == "Driving"; await Tap(JoyButton.B); Expect(list, "Cross opens a category and then a setting, Circle leads back out of both");
        Expect(front.Visible && !Current.Menu.Visible && Focused?.State == "Settings" && Settings.Load().AutoGears != (gears == "On"), "a change there is saved, and Circle returns to the same row");
        Expect(MenuSound.Count >= clicks + 4, "moving, accepting and going back click");
        await Tap(JoyButton.B); Expect(Focused?.State == "Quit", "Circle on the first screen only points at Quit");
        { int quits = 0; Main.Quitting = () => quits++; await Asked("Quit", "Quit"); bool not = quits == 0 && front.Visible; await Tap(JoyButton.A); Expect(not && quits == 1 && _asked == "", $"quitting the game asks first{_asked}"); }
        front.Open(FrontEnd.Screen.Home);
        // The first screen is a grid: up and down stay in the column, and the row below doesn't slide away.
        {
            var modes = (CardRow)front.Rows[^2]; var below = (CardRow)front.Rows[^1]; string column = "", slid = "";
            for (int i = 0; i < 3; i++)
            {
                below.GrabFocus(); below.Choose((i + 1) % 3); modes.GrabFocus(); modes.Choose(i); await Wait(0.6); await Tap(JoyButton.DpadDown); if (Focused != below || below.Index != i) column += $" down from {modes.State} to {below.State};";
                await Wait(1); if (Mathf.Abs(below.Place(0).Position.X) > 0.5f || Mathf.Abs(below.Place(2).End.X - below.Size.X) > 0.5f) slid += $" by {below.Place(0).Position.X:F0} at {below.State};"; await Tap(JoyButton.DpadUp); if (Focused != modes || modes.Index != i) column += $" up from {below.State} to {modes.State};";
                await Wait(1); if (Mathf.Abs(below.Place(0).Position.X) > 0.5f || Mathf.Abs(modes.Place(0).Position.X) > 0.5f) slid += $" by {below.Place(0).Position.X:F0} after {below.State};";
            }
            Expect(column == "" && slid == "", $"up and down go straight from card to card, and the rows stay in place{column}{slid}"); front.Open(FrontEnd.Screen.Home);
        }
        await TryUpdate(front, folder);

        front.Open(FrontEnd.Screen.Home); await Frames(3); var tiles = (CardRow)front.Rows[^1]; var target = GetViewport().GetScreenTransform() * (tiles.GlobalPosition + tiles.Place(0).GetCenter());
        Input.ParseInputEvent(new InputEventMouseMotion { Position = target, GlobalPosition = target, Relative = new(5, 5) }); await Frames(3); bool pointed = Focused == tiles && tiles.Index == 0;
        foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { Position = target, GlobalPosition = target, ButtonIndex = MouseButton.Left, Pressed = down, ButtonMask = down ? MouseButtonMask.Left : 0 }); await Frames(2); }
        Expect(pointed && front.Now == FrontEnd.Screen.Showroom, "the mouse picks a card by pointing and opens it with a click");

        front.Open(FrontEnd.Screen.Home); front.Open(FrontEnd.Screen.Showroom); await Frames(3); var chip = GetViewport().GetScreenTransform() * new Vector2(Mathf.Max(28, (front.Size.X - 1240) / 2) + 17, 31);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = chip, GlobalPosition = chip, Relative = new(5, 5) }); await Frames(2); foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { Position = chip, GlobalPosition = chip, ButtonIndex = MouseButton.Left, Pressed = down }); await Frames(2); }
        Expect(front.Now == FrontEnd.Screen.Home, "the arrow at the top leads back with a click");

        // A steering wheel with nothing but its D-pad and two buttons chosen by the player. Its axes are looked after in InputCheck.
        const int rim = 9; Prompts.Pretend = null; Binding.PretendWheel = rim; var keys = Prompts.Settings.Bindings; foreach (var (name, code) in new[] { (Controls.MenuAccept, 5), (Controls.MenuBack, 4) }) keys[name] = [new() { Kind = BindKind.Button, Device = Binding.GuidOf(rim), Code = code }];
        async Task Press(int b) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { Device = rim, ButtonIndex = (JoyButton)b, Pressed = d }); await Frames(2); } }
        async Task Left() { for (int i = 0; i < 5; i++) await Press((int)JoyButton.DpadLeft); }
        front.Open(FrontEnd.Screen.Home); await Left(); await Press(5); bool on = front.Now == FrontEnd.Screen.Drive && front.Mode == Mode.Trial && Focused?.State == "Car"; await Left(); await Press(5); on &= front.Now == FrontEnd.Screen.Stages;
        await Left(); await Press((int)JoyButton.DpadRight); on &= front.Track == Stages.All[1].Id; await Press(3); on &= front.Now == FrontEnd.Screen.Stages; await Press(4); on &= Focused?.State == "Stage" && front.Now == FrontEnd.Screen.Drive; await Press(4);
        Expect(on && front.Now == FrontEnd.Screen.Home, "a steering wheel's D-pad and its two menu buttons are enough to get around"); keys[Controls.MenuAccept] = []; keys[Controls.MenuBack] = []; Binding.PretendWheel = null; Prompts.Pretend = PadStyle.PlayStation;

        // Every row inside the screen and none over another, whatever the shape of the window.
        string outside = ""; int looked = 0;
        foreach (var shape in new Vector2I[] { new(1147, 480), new(854, 480), new(1706, 480) })
        {
            // There is no real window here, so the panels are given the size it would have.
            foreach (var screen in Enum.GetValues<FrontEnd.Screen>())
            {
                front.SetAnchorsPreset(Control.LayoutPreset.TopLeft); front.Size = shape; front.Open(screen); await Wait(0.4); var inside = new Rect2(Vector2.Zero, shape).Grow(-8); var boxes = front.Rows.Select(r => r.GetGlobalRect()).ToArray(); looked += boxes.Length;
                for (int i = 0; i < boxes.Length; i++) { if (!inside.Encloses(boxes[i]) || boxes[i].Size.X < 100) outside += $" {screen} {shape.X}: {front.Rows[i].State} {boxes[i]};"; for (int k = 0; k < i; k++) if (boxes[i].Grow(-1).Intersects(boxes[k])) outside += $" {screen} {shape.X}: rows {k + 1} and {i + 1} overlap;"; }
            }
        }
        front.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Expect(outside == "" && looked == 45, $"all {looked} rows stay inside the screen at 16:9, 21:9 and 32:9{outside}");

        // --- Leaderboard with the old best time ---
        front.Open(FrontEnd.Screen.Boards); await Pick("PS1", false);
        var board = Boards.Stage(falco);
        Expect(front.BoardCard.Shown == 1 && board.List.Count == 1 && board.List[0].Time == 171.25f && board.List[0].Date == day && board.List[0].Abs == null, $"the best time of 0.1.2 is on the leaderboard, {StageRun.Format(board.List[0].Time)} from {board.List[0].Date:yyyy-MM-dd}");
        await Tap(JoyButton.A); Expect(front.Now == FrontEnd.Screen.Drive && Focused?.State == "Car" && front.Choice == new Session(Mode.Trial, falco, "tarmac"), $"accept there chooses that stage and opens its time trial: {front.Choice}");

        // Whoever goes back finds the selection where it was: out of every door of every mode, by choosing and by turning round.
        {
            string moved = ""; int doors = 0; var was = (front.Track, front.Car, front.Mode);
            foreach (var mode in Enum.GetValues<Mode>())
            {
                front.Open(FrontEnd.Screen.Home); front.Enter(mode); if (Focused?.State != "Car") moved += $" {mode} opens on {Focused?.State};";
                foreach (string door in front.Rows.OfType<CardRow>().First().Names.ToArray())
                    foreach (bool choose in new[] { true, false })
                    {
                        await Pick(door); if (front.Now == FrontEnd.Screen.Drive) moved += $" {door} stays shut;"; bool settings = front.Now == FrontEnd.Screen.Ready; await Tap(choose && !settings ? JoyButton.A : JoyButton.B); doors++;
                        if (front.Now != FrontEnd.Screen.Drive || Focused?.State != door) moved += $" {mode}, {door}, {(choose ? "chosen" : "left")}: {Focused?.State};";
                    }
                if (mode != Mode.Free) { await Pick("Leaderboards"); bool open = front.Now == FrontEnd.Screen.Boards; await Tap(JoyButton.B); doors++; if (!open || front.Now != FrontEnd.Screen.Drive || Focused?.State != "Leaderboards") moved += $" {mode}, leaderboards: {Focused?.State};"; }
                await Tap(JoyButton.B); if (Focused?.State != FrontEnd.ModeName(mode)) moved += $" back from {mode} to {Focused?.State};";
            }
            foreach (string tile in new[] { "Showroom", "Settings" }) { await Pick(tile); await Tap(JoyButton.B); doors++; if (front.Now != FrontEnd.Screen.Home || Focused?.State != tile) moved += $" back from {tile} to {Focused?.State};"; }
            Expect(moved == "" && doors == 20, $"every mode opens on the car, and going back leads to the same card, {doors} ways tried{moved}"); front.Open(FrontEnd.Screen.Home); front.Enter(was.Mode); front.Track = was.Track; front.Car = was.Car; Prompts.Settings.Tyres.Clear();
        }

        // --- Showroom ---
        {
            front.Open(FrontEnd.Screen.Home); var own = (front.Car, front.Tyres); await Pick("Showroom"); await Wait(0.3); var room = front.Room; string engines = "", odd = "";
            async Task Gas(bool down) { Hold(Godot.Key.W, down); await Frames(1); }
            foreach (var car in Cars.All)
            {
                if (room.Car != car) await Pick(car.Name, false); await Pick("Engine", false); var live = room.Alive!; if (live.Info != car || live.State != ShowCar.Run.Off || live.Rpm != 0) odd += $" {car.Name} is not asleep;";
                await Tap(JoyButton.A); bool cranks = live.State == ShowCar.Run.Cranking; await Wait(3); float idle = live.Rpm, want = live.Sim.Spec.IdleRpm; await Gas(true); float top = 0, bar = 0; for (int i = 0; i < 100; i++) { await Frames(1); top = Mathf.Max(top, live.Rpm); bar = Mathf.Max(bar, live.Sim.Boost); } await Gas(false); await Wait(6); float back = live.Rpm;
                if (!cranks || Mathf.Abs(idle - want) > 150 || Mathf.Abs(top - live.Sim.Spec.LimiterRpm) > 250 || Mathf.Abs(back - want) > 200) odd += $" {car.Name};"; engines += $" {car.Name} {idle:F0} to {top:F0} and back to {back:F0} rpm;";
                await Pick("View", false); for (int i = 0; i < 4; i++) await Tap(JoyButton.A); await Wait(0.4); var eye = GetViewport().GetCamera3D().GlobalPosition; bool sits = room.Inside && live.Cabin is { Visible: true } && eye.DistanceTo(live.GlobalPosition) < 1.2f && live.Cabin.ShownRpm > want * 0.6f; await Tap(JoyButton.A); if (!sits || room.Inside || live.Cabin!.Visible) odd += $" sitting in the {car.Name};";
                await Pick("Lights", false); for (int i = 1; i < 4; i++) { await Tap(JoyButton.A); await Frames(2); if (live.Lamps != i % 3 || live.Lights.Mode != i % 3) odd += $" lamps of the {car.Name} {live.Lights.Mode};"; }
                await Pick("Tyres", false); string shod = front.Tyres; await Tap(JoyButton.A); await Wait(0.2); if (front.Tyres == shod || room.Alive == live || room.Alive!.State == ShowCar.Run.Off) odd += $" tyres of the {car.Name};"; await Pick("Engine", false); await Tap(JoyButton.A); await Wait(3); if (room.Alive.State != ShowCar.Run.Off) odd += $" {car.Name} does not stop;";
            }
            Expect(odd == "", $"in the showroom every engine starts, idles, revs to its limiter and stops, and cabin, lamps and tyres work:{engines}{(odd == "" ? "" : " wrong:" + odd)}");
            int stood = Array.IndexOf(Cars.All, room.Car); await Tap(JoyButton.RightShoulder); bool turned = Array.IndexOf(Cars.All, room.Car) == (stood + 1) % Cars.All.Length; await Tap(JoyButton.B); await Wait(0.2);
            Expect(turned && front.Now == FrontEnd.Screen.Home && (front.Car, front.Tyres) == own && room.Alive == null && room.Car == own.Car, "looking at cars there changes nothing the player has chosen, and everything is quiet afterwards");
            await Pick("Showroom"); await Pick("Delta", false); await Pick("Drive it"); Expect(front.Now == FrontEnd.Screen.Drive && front.Mode == Mode.Trial && front.Car.Id == "delta" && Focused?.State == "Car", "Drive it leads to a time trial with that car");
            // Back from there is back to the showroom, as it was left, even after a look at the leaderboards; only then to the first screen. From the first screen the mode leads back to it as ever.
            await Tap(JoyButton.B); await Wait(0.2); bool again = front.Now == FrontEnd.Screen.Showroom && Focused?.State == "Drive it" && room.Car?.Id == "delta" && room.Look == 0; await Pick("Wins", false); await Pick("View", false); await Tap(JoyButton.A); await Tap(JoyButton.A); await Pick("Drive it"); await Pick("Leaderboards"); await Tap(JoyButton.B); await Tap(JoyButton.B); await Wait(0.2);
            again &= front.Now == FrontEnd.Screen.Showroom && Focused?.State == "Drive it" && room.Look == 2 && front.Rows.OfType<CardRow>().First().State == "Wins" && room.Alive != null; await Tap(JoyButton.B); again &= front.Now == FrontEnd.Screen.Home && Focused?.State == "Showroom" && room.Alive == null; await Pick("Time trial"); await Tap(JoyButton.B); again &= front.Now == FrontEnd.Screen.Home;
            Expect(again, $"Circle after Drive it leads back to the showroom as it was left, then to the first screen: {front.Now}, {Focused?.State}"); front.Enter(Mode.Trial); front.Car = own.Car; Prompts.Settings.Car = own.Car.Id; Prompts.Settings.Tyres.Clear();
        }

        // --- Time trial ---
        // Stage and car are chosen apart from each other, and Back leaves everything as it was.
        await Pick("Car"); await Pick("Delta"); bool delta = front.Now == FrontEnd.Screen.Drive && front.Choice.Car == "delta"; await Pick("Stage"); await Pick("PS3"); delta &= front.Choice is { Car: "delta" } at3 && at3.Track == Stages.All[2].Id; await Tap(JoyButton.B); await Pick("Free drive"); await Pick("Stage"); await Pick("Test area"); delta &= front.Choice is { Car: "delta", Track: Stages.Test, Tyres: "gravel" };
        await Tap(JoyButton.B); await Pick("Time trial"); delta &= front.Choice is { Car: "delta", Tyres: "tarmac" } && front.Track == Stages.All[2].Id; var chosen = front.Choice; await Pick("Stage"); await Pick("PS2", false); await Tap(JoyButton.B); bool kept = front.Choice == chosen && Focused?.State == "Stage"; await Pick("Car"); await Pick("Stratos", false); await Tap(JoyButton.B); kept &= front.Choice == chosen && Focused?.State == "Car" && front.Room.Car == Cars.Find("delta");
        Expect(delta, $"the car stays when stage or mode change, and each mode keeps its own stage: {front.Choice}"); Expect(kept, "Circle leaves stage and car as they were and returns to the same card"); await Pick("Car"); await Pick("Stratos");
        await Pick("Stage"); await Pick("PS2", false); bool costa = front.Track == Stages.All[1].Id;
        await Pick("PS1", false); Expect(costa && front.Track == falco, "the stage screen follows the chosen card");
        await Tap(JoyButton.A); await Pick("Tyres and time"); Expect(front.Now == FrontEnd.Screen.Ready && Focused?.State == "Tarmac", "tyres and start time have a screen of their own");
        // With the mouse: a click on a tyre changes it and nothing else, and the line of the start time can be dragged.
        var tyres = (CardRow)front.Rows[0]; var strip = (SkyRow)front.Rows[1]; string jumps = ""; Vector2 Screen(Vector2 p) => GetViewport().GetScreenTransform() * p;
        async Task Mouse(Vector2 to, bool? button = null, bool held = false)
        {
            to = Screen(to); if (button is { } b) Input.ParseInputEvent(new InputEventMouseButton { Position = to, GlobalPosition = to, ButtonIndex = MouseButton.Left, Pressed = b, ButtonMask = b ? MouseButtonMask.Left : 0 });
            else Input.ParseInputEvent(new InputEventMouseMotion { Position = to, GlobalPosition = to, Relative = new(5, 5), ButtonMask = held ? MouseButtonMask.Left : 0 });
            await Frames(1); if (Focused != tyres && Focused != strip) jumps += $" {Focused?.State}"; await Frames(1);
        }
        await Frames(20); Vector2 Tyre(int i) => tyres.GlobalPosition + tyres.Place(i).GetCenter(); string had = front.Tyres;
        await Mouse(Tyre(0)); await Mouse(Tyre(1)); bool hover = front.Tyres == had; await Mouse(Tyre(1), true); await Mouse(Tyre(1), false); await Mouse(Tyre(1)); bool fitted2 = front.Tyres == "gravel"; await Frames(20); await Mouse(Tyre(0), true); await Mouse(Tyre(0), false); fitted2 &= front.Tyres == "tarmac"; await Tap(JoyButton.A); fitted2 &= front.Tyres == "gravel" && Focused == tyres; await Tap(JoyButton.A);
        Expect(hover && fitted2 && front.Tyres == "tarmac" && jumps == "", $"tyres change with a click or accept, not by pointing, and the selection stays with them{(jumps != "" ? ", but went to" + jumps : "")}"); jumps = "";
        Vector2 At(float h) => strip.GlobalPosition + strip.Spot(h); await Mouse(At(11)); await Mouse(At(11), true); await Mouse(At(14), held: true); bool follows = front.Choice.Hour == 14; await Mouse(Tyre(1), held: true); follows &= Focused == strip; await Mouse(At(20) + new Vector2(0, 150), held: true); follows &= front.Choice.Hour == 20; await Mouse(At(30), held: true); follows &= front.Choice.Hour == 23.5f; await Mouse(At(-5), held: true); follows &= front.Choice.Hour == 0; await Mouse(At(11), held: true); await Mouse(At(11), false); await Mouse(At(16));
        Expect(follows && front.Choice.Hour == 11 && front.Tyres == "tarmac" && jumps == "", $"the line of the start time can be dragged, also with the mouse beside the strip, and stays where it is let go: {front.Choice.Hour}{jumps}");
        await Pick("Tarmac", false); await Tap(JoyButton.DpadRight);
        // The clock goes round at midnight, "Now" is one of the choices, and the strip shows what the hour means.
        await Pick("11:00", false); await Tap(JoyButton.DpadLeft); bool earlier = front.Choice.Hour == 10.5f; await Tap(JoyButton.DpadRight); for (int i = 0; i < 25; i++) await Tap(JoyButton.DpadRight);
        bool late = front.Choice.Hour == 23.5f; await Tap(JoyButton.DpadRight); bool clock = Focused?.State == "Now" && Mathf.Abs(front.Choice.Hour - (float)DateTime.Now.TimeOfDay.TotalHours) < 0.05f; for (int i = 0; i < 6; i++) await Tap(JoyButton.DpadLeft);
        Expect(earlier && late && clock && front.Choice.Hour == 21, $"the start time goes in half hours round the clock and can follow the PC's: {front.Choice.Hour}");
        await Pick("This car", false); await Tap(JoyButton.DpadLeft); bool off0 = Focused?.State == "Off" && Prompts.Settings.GhostOff;
        string fitted = front.Choice.Tyres!, shown = front.Room.Setup;
        await Tap(JoyButton.B); Expect(front.Now == FrontEnd.Screen.Drive && front.Choice is { Tyres: "gravel", Hour: 21 }, "going back from there keeps tyres and time");
        // The settings menu was built before that choice. Its rows must also end before the panel beside them, on a 16:9 screen too.
        await Tap(JoyButton.B); await Pick("Settings"); var tabs = Current.Menu; int tab = tabs.Tab; tabs.Tab = 0; await Frames(3); string ghost = tabs.Rows.First(r => r.Icon == "ghost").State, wide = ""; bool noTyres = true;
        tabs.SetAnchorsPreset(Control.LayoutPreset.TopLeft); tabs.Size = new(854, 480); for (int i = 0; i < tabs.Tabs; i++) { tabs.Tab = i; await Frames(3); if (tabs.Overlap > 0) wide += $" category {i + 1} by {tabs.Overlap:F0};"; noTyres &= !tabs.Rows.Any(r => r.State.Contains("tyres")); }
        tabs.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); tabs.Tab = tab; await Tap(JoyButton.B); await Pick("Time trial");
        Expect(ghost == "Off" && wide == "" && noTyres, $"the settings menu knows that the ghost was turned off elsewhere: {ghost}; no category reaches under the panel beside it{wide}; none has tyres");
        double load = await Leave("Start");
        Expect(Current.Driving == new Session(Mode.Trial, falco, fitted, "stratos", 21) && Mathf.Abs(Current.Sky.Hour - 21) < 0.01 && fitted == "gravel" && shown == fitted && Current.Car.Setup == fitted && Current.Run is { State: StageRun.Phase.Waiting }, $"time trial starts on {Current.Driving?.Track} with {Current.Car.Setup} tyres after {load:F1} s");
        // The mouse goes away when it is still or something else is used, but not for good.
        {
            string wrong = ""; var spot0 = new Vector2(300, 200); void At0(Vector2 p) => Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = new(1, 0) }); void Axis0(int device, float v) => Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.RightX, AxisValue = v });
            void Must(bool hidden, string when) { if (Pointer.Hidden != hidden) wrong += $" {(hidden ? "still there" : "gone")} {when};"; }
            At0(spot0); await Frames(2); At0(spot0 += new Vector2(40, 0)); await Wait(1.5); Must(false, "after a moment"); await Wait(0.8); Must(true, "after two seconds");
            for (int i = 0; i < 20; i++) { At0(spot0 + new Vector2(i % 2 * 3, 0)); await Frames(1); } Must(true, "when the desk shakes"); At0(spot0 += new Vector2(40, 0)); await Frames(2); Must(false, "after moving it");
            foreach (float v in new[] { 0.03f, -0.03f, 0.05f }) { Axis0(9, v); await Frames(1); } Must(false, "with a pedal at rest"); Axis0(9, 0.5f); await Frames(2); Must(true, "when the wheel turns"); Axis0(9, 0);
            await Tap(JoyButton.Start); Must(true, "in the menu opened with the gamepad"); At0(spot0 += new Vector2(40, 0)); await Wait(3); Must(false, "in a menu, however long it is still"); await Tap(JoyButton.DpadDown); Must(true, "in a menu once the gamepad is used"); await Tap(JoyButton.DpadUp); await Tap(JoyButton.B);
            Expect(wrong == "", $"the mouse hides after two still seconds of driving, or when a gamepad or wheel is used, and comes back when it is moved{wrong}");
            bool no = !Current.Fps.Visible; Prompts.Settings.ShowFps = true; var real = System.Diagnostics.Stopwatch.StartNew(); int drawn = 0; while (real.Elapsed.TotalSeconds < 1.2) { await Frames(1); drawn++; }
            float rate = drawn / 1.2f; int says = Current.Fps.Shown; bool yes = Current.Fps.Visible; Prompts.Settings.ShowFps = false; await Frames(2); Expect(no && yes && !Current.Fps.Visible && says > rate * 0.6f && says < rate * 1.6f, $"the frame rate is shown when it is switched on: {says}, counted {rate:F0}");
        }
        // On the start line, with a pretend wheel that is still turned by a full turn, and a clutch the player works.
        {
            var set = Prompts.Settings; var go = Current.Run!; var hands = Current.Car.Controls; const int rig = 9; Binding.PretendWheel = rig; set.Bindings[Controls.Wheel] = [new() { Kind = BindKind.Axis, Device = Binding.GuidOf(rig), Code = 0, From = 0, To = 1 }]; set.AutoClutch = false; Binding.Forget(rig);
            async Task Turn(float v) { Input.ParseInputEvent(new InputEventJoypadMotion { Device = rig, Axis = JoyAxis.LeftX, AxisValue = v }); await Wait(0.1); }
            await Wait(1.5); bool silent = hands.WheelSilent; await Turn(-0.8f); float left = hands.WheelAngle ?? 0; bool heard = !hands.WheelSilent; await Turn(0.02f); float middle = hands.WheelAngle ?? 99; await Turn(-0.8f);
            Expect(silent && heard && Mathf.Abs(left + 360) < 5 && Mathf.Abs(middle) < Controls.Straight, $"the start line knows how far the real wheel is turned: {left:F0} degrees, then {middle:F0}");
            Hold(Godot.Key.Space, true); await Wait(1); bool one = go.State == StageRun.Phase.Waiting; Hold(Godot.Key.Shift, true); await Wait(0.25); Hold(Godot.Key.Shift, false); await Wait(1); bool brief = go.State == StageRun.Phase.Waiting;
            Hold(Godot.Key.Shift, true); await Wait(0.8); bool held2 = go.State == StageRun.Phase.Countdown; Hold(Godot.Key.Shift, false); Hold(Godot.Key.Space, false); await Wait(1); bool runsOn = go.State == StageRun.Phase.Countdown && go.CountdownLeft < 4.2f;
            Expect(one && brief && held2 && runsOn, $"the countdown waits until handbrake and clutch are both held for a moment, then runs on: {one} {brief} {held2} {runsOn}");
            // The throttle held down until the clock runs: the automatic gearbox has to wait in first.
            bool byItself = set.AutoGears; set.AutoGears = true; Hold(Godot.Key.Up, true); int others = 0; float revved = 0, counted = go.CountdownLeft; while (go.State == StageRun.Phase.Countdown) { await Frames(1); if (Current.Car.Sim.Gear != 1 || Current.Car.Sim.Shifting) others++; revved = Mathf.Max(revved, Current.Car.Sim.Rpm); }
            Hold(Godot.Key.Up, false); set.AutoGears = byItself; Expect(counted > 3 && others == 0 && revved > Current.Car.Sim.Spec.ShiftUpRpm, $"with the throttle down for {counted:F1} s of countdown the gearbox stays in first, at up to {revved:F0} rpm; {others} frames in another gear");
            go.Restart(); set.AutoClutch = true; await Turn(0); set.Bindings[Controls.Wheel] = []; Binding.PretendWheel = null;
        }
        await PastTheFinish();
        await DriveToFinish();
        var end = Current.Finish; var run = Current.Run!;
        Expect(end != null && run.Place == 1 && run.NewBest && end.Board.Shown == 2 && Boards.Stage(falco).List is [{ Tyres: "gravel", Abs: > 0.6f, Hour: 21 }, { Time: 171.25f, Hour: null }], $"the finish shows place {run.Place} of {end?.Board.Shown}, saved with its tyres and helps");
        for (int i = 0; i < 900 && Current.Car.LinearVelocity.Length() > 0.3f; i++) await Frames(1);
        var spot = Current.Car.GlobalPosition; var (_, off) = run.World.NearestRoad(new(spot.X, spot.Z)); int last = run.World.Route.Nearest(spot.X, spot.Z);
        Expect(Current.Car.LinearVelocity.Length() < 0.3f && off < 2.5f && last < run.World.Count - 5, $"the car stops by itself on the road, {(last - run.World.Route.FinishIndex) * StageRoute.Step:F0} m after the finish, {off:F1} m from the middle");
        float rolling = _pushed.after; Expect(rolling == 0, $"the steering wheel is left alone once the car drives itself after the finish: force up to {_pushed.before:F2} before, {rolling:F2} after");
        await Pick("Watch the replay"); bool watching = Current.Replaying is { Tv: not null } && !end!.Visible && Current.Camera.View == Replay.TvView && !GetTree().Paused; await Key(Godot.Key.C); int other = Current.Camera.View; await Tap(JoyButton.A); bool waits = Current.Replaying!.Paused; await Tap(JoyButton.B);
        Expect(watching && other == 0 && waits && Current.Replaying == null && end!.Visible && Focused?.State == "Watch the replay" && Settings.Load() is { ReplayView: 0, View: 0 }, "the replay opens from the results, its camera changes and is remembered apart from the driving one, the pad pauses it, and Circle leads back to the same row");
        { var chosen0 = Focused; int clicks0 = MenuSound.Count; await Tap(JoyButton.B); Expect(end!.Visible && !Current.Pausing.Visible && !GetTree().Paused && Focused == chosen0 && MenuSound.Count == clicks0, "Circle does nothing on the results"); await Key(Godot.Key.Escape); bool opened = Current.Pausing.Visible; await Key(Godot.Key.Escape); Expect(opened && end.Visible && !GetTree().Paused, "Esc opens and closes the menu there"); }
        // The master works on the way out of the game, so nothing may play past it.
        {
            var set = Prompts.Settings; float was = set.Volume; var heard = new List<string>(); foreach (float v in new[] { 0.5f, 0, 1, was }) { set.Volume = v; Current.Menu.Changed(); heard.Add(AudioServer.IsBusMute(0) ? "off" : $"{Mathf.DbToLinear(AudioServer.GetBusVolumeDb(0)):F2}"); }
            var players = GetTree().Root.FindChildren("*", "", true, false).Where(n => n is AudioStreamPlayer or AudioStreamPlayer2D or AudioStreamPlayer3D).ToArray(); var past = players.Where(n => (string)n.Get("bus") != "Master").Select(n => n.Name.ToString()).ToArray();
            Expect(string.Join(" ", heard) == $"0.50 off 1.00 {(was < 0.01f ? "off" : $"{was:F2}")}" && players.Length >= 3 && past.Length == 0, $"the master audio sets the loudness of everything: {string.Join(" ", heard)}; {players.Length} players{(past.Length > 0 ? ", past it: " + string.Join(", ", past) : "")}");
            string saved0 = Path.Combine(Settings.Folder, "settings.json"), mineThen = File.Exists(saved0) ? File.ReadAllText(saved0) : ""; File.WriteAllText(saved0, $"{{\"Volume\":0.4,\"CoDriver\":0.2,\"SteeringHelp\":0.6,\"Version\":\"{set.Version}\"}}");
            var once = Settings.Load(); once.Save(); var twice = Settings.Load(); if (mineThen != "") File.WriteAllText(saved0, mineThen); else File.Delete(saved0);
            Expect(Mathf.Abs(once.CoDriver - 0.4f) < 0.001f && once.Volume == 0.4f && twice.CoDriver == once.CoDriver && once.SteeringHelp == new Settings().SteeringHelp && twice.SteeringHelp == once.SteeringHelp, $"older settings keep the co-driver as loud as he was, take on the new steering help if the old one was untouched, and are changed only once: {once.CoDriver:F2}, {twice.CoDriver:F2}, help {once.SteeringHelp:F1}");
        }
        // Down on the D-pad is the headlight button too, but here it only moves the selection.
        { var lamps = Current.Car.Lights; int mode = lamps.Mode; var from = Focused; await Key(Godot.Key.L); int byKey = lamps.Mode; await Tap(JoyButton.DpadDown); int byPad = lamps.Mode; bool moved = Focused != from; await Tap(JoyButton.DpadUp); Expect(byKey == mode && byPad == mode && moved && Focused == from, $"after the finish the headlight button leaves the lamps alone and down only moves the selection: mode {mode}, {byKey} after L, {byPad} after the pad"); }
        await Tap(JoyButton.Start); bool paused = GetTree().Paused && Current.Pausing.Visible && !end!.Visible; await Tap(JoyButton.B); string held = Focused?.State ?? ""; await Pick("Main menu", false); await Tap(JoyButton.Start); await Tap(JoyButton.B);
        Expect(paused && end!.Visible && !GetTree().Paused && held == "Watch the replay" && Focused?.State == "Main menu", $"the pause menu opens over the result and closes again, and the selection stays: {held}, {Focused?.State}");
        Current.Sky.Set(23); await Pick("Drive it again"); await Frames(4); bool ownAgain = Current.Car.Controls.Takeover == null;
        { var lamps = Current.Car.Lights; int mode = lamps.Mode; await Key(Godot.Key.L); Expect(lamps.Mode == (mode + 1) % 3, "back at the start the headlight button works again"); }
        Expect(Mathf.Abs(Current.Sky.Hour - 21) < 0.01, "a new start goes back to the chosen hour");
        // The run just driven has a ghost now, but it was turned off before the start. The car stands still, so a ghost would soon be seen.
        bool compared = run.PreviousBest == 171.25f; await Begin(); for (int i = 0; i < 160 && run.State == StageRun.Phase.Countdown; i++) await Wait(0.05);
        float unseen = 0, seen = 0, gone = 0; for (int i = 0; i < 8; i++) { await Wait(0.05); unseen = Mathf.Max(unseen, run.GhostShown); }
        async Task Switch(string want, double wait) { await Tap(JoyButton.Start); await Pick("Settings"); await Tap(JoyButton.A); for (int i = 0; i < 12 && Focused?.Icon != "ghost"; i++) await Tap(JoyButton.DpadDown); await Tap(JoyButton.A); for (int i = 0; i < 2; i++) await Tap(JoyButton.DpadLeft); for (int i = 0; i < 2 && Focused?.State != want; i++) await Tap(JoyButton.DpadRight); await Tap(JoyButton.B); await Tap(JoyButton.B); await Tap(JoyButton.B); await Tap(JoyButton.B); await Wait(wait); }
        bool ready = run.Best is { Ghost.Length: > 14 }; await Switch("This car", 0.4); seen = run.GhostShown; bool saved = !Settings.Load().GhostOff; await Switch("Any car", 0); await Switch("Off", 0.4); gone = run.GhostShown; bool underWay = run.Clock < run.Best!.Ghost.Length / 7 * 0.1f - 0.2f; saved &= Settings.Load().GhostOff; await Switch("This car", 0); run.Restart(); await Frames(4);
        Expect(off0 && compared && ready && underWay && unseen == 0 && seen > 0.1f && gone == 0 && saved && !Prompts.Settings.GhostOff, $"the ghost can be turned off before the start, while the result still compares with the best run; the pause menu turns it on and off at once: {unseen:F2}, {seen:F2}, {gone:F2}");
        Expect(Current.Finish == null && ownAgain && run is { State: StageRun.Phase.Waiting } && Current.Car.GlobalPosition.DistanceTo(run.World.StartPose.Origin) < 2, "Drive it again goes back to the start line");
        // Starting again, in the middle of a run.
        await Begin(); for (int i = 0; i < 160 && run.State == StageRun.Phase.Countdown; i++) await Wait(0.05); await Wait(0.5); await Tap(JoyButton.Start); await Asked("Restart the stage", "Restart"); bool runs = run.State == StageRun.Phase.Running && GetTree().Paused; await Tap(JoyButton.A); await Frames(4);
        Expect(runs && _asked == "" && run is { State: StageRun.Phase.Waiting, Clock: 0 } && !GetTree().Paused && !Current.Pausing.Visible, $"starting the stage again asks first, and Cancel leaves the run as it was{_asked}");
        await Out(); Expect(_asked == "", $"leaving a stage asks first{_asked}");
        Expect(Current.Front is { Now: FrontEnd.Screen.Home } && !GetTree().Paused, "the pause menu leads back to the main menu"); front = Current.Front!;

        // --- Rally ---
        await Pick("Rally"); Expect(front.Now == FrontEnd.Screen.Drive && front.Choice.Tyres == "tarmac" && front.Rows[1] is CardRow { Names.Count: 2 }, "the rally has its own tyres, and no stage to choose");
        await Pick("Car"); await Pick("Stratos", false); await Tap(JoyButton.DpadRight); await Frames(3);
        Expect(front.Choice.Car == "delta" && front.Room.Car == Cars.Find("delta"), "the Delta can be chosen and stands in the garage"); await Tap(JoyButton.A); await Leave("Start");
        Expect(Current.Rallying is { Done.Count: 0 } && Current.Driving is { Mode: Mode.Rally } && Current.Driving.Track == falco && Current.Driving.Hour == 21, "the rally starts on the first stage, at the chosen hour");
        // The Stratos has a time here, the Delta has none yet.
        bool none = Current.Run!.Best == null; await Switch("Any car", 0); Current.Run.Restart(); await Frames(3);
        Expect(Current.Car.Info.Id == "delta" && Current.Car.Sim.Spec.AllWheelDrive && none && Current.Run is { Best: not null, BestCar.Id: "stratos" }, "a new car has no ghost of its own; with the setting on any car it chases the Stratos");
        await Begin(); for (int i = 0; i < 160 && Current.Run!.State == StageRun.Phase.Countdown; i++) await Wait(0.05);
        await Wait(1); await Key(Godot.Key.F); await Key(Godot.Key.R); await Wait(0.3);
        Expect(Current.Run!.State == StageRun.Phase.Running && Current.Run.Clock > 1 && Current.Car.Setup == "tarmac", "the tyre and reset buttons don't stop the rally clock");
        await Tap(JoyButton.Start); bool restart = Current.Pausing.Rows.Any(r => r.State.StartsWith("Restart")); await Pick("Abandon"); var asked = Current;
        Expect(!restart && Current.Rallying != null && Focused?.State == "Cancel" && Current.Pausing.Visible, "no restart in a rally, and abandoning asks first"); await Tap(JoyButton.B); await Tap(JoyButton.B); await Frames(5);
        await DriveToFinish(); bool half = Current.Finish != null && Current.Rallying is { Done.Count: 1 } && Boards.Rally().List.Count == 0;
        await Pick("Watch the replay"); half &= Current.Replaying != null; await Tap(JoyButton.B); await Asked("Abandon the rally", "Abandon"); await Tap(JoyButton.B); half &= _asked == "" && Current.Rallying != null; await Leave("Next stage");
        Expect(half && Current.Driving?.Track == Stages.All[1].Id && Current.Rallying is { Done.Count: 1 } && Current.Run != null, $"the next stage follows: {Current.Driving?.Track}");
        var hours = new List<float> { Current.Driving!.Hour }; string wrongTyres = ""; for (int k = 2; k < Stages.All.Length; k++) { await DriveToFinish(); await Leave("Next stage"); hours.Add(Current.Driving!.Hour); if (Current.Car.Setup != Stages.All[k].Tyres) wrongTyres += $" {Current.Car.Setup} on {Stages.All[k].Name}"; }
        Expect(wrongTyres == "", $"gravel tyres are selected where the rally turns to gravel{wrongTyres}");
        await DriveToFinish(); var sum = Boards.Rally().List; var done = Current.Rallying!.Done;
        Expect(sum.Count == 1 && done.Count == Stages.All.Length && Mathf.Abs(sum[0].Time - done.Sum(r => r.Time)) < 0.01f && sum[0].Splits.Length == Stages.All.Length && Current.Finish!.RallyPlace == 1, $"the rally total {StageRun.Format(sum.FirstOrDefault()?.Time ?? 0)} is saved");
        Expect(hours.SequenceEqual(Enumerable.Range(1, hours.Count).Select(i => (21 + i * 2.5f) % 24)) && sum[0].Hour == 21, $"each stage of a rally starts two and a half hours after the one before: {string.Join(", ", hours.Select(h => RallySim.Daylight.Clock(h)))}");
        var both = Boards.Stage(falco).List.Select(r => Cars.Of(r).Id).ToArray();
        Expect(both.Count(c => c == "delta") == 1 && both.Count(c => c == "stratos") == 2 && StageRun.LoadBest(falco, Cars.Find("delta")) != null && StageRun.LoadBest(falco, Cars.Find("stratos")) is { Time: < 100 } && Cars.Of(sum[0]).Id == "delta" && Current.Driving!.Car == "delta",
            $"one shared leaderboard, a ghost saved for each car, and the same car for the whole rally: {string.Join(" ", both)}");
        Expect(Boards.Stage(falco).List.Count == 3 && Boards.Stage(Stages.All[1].Id).List.Count == 1, "its stages count for the stage leaderboards too");
        await Leave("Main menu"); front = Current.Front!; Expect(front != null && Current.Rallying == null, "leaving ends the rally");

        // --- Free drive ---
        Expect(front!.Choice is { Mode: Mode.Rally, Car: "delta" } && Focused?.State == "Rally", "the mode driven last is preselected");
        await Pick("Free drive"); await Pick("Stage"); await Pick("PS2"); await Leave("Start");
        Expect(Current.Driving is { Mode: Mode.Free } && Current.Run == null && !Current.IsStage, "free drive on a stage has no clock");
        await Key(Godot.Key.Escape); await Out(); await Pick("Free drive"); await Pick("Stage"); await Pick("Test area"); await Leave("Start");
        Expect(Current.Driving is { Mode: Mode.Free, Track: Stages.Test } && Current.Car.Setup == "gravel", "free drive in the test area starts on gravel tyres");
        await Out(); await Tap(JoyButton.A); await Leave("Start");
        Expect(Current.Driving is { Mode: Mode.Free, Track: Stages.Test } && Current.Car.Setup == "gravel", "two presses drive the same again"); await Out(); Expect(_asked == "", $"every question can be turned down and leads back to its line{_asked}");
        Expect(Current.Front != null && Boards.Stage(falco).List.Count == 3, "back in the main menu, and free drives leave no times");
        Expect(Saved() == player, "the player's own saved files were not touched");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    /// <summary>A newer version from a pretend GitHub: seen on the first screen, fetched and put in place. Then what happens when that fails.</summary>
    async Task TryUpdate(FrontEnd front, string folder)
    {
        string home = Path.Combine(folder, "game"), exe = Path.Combine(home, "Prova Speciale.exe"), started = ""; Directory.CreateDirectory(home); File.WriteAllText(exe, "old");
        var u = Updater.Shared; var (ask, start, own) = (u.Ask, u.StartLater, u.Exe); u.Exe = exe; u.StartLater = (e, _) => started = e;
        PretendRelease(u, broken: true);
        Task Until(Updater.Step s) => Reach(u, s);

        front.Open(FrontEnd.Screen.Home); await Frames(2); var kept = Focused; int before = front.Rows.Count;
        u.Look(); await Until(Updater.Step.Available); await Frames(3);
        bool sign = front.Rows.Count == before + 1 && Focused == kept && front.Rows[0].State == "Version 99.1.0 is available" && new Rect2(Vector2.Zero, front.Size).Encloses(front.Rows[0].GetGlobalRect()) && !front.Rows.Skip(1).Any(r => r.GetGlobalRect().Intersects(front.Rows[0].GetGlobalRect()));
        await Pick("Version 99"); Expect(sign && Current!.Menu.Visible && Focused is UpdateRow { State: "Update to version 99.1.0" }, $"a newer version shows on the first screen without taking the focus, and leads to its settings: {Focused?.State}");
        await Tap(JoyButton.A); await Until(Updater.Step.Failed); string damaged = u.Now.Problem; bool safe = File.ReadAllText(exe) == "old" && started == "" && Focused?.State == "Try again";
        Expect(safe && damaged.Contains("damaged"), $"a damaged download changes nothing: {damaged}");

        PretendRelease(u, broken: false); await Tap(JoyButton.A); await Until(Updater.Step.Available); await Tap(JoyButton.A); await Tap(JoyButton.B); await Tap(JoyButton.B); await Until(Updater.Step.Ready); await Wait(0.2);
        Expect(File.ReadAllText(exe) == "old" && started == "" && front.Visible, "whoever leaves the settings while it loads is not interrupted");
        // Pressing the row would end this check too, so the last step is done by hand.
        await Pick("Version 99"); string ready = Focused?.State ?? ""; bool done = u.Install();
        Expect(done && ready == "Restart with version 99.1.0" && File.ReadAllText(exe) == "new" && File.ReadAllText(exe + ".old") == "old" && started == exe && new UpdateFiles(exe).Clean() && Directory.GetFileSystemEntries(home).Length == 1, $"then the new version takes the place of the old one and is started: {ready}");
        await Tap(JoyButton.B); await Tap(JoyButton.B); (u.Ask, u.StartLater, u.Exe) = (ask, start, own); u.Forget(); front.Open(FrontEnd.Screen.Home); await Frames(2);
    }

    /// <summary>The updater works in real time, while a check runs faster.</summary>
    async Task Reach(Updater u, Updater.Step s) { var watch = System.Diagnostics.Stopwatch.StartNew(); while (u.Now.Step != s && watch.Elapsed.TotalSeconds < 8) await Frames(1); await Frames(4); }

    /// <summary>Lets the updater find a version 99.1.0 that holds a small file instead of the game.</summary>
    static void PretendRelease(Updater u, bool broken)
    {
        var made = new MemoryStream(); using (var z = new System.IO.Compression.ZipArchive(made, System.IO.Compression.ZipArchiveMode.Create, true)) using (var w = new StreamWriter(z.CreateEntry("Prova Speciale.exe").Open())) w.Write("new");
        byte[] zip = made.ToArray(); string sum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(zip)).ToLowerInvariant(); if (broken) zip[^1] ^= 1;
        string notes = "- **New stage: Bosco Vecchio**, six kilometres of narrow road through a beech forest, with two bridges.\n- **Delta:** the turbo whistles.\n- **Replays:** a camera on the roof, and one beside the front wheel.\n- **Costa dei Corvi:** new guard rails above the sea, a second tunnel and more people at the hairpins, who leave the road earlier than before.\n- **Sound:** gravel in the wheel arches, the wind at speed and the gearbox of the Impreza, each louder or softer with the settings for sound.\n- **Wheel:** softer end stops, and the force no longer drops for a moment when the car lands after a jump. The driver of the wheel itself needs no change.";
        string answer = JsonSerializer.Serialize(new { tag_name = "v99.1.0", body = notes, assets = new[] { new { id = 7, name = "game.zip", size = zip.Length, digest = "sha256:" + sum } } });
        u.Ask = async (address, file, take, end) => { await Task.Delay(60, end); byte[] b = file ? zip : System.Text.Encoding.UTF8.GetBytes(answer); take(b, b.Length); };
    }

    async Task Photograph(string to)
    {
        async Task Shot(string name)
        {
            await Wait(0.6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{to}/{name}.png"); if (OS.GetCmdlineUserArgs().Contains("--rates")) { var watch = System.Diagnostics.Stopwatch.StartNew(); await Frames(60); GD.Print($"RATE {name} {60 / watch.Elapsed.TotalSeconds:F0} fps"); }
        }
        // A few made-up runs, so the lists have something to show. They stay in the check's own folder.
        foreach (var s in Stages.All) for (int i = 0; i < 6; i++) Boards.Stage(s.Id).Add(new Result { Time = 168.4f + i * 2.37f, Date = DateTime.Now.AddDays(-i * 9), Hour = i % 2 == 0 ? null : 14.5f + i * 2, Tyres = i == 4 ? "gravel" : "tarmac", Abs = i % 4 / 3f, Traction = i % 2 / 3f, Stability = i == 5 ? 1 : 0, AutoGears = i % 2 == 0, Car = i % 3 == 0 ? Cars.All[1].FullName : "" });
        Boards.Rally().Add(new Result { Time = 352.9f, Date = DateTime.Now, Tyres = "tarmac", Abs = 0.67f, Traction = 0, Stability = 0, AutoGears = false });
        foreach (var style in new[] { PadStyle.PlayStation, PadStyle.Xbox, PadStyle.Keyboard })
        {
            Prompts.Pretend = style == PadStyle.Keyboard ? PadStyle.Xbox : style;
            var front = Current!.Front!; front.Open(FrontEnd.Screen.Home);
            await Tap(JoyButton.DpadLeft); if (style == PadStyle.Keyboard) await Key(Godot.Key.Shift);
            async Task Do(Key key, JoyButton b) { if (style == PadStyle.Keyboard) await Key(key); else await Tap(b); }
            Task Yes() => Do(Godot.Key.Enter, JoyButton.A); Task Down() => Do(Godot.Key.Down, JoyButton.DpadDown); Task Off() => Do(Godot.Key.Escape, JoyButton.B);
            await Shot($"{style}_1home"); if (style == PadStyle.Xbox) continue; await Pick("Time trial"); await Shot($"{style}_2drive"); foreach (var (screen, name) in new[] { (FrontEnd.Screen.Stages, "3stages"), (FrontEnd.Screen.Car, "4car"), (FrontEnd.Screen.Ready, "5ready") }) { front.Open(screen); await Shot($"{style}_{name}"); await Off(); }
            front.Open(FrontEnd.Screen.Boards); await Shot($"{style}_6boards"); front.Open(FrontEnd.Screen.Home); await Pick("Settings"); await Shot($"{style}_7settings"); await Off();
            if (style != PadStyle.PlayStation) continue; // the rest once
            { var before = front.Car; front.Car = Cars.All.First(c => c.Sequential); front.Open(FrontEnd.Screen.Car); await Wait(0.6); await Shot("car_sequential"); await Off(); front.Car = before; front.Open(FrontEnd.Screen.Home); } // its lever is drawn differently
            PretendRelease(Updater.Shared, false); Updater.Shared.Look(); await Reach(Updater.Shared, Updater.Step.Available); await Shot("update_home"); await Pick("Version 99", false); await Shot("update_sign"); await Tap(JoyButton.A); await Shot("update_found"); await Off(); await Off(); Updater.Shared.Forget(); front.Open(FrontEnd.Screen.Home);
            await Pick("Rally"); await Pick("Car"); await Pick("Delta"); await Shot("rally_drive"); await Pick("Tyres and time"); await Pick("11:00", false); for (int i = 0; i < 16; i++) await Tap(JoyButton.DpadRight); await Shot("rally_ready"); front.Open(FrontEnd.Screen.Home); await Shot("rally_home");
            await Pick("Rally"); await Shot("rally_boards_door"); await Pick("Leaderboards"); await Pick("Rally", false); await Shot("rally_boards"); await Off(); await Off();
            await Pick("Showroom"); await Wait(1.2);
            foreach (var car in Cars.All)
            {
                if (front.Room.Car != car) await Pick(car.Name, false); foreach (string page in new[] { "Story", "Wins", "Machine", "You" }) { await Pick(page, false); await Wait(0.8); await Shot($"show_{car.Id}_{page}"); }
                await Pick("Engine", false); await Tap(JoyButton.A); await Wait(2); await Pick("Lights", false); await Tap(JoyButton.A); await Tap(JoyButton.A); await Pick("View", false);
                foreach (string view in new[] { "front", "wheel", "tail", "inside" }) { await Tap(JoyButton.A); await Wait(1.3); Hold(Godot.Key.W, true); await Wait(0.5); if (view == "tail") { Hold(Godot.Key.W, false); await Wait(0.25); } await Shot($"show_{car.Id}_{view}"); Hold(Godot.Key.W, false); } await Tap(JoyButton.A);
            }
            await Off(); await Pick("Free drive"); await Pick("Stage"); foreach (string p in new[] { "PS2", "PS3", "Test area" }) { await Pick(p, false); await Shot($"free_{p}"); } await Yes(); await Shot("free_drive"); await Pick("Tyres and time"); await Shot("free_ready"); await Off();
        }
        if (OS.GetCmdlineUserArgs().Contains("--rates")) return; // without waiting for the monitor, only the screens
        foreach (var (name, next, rally) in new (string, Session, Rally?)[] { ("loading_trial", new(Mode.Trial, Stages.All[1].Id, "tarmac", "delta", 15), null), ("loading_rally", new(Mode.Rally, Stages.All[0].Id, "tarmac", "stratos", 21.5f), new Rally(21.5f)) })
        { var cover = new CanvasLayer { Layer = 3 }; cover.AddChild(new LoadingCard(next, rally)); AddChild(cover); await Shot(name); cover.QueueFree(); }
        // Every kind of pace note as a picture.
        {
            var sheet = new CanvasLayer { Layer = 3 }; AddChild(sheet); sheet.AddChild(new NoteSheet()); await Shot("notes"); sheet.QueueFree();
        }
        // The results: a stage of a rally, then the end of it.
        Current!.Front!.Open(FrontEnd.Screen.Home); await Pick("Rally"); await Pick("Car"); await Pick("Delta"); await Leave("Start"); 
        {
            var set = Prompts.Settings; const int rig = 9; set.AutoClutch = false; set.Bindings[Controls.Wheel] = [new() { Kind = BindKind.Axis, Device = "pretend", Code = 0, From = 0, To = 1 }]; Binding.PretendWheel = rig; void Turn(float v) => Input.ParseInputEvent(new InputEventJoypadMotion { Device = rig, Axis = JoyAxis.LeftX, AxisValue = v });
            Current!.Camera.View = 2; await Wait(0.5); await Shot("start_silent"); Current.Camera.View = 0; Turn(-0.8f); await Shot("start_turned"); Current.Camera.View = 2; Hold(Godot.Key.Space, true); Turn(0.01f); await Shot("start_half"); Turn(0.75f); Hold(Godot.Key.Shift, true); await Wait(0.6); Hold(Godot.Key.Shift, false); Hold(Godot.Key.Space, false); await Shot("start_count"); Turn(0); await Wait(4.6); await Shot("start_go"); await Wait(2.5); await Shot("start_after"); Current.Camera.View = 0; Turn(0); await Frames(3); set.AutoClutch = true; set.Bindings[Controls.Wheel] = []; Binding.PretendWheel = null; Current!.Run!.Restart();
        }
        await Shot("delta_start"); await DriveToFinish(); await Shot("finish_stage");
        await Tap(JoyButton.Start); await Shot("pause_rally"); await Tap(JoyButton.B); for (int k = 1; k < Stages.All.Length; k++) { await Leave("Next stage"); await DriveToFinish(); if (k == 2) await Shot("finish_gravel_next"); } await Shot("finish_rally"); await Leave("Main menu"); await Shot("home_continue"); await Pick("Settings"); foreach (string tab in new[] { "driving", "setup", "controls", "wheel", "picture", "sound" }) { await Shot("settings_" + tab); await Tap(JoyButton.A); await Tap(JoyButton.DpadDown); await Tap(JoyButton.A); await Tap(JoyButton.DpadRight); await Shot("settings_" + tab + "_in"); await Tap(JoyButton.B); await Tap(JoyButton.B); await Tap(JoyButton.RightShoulder); }
    }
}

/// <summary>All pace note pictures side by side, with their names, to look at.</summary>
public partial class NoteSheet : Control
{
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); TextureFilter = TextureFilterEnum.LinearWithMipmaps; }
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("5d7a4a")); string[] kinds = ["brake_r0_rocksout", "brake_l3_cut_dropout", "watch_l6_rocksout", "watch_r4_ongravel", "watch_l5_onrock_rocksout", "caution_r4_dropout", "caution_l6_tightens3_late", "caution_l5_long_throughford_rocksout", "r5_ongutter", "l6_onsmooth", "l0_rocksout", "r4_keepin_rocksout", "r0_onasphalt", "watch_rock", "gravel", "asphalt", "smooth", "caution_ford", "gutter", "r1", "l2", "r3", "l4", "r5", "l6", "r0", "l0_narrows", "r3_long", "l2_sharp_dontcut", "r3_double", "l4_tightens2_dontcut", "r5_long_tightens2_late", "l6_tightens3_late", "r0_tightens", "l3_tightens", "r4_opens", "l3_long_opens_dontcut", "r3_cut", "l2_cut", "r4_keepin", "l3_narrows_keepin", "r5_narrows", "l5_overcrest", "r4_onbridge", "l5_flat", "crest", "jump", "bridge", "bumpy"];
        float x = 14, y = 12;
        foreach (string k in kinds)
        {
            var part = k.Split('_'); string warn = part[0] is "brake" or "watch" or "caution" ? part[0] : ""; if (warn != "") part = part[1..]; bool bend = part[0].Length == 2 && char.IsDigit(part[0][1]); var n = new RallySim.PaceCall(0, 40, bend ? part[0][1] - '0' : -1, part[0][0] == 'r', "", bend ? part[1..] : part) { Warn = warn };
            const float S = 0.86f; DrawRect(new Rect2(x, y, NoteIcon.Size.X * S, NoteIcon.Size.Y * S), Look.Panel with { A = 0.82f }); NoteIcon.Progress(this, new(x, y), S, n, 0.4f); NoteIcon.Draw(this, new(x, y), S, n); Look.Text(this, x - 4, y + 90, k, 6, Colors.White, HorizontalAlignment.Center, 80); x += 82; if (x > Size.X - 76) { x = 14; y += 94; }
        }
    }
}
