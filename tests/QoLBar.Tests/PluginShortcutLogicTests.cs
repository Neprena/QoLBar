using QoLBar;

namespace QoLBar.Tests;

public class PluginShortcutLogicTests
{
    static readonly (string, string)[] Plugins = [("Weatherman", "Weatherman"), ("AutoDuty", "AutoDuty"),
        ("Penumbra", "Penumbra"), ("CustomizePlus", "Customize+"), ("SimpleHeels", "Simple Heels"),
        ("SimpleTweaksPlugin", "Simple Tweaks"), ("ChatTwo", "Chat 2"), ("ChatProximity", "Chat Proximity")];

    [Theory]
    [InlineData("/penumbra", "Penumbra")]              // exact InternalName
    [InlineData("/AutoDuty", "AutoDuty")]              // case is ignored
    [InlineData("/customize", "CustomizePlus")]        // normalised name "customize"
    [InlineData("/heels", "SimpleHeels")]              // contains
    [InlineData("/tweaks", "SimpleTweaksPlugin")]      // contains
    [InlineData("/penumbra toggle\n/e x", "Penumbra")] // first word of the first line
    [InlineData("/chat", null)]                        // ambiguous: ChatTwo and ChatProximity
    [InlineData("/select", null)]                      // no plugin
    [InlineData("penumbra", null)]                     // not a command
    [InlineData("", null)]
    public void GuessPlugin(string command, string? expected) => Assert.Equal(expected, PluginShortcutLogic.GuessPlugin(command, Plugins));

    [Theory]
    [InlineData(false, false, false, false, PluginShortcutState.NotInstalled)]
    [InlineData(true, false, true, true, PluginShortcutState.Disabled)]
    [InlineData(true, true, false, false, PluginShortcutState.NoWindow)]
    [InlineData(true, true, false, true, PluginShortcutState.Ready)]
    [InlineData(true, true, true, false, PluginShortcutState.Ready)]
    public void GetState(bool installed, bool loaded, bool main, bool config, PluginShortcutState expected)
        => Assert.Equal(expected, PluginShortcutLogic.GetState(installed, loaded, main, config));
}
