using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UniversalServerSelector.Core;

/// <summary>
/// Gets a game's real icon without shipping any game artwork: from its exe on this PC, or,
/// when it isn't installed, the official desktop icon Steam publishes for it (downloaded once and cached).
/// </summary>
public static partial class GameIcon
{
    private const int MaxIconBytes = 2 * 1024 * 1024;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private static readonly string CacheFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UniversalServerSelector", "icons");

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex IconHash();

    /// <summary>The exe's main icon at <paramref name="size"/> pixels, or null if it has none or can't be read.</summary>
    public static ImageSource? FromExe(string? exePath, int size = 64)
    {
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return null;

        var icons = new IntPtr[1];
        var ids = new uint[1];
        try
        {
            if (PrivateExtractIcons(exePath, 0, size, size, icons, ids, 1, 0) < 1 || icons[0] == IntPtr.Zero)
                return null;
            var image = Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (icons[0] != IntPtr.Zero) DestroyIcon(icons[0]);
        }
    }

    /// <summary>The game's Steam desktop icon (cached after the first download), or null if it has none or can't be fetched.</summary>
    public static async Task<ImageSource?> FromSteamAsync(GameInfo game)
    {
        if (game.SteamAppId <= 0 || game.SteamClientIcon is not { } hash || !IconHash().IsMatch(hash))
            return null;

        var cache = Path.Combine(CacheFolder, $"{game.SteamAppId}-{hash}.ico");
        try
        {
            if (File.Exists(cache) && Decode(await File.ReadAllBytesAsync(cache)) is { } cached)
                return cached;

            var url = $"https://cdn.cloudflare.steamstatic.com/steamcommunity/public/images/apps/{game.SteamAppId}/{hash}.ico";
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxIconBytes) return null;
            var bytes = await response.Content.ReadAsByteArrayAsync();
            if (bytes.Length > MaxIconBytes || Decode(bytes) is not { } icon) return null;

            Directory.CreateDirectory(CacheFolder);
            await File.WriteAllBytesAsync(cache, bytes);
            return icon;
        }
        catch (Exception)
        {
            return null; // offline or not available: the badge letters are shown instead
        }
    }

    /// <summary>Picks the smallest frame that's still sharp at 64 px (or the largest there is).</summary>
    private static ImageSource? Decode(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frames = decoder.Frames.OrderBy(f => f.PixelWidth).ToList();
            var frame = frames.FirstOrDefault(f => f.PixelWidth >= 64) ?? frames.LastOrDefault();
            if (frame is null) return null;
            frame.Freeze();
            return frame;
        }
        catch (Exception)
        {
            return null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy,
        IntPtr[] icons, uint[] ids, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
