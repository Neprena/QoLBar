# Changelog

## 3.0.0.0
- Fixes loading after patch 7.58 hotfix 1: the macro line count signature no longer depends on CPU registers.
- Sending commands and running macros now go through FFXIVClientStructs, which Dalamud updates with each game patch.
- Secondary features (macros over 15 lines, /performance, chat message detection) no longer stop the plugin from loading when the game changes: only the affected feature is disabled.
- First release of the Neprena fork, installable from its own Dalamud repository.
