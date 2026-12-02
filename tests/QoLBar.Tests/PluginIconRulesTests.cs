using QoLBar;

namespace QoLBar.Tests;

public class PluginIconRulesTests
{
    [Theory] [InlineData("Penumbra", true)] [InlineData("SimpleTweaksPlugin", true)] [InlineData("../x", false)]
    [InlineData("a/b", false)] [InlineData("..", false)] [InlineData("", false)]
    public void IsSafeFileName(string name, bool ok) => Assert.Equal(ok, PluginIconRules.IsSafeFileName(name));

    [Theory] [InlineData("https://raw.githubusercontent.com/x/icon.png", true)] [InlineData("http://example.com/i.png", false)]
    [InlineData("file:///C:/x.png", false)] [InlineData("icon.png", false)] [InlineData(null, false)]
    public void IsAllowedUrl(string? url, bool ok) => Assert.Equal(ok, PluginIconRules.IsAllowedUrl(url));

    [Fact]
    public void CheckCacheReadsTheFolder()
    {
        var folder = Directory.CreateTempSubdirectory("qolbar-icons-").FullName;
        try
        {
            Assert.Equal(true, PluginIconRules.CheckCache(folder, "Penumbra", "https://a/i.png"));
            File.WriteAllBytes(Path.Combine(folder, "Penumbra.png"), [1]);
            File.WriteAllText(Path.Combine(folder, "Penumbra.url"), "https://a/i.png");
            Assert.Equal(false, PluginIconRules.CheckCache(folder, "Penumbra", "https://a/i.png"));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void CheckCacheNeverThrows()
    {
        // It runs on the draw thread, where an exception would replace QoLBar's whole UI with an error window
        var folder = Directory.CreateTempSubdirectory("qolbar-icons-").FullName;
        try
        {
            var urlFile = Path.Combine(folder, "Penumbra.url");
            File.WriteAllText(urlFile, "https://a/i.png");
            using (new FileStream(urlFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Null(PluginIconRules.CheckCache(folder, "Penumbra", "https://a/i.png"));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory] [InlineData(null, "https://a/i.png", false, true)] [InlineData("https://a/i.png", "https://a/i.png", true, false)]
    [InlineData("https://a/old.png", "https://a/i.png", true, true)] [InlineData("https://a/i.png", "https://a/i.png", false, true)]
    public void NeedsDownload(string? cached, string current, bool exists, bool expected)
        => Assert.Equal(expected, PluginIconRules.NeedsDownload(cached, current, exists));
}
