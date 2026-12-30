using System.Diagnostics;
using System.Text;
using Godot;
using RallySim;

namespace RallyGame;

/// <summary>
/// Looks on GitHub for a newer version of the game, fetches it and puts it in place. The repository is private, so GitHub's own command
/// line tool does the asking with the player's login; the game never sees a password or key. One of these lives as long as the program.
/// Files are handled in sim/GameUpdate.cs.
/// </summary>
public partial class Updater : Node
{
    public enum Step { Unknown, Looking, Newest, Available, Loading, Ready, Failed }
    /// <summary>How far things are. Problem says in words what the player can do about it.</summary>
    public sealed record Status(Step Step, GameRelease? Found = null, float Part = 0, string Problem = "");

    const string Releases = "repos/voltuz/prova-speciale/releases";
    public static Updater Shared { get; private set; } = null!;
    volatile Status _now = new(Step.Unknown);
    public Status Now => _now;
    readonly CancellationTokenSource _end = new();

    /// <summary>The version that is running.</summary>
    public Version Current = GameRelease.Number(ProjectSettings.GetSetting("application/config/version").AsString());
    /// <summary>The file to replace. Only the finished game can update itself; started from the project there is none.</summary>
    public string? Exe = OS.HasFeature("template") ? OS.GetExecutablePath() : null;
    /// <summary>What the new version is started with.</summary>
    public string[] StartWith = [];
    /// <summary>Asks GitHub: an address, and who takes the bytes of the answer. The menu check puts something else here.</summary>
    public Func<string, bool, Action<byte[], int>, CancellationToken, Task> Ask = Gh;
    /// <summary>Starts a program once this one has ended.</summary>
    public Action<string, string[]> StartLater = AfterThis;

    public Updater() { Shared = this; ProcessMode = ProcessModeEnum.Always; }

    public override void _Ready()
    {
        if (Exe is not { } exe) return;
        // The old version may need a moment to close.
        Task.Run(async () => { var files = new UpdateFiles(exe); for (int i = 0; i < 20 && _now.Step is not (Step.Loading or Step.Ready) && !files.Clean(); i++) await Task.Delay(500); });
    }
    public override void _ExitTree() => _end.Cancel();

    /// <summary>Looks for a newer version in the background.</summary>
    public async void Look()
    {
        if (_now.Step is Step.Looking or Step.Loading or Step.Ready) return;
        _now = new(Step.Looking);
        await Task.Run(async () =>
        {
            try
            {
                var answer = new MemoryStream(); await Ask($"{Releases}/latest", false, (b, n) => answer.Write(b, 0, n), _end.Token);
                var found = GameRelease.Parse(Encoding.UTF8.GetString(answer.ToArray())); _now = new(found.Version > Current ? Step.Available : Step.Newest, found);
            }
            catch (Exception e) { Fail(e); }
        });
    }

    /// <summary>Fetches the version that was found and unpacks it beside the game. The game can be played meanwhile.</summary>
    public async void Load()
    {
        if (_now is not { Step: Step.Available, Found: { } found }) return;
        if (Exe is not { } exe) { _now = new(Step.Failed, Problem: "Only the finished game can update itself, not one started from the project."); return; }
        _now = new(Step.Loading, found);
        await Task.Run(async () =>
        {
            try
            {
                var files = new UpdateFiles(exe);
                try { files.Prepare(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Trouble($"The game's folder can't be written to. Move the game somewhere else, such as your documents."); }
                using (var zip = File.Create(files.Zip))
                {
                    long got = 0;
                    await Ask($"{Releases}/assets/{found.Asset}", true, (b, n) => { zip.Write(b, 0, n); got += n; _now = new(Step.Loading, found, Math.Min(1, got / (float)found.Size)); }, _end.Token);
                }
                files.Unpack(found); _now = new(Step.Ready, found, 1);
            }
            catch (Exception e) { Fail(e); }
        });
    }

    /// <summary>Swaps the versions. True if the game must close now, without loading anything more; the new one starts by itself.</summary>
    public bool Install()
    {
        if (_now is not { Step: Step.Ready } || Exe is not { } exe) return false;
        try { new UpdateFiles(exe).Swap(); } catch (Exception e) { Fail(e); return false; }
        try { StartLater(exe, StartWith); } catch (Exception e) { GD.PushWarning($"The new version has to be started by hand: {e.Message}"); }
        return true;
    }

    /// <summary>For the menu check: as if nobody had looked yet.</summary>
    public void Forget() => _now = new(Step.Unknown);

    void Fail(Exception e)
    {
        if (_end.IsCancellationRequested) return;
        GD.Print($"Update: {e.Message}");
        _now = new(Step.Failed, Problem: e is Trouble ? e.Message : $"That didn't work: {e.Message}. Your version stays as it is.");
    }

    /// <summary>Something the player can do something about.</summary>
    public sealed class Trouble(string what) : Exception(what);

    // --- GitHub's command line tool ---

    static string? Tool()
    {
        var places = new[] { System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFiles) + "\\GitHub CLI" }.Concat((System.Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries));
        return places.Where(Path.IsPathFullyQualified).Select(p => Path.Combine(p.Trim(), "gh.exe")).FirstOrDefault(File.Exists);
    }

    static async Task Gh(string address, bool file, Action<byte[], int> take, CancellationToken end)
    {
        var start = new ProcessStartInfo(Tool() ?? throw new Trouble("GitHub's tool is missing on this PC. Open a terminal and type: winget install GitHub.cli   Then sign in with: gh auth login"))
        { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true, StandardErrorEncoding = Encoding.UTF8 };
        foreach (string a in new[] { "api", address, "--hostname", "github.com", "-H", file ? "Accept: application/octet-stream" : "Accept: application/vnd.github+json" }) start.ArgumentList.Add(a);
        start.Environment["GH_PROMPT_DISABLED"] = start.Environment["GH_NO_UPDATE_NOTIFIER"] = "1"; start.Environment.Remove("GH_DEBUG");
        using var p = Process.Start(start)!; p.StandardInput.Close();
        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(end); using var stop = quiet.Token.Register(() => { try { p.Kill(); } catch (InvalidOperationException) { } });
        var said = p.StandardError.ReadToEndAsync(CancellationToken.None); var from = p.StandardOutput.BaseStream; var buffer = new byte[1 << 17];
        while (true)
        {
            quiet.CancelAfter(30000); // half a minute without a byte: the line is dead
            int n = await from.ReadAsync(buffer, CancellationToken.None); if (n == 0) break;
            take(buffer, n);
        }
        await p.WaitForExitAsync(CancellationToken.None); string error = (await said).Trim(); end.ThrowIfCancellationRequested();
        if (p.ExitCode == 0 && !quiet.IsCancellationRequested) return;
        GD.Print($"Update: gh ended with {p.ExitCode}: {error}");
        throw new Trouble(p.ExitCode == 4 || error.Contains("HTTP 401") ? "You are not signed in to GitHub on this PC. Open a terminal and type: gh auth login"
            : error.Contains("HTTP 404") || error.Contains("HTTP 403") ? "GitHub does not let this account see the game's versions. Sign in with the right one: gh auth login"
            : "GitHub can't be reached. Are you online?");
    }

    /// <summary>
    /// The new version must not start while this one runs: both unpack their program files to the same folder. So a hidden helper waits for the end.
    /// </summary>
    static void AfterThis(string exe, string[] with)
    {
        static string Quote(string s) => "'" + s.Replace("'", "''") + "'";
        string args = with.Length > 0 ? " -ArgumentList " + Quote(string.Join(" ", with.Select(a => a.Contains(' ') ? $"\"{a}\"" : a))) : "";
        string script = $"Wait-Process -Id {System.Environment.ProcessId} -Timeout 60 -ErrorAction SilentlyContinue; Start-Process -FilePath {Quote(exe)} -WorkingDirectory {Quote(Path.GetDirectoryName(exe)!)}{args}";
        var start = new ProcessStartInfo(Path.Combine(System.Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe")) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string a in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) start.ArgumentList.Add(a);
        Process.Start(start)?.Dispose();
    }
}

/// <summary>The line in the settings that looks for a newer version, fetches it with a bar that fills up, and starts it.</summary>
public partial class UpdateRow : MenuRow
{
    readonly Action _close; readonly Label _label = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill }; Updater.Status? _seen; bool _asked;
    /// <param name="close">Saves the settings and ends the game.</param>
    public UpdateRow(Action close) : base("") { _close = close; Line.AddChild(new Mark("update")); Line.AddChild(_label); Icon = "update"; About = "Gets the newest version from GitHub. The game then closes and starts again by itself. Settings, best times and ghosts stay."; }
    public override string State => _label.Text;
    public override string Help => _seen?.Step is Updater.Step.Looking or Updater.Step.Loading ? "One moment" : "{Accept} select";

    public override void Accept()
    {
        var u = Updater.Shared;
        switch (u.Now.Step)
        {
            case Updater.Step.Available: _asked = true; u.Load(); break;
            case Updater.Step.Ready: Finish(); break;
            default: u.Look(); break;
        }
    }

    void Finish() { _asked = false; if (Updater.Shared.Install()) _close(); }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) { _asked = false; return; } // whoever leaves while it loads may be driving by the time it is done
        var now = Updater.Shared.Now; if (now == _seen) return;
        _seen = now; string name = now.Found?.Name ?? "";
        _label.Text = now.Step switch
        {
            Updater.Step.Looking => "Looking for a newer version ...", Updater.Step.Available => $"Update to version {name}", Updater.Step.Ready => $"Restart with version {name}",
            Updater.Step.Loading => now.Part < 1 ? $"Loading version {name}   {now.Part * 100:F0}%" : "Unpacking ...", Updater.Step.Failed => "Try again", _ => "Look for a newer version",
        };
        QueueRedraw();
        if (now.Step == Updater.Step.Ready && _asked) Finish();
    }

    public override void _Draw() { if (_seen is { Step: Updater.Step.Loading } s) DrawRect(new Rect2(1, Size.Y - 4, (Size.X - 2) * s.Part, 3), Look.Gold); }
}

/// <summary>Below that line: which version this is, what went wrong, and what is new in the one that was found.</summary>
public partial class UpdateNews : Control
{
    Updater.Status? _seen; float _wide;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SizeFlagsHorizontal = SizeFlags.ExpandFill; }
    public override void _Process(double delta) { if (IsVisibleInTree() && (Updater.Shared.Now != _seen || _wide != Size.X)) { _seen = Updater.Shared.Now; _wide = Size.X; QueueRedraw(); } }
    public override void _Draw()
    {
        if (_seen is not { } s) return;
        string mine = Updater.Shared.Current.ToString(); bool newer = s.Found != null && s.Step != Updater.Step.Newest; float y = 20;
        y += Look.Lines(this, 4, y, s.Step switch { Updater.Step.Failed => s.Problem, Updater.Step.Newest => $"You have version {mine}, the newest there is.", _ => $"You have version {mine}." }, 13, s.Step == Updater.Step.Failed ? Look.Gold : Look.Soft, Size.X - 8);
        if (newer) { y += 18; Look.Title(this, 4, y, $"NEW IN {s.Found!.Name}", 15, Look.White); y += 19; y += Look.Lines(this, 4, y, s.Found.News((int)(Size.X * 1.6f)), 12, Look.Soft, Size.X - 8); }
        CustomMinimumSize = new(0, y);
    }
}

/// <summary>On the first screen: there is a newer version. Leads to the settings that fetch it.</summary>
public partial class UpdateSign : MenuRow
{
    readonly string _text; readonly Action _open;
    public UpdateSign(string version, Action open) : base("", bare: true) { _text = $"Version {version} is available"; _open = open; }
    public override string State => _text;
    public override string Help => "{Accept} see what is new";
    public override void Accept() => _open();
    public override void _Ready() { FocusEntered += QueueRedraw; FocusExited += QueueRedraw; }
    public override void _Draw()
    {
        bool lit = HasFocus(); var r = new Rect2(Vector2.Zero, Size); DrawRect(r, lit ? Look.Gold : Look.Panel); if (!lit) DrawRect(r.Grow(-0.5f), Look.Gold with { A = 0.6f }, false, 1);
        Icons.Draw(this, "update", new(18, Size.Y / 2), 19, lit ? Look.Ink : Look.Gold); Look.Title(this, 36, Size.Y / 2 + 5, _text, Look.Fit(Look.Head, _text, 15, Size.X - 44), lit ? Look.Ink : Look.White);
    }
}
