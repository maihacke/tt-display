using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace TtDisplay;

/// <summary>
/// Update from the GitHub releases, used by the settings window only. The transfer is done by curl.exe (part of
/// Windows), so no network code is in this program. Releases are not signed: the checksum that GitHub reports
/// catches a damaged download, not a release somebody else put there.
/// </summary>
static class Update
{
    public sealed record Release(string Version, string Url, string Sha256, long Size);

    const string Repo = "maihacke/tt-display";
    static readonly string Installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ttdisplay");

    /// <summary>Only the installed copy is offered updates: the setup would replace a developer setup.</summary>
    public static bool Possible => Environment.ProcessPath?.StartsWith(Installed + "\\", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>A newer release than this one, or null (also when GitHub cannot be reached).</summary>
    public static Release? Newer()
    {
        try
        {
            var (code, json) = Curl($"--max-time 10 -H \"Accept: application/vnd.github+json\" https://api.github.com/repos/{Repo}/releases/latest");
            return code == 0 ? Parse(json, App.Version) : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or System.ComponentModel.Win32Exception) { return null; }
    }

    /// <summary>The release in GitHub's answer, if it is newer than "current" and has the zip with its checksum.</summary>
    public static Release? Parse(string json, string current)
    {
        using var doc = JsonDocument.Parse(json);
        var version = doc.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v');
        if (!System.Version.TryParse(version, out var latest) || !System.Version.TryParse(current, out var mine) || latest <= mine) return null;
        foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != $"ttdisplay-{version}.zip") continue;
            var url = asset.GetProperty("browser_download_url").GetString()!;
            var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
            if (digest?.StartsWith("sha256:", StringComparison.Ordinal) != true
                || !url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.Ordinal)
                || url.Contains('"')) return null;
            return new(version, url, digest[7..], asset.GetProperty("size").GetInt64());
        }
        return null;
    }

    /// <summary>Downloads, checks and unpacks the release. Returns the path of its setup.ps1.</summary>
    public static string Fetch(Release release)
    {
        foreach (var old in Directory.GetDirectories(Path.GetTempPath(), "ttdisplay-update-*"))
            try { Directory.Delete(old, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var folder = Directory.CreateTempSubdirectory("ttdisplay-update-").FullName;
        var zip = Path.Combine(folder, "release.zip");

        var (code, _) = Curl($"--max-time 300 --location --proto =https --output \"{zip}\" \"{release.Url}\"");
        if (code != 0) throw new IOException($"The download failed (curl code {code}).");
        using (var file = File.OpenRead(zip))
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new IOException("The download is damaged (the checksum does not match).");

        var into = Path.Combine(folder, "release");
        ZipFile.ExtractToDirectory(zip, into);
        var setup = Path.Combine(into, "setup.ps1");
        return File.Exists(setup) ? setup : throw new IOException("The release has no setup.ps1.");
    }

    /// <summary>Runs the setup in a window of its own; it asks for admin rights.</summary>
    public static void Install(string setup) => Process.Start(new ProcessStartInfo(
        "powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{setup}\"")
        { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(setup)! })?.Dispose();

    static (int Code, string Output) Curl(string arguments)
    {
        var exe = Path.Combine(Environment.SystemDirectory, "curl.exe");     // the one of Windows, not one on the PATH
        using var p = Process.Start(new ProcessStartInfo(exe, $"--silent --fail --user-agent ttdisplay {arguments}")
            { RedirectStandardOutput = true, CreateNoWindow = true })!;
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, output);
    }
}
