# Boss shortcut prompt

- DungeonReturnPortal selects a distinct GameText key for the blue shortcut. DungeonBossShortcut.prefab and DungeonBossShortcutInstaller set the flag and Korean fallback. Added the shared entry and five locale strings; updated DungeonReturnPortalPlayModeTests to compare the localized prompt.
- Editor and ProceduralPlayModeTests projects compiled with warnings, no errors. Checked locale IDs and git diff --check. No Unity play test executed.
- Travel gates unchanged. A landing point valid at generation may be blocked when checked with the player's actual clearance.
