# Run health restoration

- Preserve linked HP across RunLevelRewards rebuilds to avoid temporary max HP clamps. Extend deficit restoration to active-run destinations except Hub and Title. Exclude synchronous player restoration from Steel Training and Future Level Full Restore damage tracking.
- See [scene runtime save structure](../StructureMemory/ScriptSystems/SceneRuntimeSaveStructure.md). No save schema changes.
- ProceduralPlayModeTests compiled. Unity PlayMode LevelRewardStatRuntimePlayModeTests: 23 passed, 0 failed after isolating temporary scene names between tests. Checked fresh player capture/restore in four empty named scenes, three HP deficits, twelve reward stats, and HP/soul heart tracking.
- Not tested through full authored scenes, live portals, or a standalone build. Equipment and upgrade combinations still need manual verification.
