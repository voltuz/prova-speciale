using System.Text.Json;
using Godot;

namespace RallyGame;

/// <summary>Player options, saved to user://settings.json.</summary>
public sealed class Settings
{
    /// <summary>"test" for the test area, otherwise the name of a stage file.</summary>
    public string Track { get; set; } = "passo_del_falco";

    /// <summary>What was driven last: Trial, Rally or Free.</summary>
    public Mode Mode { get; set; }
    /// <summary>The place of the last free drive, which can be the test area.</summary>
    public string? FreeTrack { get; set; }
    /// <summary>Tyres chosen last for each stage, and for "rally".</summary>
    public Dictionary<string, string> Tyres { get; set; } = [];
    /// <summary>The car chosen last. It stays when stage or mode change.</summary>
    public string Car { get; set; } = "stratos";
    /// <summary>The ghost and split gaps: false for your fastest run with the current car, true for your fastest ever.</summary>
    public bool GhostEver { get; set; }
    /// <summary>No ghost drives along. Best runs are saved and compared all the same.</summary>
    public bool GhostOff { get; set; }
    /// <summary>Both as one choice: 0 off, 1 this car, 2 any car. Off compares with this car.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Ghost { get => GhostOff ? 0 : GhostEver ? 2 : 1; set { GhostOff = value == 0; GhostEver = value == 2; } }

    /// <summary>Local time at the start in hours, or Clock for the time on this PC.</summary>
    public float Hour { get; set; } = RallySim.Daylight.DefaultHour;
    public const float Clock = -1;
    [System.Text.Json.Serialization.JsonIgnore] public float StartHour => Hour < 0 ? (float)DateTime.Now.TimeOfDay.TotalHours : Hour % 24;

    /// <summary>Camera used last: 0 near, 1 far, 2 driver's seat, 4 close to the instruments.</summary>
    public int View { get; set; }
    /// <summary>The same for replays, where 3 is television.</summary>
    public int ReplayView { get; set; } = 3;
    /// <summary>How the window was left, and how it comes back out of fullscreen.</summary>
    public bool Maximized { get; set; }
    public bool Fullscreen { get; set; }

    public bool AutoGears { get; set; } = true;
    public bool AutoClutch { get; set; } = true;
    public float SteeringHelp { get; set; } = 0.3f;
    /// <summary>False in files from before 0.31.0, when the help was 0.6 unless the player had changed it. With the gentler tyres that is too much.</summary>
    public bool LessHelp { get; set; }
    public float Abs { get; set; } = 2 / 3f;
    public float Traction { get; set; }
    public float Stability { get; set; }
    /// <summary>Added to the front brake share. Negative = more rear.</summary>
    public float BrakeShift { get; set; }

    public float WheelRotation { get; set; } = 900;  // degrees, lock to lock, as set in the wheel's driver
    public float WheelQuickness { get; set; } = 1.5f; // 1 = the real car's 3.3 turns
    public float ForceFeedback { get; set; } = 0.6f;
    public bool InvertForce { get; set; }

    /// <summary>Master of everything the game plays. Every other loudness counts on top of it.</summary>
    public float Volume { get; set; } = 0.8f;
    /// <summary>False in files from before 0.22.1, when the co-driver did not follow the master.</summary>
    public bool MasterForAll { get; set; }
    public float Pops { get; set; } = 0.4f;
    /// <summary>Loudness of the wind and of what the car goes past, 0 to 1. The player found it far too loud at 1.</summary>
    public float Wind { get; set; } = 0.2f;
    /// <summary>Loudness of the co-driver, 0 = none, and how early the calls come: 0 late, 1 normal, 2 early.</summary>
    public float CoDriver { get; set; } = 0.8f;
    public int CallEarly { get; set; } = 1;

    /// <summary>Sense of speed: how far the view opens as the car goes faster, 0 to 1.</summary>
    public float Rush { get; set; } = 1;
    public float Wobble { get; set; } = 0.35f;
    public float Warp { get; set; } = 0.25f;
    public float Dither { get; set; } = 0.5f;
    public float Fog { get; set; } = 0.5f;
    /// <summary>Speed, gear and revs on screen while in the driver's seat, on top of the real gauges.</summary>
    public bool CockpitReadout { get; set; } = true;
    public bool ShowFps { get; set; }

    /// <summary>Spectators along the stages: 0 none, 1 few, 2 medium, 3 high, 4 Group B.</summary>
    public int Crowd { get; set; } = 2;
    /// <summary>False in files from before 0.32.0, whose largest crowd is the medium one now.</summary>
    public bool BigCrowds { get; set; }
    /// <summary>Spectators who stand in the road and run at the last second: 0 none, 1 few, 2 normal, 3 many.</summary>
    public int InTheRoad { get; set; } = 2;
    /// <summary>The on/off switch of 0.1.1, read once.</summary>
    public bool? CrowdOnRoad { get; set; }

    /// <summary>Which gamepad buttons to draw: Auto, PlayStation or Xbox.</summary>
    public string Icons { get; set; } = "Auto";

    public Dictionary<string, List<Binding>> Bindings { get; set; } = [];

    /// <summary>The game that saved them last. When a newer one starts, it first keeps a copy of them.</summary>
    public string Version { get; set; } = "";
    /// <summary>Made up for an automatic check. They are never saved, whoever asks: the player's own would be lost.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Temporary { get; init; }

    /// <summary>Another place for the file, so a check can test saving without touching the player's settings.</summary>
    public static string? FileOverride;
    /// <summary>Another place for everything that is saved: settings, best times and leaderboards. For the menu check.</summary>
    public static string? FolderOverride;
    public static string Folder => FolderOverride ?? (FileOverride != null ? Path.GetDirectoryName(Path.GetFullPath(FileOverride))! : ProjectSettings.GlobalizePath("user://"));
    static string FilePath => FileOverride ?? Path.Combine(Folder, "settings.json");

    /// <summary>
    /// Saved data lives in a folder named after the game, and that has changed twice: up to 0.0.7 it was the engine's own folder, up to
    /// 0.3.1 "Rally Game". Copies everything once from the newest old folder that has settings; the old files stay where they are.
    /// </summary>
    public static void MoveIn(string to, params string[] from)
    {
        if (File.Exists(Path.Combine(to, "settings.json")) || from.FirstOrDefault(f => File.Exists(Path.Combine(f, "settings.json"))) is not { } old) return;
        try
        {
            foreach (string f in Directory.GetFiles(old, "best_*.json").Concat(Directory.GetFiles(old, "times_*.json")).Append(Path.Combine(old, "settings.json"))) // settings last: they mark the move as done
                if (Path.Combine(to, Path.GetFileName(f)) is var copy && !File.Exists(copy)) File.Copy(f, copy);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Saved data could not be moved: {e.Message}"); }
    }

    static void MoveIn()
    {
        string data = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
        MoveIn(ProjectSettings.GlobalizePath("user://"), Path.Combine(data, "Rally Game"), Path.Combine(data, "Godot", "app_userdata", "Rally Game"));
    }

    public static Settings Load()
    {
        if (FileOverride == null && FolderOverride == null) MoveIn();
        Settings s = new();
        try
        {
            if (File.Exists(FilePath)) { s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? s; KeepCopy(s); }
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            // Keep the unreadable file so nothing is lost, then start from defaults.
            GD.PushWarning($"Settings could not be read, using defaults: {e.Message}");
            try { File.Copy(FilePath, FilePath + ".bad", true); } catch (IOException) { }
            s = new();
        }
        s.Version = Now;
        if (s.CrowdOnRoad == false) s.InTheRoad = 0;
        s.CrowdOnRoad = null;
        if (!s.MasterForAll && s.Volume > 0.01f) s.CoDriver = Mathf.Min(1, s.CoDriver * new Settings().Volume / s.Volume); // as loud as he was
        s.MasterForAll = true;
        if (!s.LessHelp && Mathf.Abs(s.SteeringHelp - 0.6f) < 0.001f) s.SteeringHelp = new Settings().SteeringHelp;
        s.LessHelp = true;
        if (!s.BigCrowds) s.Crowd = Math.Clamp(s.Crowd, 0, 2);
        s.BigCrowds = true;
        foreach (var (name, list) in Controls.Defaults()) s.Bindings.TryAdd(name, list);
        foreach (string gone in s.Bindings.Keys.Except(Controls.Actions).ToArray()) s.Bindings.Remove(gone); // actions of older versions
        return s;
    }

    /// <summary>Before a new version touches them, the settings as the old one left them stay beside the file, one copy for each version.</summary>
    static void KeepCopy(Settings s)
    {
        if (s.Version == Now) return;
        string old = string.Concat((s.Version == "" ? "earlier" : s.Version).Where(c => char.IsLetterOrDigit(c) || c == '.'));
        try { File.Copy(FilePath, Path.Combine(Path.GetDirectoryName(FilePath)!, $"settings_{old}.json"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Settings could not be copied: {e.Message}"); }
    }
    static string Now => (string)ProjectSettings.GetSetting("application/config/version");

    public void Save()
    {
        if (Temporary) return;
        // Written beside the file first, so that a crash in the middle never leaves half of it.
        try { string made = FilePath + ".new"; File.WriteAllText(made, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); File.Move(made, FilePath, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Settings could not be saved: {e.Message}"); }
    }
}
