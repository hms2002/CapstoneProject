# Save and travel failure protection

- Author: `nadoman354` (account confirmed with `gh api user --jq .login`).
- Mode: Implementation, authorized by the user's request to fix Ponytail audit items 1 and 2 only.
- Goal: preserve save files on load/write failure and recover rejected scene travel without changing authored scene or save schemas.
- Existing unrelated working-tree changes were preserved, including earlier health-restoration edits in the shared memory/error documents.

## Changed files and reasons

| File | Reason |
| --- | --- |
| [GameDataRepository.cs](../../Assets/_Project/Runtime/Infrastructure/Save/GameDataRepository.cs) | Read backup after primary failure; reject unreadable existing slots; retain backup; remove delete-before-move fallback; avoid rewriting valid saves during reads; remove backups on explicit slot deletion. Custom save paths do not write the real Editor inspection mirror. |
| [GameDataManager.cs](../../Assets/_Project/Runtime/Infrastructure/Save/GameDataManager.cs) | Commit profile selection only after load succeeds; block saving transient defaults or a failed current-slot reload. |
| [TitleProfileLaunchService.cs](../../Assets/_Project/Runtime/UI/Title/TitleProfileLaunchService.cs) | Abort preload/launch when the selected profile cannot load. |
| [SceneDomainCoordinator.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/SceneDomainCoordinator.cs) | Honor failed profile load in the existing development initialization path. |
| [SceneTransitionCoordinator.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/SceneTransitionCoordinator.cs) | Preflight scene availability, deliver actual load-start/failure callbacks, and reserve transition activity before coroutine execution. The no-fade fallback uses the same async load boundary. |
| [PortalRouteManager.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/PortalRouteManager.cs) | Snapshot/restore stages, pending plans, catalog and loading context using one internal closure. |
| [SceneConnectionTravelService.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/SceneConnectionTravelService.cs) | Defer run actions and restore pending state, route, endpoint reservation, position and interaction after load rejection/failure. |
| [ScenePortalTravelService.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/ScenePortalTravelService.cs) | Apply destination preflight and rollback to the legacy portal path. |
| [ScenePortalTravelExecutor.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/ScenePortalTravelExecutor.cs) | Commit run actions/context and consume one-shot destinations only after the native load request is accepted. |
| [ScenePortal.cs](../../Assets/_Project/Runtime/Features/Map/Portals/ScenePortal.cs) | Reuse existing failure restoration for portals without entrance animation. |
| [SceneConnectionRouteContextPlayModeTests.cs](../../Assets/_Project/Tests/PlayMode/Procedural/SceneConnectionRouteContextPlayModeTests.cs) | Add durable regressions for destination rejection, late load failure, route restoration and isolated temporary-file save recovery. Tests were compiled, not executed. |
| [SceneRuntimeSaveStructure.md](../StructureMemory/ScriptSystems/SceneRuntimeSaveStructure.md) | Record save and scene-failure ownership at the existing feature memory entry. |
| [ErrorLog.md](../ErrorLog.md) | Record the recurring failed-load/default-save and accepted-request/committed-travel traps. |
| This session log | Record scope, verification and remaining runtime checks. |

## Verification

- MSBuild `Gameplay.csproj`, `Infrastructure.csproj`, `UI.csproj` and `ProceduralPlayModeTests.csproj`, target `Build`, configuration `Debug`: passed. Initial build with project references disabled failed because Core/Ink output DLLs were absent; normal dependency builds resolved that environment prerequisite. Existing deprecation/unused-field warnings remain.
- Build logs: `Temp/save-travel-infrastructure-build.log`, `Temp/save-travel-ui-build.log`, `Temp/save-travel-test-compile.log` (local generated artifacts).
- Source/reference/diff review covered LoadSlot callers, title abort handling, Editor save callers, both travel executors, route snapshots, pending-state null restoration, fade input/time ownership and assembly boundaries.
- No serialized fields, save schemas, enums, scenes, prefabs, `.meta`, asmdefs, ProjectSettings or authored presentation assets were changed by this task.
- Scoped `git diff --check` passed; all newly added documentation links resolve. Full scans also found two pre-existing ErrorLog links to removed `SettingsSkinScopeValidation.py` / `SettingsSkinValidation.cs` tools; unrelated historical-link cleanup is Suggested Later.
- Automated tests and Unity Play Mode were **not executed**, per repository instructions. MSBuild compilation does not establish Unity import or runtime behavior.

## Remaining verification and limits

- Manually confirm a normal title launch and Hub/Grand Hall/Boss travel, including fade/preload/arrival state and portals with/without entrance animation.
- With disposable copied profiles, confirm corrupt-primary recovery, missing-primary/backup-only recovery, and refusal to launch when both files are unreadable; quitting must preserve the failed slot.
- Confirm a rejected/unavailable destination leaves the run unchanged and permits another interaction. Exercise late native-load rejection with the regression suite when test execution is authorized.
- Backups recover the previous successful save, so the newest unsaved progress may be unavailable. Existing corruption without a readable backup is preserved for manual recovery, not repaired.
- On a platform/filesystem that cannot perform `File.Replace`, saving now fails without deleting the existing file. Platform-specific persistence fallback or user-facing recovery UI is outside this slice.
- Recovery here covers destination rejection and native load-request failure. Destination content-generation failure retains the existing readiness/retry UI; arbitrary gameplay-event exceptions are not a new transaction/rollback system.
- No unrelated audit findings were fixed.

## Doc Impact Check

- Updated: SessionLog, StructureMemory, ErrorLog.
- DecisionLog: not updated by this task; existing user changes preserved.
- Architecture/Contracts: no edits or promotion required for this corrective slice.
- Presentation HTML: no new stale candidate identified; no presentation files changed.

## Follow-up — transition callbacks, return rejection and Mob disable

- Date: 2026-11-08; author `nadoman354` reconfirmed with `gh api user --jq .login`.
- Mode: Implementation. The user authorized deeper-audit items 1–3 only, with normal behavior preserved and minimal changes.
- Success criteria: callback exceptions cannot strand the transition's normal completion; rejected/native-failed returns do not end the run or force a second load; game-over return can be retried; disabling StrangeCandlestick reaches common Mob cleanup.
- Boundary: retain normal fade/preload/readiness/arrival timing, the authored no-fade option, current service ownership and Unity serialization. No new manager, MonoBehaviour, scene/prefab/schema/GUID/asmdef/bootstrap change, or unrelated audit cleanup.

### Changed files and reasons

| File | Reason |
| --- | --- |
| [SceneTransitionPlayback.cs](../../Assets/_Project/Runtime/Core/Presentation/SceneTransitionPlayback.cs) | Expose existing load-start/failure callbacks through the handle and centralize managed rejection versus validated direct fallback for the three return callers. |
| [SceneTransitionCoordinator.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/SceneTransitionCoordinator.cs) | Implement that handle overload; guard both callbacks in fade/no-fade paths, preserving exception logging and completion of the already-accepted load. |
| [Mob.cs](../../Assets/_Project/Runtime/Features/Monsters/Common/Mob.cs) | Make the existing disable cleanup hook overridable. |
| [StrangeCandlestick.cs](../../Assets/_Project/Runtime/Features/Monsters/Shadow/StrangeCandlestick/StrangeCandlestick.cs) | Invoke base disable cleanup after its existing local cleanup. |
| [PlayerDeathReturnToHub2D.cs](../../Assets/_Project/Runtime/Features/Player/Health/PlayerDeathReturnToHub2D.cs) | Commit run end/arrival after load acceptance; release the handling flag and show the existing warning on failure. |
| [RunTimeOverReturnToHub.cs](../../Assets/_Project/Runtime/Features/Progression/RunTimer/RunTimeOverReturnToHub.cs) | Use the same acceptance boundary without rejected-request direct loading; release the handling flag on failure. |
| [GameOverPresentationController.cs](../../Assets/_Project/Runtime/UI/GameOver/GameOverPresentationController.cs) | Defer run end/arrival, and restore the existing pose/info/button plus return guard on rejection or late native-load failure. |
| [SceneRuntimeSaveStructure.md](../StructureMemory/ScriptSystems/SceneRuntimeSaveStructure.md), [BossAndMobEncounterStructure.md](../StructureMemory/ScriptSystems/BossAndMobEncounterStructure.md) | Record the current request and cleanup ownership in existing maps. |
| [ErrorLog.md](../ErrorLog.md) and this log | Record the callback/return/lifecycle traps, limits and verification. |

### Verification and limits

- `MSBuild UI.csproj /t:Build /p:Configuration=Debug` exited 0, including Core, Gameplay, Infrastructure, Presentation and UI; 0 errors, 347 warnings. The build log is `Temp/ponytail-failure-cleanup-build.log`. All seven changed scripts are included in their generated projects.
- Reviewed source calls to `TryLoadScene`, handle implementations, run-end/arrival timing, both coordinator callback paths, failure retry UI, and the enclosing types of monster disable methods. Compared the patch against the pre-follow-up working-tree snapshot to preserve prior edits.
- Scoped whitespace/diff and newly added Markdown file-link checks passed. No tests were added or executed; Unity Editor import/compilation, Play Mode, Player build and manual play confirmation were not executed.
- Manual handoff: normal death/time-over/victory return with and without fade; busy/unavailable destination leaves run state unchanged; game-over button/pose recovery and retry after late failure; an exception in load-start/failure callback does not prevent transition completion; StrangeCandlestick disable/re-enable while attacking leaves no old FSM/telegraph.
- An accepted Unity load cannot be cancelled. Callback exceptions are logged and loading continues; arbitrary partially executed run/event mutations are not rolled back by this fix. Storage failure recovery/retry remains separate from releasing transition locks. Fallback paths with no authored game-over UI show the existing warning and clear their guard; this slice adds no new retry screen or automatic retry loop.
- Suggested Later: the remaining audit items, full run-commit transactions, and title/boss-ending flows outside these three return callers.
- Doc Impact: SessionLog + StructureMemory + ErrorLog updated. DecisionLog and Architecture/Contracts unchanged; no Presentation HTML stale candidate identified.

## Follow-up — remaining audit items and interaction review

- Date: 2026-11-08; author `nadoman354` (previously confirmed account).
- Mode: Implementation. The user expanded the work to the remaining audit items and asked for continuing review as changes interact.
- Success criteria: remove dead/duplicated selection paths and implicit type/member lookup, make existing settings precedence explicit, reduce oversized source files without new runtime owners, retain authored data and gameplay order, and guard interactive installer scene replacement against unsaved edits.
- Boundary: no scene/prefab/ScriptableObject schema, existing serialized field name, enum value, GUID, asmdef, ProjectSettings or authored bootstrap change. Ten new source files have Unity-generated `.meta` files; existing asset GUIDs were not rewritten. Prior save/transition/lifecycle and unrelated user edits remain in the working tree.
- Review-driven limitation: Lightning Spear placement clearance and rush collision read different authored settings. This pass centralizes existing reads, but deliberately does not merge their values or delete serialized fallback data.

### Changed source files and reasons

45 source files changed; most changes move existing implementations. The twelve Demon King asset-wrapper files are reused rather than creating another file per pattern.

| File | Reason |
| --- | --- |
| [DemonKingPatternPreviewDefinition.cs](../../Assets/_Project/Editor/Tools/Bosses/DemonKing/DemonKingPatternPreviewDefinition.cs) | Move existing preview model types and replace class-name matching with actual ability types. |
| [DemonKingVisualTuningPreviewWindow.Patterns.cs](../../Assets/_Project/Editor/Tools/Bosses/DemonKing/DemonKingVisualTuningPreviewWindow.Patterns.cs) | Hold unchanged pattern controls, execution and timeline helpers. |
| [DemonKingVisualTuningPreviewWindow.Preview.cs](../../Assets/_Project/Editor/Tools/Bosses/DemonKing/DemonKingVisualTuningPreviewWindow.Preview.cs) | Hold unchanged preview instance/rendering/cleanup helpers. |
| [DemonKingVisualTuningPreviewWindow.cs](../../Assets/_Project/Editor/Tools/Bosses/DemonKing/DemonKingVisualTuningPreviewWindow.cs) | Retain window state, main UI and lifecycle; split pattern and rendering details. |
| [ProceduralDungeonSceneInstaller.HubUi.cs](../../Assets/_Project/Editor/Tools/Dungeon/ProceduralDungeonSceneInstaller.HubUi.cs) | Group unchanged Hub UI cloning, rebinding and validation helpers. |
| [ProceduralDungeonSceneInstaller.Rooms.cs](../../Assets/_Project/Editor/Tools/Dungeon/ProceduralDungeonSceneInstaller.Rooms.cs) | Group unchanged room generation and palette helpers. |
| [ProceduralDungeonSceneInstaller.Validation.cs](../../Assets/_Project/Editor/Tools/Dungeon/ProceduralDungeonSceneInstaller.Validation.cs) | Group existing pipeline verification helpers; none were executed. |
| [ProceduralDungeonSceneInstaller.cs](../../Assets/_Project/Editor/Tools/Dungeon/ProceduralDungeonSceneInstaller.cs) | Retain scene/menu orchestration and add save/cancel guards before three interactive scene-replacement operations. |
| [TextPresentationBinding.cs](../../Assets/_Project/Runtime/Core/Presentation/TextPresentationBinding.cs) | Replace reflected member lookup with the typed presentation contract; retain Component references and ITextValueSink. |
| [AbilityLogicAsset_DemonKingBombardment.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingBombardment.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingEgoSwordCrossLaser.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingEgoSwordCrossLaser.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingEgoSwordVerticalStrike.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingEgoSwordVerticalStrike.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingExplosionJump.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingExplosionJump.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingFinalDesperation.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingFinalDesperation.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingGroggyRecoverCounter.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingGroggyRecoverCounter.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingHeavySlash.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingHeavySlash.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingHomingMagic.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingHomingMagic.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingPierceCombo.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingPierceCombo.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingRecallEgoSword.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingRecallEgoSword.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingThrowEgoSword.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingThrowEgoSword.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [AbilityLogicAsset_DemonKingWallBounceRush.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingWallBounceRush.cs) | Co-locate the matching pattern implementation with its existing asset wrapper; preserve the implementation body, type and GUID. |
| [DemonKingAbilityLogics.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/DemonKingAbilityLogics.cs) | Retain shared pattern models/base code; move the twelve pattern implementations beside their existing asset wrappers. |
| [DemonKingController.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/DemonKingController.cs) | Remove name-based component destruction from EgoSword reference resolution. |
| [ChainSpearRuntimeState.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/ChainSpearRuntimeState.cs) | Remove the selection override that always returned false. |
| [EclipseSwordRuntimeState.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/EclipseSwordRuntimeState.cs) | Remove the selection override that always returned false. |
| [ExecutionerGreatswordRuntimeState.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/ExecutionerGreatswordRuntimeState.cs) | Remove the selection override that always returned false. |
| [LightningSpearLoadout.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/LightningSpearLoadout.cs) | Place shared LightningSpearSettings lookup helpers beside their source settings; retain serialized fallback fields. |
| [LightningSpearMarkPlacementPlanner.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/LightningSpearMarkPlacementPlanner.cs) | Reuse settings lookup precedence while retaining the distinct Loadout placement body radius. |
| [LightningSpearPlacementWorldQuery.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/LightningSpearPlacementWorldQuery.cs) | Reuse the existing effective landing-radius lookup. |
| [LightningSpearRuntimeState.PlacementBenchmark.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/LightningSpearRuntimeState.PlacementBenchmark.cs) | Keep the existing benchmark caller connected to the moved helpers; benchmark was not executed. |
| [LightningSpearRuntimeState.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/LightningSpearRuntimeState.cs) | Use the moved settings helpers without changing marks, execution or cleanup. |
| [OddIronSelectionStrategy.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/OddIronSelectionStrategy.cs) | Own the existing empty-magazine relic rule for Attack and Skill2. |
| [WeaponAbilitySelector.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/WeaponAbilitySelector.cs) | Remove the Odd Iron-specific branch and unused RuntimeState selection fallback; retain strategy/loadout/definition order. |
| [WeaponRuntimeState.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/WeaponRuntimeState.cs) | Remove the unused virtual selection API; preserve activation and lifecycle hooks. |
| [WeaponSelectionContext.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Abilities/WeaponSelectionContext.cs) | Pass the inventory owner explicitly to selection strategies. |
| [FloweringDashSlashHitboxActor.cs](../../Assets/_Project/Runtime/Features/Items/Weapons/Flowering/FloweringDashSlashHitboxActor.cs) | Reuse the identical inherited IsIgnoredTarget implementation. |
| [DungeonRoomBuilder.ReturnPortals.cs](../../Assets/_Project/Runtime/Features/Map/Procedural/DungeonRoomBuilder.ReturnPortals.cs) | Co-locate existing authored travel-endpoint helpers with return travel realization. |
| [DungeonRoomBuilder.RoomObjects.cs](../../Assets/_Project/Runtime/Features/Map/Procedural/DungeonRoomBuilder.RoomObjects.cs) | Hold existing discovery, encounter, object construction and feature-binding helpers. |
| [DungeonRoomBuilder.TilesAndCorridors.cs](../../Assets/_Project/Runtime/Features/Map/Procedural/DungeonRoomBuilder.TilesAndCorridors.cs) | Hold existing tiles, void fill, sockets, corridor realization and geometry helpers. |
| [DungeonRoomBuilder.cs](../../Assets/_Project/Runtime/Features/Map/Procedural/DungeonRoomBuilder.cs) | Retain authored fields, orchestration, snapshots and cleanup; move existing implementation blocks into partial files. |
| [TextPresentationBackend.cs](../../Assets/_Project/Runtime/Presentation/TextPresentationBackend.cs) | Implement TMP/uGUI text, width and mesh calls in the assembly that already references those packages; register for Editor and runtime. |
| [ChestFirstOpenRevealPresentation.Layout.cs](../../Assets/_Project/Runtime/UI/Chest/ChestFirstOpenRevealPresentation.Layout.cs) | Hold existing layout values, geometry and reveal-pose helpers on the same component. |
| [ChestFirstOpenRevealPresentation.cs](../../Assets/_Project/Runtime/UI/Chest/ChestFirstOpenRevealPresentation.cs) | Retain animation/lifecycle ownership; apply fixed closed geometry once during positional animation. |
| [DialogueTextAnimationUtility.cs](../../Assets/_Project/Runtime/UI/Dialogue/DialogueTextAnimationUtility.cs) | Co-locate those unchanged helpers with the existing public text-animation facade. |
| [DialogueView.cs](../../Assets/_Project/Runtime/UI/Dialogue/DialogueView.cs) | Keep the view and camera-shake preset; move standalone text/reveal helper types. |

### Verification

- Unity 6000.4.2f1 batch import/script compilation and the installed Visual Studio package's solution generation completed with exit code 0. The final run includes both additional preview-window partials. Log: `Logs/ponytail-remaining-unity.log`.
- `MSBuild Editor.csproj /t:Build /p:Configuration=Debug` completed with exit code 0: 0 errors and 427 warnings, including the Core, Gameplay, Infrastructure, Presentation and UI dependencies. All 45 changed sources are included in Unity-generated projects. Log: `Logs/ponytail-remaining-build.log`. This is Editor compilation, not a Player build.
- Before importing, compared all twelve moved Demon King pattern bodies with the working-tree snapshot: exact matches, including the pre-existing Heavy Slash fix. Compared 127 builder method blocks after the source split: no body changes. Chest methods differ only at AnimatePanels; installer methods differ only at the three new save guards. All 152 preview-window method blocks remain unchanged. DialogueView, the moved text helper block and Lightning Spear lookup helper bodies remain unchanged.
- Source/reference review covered runtime-state selection callers/overrides, Odd Iron strategy/Shot asset wiring, inherited target-ignore behavior, settings fallback precedence, Unity lifecycle entry points, assembly direction and serialized text references. All 16 non-null matching text references across Assets resolve to TMP or its ShopOriginalPriceText subclass.
- Scoped diff/whitespace and newly added Markdown file-link checks passed. A broader scan found four pre-existing missing links in InventoryAndChestUIStructure and ErrorLog; all four also occur in HEAD. Existing `.meta` modifications belong to the prior scene move; this follow-up adds only the ten new source metadata files.
- No tests, existing validation/installer menu methods, automated Play Mode checks or manual playtests were run. No disposable test or validation tool was added. Inline source comparisons inspected text only.

### Remaining checks and boundaries

- Manually check shop/refresh/statue text, including Editor preview and a play session with domain reload disabled; Odd Iron empty/ammo/relic combinations and inactive HUD; Lightning Spear mark/rush placement; Demon King patterns and tuning preview; chest open/cancel/reopen; and generated room/encounter/travel cleanup. Confirm cancel leaves the current dirty scene intact before actually running an installer.
- The typed text backend supports TMP, uGUI and explicit ITextValueSink setters. New custom Component text implementations need an explicit binding; a coincidentally named property is no longer supported.
- Odd Iron's authored strategy and Shot remain required authoring. The checked current Loadout supplies both; malformed/missing strategy/ability assets are not a new fallback contract.
- Fixed-pose chest optimization removes redundant rebuilds only while closed panel geometry stays fixed. Progress-changing reveal rebuilds remain; no performance measurement is claimed.
- Partial files improve navigation and preserve ownership. They are not an architectural separation of shared mutable builder/window/installer state. Installer save guards do not provide rollback after arbitrary later asset mutations.
- Suggested Later: explicitly approved Lightning Spear asset/schema consolidation, tracked in [settings ownership debt](../RefactorBacklog/LightningSpearSettingsOwnership.md). No automatic asset migration was performed.
- Suggested Later: repair historical documentation links to `PlayerStatsAndRewardUiAuthoring.cs`, `ApprovedUiSkinValidation.cs`, `SettingsSkinScopeValidation.py` and `SettingsSkinValidation.cs`; those target files are absent and unrelated to this refactor.

### Documentation and Doc Impact Check

- SessionLog: appended this follow-up to the same author's existing log.
- StructureMemory: updated WeaponAndGASStructure, ShopStructure, BossAndMobEncounterStructure, DialogueNpcAffectionStructure, InventoryAndChestUIStructure, ProceduralDungeonRoomPipeline and LevelDesignEditorToolStructure with current source/ownership entry points.
- RefactorBacklog: added the focused LightningSpearSettingsOwnership migration entry (`partially-refactored`).
- ErrorLog: added the repeated interactive scene-replacement/save-confirmation trap.
- DecisionLog: no additional change in this follow-up; earlier user changes retained. Architecture/Contracts unchanged; no promotion required for these source organization changes.
- Presentation HTML: inspected the affected overview references; no stale candidate identified from these implementation/source-layout changes, and no Presentation files changed.

## Follow-up — domain-based parallel review (2026-11-08)

### Scope and boundaries

The user explicitly requested subagents and domain-separated work while continuing minimal repairs and reviewing interactions with preceding changes. Mode: Implementation with continuous source review. Three subagents owned disjoint runtime domains; root owned shared Core/Infrastructure, Map integration, Editor tools and final validation. No matching ActiveTask defined this broad follow-up; the current prompt is scope authority and TaskIndex remains a router.

Success criteria: preserve successful gameplay/travel/authoring behavior, fix concrete failure or cleanup gaps at existing owners, integrate call sites, retain authored/serialized contracts and compile the combined source. No new service, manager, source file, asset migration or bootstrap change was introduced. Pre-existing user/prior-turn changes remain in the working tree.

### Coverage

| Owner | First-party C# inventory | Review focus |
| --- | ---: | --- |
| Combat subagent | 309 | Bosses, monsters, player, combat and enemies: iterator cancellation, disable/reuse, inheritance and cinematic ownership. |
| Items/progression subagent | 383 | Items, loot, progression, common, cheats and encyclopedia: restore hooks, acquisition/transfer, currency and selection/cache boundaries. |
| Presentation/dialogue subagent | 348 | UI, presentation, dialogue and tutorial: failed navigation, pooled tweens and dialogue/tutorial ownership. |
| Root integration | 572 | Core 243, Infrastructure 68, Map 100, Editor 161: shared transition/save/ability contracts, generated cleanup and destructive authoring entry points. Combat subagent also cross-reviewed Map travel/cleanup read-only. |
| Total | 1,612 | Runtime 1,451 and Editor 161. Inventory/reference/pattern scans plus focused deep reads of risk paths; not a claim that every line was exhaustively audited. |

Tests (70 C#) and Tools (91 C#) were inventoried/referenced but not executed. Third-party Ink/DOTween source and installed packages were outside the first-party deep review. The working-tree source snapshot is under `Logs/ponytail-area-pass-before`; the scoped source delta is `Logs/ponytail-area-pass.diff`.

### Changed source files and reasons

31 existing C# files changed in this follow-up:

| File | Reason |
| --- | --- |
| [DemonKingLessonDialogueAuthoring.cs](../../Assets/_Project/Editor/Tools/Dialogue/DemonKingLessonDialogueAuthoring.cs) | Allow dirty-scene save/cancel before lesson authoring replaces the scene. |
| [ShadowBossDialogueAuthoring.cs](../../Assets/_Project/Editor/Tools/Dialogue/ShadowBossDialogueAuthoring.cs) | Allow dirty-scene save/cancel before dialogue authoring replaces the scene. |
| [ProceduralCorridorTravelInstaller.cs](../../Assets/_Project/Editor/Tools/Dungeon/ProceduralCorridorTravelInstaller.cs) | Guard four interactive installation/removal entry points before mutations. |
| [ProceduralDungeonSceneInstaller.cs](../../Assets/_Project/Editor/Tools/Dungeon/ProceduralDungeonSceneInstaller.cs) | Guard designer-feedback migration before its first authoring mutation. |
| [AbilityExecutionCoordinator.cs](../../Assets/_Project/Runtime/Core/Abilities/AbilityExecutionCoordinator.cs) | Guarantee execution tracking cleanup when the end notification throws. |
| [SceneTransitionPlayback.cs](../../Assets/_Project/Runtime/Core/Presentation/SceneTransitionPlayback.cs) | Expose the existing transition-handle contract with fade durations and result callbacks. |
| [BossGroggyPresentation.cs](../../Assets/_Project/Runtime/Features/Bosses/Common/FSM/Core/BossGroggyPresentation.cs) | Stop transient roots, restore tint/scale and ignore inactive cues across disable/re-entry. |
| [BossDefeatEndingSequence.cs](../../Assets/_Project/Runtime/Features/Bosses/Common/Rewards/BossDefeatEndingSequence.cs) | Await actual transition acceptance/failure before committing run ending or terminal completion. |
| [MerchantPurchaseService.cs](../../Assets/_Project/Runtime/Features/Dialogue/NPC/Merchant/MerchantPurchaseService.cs) | Delete three unused private acquisition wrappers; keep the actual failure-type path. |
| [RelicInventory.cs](../../Assets/_Project/Runtime/Features/Items/Relics/RelicInventory.cs) | Detach previous restore contexts/procs/tokens before replacing slot shells on retry. |
| [CurrencyManager.cs](../../Assets/_Project/Runtime/Features/Loot/CurrencyManager.cs) | Reject negative magic-stone spending, matching the gold path. |
| [MagicStonePickup.cs](../../Assets/_Project/Runtime/Features/Loot/MagicStonePickup.cs) | Resolve the player for travel collection during the initial following delay. |
| [WorldItemPickup2D.cs](../../Assets/_Project/Runtime/Features/Loot/WorldDrops/WorldItemPickup2D.cs) | Reject locked interactions and lock after successful delivery to prevent duplicate pickup. |
| [WorldLootContainerAdapter.cs](../../Assets/_Project/Runtime/Features/Loot/WorldDrops/WorldLootContainerAdapter.cs) | Filter locked/inactive pickups and lock a removed source slot before Destroy. |
| [DungeonRoomBuilder.cs](../../Assets/_Project/Runtime/Features/Map/Procedural/DungeonRoomBuilder.cs) | Deactivate four categories of old generated children before deferred Destroy. |
| [DeadsSkeletonSelfDestructPatternExecutor.cs](../../Assets/_Project/Runtime/Features/Monsters/Common/DeadsSkeleton/DeadsSkeletonSelfDestructPatternExecutor.cs) | Cancel the externally driven self-destruct routine when disabled. |
| [ShadowServantAttackRunner.cs](../../Assets/_Project/Runtime/Features/Monsters/Shadow/ShadowServant/ShadowServantAttackRunner.cs) | Cancel the externally driven attack when disabled. |
| [StrangeCandlestickAttackRunner.cs](../../Assets/_Project/Runtime/Features/Monsters/Shadow/StrangeCandlestick/StrangeCandlestickAttackRunner.cs) | Cancel the externally driven attack when disabled. |
| [BishopLineBlastRunner.cs](../../Assets/_Project/Runtime/Features/Monsters/Slime/BishopLineBlastRunner.cs) | Cancel the externally driven attack when disabled. |
| [KnightJumpSlamRunner.cs](../../Assets/_Project/Runtime/Features/Monsters/Slime/KnightJumpSlamRunner.cs) | Cancel the externally driven attack when disabled. |
| [WizardScatterShotRunner.cs](../../Assets/_Project/Runtime/Features/Monsters/Slime/WizardScatterShotRunner.cs) | Cancel the externally driven attack when disabled. |
| [PlayerCinematicProtection.cs](../../Assets/_Project/Runtime/Features/Player/Scene/PlayerCinematicProtection.cs) | Leave interaction state alone when ForceReleaseAll has no held owners. |
| [PrototypeTutorialUpgrade.cs](../../Assets/_Project/Runtime/Features/Tutorial/PrototypeTutorialUpgrade.cs) | End a cancelled door-close wait and release cinematic ownership without falsely completing/retrying it. |
| [TutorialScenePortal.cs](../../Assets/_Project/Runtime/Features/Tutorial/TutorialScenePortal.cs) | Restore prepared state on rejection, late load failure or pre-request cancellation; block overlapping travel. |
| [GameDataRepository.cs](../../Assets/_Project/Runtime/Infrastructure/Save/GameDataRepository.cs) | Keep custom slot-zero save paths isolated from real legacy save reads/deletes. |
| [SceneTransitionCoordinator.cs](../../Assets/_Project/Runtime/Infrastructure/SceneFlow/SceneTransitionCoordinator.cs) | Forward started/failed callbacks with the existing explicit fade-duration overload. |
| [TimeScalePauseService.cs](../../Assets/_Project/Runtime/Infrastructure/Time/TimeScalePauseService.cs) | Avoid applying a new time scale on repeated/non-owner release. |
| [EmoteController.cs](../../Assets/_Project/Runtime/UI/Dialogue/EmoteController.cs) | Stop the owned sequence and hide the pooled emote on disable. |
| [PortraitActor.cs](../../Assets/_Project/Runtime/UI/Dialogue/PortraitActor.cs) | Kill owned transform/image/CanvasGroup tweens when a pooled portrait disables. |
| [TitleReturnService.cs](../../Assets/_Project/Runtime/UI/Title/TitleReturnService.cs) | Commit popup cleanup and run ending only when native loading starts; show the existing warning on failure. |
| [TitleSceneStartInput.cs](../../Assets/_Project/Runtime/UI/Title/TitleSceneStartInput.cs) | Reset the quick-start latch on rejected/failed loading; retain the managed transition gate. |

### Verification

- Final integrated `MSBuild Editor.csproj /t:Build /p:Configuration=Debug` exited 0, with 0 errors and 427 warnings. Core, Gameplay, Infrastructure, Presentation and UI dependencies were included. All 31 changed sources occur in the generated projects. Log: `Logs/ponytail-area-pass-build.log`. This is Editor-project compilation, not a Player build or a new Unity import.
- Before/after source inspection checked the changed call sites, the sole ISceneTransitionHandle implementation, runner cancellation/finally flow, transition request-versus-native-start callbacks, same-player restore retries, destination-first loot transfer, and generated-object cleanup before overlap queries.
- Scoped comparison found no added source files, namespace changes or changed SerializeField/SerializeReference declaration lines. No scene, prefab, schema, persistent enum value, asmdef, metadata or ProjectSettings edit was made by this follow-up.
- Diff/whitespace and new Markdown links were checked. Existing unrelated dirty files and historical missing documentation links were retained.
- No automated tests, task-specific validation tools, installer menus, Unity import, Play Mode checks or manual playtests were run. Save paths were inspected without reading/deleting player save contents.

### Remaining checks and Suggested Later

- Manual acceptance remains: title return/quick-start failure and busy transition; tutorial disable before request versus late load failure; boss ending failure; runner disable during an attack; pooled portrait/emote/groggy reuse; repeated pause/protection release; early travel magic-stone pickup and same-frame item transfers; same-player relic restore retry; same-frame dungeon regeneration; dirty-scene installer cancellation.
- **P1 candidate: dialogue controller disable.** OnDisable notifies cancellation but leaves session IsPlaying and service registration intact until destruction; an active service can retain input/UI/timer ownership. Immediate abort must coordinate opening/closing/camera callbacks and re-enable semantics. Tracked in [DialogueDisableSessionCleanup](../RefactorBacklog/DialogueDisableSessionCleanup.md); not silently replaced with normal animated EndDialogue.
- **P2 conditional candidate: weapon cache zero.** With useCache=true and cacheLimit=0, TrimCache can destroy a newly created instance before activation. The checked player prefab uses 2. Decide whether zero means no caching or a minimum retained instance before changing this serialized tuning contract.
- **Cleanup candidate: empty weapon executor hooks.** Five protected virtual hooks currently have no overrides across the two derived executors. Confirm extension compatibility before removing the surface. RelicInventory still combines slot lifecycle and compensation preview; Lightning Spear benchmark/runtime coupling remains a potential source boundary. File length alone did not justify another split.
- **Conditional generation candidate:** DungeonGenerator can retain partial generated state after failure. Decide diagnostic-preview retention versus runtime rollback before broadening builder cleanup; no extra exception reproduction was run.
- Tutorial door-close cancellation releases locks but remains latched until owner reinitialization; automatic retry is not defined. Scene callbacks cannot roll back native loading once started. The ability fix covers end notification, not all start/effect callback exceptions; a throwing RelicProcManager proc Dispose can still interrupt other unregister work.

### Documentation and Doc Impact Check

- SessionLog: this follow-up appended to the same author's existing task log; source-file reasons are listed above.
- StructureMemory: updated SceneRuntimeSaveStructure, WeaponAndGASStructure, BossAndMobEncounterStructure, RelicRuntimeStructure, LootRewardStructure, DialogueNpcAffectionStructure, TutorialSupportStructure, ProceduralDungeonRoomPipeline and LevelDesignEditorToolStructure to map current cleanup/ownership boundaries and limits.
- RefactorBacklog: added the focused DialogueDisableSessionCleanup entry (`proposed`).
- ErrorLog: recorded repeated disable/deferred-destruction/owner-release traps and the seven additional authoring guards.
- DecisionLog: no additional change in this follow-up; earlier changes retained. Architecture/Contracts unchanged; no promotion proposed for these local corrections.
- Presentation HTML: source links/overview scope remain applicable; no stale candidate identified and no Presentation files changed.
