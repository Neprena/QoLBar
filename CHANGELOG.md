# Changelog

## 3.1.0.0
- New "Plugin" button type: a click opens another plugin's main window, Ctrl + click its settings. Leave the name empty to show the plugin's icon.
- Switching a command button such as `/penumbra` to the Plugin type preselects the matching plugin.
- A Plugin button whose plugin is disabled or uninstalled stays on its bar, dimmed, and its tooltip says why.
- New "Level" conditions: level greater than or equal to, and level lower than (upstream pull request #95).
- Hotkeys are cached per bar instead of being collected every frame (upstream pull request #85).

## 3.0.0.0
- Fixes loading after patch 7.58 hotfix 1: the macro line count signature no longer depends on CPU registers.
- Sending commands and running macros now go through FFXIVClientStructs, which Dalamud updates with each game patch.
- Secondary features (macros over 15 lines, /performance, chat message detection) no longer stop the plugin from loading when the game changes: only the affected feature is disabled.
- First release of the Neprena fork, installable from its own Dalamud repository.
