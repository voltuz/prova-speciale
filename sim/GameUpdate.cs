using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace RallySim;

/// <summary>A finished game as GitHub offers it: version, what is new, and the zip with its size and checksum.</summary>
public sealed record GameRelease(Version Version, string Notes, string Asset, long Size, string Sha256)
{
    public string Name => Version.ToString();

    /// <summary>Reads GitHub's answer about the latest release. Throws FormatException if there is no zip with a checksum to download.</summary>
    public static GameRelease Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json); var r = doc.RootElement;
            foreach (var a in r.GetProperty("assets").EnumerateArray())
            {
                if (!a.GetProperty("name").GetString()!.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                if (a.GetProperty("digest").GetString() is not { } sum || !sum.StartsWith("sha256:")) continue;
                return new(Number(r.GetProperty("tag_name").GetString()!), r.GetProperty("body").GetString() ?? "", a.GetProperty("id").GetInt64().ToString(), a.GetProperty("size").GetInt64(), sum[7..]);
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { throw new FormatException("GitHub's answer makes no sense", e); }
        throw new FormatException("the release has no finished game to download");
    }

    /// <summary>"v0.14.0" or "0.14.0" as something that can be compared.</summary>
    public static Version Number(string text) => Version.TryParse(text.TrimStart('v'), out var v) ? v : throw new FormatException($"\"{text}\" is no version");

    /// <summary>What is new as plain text, cut after a whole word if it is longer than there is room for.</summary>
    public string News(int longest)
    {
        string s = Notes.Replace("\r", "").Replace("**", "").Replace("`", "").Replace("{", "(").Replace("}", ")").Trim();
        return s.Length <= longest ? s : s[..Math.Max(s.LastIndexOf(' ', longest), 0)].TrimEnd(' ', ',', '.', ':', '-', '\n') + " ...";
    }
}

/// <summary>
/// Puts a downloaded version in the place of the one that is running. Windows does not let a running program be overwritten, but it can
/// be renamed: the old one stays beside the new one as ".old" until that has started and clears it away.
/// </summary>
public sealed class UpdateFiles(string exe)
{
    readonly string _dir = Path.GetDirectoryName(Path.GetFullPath(exe))!;
    /// <summary>Everything on its way lies in here, beside the game, so that moving it is a matter of renaming.</summary>
    string Work => exe + ".update";
    string Old => exe + ".old";
    public string Zip => Path.Combine(Work, "game.zip");
    string Fresh => Path.Combine(Work, "new");

    /// <summary>An empty place for the download. Throws if the game's folder can't be written to.</summary>
    public void Prepare() { if (Directory.Exists(Work)) Directory.Delete(Work, true); Directory.CreateDirectory(Work); }

    /// <summary>Compares the download with what GitHub says it is and unpacks it. Nothing of the running game is touched yet.</summary>
    public void Unpack(GameRelease release)
    {
        using (var f = File.OpenRead(Zip))
            if (f.Length != release.Size || !Convert.ToHexString(SHA256.HashData(f)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("the download is damaged");
        ZipFile.ExtractToDirectory(Zip, Fresh); File.Delete(Zip);
        if (Directory.GetFiles(Fresh, "*.exe").Length != 1) throw new InvalidDataException("the download does not hold the game");
    }

    /// <summary>
    /// Swaps the two. If that fails, the old version is back in its place. The game must end right after this: it would go on reading its
    /// pictures and sounds from the new file, where they lie somewhere else.
    /// </summary>
    public void Swap()
    {
        string fresh = Directory.GetFiles(Fresh, "*.exe").Single();
        if (File.Exists(Old)) File.Delete(Old);
        Move(exe, Old);
        try { Move(fresh, exe); } catch { Move(Old, exe); throw; }
        // The texts go along only where they came with the game, never over somebody else's file of that name.
        try
        {
            string readme = Path.Combine(_dir, "README.txt");
            if (File.Exists(readme) && File.ReadAllText(readme).StartsWith("Prova Speciale "))
                foreach (string t in Directory.GetFiles(Fresh, "*.txt")) File.Copy(t, Path.Combine(_dir, Path.GetFileName(t)), true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // the game itself is in place
    }

    /// <summary>A virus scanner may hold a new file for a moment.</summary>
    static void Move(string from, string to)
    {
        for (int i = 0; ; i++)
            try { File.Move(from, to); return; } catch (Exception e) when (i < 8 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(150); }
    }

    /// <summary>Clears away what an update left behind. Returns false if something is still in use.</summary>
    public bool Clean()
    {
        try { if (File.Exists(Old)) File.Delete(Old); if (Directory.Exists(Work)) Directory.Delete(Work, true); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
