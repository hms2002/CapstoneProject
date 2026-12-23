# Blue portal arrival sorting

DungeonBossShortcutTravelRig and DungeonBossShortcutInstaller use Entity order 1 for all arrival sprites above the boss gate (0). DungeonReturnTravel asks PlayerPortalArrivalVisual2D to raise the player body to 2 for shortcut presentation and restore its prior order on completion, cancellation or disable. Start shortcut, yellow return rig and pivots unchanged.

Editor.csproj built with 400 warnings and no errors. Inspected renderer values and git diff --check. Unity PlayMode not run; visually verify overlapping gate, falling player and restored order after travel.
