# Grand Hall and boss-entry health restoration

- Created: 2026-11-06. Author: `nadoman354`, confirmed with `gh api user --jq .login` in this session.
- Mode: Implementation, explicitly approved by the user after source investigation. No matching ActiveTask; the current prompt defines this slice.
- Required behavior: restore permanent-upgrade and relic maximum-health bonuses first, then preserve the absolute health missing before travel. Base 6 + permanent 2 + relic 3, current 8 means return at 8/11.

## Cause and boundary

The source exposes two clamping paths: current-health restoration can precede permanent-upgrade application, and replacing an existing maximum modifier removes it before adding it back. Removal immediately clamps linked current health; increasing the maximum afterward cannot recover that value. This explains the reported shape, but a native runtime reproduction was not executed.

Normal Boss exits preserve player state and return to `GrandHall.BossClear` without ending the run or requesting full healing. The initial implementation applied the requested deficit policy only when restoring a player in `Grand Hall` during an active run; the approved boss-entry extension is recorded below. It uses existing max/current snapshots and the player's authored maximum links (the player prefab currently links Health to MaxHealth). Scene/connection assets and save schemas stay unchanged.

## Changed files and reasons

- [PlayerHealthRestoreUtility.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerHealthRestoreUtility.cs): prepares permanent player effects for a Grand Hall return; after equipment restoration calculates `missing = max(0, savedMax.currentValue - savedHealth.currentValue)` and sets current health to `liveMax - missing` through the existing clamped setter. No intermediate, already-clamped current value participates in this calculation.
- [PlayerSceneRestoreBootstrapper.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerSceneRestoreBootstrapper.cs): prepares permanent effects before invoking the existing runtime restore coordinator; readiness failure uses its existing retry loop.
- [PlayerSceneRestoreConfirmationService.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerSceneRestoreConfirmationService.cs): after next-frame equipment confirmation, ensures permanent effects are ready and applies the saved health deficit before consuming pending state. Missing required snapshots/readiness do not silently consume the state.
- [UpgradeManager.cs](../../Assets/_Project/Runtime/Features/Progression/Upgrades/UpgradeManager.cs): exposes an internal restore-specific entry point for an explicit player.
- [UpgradeRuntimeEffectService.cs](../../Assets/_Project/Runtime/Features/Progression/Upgrades/UpgradeRuntimeEffectService.cs): routes that entry point through existing purchased-effect application and per-player deduplication, after profile/catalog readiness. It does not invoke purchase, run-start or Hub-target effects. Existing handling of unknown/retired purchased IDs remains unchanged.
- [PlayerAttributeUpgradeEffectSO.cs](../../Assets/_Project/Runtime/Features/Progression/Upgrades/Effects/PlayerAttributeUpgradeEffectSO.cs): preserves linked current health around permanent modifier reapplication, preventing temporary removal from leaving a reduced current value. Purchase compensation/healing is unchanged; reapply never grants the purchase bonus again.
- [SceneRuntimeSaveStructure.md](../StructureMemory/ScriptSystems/SceneRuntimeSaveStructure.md): records the restore ordering, ownership, snapshot calculation and remove/add pitfall.
- [DecisionLog.md](../DecisionLog.md): records the user's absolute-missing-health rule and Grand Hall scope.
- [ErrorLog.md](../ErrorLog.md): records both source-supported clamp mechanisms and the runtime verification limit.
- This SessionLog records implementation, validation and remaining acceptance work. Earlier HeavySlash edits and unrelated dirty scene/font/settings/assets were left intact.

## Verification

- Source/reference/diff inspection covered departure snapshot capture, base-versus-derived attributes, synchronous relic modifier restoration, next-frame confirmation, repeat upgrade reapplication, readiness retries and pending-state consumption. The saved maximum is used only to compute missing health, never as a new base/modifier that would double-count bonuses.
- Source arithmetic review: saved 11/11 returns at 11/11; saved 8/11 returns at 8/11; saved 4/11 returns at 4/11 when the reconstructed maximum remains 11. If the reconstructed maximum changes, the same absolute deficit is subtracted and the existing setter applies its valid range. These are inspected cases, not executed tests.
- All six changed C# files already appear in `Gameplay.csproj` and share the Gameplay assembly; no namespace, assembly reference, serialized field/schema, prefab, scene, GUID, Animator or new component/service owner was added. Existing restoration hooks and lifecycle owners remain in place.
- Visual Studio 18 MSBuild `Gameplay.csproj /t:Build /p:Configuration=Debug /p:BuildProjectReferences=false` completed with exit 0. Output: `Library/CodexGrandHallHealthRestore20261106/console.log`. Dependencies used existing build outputs; existing obsolete-API/unused-field warnings remain.
- Scoped whitespace/diff review and Markdown link/path checks passed. The unrelated whole-tree `ProtoTypeHub.unity` whitespace issue was not changed.
- Automated tests, Unity Editor import/compilation, Play Mode and a Player build were not executed. MSBuild establishes source compilation, not actual scene-transition acceptance.

## Remaining manual acceptance

1. With permanent max-health upgrades only, return after boss completion both at full health and with damage; the maximum and missing amount should remain unchanged.
2. Repeat with relic max-health bonuses only, then with both permanent and relic bonuses. Include current health above the base maximum and below it (e.g. 8/11 and 4/11).
3. Repeat Grand Hall/corridor/boss travel to confirm bonuses do not accumulate and repeated upgrade application does not grant healing or cut health.
4. Confirm ordinary Hub entry/death return still uses its existing healing policy. Missing profile/catalog or malformed required snapshots retain pending restoration and are subject to the existing retry timeout.

## 2026-11-06 follow-up — boss entry

- Scope: the user explicitly approved the same maximum-first, absolute-missing-health policy for boss-room entry after a read-only investigation. Current entrances for Shadow, Dragon, Slime Queen and Demon King preserve player state without requesting healing. Their shared restore path previously skipped the Grand Hall-only preparation and final correction; existing logs show travel/restore completion but do not establish the exact pre/post maximum/current health.
- [PlayerHealthRestoreUtility.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerHealthRestoreUtility.cs): renamed the internal helper entry points to `TryPrepareHealthDeficitRestore` and `TryRestoreHealthDeficit`. Expanded their shared eligibility predicate from Grand Hall to boss-entry transitions during an active run. The pending destination must match the player's scene; `ScenePortal` supplies `CorridorToBoss`, and data-driven `SceneConnection` supplies the authored `Boss.*` arrival ID. The existing snapshot calculation, upgrade readiness, retry behavior and clamped setter are reused unchanged.
- [PlayerSceneRestoreBootstrapper.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerSceneRestoreBootstrapper.cs): calls the renamed preparation method before GAS/relic restoration so boss entries also have permanent modifiers ready.
- [PlayerSceneRestoreConfirmationService.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerSceneRestoreConfirmationService.cs): calls the renamed helpers after equipment restoration and before pending-player-state consumption, preserving the same departure deficit in boss rooms.
- No additional upgrade code, serialized fields, scene/prefab assets, save formats, assembly references or Unity lifecycle methods changed in this follow-up. Existing route APIs do not reliably identify every current boss entrance: the Demon King connection has no route context, so the gate uses actual transition metadata instead. Other corridor transitions, Hub policies, inactive runs and direct Editor starts without pending snapshots retain their existing behavior.
- Source/reference review checked all four current boss connection assets, the legacy portal context producer, destination-scene matching, the lifetime of pending transition data through next-frame confirmation, stale-context exclusion and every renamed call site. The three C# files already appear in `Gameplay.csproj` and remain in Gameplay. Source arithmetic still yields 11/11, 8/11 and 4/11 respectively for those departure values and a reconstructed maximum of 11; no test was executed for these cases.
- Visual Studio 18 MSBuild `Gameplay.csproj /t:Build /p:Configuration=Debug /p:BuildProjectReferences=false` passed with exit 0. Output: `Library/CodexBossEntryHealthRestore20261106/console.log`. Dependencies used existing outputs; unrelated obsolete-API/unused-field warnings remain, with no diagnostic naming the three changed files. Scoped diff/whitespace and updated Markdown link/path checks passed.
- Automated tests, Unity Editor import/compilation, actual Play Mode transitions and a Player build were not executed. Manual acceptance remains: enter each of the four boss rooms with permanent upgrades only, relic bonuses only, and both; verify full/injured cases including current health above the base maximum; repeat the loop without bonus accumulation or unintended healing. If a future boss path uses different transition semantics or endpoint IDs, review this eligibility predicate alongside that path.
- Documentation: updated the existing StructureMemory flow/pitfall, appended the boss-entry decision and ErrorLog follow-up, and kept this continuation in the same author/task SessionLog. Existing unrelated worktree changes were preserved.

## Doc Impact Check

- Updated: SessionLog, StructureMemory, DecisionLog, ErrorLog.
- No new RefactorBacklog or Architecture/Contracts promotion candidate is needed for this local restore policy.
- No Presentation HTML stale candidate was identified; presentation pages contain general flow ownership rather than this health calculation and were not modified.
