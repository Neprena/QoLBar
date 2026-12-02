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

    [Theory] [InlineData(null, "https://a/i.png", false, true)] [InlineData("https://a/i.png", "https://a/i.png", true, false)]
    [InlineData("https://a/old.png", "https://a/i.png", true, true)] [InlineData("https://a/i.png", "https://a/i.png", false, true)]
    public void NeedsDownload(string? cached, string current, bool exists, bool expected)
        => Assert.Equal(expected, PluginIconRules.NeedsDownload(cached, current, exists));
}
