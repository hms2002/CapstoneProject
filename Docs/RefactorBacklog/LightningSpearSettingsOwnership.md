---
status: partially-refactored
authority: refactor-backlog
category: refactor-item
last_reviewed: 2026-11-08
---

# Lightning Spear Settings Ownership

## Current problem and why it exists

LightningSpearLoadout retains serialized settings also present in Skill1Data/Skill2Data. Older or incomplete assets use the Loadout fallback. `LightningSpearSettings` now centralizes the existing lookup precedence, but the serialized sources remain distinct for compatibility.

## Target shape

After an explicitly approved asset migration, skill data should own skill tuning and Loadout should own ability/strategy references. Preserve separate placement clearance and rush-collision values unless a gameplay change explicitly makes them equal.

## Risks

- The placement planner currently reads Loadout.MarkRushBodyRadius, while actual rush collision prefers Skill1Data.MarkRushBodyRadius. Repointing both to one property can change valid landing positions.
- Reference-valued settings use per-field null fallback; scalar settings prefer the data object whenever it exists. Removing fallback before converting all assets changes behavior.
- Serialized fields and ScriptableObject schemas are not removed in this source-only pass.

## Refactor trigger

An approved Lightning Spear tuning/schema migration with an asset inventory, preserved effective values, and manual mark-placement/rush checks. Further source-only cleanup alone is not a reason to remove fallback data.

## Related documents

- [Weapon and GAS structure](../StructureMemory/ScriptSystems/WeaponAndGASStructure.md)
- [Gameplay ability and weapon architecture](../Architecture/GameplayAbilityWeaponArchitecture.md)
- [Session log](../SessionLogs/2026-11-08-nadoman354-save-travel-failure-protection.md)

## Status

partially-refactored — shared lookup implemented; authored data migration deferred.
