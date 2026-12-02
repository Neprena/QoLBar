#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin;

namespace QoLBar;

public sealed record PluginEntry(string InternalName, string Name, bool IsLoaded, bool HasMainUi, bool HasConfigUi, string IconUrl);

// Installed plugins as seen by Plugin buttons. The list is rebuilt when plugins change, never every frame.
public static class PluginShortcuts
{
    // Replaced as a whole so the draw thread always reads a complete list, even if Dalamud reports a change from another thread
    private static IReadOnlyList<PluginEntry> plugins = Array.Empty<PluginEntry>();

    public static IReadOnlyList<PluginEntry> Plugins => plugins;

    public static void Initialize()
    {
        Refresh();
        DalamudApi.PluginInterface.ActivePluginsChanged += OnActivePluginsChanged;
    }

    public static void Dispose()
    {
        DalamudApi.PluginInterface.ActivePluginsChanged -= OnActivePluginsChanged;
        plugins = Array.Empty<PluginEntry>();
    }

    private static void OnActivePluginsChanged(IActivePluginsChangedEventArgs args) => Refresh();

    public static void Refresh()
    {
        try
        {
            plugins = DalamudApi.PluginInterface.InstalledPlugins
                .Select(p => new PluginEntry(p.InternalName, p.Name, p.IsLoaded, p.HasMainUi, p.HasConfigUi, p.Manifest.IconUrl ?? string.Empty))
                .OrderByDescending(p => p.IsLoaded)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception e)
        {
            DalamudApi.LogError("Failed to list installed plugins", e);
        }
    }

    public static PluginEntry? Find(string internalName) => plugins.FirstOrDefault(p => p.InternalName == internalName);

    public static PluginShortcutState GetState(string internalName)
    {
        var entry = Find(internalName);
        return PluginShortcutLogic.GetState(entry != null, entry?.IsLoaded ?? false, entry?.HasMainUi ?? false, entry?.HasConfigUi ?? false);
    }

    public static void Open(string internalName, bool config)
    {
        // Read again from Dalamud: the cached entry may be a few frames old and cannot open anything
        var plugin = PluginShortcutLogic.PickInstance(DalamudApi.PluginInterface.InstalledPlugins.Where(p => p.InternalName == internalName), p => p.IsLoaded);
        var name = plugin?.Name ?? Find(internalName)?.Name ?? internalName;

        if (plugin is not { IsLoaded: true })
        {
            QoLBar.PrintError($"{name} is not loaded.");
            return;
        }

        if (!plugin.HasMainUi && !plugin.HasConfigUi)
        {
            QoLBar.PrintError($"{name} has no window.");
            return;
        }

        try
        {
            if (config ? plugin.HasConfigUi : !plugin.HasMainUi)
                plugin.OpenConfigUi();
            else
                plugin.OpenMainUi();
        }
        catch (InvalidOperationException)
        {
            QoLBar.PrintError($"{name} has no window.");
        }
        catch (Exception e)
        {
            // An exception from the other plugin must not escape into QoLBar's own drawing
            QoLBar.PrintError($"{name} failed to open its window.");
            DalamudApi.LogError($"Failed to open {name}", e);
        }
    }
}
