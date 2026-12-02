#nullable enable
using System;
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
}
