using Godot;
using RallySim;

namespace RallyGame;

/// <summary>Trial: one stage against the clock and your ghost. Rally: every stage in a row. Free: no clock.</summary>
public enum Mode { Trial, Rally, Free }

/// <summary>What to load next. Without tyres, the ones that suit the place are fitted. Hour is the local time at the start.</summary>
public sealed record Session(Mode Mode, string Track, string? Tyres = null, string Car = "stratos", float Hour = Daylight.DefaultHour);

/// <summary>A place to drive as the menus show it. The test area has no route.</summary>
public sealed class StageInfo(string id, int grade, string about)
{
    /// <summary>How hard the stage is, 1 to 10: surface, width, bends, length and what waits beside the road.</summary>
    public readonly int Grade = grade;
    public readonly string Id = id, About = about;
    StageRoute? _route;
    public StageRoute? Route => Id == Stages.Test ? null : _route ??= StageRoute.Parse(Godot.FileAccess.GetFileAsString($"res://data/stages/{Id}.json"));
    public string Name => Route?.File.Name ?? "Test area";
    /// <summary>With its number, as Italian rallies count: PS1 is the first prova speciale.</summary>
    public string Title => Array.IndexOf(Stages.All, this) is var i and >= 0 ? $"PS{i + 1}  {Name}" : Name;
    Daylight? _sky;
    /// <summary>Sun and moon over this place on its date.</summary>
    public Daylight Sky => _sky ??= Daylight.Of(Route?.File ?? new StageFile());
    public string Tyres => Route?.File.Surface ?? "gravel";
    /// <summary>Its number as on the sign at the start: PS1, PS2. The test area has none.</summary>
    public string Number => Array.IndexOf(Stages.All, this) is var i and >= 0 ? $"PS{i + 1}" : "TEST";
    Texture2D[]? _photos;
    /// <summary>Wide pictures by day and by night, the most typical one first.</summary>
    public Texture2D[] Photos => _photos ??= [.. Enumerable.Range(1, 9).Select(i => $"res://textures/stage_{Id}_{i}.png").TakeWhile(p => ResourceLoader.Exists(p)).Select(p => GD.Load<Texture2D>(p))];
}

/// <summary>The one list of stages, in rally order. Every menu, leaderboard and rally follows it.</summary>
public static class Stages
{
    public const string Test = "test";
    public static readonly StageInfo[] All =
    [
        new("passo_del_falco", 3, "Alpine pass: river valley, village, forest climb, four hairpins and a cliff road."),
        new("costa_dei_corvi", 5, "Old coast road, very twisty: cliffs above the sea, a fishing village and olive terraces."),
        new("colle_della_ronda", 7, "Hills behind the Ligurian coast in October: olive terraces, a stone village, chestnut woods and a high pass."),
        new("aetorachi", 9, "Gravel in the mountains of central Greece: a slow climb through firs, a bare plateau, a stream, a rocky drop and a red mine road."),
        new("xeropetra", 8, "Gravel above the Gulf of Corinth in June: olive groves, bare rock, a fast ridge over the sea, a ledge and a dry riverbed."),
    ];
    public static readonly StageInfo TestArea = new(Test, 1, "A loop of tarmac and gravel with two jumps, and a skidpad in the middle.");
    public static StageInfo Find(string id) => All.FirstOrDefault(s => s.Id == id) ?? TestArea;
}

/// <summary>A rally under way. It survives loading the next stage and ends when the player leaves.</summary>
public sealed class Rally(float start)
{
    /// <summary>From one start to the next, in hours: the stage, the drive to the next one and the service in between.</summary>
    public const float Apart = 2.5f;
    public readonly float Start = start;
    public static float HourOf(float start, int stage) => (start + stage * Apart) % 24;
    /// <summary>When the stage that comes now starts.</summary>
    public float Hour => HourOf(Start, Done.Count);
    public readonly StageInfo[] Route = Stages.All;
    public readonly List<Result> Done = [];
    public StageInfo? Next => Done.Count < Route.Length ? Route[Done.Count] : null;
    public float Total => Done.Sum(r => r.Time);

    /// <summary>The whole rally as one line for its leaderboard: total time, a split per stage, the strongest helps used.</summary>
    public Result Sum() => new()
    {
        Time = Total, Splits = [.. Done.Select(r => r.Time)], Date = DateTime.Now, Car = Done[0].Car, Hour = Start,
        Tyres = Done.All(r => r.Tyres == Done[0].Tyres) ? Done[0].Tyres : "mixed",
        Abs = Done.Max(r => r.Abs), Traction = Done.Max(r => r.Traction), Stability = Done.Max(r => r.Stability), AutoGears = Done.Any(r => r.AutoGears == true),
    };
}

/// <summary>Where best times are kept.</summary>
public static class Boards
{
    /// <summary>The best run of one car on a stage, with its ghost. The Stratos keeps the name used before there were two cars.</summary>
    public static string BestFile(string stage, CarInfo car) => Path.Combine(Settings.Folder, car == Cars.First ? $"best_{stage}.json" : $"best_{stage}_{car.Id}.json");

    public static Leaderboard Stage(string id)
    {
        var board = Open($"times_{id}.json");
        // Up to 0.1.2 only the best run was saved. Its file's date is the day it was driven.
        if (board.List.Count == 0 && StageRun.LoadBest(id, Cars.First) is { } best) board.Adopt(new Result { Time = best.Time, Splits = best.Splits, Date = File.GetLastWriteTime(BestFile(id, Cars.First)), Car = Cars.First.FullName });
        return board;
    }

    /// <summary>Totals only compare over the same number of stages, so a longer rally starts a new list.</summary>
    public static Leaderboard Rally() => Open($"times_rally_{Stages.All.Length}_stages.json");

    static Leaderboard Open(string file)
    {
        var board = new Leaderboard(Path.Combine(Settings.Folder, file));
        if (board.Trouble is { } t) GD.PushWarning($"Leaderboard {file} {t}");
        return board;
    }
}
