#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace QoLBar;

public enum PluginShortcutState { NotInstalled, Disabled, NoWindow, Ready }

// Kept free of Dalamud types so it can be tested outside the game
public static class PluginShortcutLogic
{
    public static PluginShortcutState GetState(bool installed, bool loaded, bool hasMainUi, bool hasConfigUi)
    {
        if (!installed) return PluginShortcutState.NotInstalled;
        if (!loaded) return PluginShortcutState.Disabled;
        return hasMainUi || hasConfigUi ? PluginShortcutState.Ready : PluginShortcutState.NoWindow;
    }

    // Dalamud can list a dev copy and a repo copy of the same plugin (dev first), and only one of them can be loaded
    public static T? PickInstance<T>(IEnumerable<T> sameName, Func<T, bool> isLoaded) where T : class
        => sameName.OrderByDescending(isLoaded).FirstOrDefault();

    // Guesses which plugin a command button opens, from the first word of its first line. Tries an exact name,
    // then a name prefix, then a name containing the word; a level matching several plugins gives no guess.
    public static string? GuessPlugin(string command, IReadOnlyList<(string InternalName, string Name)> plugins)
    {
        if (string.IsNullOrEmpty(command)) return null;

        var firstLine = command.Split('\n')[0].Trim();
        if (!firstLine.StartsWith('/')) return null;

        var word = Normalize(firstLine.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0]);
        if (word.Length == 0) return null;

        var names = plugins.Select(p => (p.InternalName, Internal: Normalize(p.InternalName), Display: Normalize(p.Name))).ToList();
        var levels = new Func<string, bool>[] { n => n == word, n => n.StartsWith(word, StringComparison.Ordinal), n => n.Contains(word, StringComparison.Ordinal) };
        foreach (var matches in levels)
        {
            var found = names.Where(p => matches(p.Internal) || matches(p.Display)).Select(p => p.InternalName).Distinct().ToList();
            if (found.Count == 1) return found[0];
            if (found.Count > 1) return null;
        }

        return null;
    }

    private static string Normalize(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
