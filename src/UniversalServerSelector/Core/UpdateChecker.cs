using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace UniversalServerSelector.Core;

/// <summary>
/// Checks GitHub for a newer release and installs it in place:
/// download the matching zip, check its SHA-256, swap the exe, restart.
/// </summary>
public static class UpdateChecker
{
    public const string Repo = "SwiftCS/universal-server-selector";
    public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
    private const string ExeName = "UniversalServerSelector.exe";

    private static readonly HttpClient Http = CreateClient();

    public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string? AssetUrl, string? Sha256, long Size);

    public static Version CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }
    }

    /// <summary>"full" or "lite" for release builds (set by scripts/package.ps1), "dev" for local builds.</summary>
    public static string Flavor =>
        Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "ReleaseFlavor")?.Value is { Length: > 0 } f ? f : "dev";

    /// <summary>Only release builds replace themselves; local builds just point to the release page.</summary>
    public static bool CanSelfUpdate => Flavor is "full" or "lite" && Environment.ProcessPath is not null;

    /// <summary>The newer release, or null if this is the latest (or there are no public releases yet).</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var response = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null; // no published release (or the repository is private)
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest))
            return null;
        latest = new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0));
        if (latest <= CurrentVersion)
            return null;

        var suffix = Flavor == "lite" ? "-win-x64-lite.zip" : "-win-x64.zip";
        string? assetUrl = null, sha = null;
        long size = 0;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                assetUrl = asset.GetProperty("browser_download_url").GetString();
                size = asset.TryGetProperty("size", out var s) ? s.GetInt64() : 0;
                if (asset.TryGetProperty("digest", out var d) && d.GetString() is { } digest && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    sha = digest["sha256:".Length..];
                break;
            }
        }

        var page = root.TryGetProperty("html_url", out var html) ? html.GetString() ?? ReleasesPage : ReleasesPage;
        return new UpdateInfo(latest, tag, page, assetUrl, sha, size);
    }

    /// <summary>Downloads the release zip and returns the path of the new exe, ready to install.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double> progress, CancellationToken ct = default)
    {
        if (info.AssetUrl is null || !Uri.TryCreate(info.AssetUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || !uri.AbsolutePath.StartsWith($"/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The release doesn't have a download for this version of the app.");

        var folder = Path.Combine(Path.GetTempPath(), "UniversalServerSelector-update", info.Tag);
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        Directory.CreateDirectory(folder);
        var zipPath = Path.Combine(folder, "update.zip");

        using (var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? info.Size;
            await using var input = await response.Content.ReadAsStreamAsync(ct);
            await using var output = File.Create(zipPath);
            var buffer = new byte[81920];
            long read = 0;
            int n;
            while ((n = await input.ReadAsync(buffer, ct)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                if (total > 0) progress.Report((double)read / total);
            }
        }

        if (info.Sha256 is not null)
        {
            await using var stream = File.OpenRead(zipPath);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The download didn't match its checksum, so it wasn't installed. Try again later.");
        }

        using var zip = ZipFile.OpenRead(zipPath);
        var entry = zip.Entries.FirstOrDefault(e => e.FullName.Equals(ExeName, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException("The download doesn't contain the app.");
        var newExe = Path.Combine(folder, ExeName);
        entry.ExtractToFile(newExe, overwrite: true);
        return newExe;
    }

    /// <summary>Swaps the running exe for the new one and starts it. The caller should then exit.</summary>
    public static void InstallAndRestart(string newExe)
    {
        var current = Environment.ProcessPath ?? throw new InvalidOperationException("Can't find the running app.");
        var old = current + ".old";
        if (File.Exists(old)) File.Delete(old);

        // Windows lets a running exe be renamed, so move it aside and put the new one in its place.
        File.Move(current, old);
        try
        {
            File.Move(newExe, current);
        }
        catch
        {
            File.Move(old, current);
            throw;
        }

        Process.Start(new ProcessStartInfo(current, "--updated") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(current)! });
    }

    /// <summary>Removes the previous exe left behind by an update.</summary>
    public static void CleanUpOldVersion()
    {
        try
        {
            if (Environment.ProcessPath is { } current && File.Exists(current + ".old"))
                File.Delete(current + ".old");
        }
        catch (Exception)
        {
            // It may still be closing; next start will try again.
        }
    }

    /// <summary>Opens a web page in the normal (non-admin) browser.</summary>
    public static void OpenInBrowser(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return;
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{uri.AbsoluteUri}\"") { UseShellExecute = false });
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("UniversalServerSelector", CurrentVersion.ToString()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }
}
