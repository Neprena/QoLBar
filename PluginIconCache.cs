#nullable enable
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.Textures.TextureWraps;

namespace QoLBar;

// Icons of other plugins, downloaded once from their manifest's IconUrl into QoLBar's config folder
public static class PluginIconCache
{
    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly CancellationTokenSource cancel = new();

    // Plugins whose icon file is known to match their current IconUrl (internal name → URL)
    private static readonly ConcurrentDictionary<string, string> ready = new();
    // Plugins whose download already started this session, successful or not: never more than one try each
    private static readonly ConcurrentDictionary<string, byte> attempted = new();

    private static string Folder => Path.Combine(DalamudApi.PluginInterface.ConfigDirectory.FullName, "pluginIcons");

    // Null while the icon is not ready, and for good this session if it cannot be downloaded
    public static IDalamudTextureWrap? Get(PluginEntry plugin)
    {
        var name = plugin.InternalName;
        if (!PluginIconRules.IsSafeFileName(name) || !PluginIconRules.IsAllowedUrl(plugin.IconUrl)) return null;

        var png = Path.Combine(Folder, name + ".png");
        if (!ready.TryGetValue(name, out var readyUrl) || readyUrl != plugin.IconUrl)
        {
            // Checked once per URL rather than every frame
            if (attempted.ContainsKey(name)) return null;

            var urlFile = Path.Combine(Folder, name + ".url");
            var cachedUrl = File.Exists(urlFile) ? File.ReadAllText(urlFile).Trim() : null;
            if (PluginIconRules.NeedsDownload(cachedUrl, plugin.IconUrl, File.Exists(png)))
            {
                if (attempted.TryAdd(name, 0))
                    _ = Task.Run(() => DownloadAsync(name, plugin.IconUrl, png, urlFile, cancel.Token));
                return null;
            }

            ready[name] = plugin.IconUrl;
        }

        // The texture provider owns the wrap: it must not be disposed here
        return DalamudApi.TextureProvider.GetFromFileAbsolute(png).GetWrapOrDefault();
    }

    private static async Task DownloadAsync(string name, string url, string png, string urlFile, CancellationToken token)
    {
        var tmp = png + ".tmp";
        try
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > PluginIconRules.MaxBytes)
                throw new InvalidDataException($"icon larger than {PluginIconRules.MaxBytes} bytes");

            // The announced length can be missing or wrong, so the limit is enforced while reading
            await using var body = await response.Content.ReadAsStreamAsync(token);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await body.ReadAsync(chunk, token)) > 0)
            {
                if (buffer.Length + read > PluginIconRules.MaxBytes)
                    throw new InvalidDataException($"icon larger than {PluginIconRules.MaxBytes} bytes");
                buffer.Write(chunk, 0, read);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(png)!);
            await File.WriteAllBytesAsync(tmp, buffer.ToArray(), token);
            File.Move(tmp, png, true);
            await File.WriteAllTextAsync(urlFile, url, token);
            ready[name] = url;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception e)
        {
            DalamudApi.LogWarning($"Failed to download the icon of {name} from {url}: {e.Message}");
        }
        finally
        {
            try { File.Delete(tmp); } catch { /* best effort */ }
        }
    }

    public static void Dispose()
    {
        cancel.Cancel();
        http.Dispose();
    }
}
