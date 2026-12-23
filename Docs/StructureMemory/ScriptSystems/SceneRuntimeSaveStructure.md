---
status: active
authority: structure-memory
category: script-system-map
last_reviewed: 2026-11-08
---

# Scene Runtime Save Structure

## Purpose

Map scene/run transition, title-to-game bootstrap, player runtime capture/restore, save data, run timer, map, and shortcut scripts.

## Current Structure

- `GameDataRepository` distinguishes absent saves from unreadable saves. It reads the primary then `.bak`, retains the last backup after atomic replacement, and preserves that good backup when saving data recovered from a corrupt primary. An unreadable existing slot is never recreated automatically. `GameDataManager.LoadSlot` commits the active profile only after a successful load; initial/current-slot load failure blocks automatic saving until a successful load or explicit reset. Title launch and development scene initialization honor the failure result. Explicit slot deletion also removes backups. Custom save paths omit the Editor inspection mirror. See the [save/travel protection session](../../SessionLogs/2026-11-08-nadoman354-save-travel-failure-protection.md).
- `SceneConnectionTravelService` and legacy `ScenePortalTravelService` preflight the destination and defer run start/end plus pending transition publication until `LoadSceneAsync` returns an operation. Player capture remains before the fade to avoid persisting temporary input-block tags. Route context remains available for the existing preload sequence, with an internal `PortalRouteManager` restoration closure for failed loads. Failure restores pending player/transition data and route state; endpoints release reservations and restore player position/interaction, including portals without entrance animation. `SceneTransitionCoordinator` reserves its active flag before starting the coroutine so synchronous completion cannot leave a stale handle.
- Item unlock restoration after new affection content stays in `ItemManager`: once its item database is ready, initialization and unlock queries restore missing `UnlockItemAffectionEffect` weapon/relic IDs using committed profile affection and the current NPC reward data. Late NPC database adoption is handled by later query retries. It only adds to runtime sets; existing ready-source `GameDataManager.SaveData` collection owns persistence. Pending current-run gains still follow the normal reward/commit flow; no historical reward UI or unrelated effects are replayed. [Melta/Chloe scope](../../ActiveTasks/melta-chloe-tier-two-unlocks.md).
- `RunTimeLimitSystem.ResolveInitialLimitSeconds` reads committed profile affection for Demon King NPC 1005. At affection >=1 it adds a single 120 seconds to the authored initial time (current config 900 → 1020); both new-run initialization and inactive HUD preview share this calculation. The positive-remaining-time restoration branch remains unchanged. The extension does not alter current-run remaining time when affection is earned, and existing run-end commit/save ownership remains intact. No saved fields or timer config schema were added. See [patience reward scope](../../ActiveTasks/demon-king-patience-reward.md).

- Death/time-over return requests a one-shot destination-scoped fall through `PlayerHubSpawnPresentation2D.RequestDeathReturn` immediately before scene loading (game-over UI and no-UI fallback). PlayerSpawner's existing arrival call consumes it, independently of the tutorial intro gate. Death arrival does not emit the tutorial completion event. Requests reset on play initialization or a subsequent unrelated Single scene load; ordinary travel and victory do not request this presentation.

| Area | Count | Responsibility |
| --- | ---: | --- |
| Scene / Run Transition | 39 | Scene domain, player runtime capture/restore, portals, run progress, transition policies, route catalogs, title profile flow. |
| Save Data | 8 | Game/profile/run data managers, repositories, runtime state DTOs, merchant/shortcut progress. |
| Run Timer | 6 | Run timer HUD, timer policy/config, time limit system, time-over return flow. |
| Map / Shortcuts | 11 | Shortcut doors, construction site tilemap modules, door ID helpers, map gimmicks, legacy map interaction object. |

### Scene / Run Transition Breakdown

| Area | Count | Responsibility |
| --- | ---: | --- |
| Scene Transition / Fade | 11 | Scene transition services/policies, fade transition, scene domain/loader support, and transition flow helpers. |
| Player Runtime Snapshot / Restore | 10 | Player runtime state capture/restore, restore catalog/coordinator, spawn runtime policy, spawner, spawn point, and restore bootstrap. |
| Run Progress / Route | 7 | Run progress coordinator, portal route manager/catalog, route set plan, and route support data. |
| SceneManagement Other | 4 | Miscellaneous scene management helpers that do not yet justify a narrower responsibility area. |
| Title / Profile Entry | 3 | Title menu/controller and profile slot service flow. |
| Portal / Scene Entry Points | 3 | Scene portal and scene entry/exit point helpers. |
| Scene Runtime Services | 1 | Scene runtime service owner. |

### Save Data Breakdown

| Area | Count | Responsibility |
| --- | ---: | --- |
| Game Data Core | 4 | Game data model, manager, repository, and save coordinator. |
| Gameplay Data | 2 | Gameplay data model and manager. |
| Shortcut Progress | 1 | Shortcut progress service. |
| Merchant Runtime State | 1 | Merchant runtime state data. |

## Key Files

- `Assets/LeeJunMo/Script/SceneManagement/ScenePortalTravelService.cs`
- `Assets/LeeJunMo/Script/SceneManagement/SceneDomainCoordinator.cs`
- `Assets/LeeJunMo/Script/SceneManagement/TitleMenuController.cs`
- `Assets/LeeJunMo/Script/SceneManagement/TitleProfileSlotService.cs`
- `Assets/LeeJunMo/Script/SceneManagement/SceneTransitionCoordinator.cs`
- `Assets/LeeJunMo/Script/SceneManagement/PlayerSceneRestoreBootstrapper.cs`
- `Assets/LeeJunMo/Script/SceneManagement/PlayerRuntimeState.cs`
- `Assets/LeeJunMo/Script/SceneManagement/PlayerRuntimeRestoreCoordinator.cs`
- `Assets/LeeJunMo/Script/SceneManagement/RunProgressCoordinator.cs`
- `Assets/LeeJunMo/Script/SaveData/GamePlayDataManager.cs`
- `Assets/LeeJunMo/Script/SaveData/GameDataSaveCoordinator.cs`
- `Assets/LeeJunMo/Script/Map/Construction/ConstructionSiteTilemapModule.cs`

## Ownership And Lifecycle

- `GameDataRepository` uses legacy slot-zero migration/read/delete only when constructed without an explicit save path. A custom path stays isolated from the default legacy save and backup.
- `TimeScalePauseService.Release` applies a new scale only when it actually removes an owner, after cleaning dead owners. Repeated/non-owner release leaves the restored pre-pause scale intact.
- Title return commits popup cleanup and EndRun only from the scene-load-started callback, after native loading is accepted. Rejected or failed requests retain run state and report the existing travel warning. Quick-start resets its loading latch on rejection/failure and does not bypass a busy managed transition with direct loading.
- `ISceneTransitionHandle` exposes started/failed callbacks with explicit fade durations for terminal boss travel. `BossDefeatEndingSequence` waits for that result before reporting terminal completion; accepted loading commits EndRun, while failure releases its cinematic state. These callbacks do not provide rollback after native loading has already started.
- `SceneTransitionPlayback.TryLoadScene(scene, useTransition, onLoadStarted, onLoadFailed)` is the shared request path for death, time-over and game-over returns. The caller owns the run-end and arrival commands; the transition handle publishes the accepted native-load boundary. Busy/rejected requests do not fall through to a direct load. No-fade/no-service requests retain their direct load after destination validation. Rejection returns `false`; a later native-load failure invokes `onLoadFailed`.
- The coordinator logs callback exceptions and continues the accepted load through its existing fade/unlock completion. Callback side effects are not transactional. Game-over rejection/failure restores the authored return pose, info group and button; fallback death/time-over paths release their handling flags and show the existing travel warning without ending the run.

- Scene transition should coordinate route/portal flow without owning player runtime state semantics.
- Title/game scene bootstrap rules should follow `Docs/Architecture/SceneDomainBootstrapArchitecture.md`: `TitleScene` is the app entry scene and gameplay session boundary.
- `SceneDomainCoordinator` is the current app-scope/gameplay-scope bootstrap lifecycle owner. It owns singleton lifecycle, Unity scene-loaded subscription, and development direct-start orchestration, while helper files now own loaded-scene classification (`SceneDomainScenePolicy`), app-scope service ensure (`SceneDomainAppScopeServices`), gameplay session service ensure (`SceneDomainGameplaySessionScope`), title cleanup (`SceneDomainTitleCleanupScope`), and development direct-start constants/eligibility (`SceneDomainDevelopmentStartPolicy`). Core `EditorDirectSceneStartContext` records only the initial direct-Play Hub scene handle: Hub spawn/intro presentation reads it, and the coordinator clears it on every later scene load.
- `TitleMenuController` owns title-local menu flow and scene load request. `TitleProfileSlotService` resolves the launch request target and slot action: empty-slot `StartNewRun` uses `newProfileTargetSceneName` (`TutorialCorridor` by default), while existing/default launches use `targetSceneName`. `TitleProfileLaunchService` prepares the selected durable profile through `GameDataManager`.
- `UIManager.ReturnToTitleScreen()` remains the stack UI compatibility entry point for gameplay-to-title return. Same-file `TitleSceneNameResolver` and `TitleReturnService` now own title scene name resolution, UI prompt/popup cleanup handoff, run end, `SceneTransitionCoordinator` scene load request, and direct `SceneManager.LoadScene(...)` fallback.
- Player runtime capture/restore should follow `Docs/Architecture/RuntimeSaveArchitecture.md`.
- Save data managers/repositories own persistence; UI and scene objects should not become persistence owners.
- Run timer pause/complete behavior is progression-sensitive and should be coordinated through run progress/timer owners.
- Editor direct starts in non-Hub gameplay scenes use `SceneDomainDevelopmentRunTimerPolicy` to create the existing run-timer package (`RunTimeLimitSystem`, `DefaultStageTimerPolicy`, and `RunTimeOverReturnToHub`) only when no timer exists. The policy loads the canonical `RunTimeLimitConfig.asset` before the coordinator's development `StartRun()` call, tracks only the instance it created, and destroys that instance on Title-scene cleanup. Hub-authored and Hub-persistent timers remain authoritative when present.
- Treat `ScenePortalTravelService.TryTravel(...)` as the portal travel compatibility wrapper. It delegates to `ScenePortalTravelCoordinator`, while route resolution, run transition directive selection, transition policy resolution, and transition context construction sit in `ScenePortalTravelPlanner`. Travel execution sits in `ScenePortalTravelExecutor`, and player runtime capture/transition cleanup sits in `ScenePortalPlayerRuntimeCaptureService`.
- `ScenePortal` owns only the pre-travel entrance presentation: it can pull, shrink, and rotate the player before calling `TryTravel(...)`, then the existing travel service still owns route resolution, run state, transition context, and runtime capture. Temporary `PlayerCinematicProtection` and `GameFlowInputBlocker` locks are released before `TryTravel(...)` so presentation/UI block tags are not captured. Portal interaction must stay disabled while `SceneTransitionCoordinator` is already active, because the delayed post-presentation travel request will be rejected by the travel service.
- Keep shared `ScenePortal.prefab` semantic-neutral. Hub start portals own `HubToRunStart` plus `RunRouteCatalogSO` on their scene instance, while corridor/boss/battle-end portals can use `TransitionType.None` so `PortalRouteManager` resolves the effective route from the active run plan and portal scene.
- Grand Hall is an in-run route checkpoint, not the Hub domain. Its `HubToRunStart` portals start a run only when none is active; during an active run they replace the completed route context while preserving the player snapshot and skipping new-run transition policy. The three normal Boss exit connections return to the arrival-only `GrandHall.BossClear` endpoint with `RunAction.None`.
- Active-run player restoration outside the Hub and Title scenes preserves the departure health deficit. Before the existing coordinator restores GAS/equipment state, `PlayerSceneRestoreBootstrapper` calls `PlayerHealthRestoreUtility.TryPrepareHealthDeficitRestore`, which reapplies purchased player effects through `UpgradeManager`/`UpgradeRuntimeEffectService` using the existing per-player deduplication. Relic restore hooks then reconstruct their maximum-health modifiers. After registration callbacks, selected rewards and synchronous equipment hooks complete, `PlayerSceneRestoreConfirmationService` calls `TryRestoreHealthDeficit` to finalize linked health as `restored maximum - max(0, saved maximum - saved current)` before consuming pending state. Both saved values come from existing `AttributeRuntimeSnapshot.currentValue` entries; derived maximum values are rebuilt, not copied into base values. Missing profile/upgrade readiness or required snapshots leave pending state for the existing retry flow. A specified pending destination must match the player's scene. No boss endpoint or transition type is required. See the [health restoration decision](../../DecisionLog.md#2026-11-06--grand-hall-return-preserves-missing-health), [boss-entry extension](../../DecisionLog.md#2026-11-06--boss-entry-also-preserves-missing-health), and [verification record](../../SessionLogs/2026-11-06-nadoman354-grand-hall-health-restore.md).
- Checkpoint availability and warning queries prepare only pending destinations; they retain the committed stage and load-presentation context. `TryActivatePendingPlan` replaces the active route only after destination preparation succeeds, preserving the exact pending selection inspected by the warning check. Clearing the active plan during prompt queries used to leave procedural event generation with no route context. Regression: `SceneConnectionRouteContextPlayModeTests.CheckpointQueries_PreserveCommittedRouteAndEventCandidates_UntilDeparture`.
- Corridor reentry from `ScenePortal` is checked through `RunRoutePlayback.GetTravelBlockWarning`. `PortalRouteManager` examines the prepared first stage for a start portal, or the next stage for `BossToCorridor`, against the active run's defeated boss IDs. It does not use permanent clear progress, so new runs can enter again. `ScenePortal` shows the existing `BossAlreadyDefeatedThisRun` popup before entrance animation/input locking; `ScenePortalTravelCoordinator` repeats the check before route activation, player capture, or travel. Explicit one-shot boss travel overrides retain their existing cheat behavior. Data-driven `SceneConnection` gates and the Demon King portal's separate prerequisite component remain unchanged.
- ScenePortal routes with a non-default entry ID publish that ID as `destinationEndpointId`. `PlayerSpawner` waits for the generated endpoint without requiring a `SceneConnectionSO` ID, allowing Grand Hall route catalogs to place the player at each procedural Start room's `Corridor.<theme>.Lobby` endpoint.
- Tutorial fixed scene travel uses `TutorialScenePortal`, not `ScenePortal`, when the target is an authored tutorial destination such as `DarkLord_Tutorial` and should not consume a run route plan.
- Boss battle-end portal placement comes from the authored inactive `ScenePortal` object referenced by the scene `BossBattleEndHandler.exitPortal`. The handler only toggles that object; it does not instantiate, detach, or move portals.
- Treat `GamePlayDataManager` as run-session state, not durable save ownership. Pending run progress commit/clear policy sits in `RunSessionProgressCommitPolicy`, run start/end mutation sits in `RunSessionLifecycleService`, and volatile timer/pending transition/player/reward/affection/shortcut mutation sits in `RunSessionStateService`. The manager still owns singleton lifecycle, public compatibility APIs, run events, and save flush orchestration.
- Sasha's capped gold retention uses additive profile `retainedRunGold`, written by run-end commit only for Defeat/TimeOver using the current reward snapshot. StartRun consumes and flushes this credit through GameDataStore before activating the run, assigns it to runGold before OnRunStarted, and guards repeated active calls. No active-run resume schema or magic-stone transfer is introduced. See [gold/shop map](../RunGoldAndShop.md).
- `GamePlayData.affectionGainNpcIds` tracks consumed NPC choice-conversation opportunities. Opted-in ordinary NPCs use it only during active runs and also consume on completed failed conversations or completed no-gain conversations at maximum affection; legacy/unconfigured NPCs and bosses retain their hub-preparation-plus-run positive-gain policy. `TryConsumeAffectionGain` goes through RunSessionStore -> GamePlayDataManager -> RunSessionStateService. StartRun and pending-progress clears preserve this history; active EndRun and development reset clear it. It follows the existing volatile session lifetime, not durable profile saving. See `DialogueNpcAffectionStructure.md` for cumulative unlocking, cap dialogue/indicator separation, rewards and shop-price projection.
- Treat `RunProgressCoordinator` as a boss battle-end/run-progress bridge when reviewing boss reward, portal, and timer behavior. Boss reward modifier data is read through `RunRewardModifierSnapshot`, route-key/final-boss/context policy sits in `BossRunProgressPolicy`, and unhandled reward/portal authoring warnings sit in `BossRewardFallbackService`.
- Treat `PlayerSceneRestoreBootstrapper` as the player runtime restore lifecycle and handoff owner. Player lookup, scene eligibility, item database readiness, and post-restore equipment matching sit in `PlayerSceneRestorePlanner`. Pending equipment resolvability, player component gathering, and restore result creation now sit behind `PlayerSceneRestoreExecutionService`; confirmation and pending-state consumption sit in `PlayerSceneRestoreConfirmationService`.
- Run-internal special NPCs cross this boundary when they unlock permanent shortcuts, track construction progress across runs, or move the player within the same scene. Construction progress now uses `GameData.runSpecialNpcData.constructionRecords` plus `GamePlayData.pendingRunSpecialNpcConstructionStarts`, and run-active starts commit through `RunSessionProgressCommitPolicy`. Completed construction toggles scene-authored `ConstructionSiteTilemapModule` blocked/open roots and keeps the durable shortcut state on `DoorObject` / `ShortcutProgressService`. Same-scene teleport remains separate from `ScenePortal` scene transitions.

## Refactor Candidates

- `Docs/RefactorBacklog/SceneRunStateBoundarySplit.md` records the resolved P1 helper/file split between portal travel orchestration, run-session state, persistent save data, player runtime capture/restore, and boss battle-end/run-progress bridging.
- `Docs/RefactorBacklog/SceneRunStateLifecycleOwnershipSplit.md` records the resolved P2 compatibility facade choice for scene-facing contracts. Reopen it only for a planned naming/scene-reference migration.
- `Docs/RefactorBacklog/SceneDomainBootstrapBoundarySplit.md` records the resolved title/game bootstrap boundary split. Reopen that area only when adding new title entry modes, continue-run semantics, return-to-title behavior, app/gameplay bootstrap services, or camera title behavior.
- `ScenePortalTravelService` remains the portal travel compatibility entry point. Coordinator, planner, executor, and capture helpers own the implementation details; static entry ownership is now intentionally retained as a compatibility facade.
- `GamePlayDataManager` is documented as volatile run-session state. It holds pending transition, pending player runtime state, run timer values, pending run rewards, affection deltas, shortcut unlocks, and merchant state before durable save commit. Pending progress commit/clear mutation is isolated in `RunSessionProgressCommitPolicy`, start/end mutation is isolated in `RunSessionLifecycleService`, and field-level volatile mutation is isolated in `RunSessionStateService`.
- `RunProgressCoordinator` remains cross-linked with boss battle-end structure because it handles boss defeat, reward readiness, final boss timer pause, and boss reward modifier snapshot consumption. It delegates route-key resolution, final-route detection, identity-key resolution, and reward-context construction to `BossRunProgressPolicy`, and unhandled reward/portal authoring warnings to `BossRewardFallbackService`.
- PlayerRuntimeRegistry signals registration completion after PlayerRegistered callbacks. PlayerSceneRestoreBootstrapper waits for Start, the registered player in the active destination, selected reward definitions, item data, inventory/GAS and permanent bonuses. Its synchronous apply and verify steps replace next-frame confirmation. Only a matching pending snapshot may be consumed. Automatic retries recheck readiness or verification, not already applied equipment; a manual retry can rebuild mismatched gear. The unscaled deadline reports a failure, never success.
- PlayerSpawner implements ISceneEntryReadiness even before dynamic spawn. SceneTransitionCoordinator waits before reveal (also after no-fade load). No matching pending snapshot means no restore wait. Hub return/load heal requests run after restoration when a snapshot exists.

## Extension Entry Points

- Add scene transition behavior through transition/fade and portal/route buckets.
- Add title/game bootstrap behavior through the scene-domain architecture, not through ad hoc title UI or camera/audio services.
- Add runtime state restoration through player runtime snapshot/restore buckets.
- Add save data only through save coordinator/repository/data model patterns.
- For run special NPCs, use [Run Special NPC Structure](./RunSpecialNpcStructure.md) as the feature map and this document for shortcut/save/teleport persistence boundaries.
- For construction NPCs, durable progress belongs in `RunSpecialNpcSaveData`, pending run starts belong in `GamePlayData`, scene path presentation belongs in `ConstructionSiteTilemapModule`, and permanent path unlocks should still use `DoorObject` / `ShortcutProgressService`.

## Known Pitfalls

- Scene, portal, and spawn scripts are prefab/scene-facing; moving or renaming them needs Unity reference review.
- A shared portal prefab must not carry a start-run catalog or hub-start semantic. Boss battle-end now uses authored portal instances, and hub-start catalog ownership still needs validation after portal prefab or scene portal changes.
- Do not route normal Boss exits to `ProtoTypeHub` or reuse `Lobby.<theme>.Corridor` as their arrival ID. That crosses the real Hub boundary and bypasses the Grand Hall loop. Do not leave a procedural route set's `corridorEntryPointId` at `Default`; it bypasses the generated Start-room endpoint and can spawn the player at an unrelated authored point.
- Pre-travel portal presentations must not start while a previous scene transition/fade is still active. Otherwise the entrance animation can complete and then restore the player because `ScenePortalTravelService.TryTravel(...)` rejects overlapping scene transitions.
- Do not add tutorial-only fixed scene jumps to `TransitionType` unless they become real run route semantics. Use `TutorialScenePortal` for direct tutorial destinations.
- Runtime state restore can silently break if ownership shifts between player, weapon, relic, and save data.
- Use AttributeSet.BeginBatch for synchronous max modifier replacements: PlayerAttributeUpgradeEffectSO reapplication and RunLevelRewards rebuilds defer linked HP normalization to the final cap. RestoreAll and deficit confirmation are separate SceneRestore batches; no scope crosses a frame boundary. Hub full healing remains separate; direct starts without pending snapshots have no departure deficit to restore.
- Title return can silently break if run end, route clear, gameplay UI cleanup, and title scene transition drift apart.
- Title launch currently prepares profile data directly before target scene load. New profiles enter the tutorial target, while existing/default launches keep the normal target; a future continue-run persistence model would need explicit runtime state and target-scene restore rules.
- Direct `ProtoTypeHub` Play must skip both `PlayerHubSpawnPresentation2D` and `HubIntroAfterDarkLordSequence` through the same `EditorDirectSceneStartContext`. Skipping only one presentation can leave the other presentation owning input while the development bootstrap reports the Hub portal route as ready.
- Direct Boss/Corridor Play does not load the Hub-authored `RunTimeLimitSystemManager`. Keep its editor-only timer fallback before the development `StartRun()` event; creating it afterward misses run initialization and leaves `RunTimerHUD` hidden or inactive.
- `PortalRouteManager` and `RunRoutePlayback` have separate Unity-object and static-backend lifetimes. Play-session initialization must reset stale static ownership, and an existing/enabled manager must rebind the backend; otherwise Hub portals report `route=manager=null` even when the scene-authored manager object exists.
- `ProtoTypeHub/SceneManagers` co-locates `RunTransitionResolver`, `PortalRouteManager`, and `SceneTransitionPolicyResolver`. Their duplicate-instance paths must destroy only the duplicate component (`Destroy(this)`), never the shared GameObject, because whole-host destruction removes sibling services and unregisters their static backends.
- Do not treat pending run data in `GamePlayDataManager` as already-persisted profile data.
- Scene/run/save helper boundaries have been moved to dedicated helper files. Generated project files now include the recent helper files and Visual Studio MSBuild errors-only verification passes, but Unity Editor import/compile confirmation remains the final verification path for scene-facing flows.
- Do not split boss progress/reward/portal behavior without checking the resolved `Docs/RefactorBacklog/BossDropResponsibilitySplit.md` and the current battle-end validator behavior.
- Do not claim compile/import safety without Unity verification after schema or MonoBehaviour changes.
- Construction NPC state now adds save-schema fields. Keep `GameDataManager.NormalizeLoadedData()` and save-time normalization updated for existing profiles, and do not claim Unity import safety without Editor verification.
- Construction site additive tilemaps require active-object filtering in tilemap scanners. If a consumer searches inactive tilemaps without filtering, unopened `OpenState` ground or closed `BlockedState` walls can affect safety/drop/path decisions.

## Promotion Candidate

Runtime save rules already belong to `Docs/Architecture/RuntimeSaveArchitecture.md`. Title/game bootstrap rules now belong to `Docs/Architecture/SceneDomainBootstrapArchitecture.md`. Keep this map as current script topology for the related scripts.
