#nullable enable
using System;
using Dalamud.Bindings.ImGui;

namespace QoLBar;

// Labels, tooltips and the editor field of Plugin buttons
public static class PluginShortcutUI
{
    private static string filter = string.Empty;

    // A Plugin button without a visible name (a "##tooltip" alone counts as no name) shows the plugin's name or icon
    public static bool ShowsPlugin(ShCfg sh)
        => sh.Type == ShCfg.ShortcutType.Plugin && sh.Name.Split("##", 2)[0].Length == 0;

    public static string GetLabel(ShCfg sh)
    {
        if (PluginShortcuts.Find(sh.PluginInternalName) is { } plugin) return plugin.Name;
        return string.IsNullOrEmpty(sh.PluginInternalName) ? "(no plugin)" : sh.PluginInternalName;
    }

    public static string GetTooltip(ShCfg sh)
    {
        var label = GetLabel(sh);
        return PluginShortcuts.GetState(sh.PluginInternalName) switch
        {
            PluginShortcutState.NotInstalled => $"{label}\nPlugin not installed",
            PluginShortcutState.Disabled => $"{label}\nPlugin disabled",
            PluginShortcutState.NoWindow => $"{label}\nThis plugin has no window",
            _ => PluginShortcuts.Find(sh.PluginInternalName)?.HasConfigUi == true ? $"{label}\nCtrl + click: plugin settings" : label
        };
    }

    public static bool IsDimmed(ShCfg sh) => PluginShortcuts.GetState(sh.PluginInternalName) != PluginShortcutState.Ready;

    public static void DrawPluginPicker(ShCfg sh, bool editing)
    {
        var current = PluginShortcuts.Find(sh.PluginInternalName);
        var preview = current != null ? FormatEntry(current) : sh.PluginInternalName;
        if (ImGui.BeginCombo("Plugin##PluginPicker", preview))
        {
            if (ImGui.IsWindowAppearing())
            {
                PluginShortcuts.Refresh();
                filter = string.Empty;
                ImGui.SetKeyboardFocusHere();
            }

            ImGui.InputTextWithHint("##PluginFilter", "Filter", ref filter, 64);

            foreach (var plugin in PluginShortcuts.Plugins)
            {
                var label = FormatEntry(plugin);
                if (filter.Length > 0 && !label.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
                if (!ImGui.Selectable(label, plugin.InternalName == sh.PluginInternalName)) continue;

                sh.PluginInternalName = plugin.InternalName;
                if (editing)
                    QoLBar.Config.Save();
            }

            ImGui.EndCombo();
        }
        ImGuiEx.SetItemTooltip("Leave the name empty to show the plugin icon.");
    }

    private static string FormatEntry(PluginEntry plugin)
        => $"{plugin.Name} ({plugin.InternalName})" + (plugin.IsLoaded ? string.Empty : " [disabled]");
}
