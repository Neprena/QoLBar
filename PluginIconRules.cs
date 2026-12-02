#nullable enable
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace QoLBar;

// Safety rules for plugin icons downloaded from URLs found in other plugins' manifests.
// Kept free of Dalamud types so they can be tested outside the game.
public static class PluginIconRules
{
    public const int MaxBytes = 1_048_576;

    private static readonly Regex SafeFileName = new(@"^[A-Za-z0-9_.-]{1,100}$", RegexOptions.CultureInvariant);

    // The internal name becomes a file name in QoLBar's config folder, so it must not be able to leave it
    public static bool IsSafeFileName(string internalName)
        => internalName is not ("." or "..") && SafeFileName.IsMatch(internalName);

    public static bool IsAllowedUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    public static bool NeedsDownload(string? cachedUrl, string currentUrl, bool fileExists)
        => !fileExists || cachedUrl != currentUrl;

    // Whether the icon cached in folder must be downloaded, or null when the cache cannot be read.
    // Never throws: it runs on the draw thread, where an exception would replace QoLBar's whole UI with an error window.
    public static bool? CheckCache(string folder, string internalName, string currentUrl)
    {
        try
        {
            var urlFile = Path.Combine(folder, internalName + ".url");
            var cachedUrl = File.Exists(urlFile) ? File.ReadAllText(urlFile).Trim() : null;
            return NeedsDownload(cachedUrl, currentUrl, File.Exists(Path.Combine(folder, internalName + ".png")));
        }
        catch (Exception)
        {
            return null;
        }
    }
}
