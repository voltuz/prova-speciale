using System.Text.Json;

namespace RallySim;

/// <summary>One finished run: the time and what it was driven with. Unknown details stay empty.</summary>
public sealed class Result
{
    public float Time { get; set; }
    /// <summary>Split times of a stage, or the time of each stage of a rally.</summary>
    public float[] Splits { get; set; } = [];
    public DateTime Date { get; set; }
    public string Car { get; set; } = "";
    public string Tyres { get; set; } = "";
    /// <summary>The strongest driving help used at any moment of the run, 0 to 1. Null for runs from before 0.2.0.</summary>
    public float? Abs { get; set; }
    public float? Traction { get; set; }
    public float? Stability { get; set; }
    public bool? AutoGears { get; set; }
    /// <summary>Local time at the start in hours. Null for runs from before 0.9.0, when it was always day.</summary>
    public float? Hour { get; set; }
}

/// <summary>The ten best runs of one stage or rally, fastest first, kept in one file.</summary>
public sealed class Leaderboard
{
    public const int Size = 10;
    readonly string? _file;
    readonly List<Result> _list = [];
    public IReadOnlyList<Result> List => _list;
    /// <summary>What went wrong with the file, if anything.</summary>
    public string? Trouble { get; private set; }

    /// <param name="file">Where it is kept, or null to keep it only in memory.</param>
    public Leaderboard(string? file)
    {
        _file = file;
        if (file == null || !File.Exists(file)) return;
        try
        {
            var read = JsonSerializer.Deserialize<List<Result>>(File.ReadAllText(file)) ?? [];
            _list.AddRange(read.Where(r => r is { Time: > 0 }).OrderBy(r => r.Time).Take(Size));
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            // Keep the unreadable file, so the next save doesn't wipe it out.
            Trouble = $"could not be read: {e.Message}";
            try { File.Copy(file, file + ".bad", true); } catch (IOException) { }
        }
    }

    /// <summary>Adds a run and saves. Returns its place, 1 for the fastest, or 0 if it was too slow for the list.</summary>
    public int Add(Result r)
    {
        int at = _list.FindIndex(o => r.Time < o.Time); // equal times: whoever did it first stays ahead
        if (at < 0) at = _list.Count;
        if (at >= Size) return 0;
        _list.Insert(at, r);
        if (_list.Count > Size) _list.RemoveAt(Size);
        Save();
        return at + 1;
    }

    /// <summary>Takes in the best time saved by versions before 0.2.0, unless the list already has something as good.</summary>
    public void Adopt(Result best) { if (_list.Count == 0 || best.Time < _list[0].Time - 0.0005f) Add(best); }

    void Save()
    {
        if (_file == null) return;
        try { File.WriteAllText(_file, JsonSerializer.Serialize(_list, new JsonSerializerOptions { WriteIndented = true })); Trouble = null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trouble = $"could not be saved: {e.Message}"; }
    }
}
