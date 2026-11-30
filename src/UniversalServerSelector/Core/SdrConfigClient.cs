using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace UniversalServerSelector.Core;

/// <summary>Downloads (and caches) a Steam game's relay list (its server regions).</summary>
public static partial class SdrConfigClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private static readonly string CacheFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UniversalServerSelector");

    public static string CachePath(int appId) => Path.Combine(CacheFolder, $"sdr-config-{appId}.json");

    public sealed record LoadResult(IReadOnlyList<Pop> Pops, DateTime? CachedAt);

    /// <summary>
    /// Gets the live relay list for a Steam app from Steam. If Steam can't be reached, falls back
    /// to the last saved copy (CachedAt is then set).
    /// </summary>
    public static async Task<LoadResult> LoadAsync(int appId, CancellationToken ct = default)
    {
        var cache = CachePath(appId);
        try
        {
            var url = $"https://api.steampowered.com/ISteamApps/GetSDRConfig/v1/?appid={appId}";
            var json = await Http.GetStringAsync(url, ct);
            var pops = Parse(json);
            if (pops.Count == 0)
                throw new InvalidDataException("Steam returned an empty server list.");

            Directory.CreateDirectory(CacheFolder);
            await File.WriteAllTextAsync(cache, json, ct);
            return new LoadResult(pops, null);
        }
        catch (Exception) when (File.Exists(cache))
        {
            var pops = Parse(await File.ReadAllTextAsync(cache, ct));
            return new LoadResult(pops, File.GetLastWriteTime(cache));
        }
    }

    public static List<Pop> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var result = new List<Pop>();
        if (!doc.RootElement.TryGetProperty("pops", out var pops) || pops.ValueKind != JsonValueKind.Object)
            return result;

        foreach (var entry in pops.EnumerateObject())
        {
            // The code ends up in a firewall rule name, so keep it strict.
            if (!SafeCode().IsMatch(entry.Name))
                continue;

            var value = entry.Value;
            var ips = new List<string>();
            if (value.TryGetProperty("relays", out var relays) && relays.ValueKind == JsonValueKind.Array)
            {
                foreach (var relay in relays.EnumerateArray())
                {
                    if (relay.TryGetProperty("ipv4", out var ipProp) && ipProp.GetString() is { } ip && IsPlainIpv4(ip))
                        ips.Add(ip);
                }
            }

            // Regions without relays can't be reached directly, so there is nothing to block.
            if (ips.Count == 0)
                continue;

            double lon = 0, lat = 0;
            if (value.TryGetProperty("geo", out var geo) && geo.ValueKind == JsonValueKind.Array && geo.GetArrayLength() >= 2)
            {
                lon = geo[0].GetDouble();
                lat = geo[1].GetDouble();
            }

            var aliases = new List<string>();
            if (value.TryGetProperty("aliases", out var aliasProp) && aliasProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var alias in aliasProp.EnumerateArray())
                {
                    if (alias.GetString() is { } a && SafeCode().IsMatch(a))
                        aliases.Add(a);
                }
            }

            var desc = value.TryGetProperty("desc", out var d) ? d.GetString() : null;
            result.Add(new Pop(entry.Name, string.IsNullOrWhiteSpace(desc) ? entry.Name : desc, lon, lat, aliases, ips.Distinct().ToList()));
        }

        return result;
    }

    private static bool IsPlainIpv4(string value) =>
        IPAddress.TryParse(value, out var address)
        && address.AddressFamily == AddressFamily.InterNetwork
        && address.ToString() == value;

    [GeneratedRegex("^[a-z0-9]{2,12}$")]
    private static partial Regex SafeCode();
}
