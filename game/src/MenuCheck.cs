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

    /// <summary>Moves down to the row that starts with this text, like a player would, and presses accept.</summary>
    async Task Pick(string text, bool accept = true)
    {
        for (int i = 0; i < 12 && Focused?.State.StartsWith(text) != true; i++) await Tap(JoyButton.DpadDown);
        if (Focused?.State.StartsWith(text) != true) { Expect(false, $"no row \"{text}\", stopped at \"{Focused?.State}\""); return; }
        if (accept) await Tap(JoyButton.A);
    }

    /// <summary>Picks a row that loads something and waits until it is there.</summary>
    async Task<double> Leave(string text)
    {
        var before = Current; var watch = System.Diagnostics.Stopwatch.StartNew();
        await Pick(text);
        while ((Current == before || Current == null) && watch.Elapsed.TotalSeconds < 30) await Frames(1);
        await Frames(6);
        return watch.Elapsed.TotalSeconds;
    }

    /// <summary>Sets the car down shortly before the finish at speed. Returns once the finish panel can be used.</summary>
    async Task DriveToFinish()
    {
        var run = Current!.Run!; var car = Current.Car;
        for (int i = 0; i < 600 && run.State == StageRun.Phase.Countdown; i++) await Frames(1);
        car.Teleport(run.World.PoseAt(run.World.Route.FinishIndex - 30), 30);
        for (int i = 0; i < 900 && Current.Finish == null; i++) await Frames(1);
        await Wait(1);
    }

    static string Saved() => string.Join("|", new DirectoryInfo(ProjectSettings.GlobalizePath("user://")).GetFiles("*.json").OrderBy(f => f.Name).Select(f => $"{f.Name} {f.LastWriteTimeUtc.Ticks}"));

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Prompts.Pretend = PadStyle.PlayStation;
        string folder = Settings.Folder, player = Saved(), falco = Stages.All[0].Id; var day = new DateTime(2026, 3, 5, 12, 0, 0);
        // A best time as version 0.1.2 left it.
        File.WriteAllText(Boards.BestFile(falco, Cars.All[0]), JsonSerializer.Serialize(new StageRun.Record { Time = 171.25f, Splits = [61, 118] })); File.SetLastWriteTime(Boards.BestFile(falco, Cars.All[0]), day);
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

        // --- Screens ---
        var front = Current!.Front;
        Expect(front is { Visible: true, Now: FrontEnd.Screen.Home } && Current.Driving == null && !GetTree().Paused, "the game starts in the main menu with no stage loaded");
        if (front == null) { GetTree().Quit(1); return; }
        string lost = ""; int rows = 0;
        foreach (var screen in Enum.GetValues<FrontEnd.Screen>())
        {
            front.Open(FrontEnd.Screen.Home); if (screen == FrontEnd.Screen.Car) { await Pick("Drive"); await Pick("Rally"); } else front.Open(screen);
            await Frames(2);
            var first = Focused; int from = front.Rows.ToList().IndexOf(first!);
            for (int i = 1; i <= front.Rows.Count; i++) { await Tap(JoyButton.DpadDown); rows++; if (Focused != front.Rows[(from + i) % front.Rows.Count]) lost += $" {screen} row {i}"; }
            await Tap(JoyButton.B); if (front.Now == screen && screen != FrontEnd.Screen.Home) lost += $" {screen} back";
        }
        Expect(lost == "" && rows == 17 + 2 * Stages.All.Length, $"down reaches all {rows} rows and Circle goes back on every screen{lost}");

        front.Open(FrontEnd.Screen.Home);
        int clicks = MenuSound.Count; await Pick("Settings");
        Expect(Current.Menu.Visible && !front.Visible && Current.Menu.Tabs == 6, $"Settings opens the {Current.Menu.Tabs} settings tabs"); string gears = Focused!.State;
        await Tap(JoyButton.A); await Tap(JoyButton.B);
        Expect(front.Visible && !Current.Menu.Visible && Focused?.State == "Settings" && Settings.Load().AutoGears != (gears == "On"), "a change there is saved, and Circle returns to the same row");
        Expect(MenuSound.Count >= clicks + 4, "moving, accepting and going back click");
        await Tap(JoyButton.B); Expect(Focused?.State == "Quit", "Circle on the first screen only points at Quit");

        front.Open(FrontEnd.Screen.Home); await Frames(3); var target = GetViewport().GetScreenTransform() * front.Rows[1].GetGlobalRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Position = target, GlobalPosition = target, Relative = new(5, 5) }); await Frames(3); bool pointed = Focused == front.Rows[1];
        foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { Position = target, GlobalPosition = target, ButtonIndex = MouseButton.Left, Pressed = down, ButtonMask = down ? MouseButtonMask.Left : 0 }); await Frames(2); }
        Expect(pointed && front.Now == FrontEnd.Screen.Boards, "the mouse picks a row by pointing and opens it with a click");
        await Tap(JoyButton.DpadLeft);

        // --- Leaderboard with the old best time ---
        front.Open(FrontEnd.Screen.Boards); await Pick("PS1", false);
        var board = Boards.Stage(falco);
        Expect(front.BoardCard.Shown == 1 && board.List.Count == 1 && board.List[0].Time == 171.25f && board.List[0].Date == day && board.List[0].Abs == null, $"the best time of 0.1.2 is on the leaderboard, {StageRun.Format(board.List[0].Time)} from {board.List[0].Date:yyyy-MM-dd}");
        await Tap(JoyButton.A); Expect(front.Now == FrontEnd.Screen.Car && front.Choice == new Session(Mode.Trial, falco, "tarmac"), $"accept there leads to a drive on that stage: {front.Choice}");
        await Tap(JoyButton.B); Expect(front.Now == FrontEnd.Screen.Boards, "and Circle leads back to the leaderboards");

        // --- Time trial ---
        await Tap(JoyButton.B); await Pick("Drive"); await Pick("Time trial"); await Pick("PS2", false); bool costa = front.StageCard.Stage?.Id == Stages.All[1].Id;
        await Pick("PS1", false); Expect(costa && front.StageCard.Stage?.Id == falco, "the stage card follows the chosen row");
        await Tap(JoyButton.A); await Pick("Tarmac", false); await Tap(JoyButton.DpadRight);
        // The clock goes round at midnight, "Now" is one of the choices, and the card says what the hour means.
        await Pick("11:00", false); await Tap(JoyButton.DpadLeft); bool earlier = front.Choice.Hour == 10.5f; await Tap(JoyButton.DpadRight); for (int i = 0; i < 25; i++) await Tap(JoyButton.DpadRight);
        bool late = front.Choice.Hour == 23.5f; await Tap(JoyButton.DpadRight); bool clock = Focused?.State == "Now" && Mathf.Abs(front.Choice.Hour - (float)DateTime.Now.TimeOfDay.TotalHours) < 0.05f; for (int i = 0; i < 6; i++) await Tap(JoyButton.DpadLeft);
        Expect(earlier && late && clock && front.Choice.Hour == 21, $"the start time goes in half hours round the clock and can follow the PC's: {front.Choice.Hour}");
        string fitted = front.Choice.Tyres!, shown = front.Room.Setup;
        double load = await Leave("Start");
        Expect(Current.Driving == new Session(Mode.Trial, falco, fitted, "stratos", 21) && Mathf.Abs(Current.Sky.Hour - 21) < 0.01 && fitted == "gravel" && shown == fitted && Current.Car.Setup == fitted && Current.Run is { State: StageRun.Phase.Countdown }, $"time trial starts on {Current.Driving?.Track} with {Current.Car.Setup} tyres after {load:F1} s");
        await DriveToFinish();
        var end = Current.Finish; var run = Current.Run!;
        Expect(end != null && run.Place == 1 && run.NewBest && end.Board.Shown == 2 && Boards.Stage(falco).List is [{ Tyres: "gravel", Abs: > 0.6f, Hour: 21 }, { Time: 171.25f, Hour: null }], $"the finish shows place {run.Place} of {end?.Board.Shown}, saved with its tyres and helps");
        for (int i = 0; i < 900 && Current.Car.LinearVelocity.Length() > 0.3f; i++) await Frames(1);
        var spot = Current.Car.GlobalPosition; var (_, off) = run.World.NearestRoad(new(spot.X, spot.Z)); int last = run.World.Route.Nearest(spot.X, spot.Z);
        Expect(Current.Car.LinearVelocity.Length() < 0.3f && off < 2.5f && last < run.World.Count - 5, $"the car stops by itself on the road, {(last - run.World.Route.FinishIndex) * StageRoute.Step:F0} m after the finish, {off:F1} m from the middle");
        await Pick("Watch the replay"); bool watching = Current.Replaying is { Tv: not null } && !end!.Visible && Current.Camera.View == Replay.TvView && !GetTree().Paused; await Key(Godot.Key.C); int other = Current.Camera.View; await Tap(JoyButton.A); bool waits = Current.Replaying!.Paused; await Tap(JoyButton.B);
        Expect(watching && other == 0 && waits && Current.Replaying == null && end!.Visible && Focused?.State == "Watch the replay" && Settings.Load() is { ReplayView: 0, View: 0 }, "the replay opens from the results, its camera changes and is remembered apart from the driving one, the pad pauses it, and Circle leads back to the same row");
        await Tap(JoyButton.Start); bool paused = GetTree().Paused && Current.Menu.Visible && !end!.Visible; await Tap(JoyButton.B);
        Expect(paused && end!.Visible && !GetTree().Paused, "the pause menu opens over the result and closes again");
        Current.Sky.Set(23); await Pick("Drive it again"); await Frames(4);
        Expect(Mathf.Abs(Current.Sky.Hour - 21) < 0.01, "a new start goes back to the chosen hour");
        Expect(Current.Finish == null && run is { State: StageRun.Phase.Countdown } && Current.Car.GlobalPosition.DistanceTo(run.World.StartPose.Origin) < 2, "Drive it again goes back to the start line");
        await Tap(JoyButton.Start); await Leave("Main menu");
        Expect(Current.Front is { Now: FrontEnd.Screen.Home } && !GetTree().Paused, "the pause menu leads back to the main menu"); front = Current.Front!;

        // --- Rally ---
        await Pick("Drive"); await Pick("Rally"); Expect(front.Now == FrontEnd.Screen.Car && front.Choice.Tyres == "tarmac", "the rally goes straight to the car, with its own tyres");
        await Pick("Stratos", false); await Tap(JoyButton.DpadRight); await Frames(3);
        Expect(front.Choice.Car == "delta" && front.Room.Car == Cars.Find("delta"), "the Delta can be chosen and stands in the garage"); await Leave("Start");
        Expect(Current.Rallying is { Done.Count: 0 } && Current.Driving is { Mode: Mode.Rally } && Current.Driving.Track == falco && Current.Driving.Hour == 21, "the rally starts on the first stage, at the chosen hour");
        // The Stratos has a time here, the Delta has none yet.
        bool none = Current.Run!.Best == null; await Tap(JoyButton.Start); await Tap(JoyButton.RightShoulder); await Pick("With this car"); await Tap(JoyButton.LeftShoulder); await Tap(JoyButton.B); Current.Run.Restart(); await Frames(3);
        Expect(Current.Car.Info.Id == "delta" && Current.Car.Sim.Spec.AllWheelDrive && none && Current.Run is { Best: not null, BestCar.Id: "stratos" }, "a new car has no ghost of its own; with the setting on any car it chases the Stratos");
        for (int i = 0; i < 600 && Current.Run!.State == StageRun.Phase.Countdown; i++) await Frames(1);
        await Wait(1); await Key(Godot.Key.F); await Key(Godot.Key.R); await Wait(0.3);
        Expect(Current.Run!.State == StageRun.Phase.Running && Current.Run.Clock > 1 && Current.Car.Setup == "tarmac", "the tyre and reset buttons don't stop the rally clock");
        await Tap(JoyButton.Start); bool restart = Current.Menu.Rows.Any(r => r.State.StartsWith("Restart")); await Pick("Abandon"); var asked = Current;
        Expect(!restart && Current.Rallying != null && Focused!.State.StartsWith("Really") && Current.Menu.Visible, "no restart in a rally, and abandoning asks first"); await Tap(JoyButton.B); await Frames(5);
        await DriveToFinish(); bool half = Current.Finish != null && Current.Rallying is { Done.Count: 1 } && Boards.Rally().List.Count == 0;
        await Pick("Watch the replay"); half &= Current.Replaying != null; await Tap(JoyButton.B); await Leave("Next stage");
        Expect(half && Current.Driving?.Track == Stages.All[1].Id && Current.Rallying is { Done.Count: 1 } && Current.Run != null, $"the next stage follows: {Current.Driving?.Track}");
        var hours = new List<float> { Current.Driving!.Hour }; for (int k = 2; k < Stages.All.Length; k++) { await DriveToFinish(); await Leave("Next stage"); hours.Add(Current.Driving!.Hour); }
        await DriveToFinish(); var sum = Boards.Rally().List; var done = Current.Rallying!.Done;
        Expect(sum.Count == 1 && done.Count == Stages.All.Length && Mathf.Abs(sum[0].Time - done.Sum(r => r.Time)) < 0.01f && sum[0].Splits.Length == Stages.All.Length && Current.Finish!.RallyPlace == 1, $"the rally total {StageRun.Format(sum.FirstOrDefault()?.Time ?? 0)} is saved");
        Expect(hours.SequenceEqual(Enumerable.Range(1, hours.Count).Select(i => (21 + i * 2.5f) % 24)) && sum[0].Hour == 21, $"each stage of a rally starts two and a half hours after the one before: {string.Join(", ", hours.Select(h => RallySim.Daylight.Clock(h)))}");
        var both = Boards.Stage(falco).List.Select(r => Cars.Of(r).Id).ToArray();
        Expect(both.Count(c => c == "delta") == 1 && both.Count(c => c == "stratos") == 2 && StageRun.LoadBest(falco, Cars.Find("delta")) != null && StageRun.LoadBest(falco, Cars.Find("stratos")) is { Time: < 100 } && Cars.Of(sum[0]).Id == "delta" && Current.Driving!.Car == "delta",
            $"one shared leaderboard, a ghost saved for each car, and the same car for the whole rally: {string.Join(" ", both)}");
        Expect(Boards.Stage(falco).List.Count == 3 && Boards.Stage(Stages.All[1].Id).List.Count == 1, "its stages count for the stage leaderboards too");
        await Leave("Main menu"); front = Current.Front!; Expect(front != null && Current.Rallying == null, "leaving ends the rally");

        // --- Free drive ---
        await Pick("Drive"); Expect(Focused?.State == "Rally", "the mode driven last is preselected");
        await Tap(JoyButton.A); string rallyCar = front!.Choice.Car; await Tap(JoyButton.B); await Pick("Time trial"); await Pick("PS1"); string trialCar = front.Choice.Car; await Tap(JoyButton.B); await Tap(JoyButton.B);
        Expect(rallyCar == "delta" && trialCar == "stratos", $"each stage and the rally remember their car: {trialCar} there, {rallyCar} in the rally"); await Pick("Free drive"); await Pick("PS2"); await Leave("Start");
        Expect(Current.Driving is { Mode: Mode.Free } && Current.Run == null && !Current.IsStage, "free drive on a stage has no clock");
        await Key(Godot.Key.Escape); await Leave("Main menu"); await Pick("Drive"); await Pick("Free drive"); await Pick("Test area"); await Leave("Start");
        Expect(Current.Driving is { Mode: Mode.Free, Track: Stages.Test } && Current.Car.Setup == "gravel", "free drive in the test area starts on gravel tyres");
        await Tap(JoyButton.Start); await Leave("Main menu");
        Expect(Current.Front != null && Boards.Stage(falco).List.Count == 3, "back in the main menu, and free drives leave no times");
        Expect(Saved() == player, "the player's own saved files were not touched");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    async Task Photograph(string to)
    {
        async Task Shot(string name)
        {
            await Frames(5); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{to}/{name}.png");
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
            await Shot($"{style}_1home"); await Yes(); await Shot($"{style}_2modes"); await Down(); await Shot($"{style}_2rally"); front.Open(FrontEnd.Screen.Modes); await Yes();
            await Shot($"{style}_3stages"); await Yes(); await Shot($"{style}_4car"); if (style == PadStyle.Xbox) { await Pick("11:00", false); for (int i = 0; i < 21; i++) await Tap(JoyButton.DpadRight); await Shot("hour_trial"); front.Open(FrontEnd.Screen.Home); await Pick("Drive"); await Pick("Rally"); await Pick("21:30", false); for (int i = 0; i < 5; i++) await Tap(JoyButton.DpadLeft); await Shot("hour_rally"); } front.Open(FrontEnd.Screen.Stages); await Down(); await Shot($"{style}_3stages2");
            front.Open(FrontEnd.Screen.Boards); await Shot($"{style}_5boards"); front.Open(FrontEnd.Screen.Home); await Down(); await Down(); await Yes(); await Shot($"{style}_6settings"); await Off();
        }
        // The results: a stage of a rally, then the end of it.
        Current!.Front!.Open(FrontEnd.Screen.Modes); await Pick("Free drive"); await Pick("Test area", false); await Shot("test_area"); await Tap(JoyButton.B); await Pick("Rally"); await Pick("Stratos", false); await Tap(JoyButton.DpadRight); await Shot("delta_car"); await Leave("Start"); await Shot("delta_start"); await DriveToFinish(); await Shot("finish_stage");
        await Tap(JoyButton.Start); await Shot("pause_rally"); await Tap(JoyButton.B); await Leave("Next stage"); await DriveToFinish(); await Shot("finish_rally");
    }
}
