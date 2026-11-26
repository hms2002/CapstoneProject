---
status: active
authority: structure-memory
category: editor-tool-structure
last_reviewed: 2026-05-17
---

# Level Design Editor Tool Structure

## Purpose

Map the editor-only level-design tool used to inspect and author corridor, battle-room, shortcut, door, chest, monster-spawn, and portal scene wiring.

This document is project memory only. Runtime contracts remain in `Docs/Architecture/` and `Docs/Contracts/`.

## Procedural installer and Demon King preview source map (2026-11-08)

- `ProceduralDungeonSceneInstaller.cs` retains menu entry points and scene/route orchestration. `.Rooms.cs`, `.HubUi.cs` and `.Validation.cs` group existing room generation, UI reference rebinding and verification helpers on the same static partial class.
- Interactive boss-theme installation, prototype installation and Hub UI synchronization check `SaveCurrentModifiedScenesIfUserWantsTo` before changing assets or opening another scene. Cancellation returns immediately; batch invocation retains the existing non-interactive policy. This guard does not make the multi-asset installer transactional.
- `DemonKingVisualTuningPreviewWindow.cs` retains window state/lifecycle and main UI. `.Patterns.cs` and `.Preview.cs` group pattern controls and preview rendering. `DemonKingPatternPreviewDefinition.cs` owns the existing preview model types; pattern matching uses concrete ability types.
- These source splits preserve menus, asset paths, serialized property names and cleanup ownership. They do not authorize running installation or validation menus as part of a code-only refactor.

## Current Structure

- `Assets/LeeJunMo/Script/Editor/LevelDesignEditorWindow.cs` owns the `Tools/Level Design/Level Design Editor` window and SceneView overlay.
- The tool works against active-scene or loaded-scene objects without introducing runtime scripts or serialized schema changes.
- It draws an editor grid, labels, link lines, selected-room bounds, and problem markers directly in `SceneView`.
- It groups workflows into Review, Link, Rooms, Place, and Options modes.
- SceneView marker dots are actionable buttons outside placement mode and room grid edit mode. In Place or room grid edit mode they render as visual markers only so placement and polygon edit clicks are not intercepted.
- Marker navigation falls back to Unity SceneView object picking, then resolves known parent level-design components.
- Validation scans existing runtime components:
  - `DoorObject`
  - `ShortcutBase`, `LeverShortcut`, `StatueShortcut`
  - `MonsterSpawnRoomGroup`, `MonsterRoomArea2D`, `MonsterSpawnContainer`
  - `TreasureChest`, `ChestMonsterKillLock`, `RoomDoorMonsterKillLock`
  - `ScenePortal`

## Authoring Flow

- Review mode reports duplicate/missing door IDs, missing shortcut targets, invalid shortcut-door type combinations, room/spawn/chest lock gaps, door kill-lock gaps, and portal ID/config issues.
- Link mode supports click-and-click Shortcut to Door wiring through `SerializedObject` and `Undo`.
- Marker linking is the expected fast path: click a Shortcut marker, then click a Door marker to wire `ShortcutBase.targetDoor`.
- Chest/Monster marker linking is supported in both directions:
  - `ChestMonsterKillLock` marker then `MonsterSpawnContainer` marker assigns `MonsterSpawnContainer.linkedChestKillLock`.
  - `MonsterSpawnContainer` marker then `ChestMonsterKillLock` marker assigns the same field.
- Room/Door marker linking is supported in both directions:
  - `MonsterSpawnRoomGroup` marker then `DoorObject` marker creates or updates `RoomDoorMonsterKillLock`.
  - `DoorObject` marker then `MonsterSpawnRoomGroup` marker resolves the same lock wiring.
- Completed marker links must clear all pending link-source fields. `Esc` also cancels the active link from both the editor window and SceneView.
- If the click lands on the rendered object instead of the marker, the same navigation path is attempted through `HandleUtility.PickGameObject`.
- Rooms mode can create rectangle battle rooms with `BoxCollider2D` or grid-snapped polygon battle rooms with `PolygonCollider2D`. Both shapes use `MonsterRoomArea2D.areaCollider`, `MonsterSpawnRoomGroup`, and `RoomEncounterEntryTrigger2D`, so existing room membership and auto-linking continue through `Collider2D.OverlapPoint`.
- Rooms mode can edit the selected room grid in SceneView:
  - `BoxCollider2D` rooms resize from grid-snapped corner handles.
  - `PolygonCollider2D` rooms move vertices from grid-snapped handles, insert vertices from edge midpoint handles or by clicking directly near a polygon edge, and select vertices for targeted Delete/Backspace deletion.
  - A rectangle room can be converted to a polygon collider when irregular shape editing is needed.
- Place mode uses an object placement palette for Door, Lever, Statue, Chest, KillLock Chest, Portal, and Monster Spawn.
- Object palette cards can be clicked to select a placement type or dragged into SceneView to place through the same Undo-backed placement path.
- Door placement has an Auto/Horizontal/Vertical orientation control. Auto snaps to nearby Wall tilemap cell centers when possible and chooses horizontal or vertical rotation from neighboring Wall tiles or Wall collider probes.
- The monster palette is grouped by prefab folder with foldouts.
- Options mode edits selected door, shortcut, statue, spawn, room-door lock, chest lock, and portal serialized fields from one panel.
- The top context panel mirrors the selected marker/object and exposes common next actions without requiring manual tab hunting.

## Key Ownership Rules

- Interactive Demon King lesson/Shadow boss dialogue authoring, corridor travel install/removal, normal-boss hub return installation, lobby staging installation and designer-feedback migration check `SaveCurrentModifiedScenesIfUserWantsTo` at the outer entry point before mutations. Batch mode keeps the existing non-interactive path. This protects cancellation before work; it does not roll back subsequent asset writes on arbitrary exceptions.
- The tool must remain editor-only under `Assets/LeeJunMo/Script/Editor/`.
- Scene changes must be explicit, Undo-backed, and use serialized APIs where possible.
- The tool may call existing editor sync helpers such as `DoorObject.EditorSyncConfigurationFromLinkedShortcuts()`.
- It must not rename serialized fields, add runtime managers, or change runtime ScriptableObject schemas.
- It should prefer active scene context and avoid mutating prefab assets unless a future task explicitly requests prefab editing.

## Extension Entry Points

- Add new validators through the Review-mode scan path before adding new placement behavior.
- Add new placement types by reusing the existing prefab field and `PlacePrefab`/Undo pattern.
- Add new palette placement types through the object placement palette item list and `CreatePlacementAt(...)`.
- Add new selected-object editors through Options mode with serialized property fields.
- Room shape creation should keep using the existing `MonsterRoomArea2D.areaCollider` contract so room lookup, chest lock linking, spawn linking, and door lock linking do not branch by collider type.
- Room shape editing should also mutate the collider referenced by `MonsterRoomArea2D.areaCollider` instead of adding parallel room state.
- Wall leak detection is intentionally not implemented yet; add it only if the tilemap/collider ownership model is clear enough to avoid noisy false positives.

## Known Pitfalls

- The generated Unity `.csproj` may not include new editor files until the Unity Editor refreshes project files. In that case, use direct source compilation/static checks and report that Unity import/compile was not observed.
- `ShortcutBase` components are often children of `DoorObject` hierarchies, so SceneView picking needs to prefer the current link target type after a link source is selected.
- Door kill-lock markers can overlap door markers. When a Shortcut link source is active, clicking a door-lock marker should resolve the lock's target Door and complete the link if possible.
- Door clicks now start a pending Door-to-Room link when no other link source is active; use the context panel's property action when the intent is only inspection.
- Spawn clicks now start a pending Spawn-to-ChestLock link when no chest link source is active; use the context panel's property action when the intent is only inspection.
- `DoorObject.GenerateID()` can repair duplicates, but changing existing door IDs may break saved shortcut data that references the old IDs.
- Room-based chest and door kill-lock linking is inferred from room bounds, so designers still need to inspect final scene wiring.
- Polygon rooms are single-path `PolygonCollider2D` shapes. Multi-path rooms, holes, and separated islands are not represented by the current tool.
- Polygon vertex deletion is still validated after removal; if the remaining ordered path would self-intersect, the delete is rejected and the selected vertex remains selected.
- Rectangle room grid editing assumes an unrotated room transform. Convert or recreate unusual room colliders rather than silently rewriting rotated collider geometry.
- Door Wall auto-orientation is heuristic and depends on nearby objects being authored as Wall tilemaps/colliders on the `Wall` layer or with Wall in the tilemap name. Ambiguous corners should use the manual horizontal/vertical override.

## Promotion Candidate

Not yet a promotion candidate. Keep this as StructureMemory until the workflow stabilizes through real scene-authoring use.
