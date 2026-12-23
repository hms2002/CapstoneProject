# Scene restore readiness

- PlayerRuntimeRegistry, RunLevelRewards, PlayerSceneRestoreBootstrapper and confirmation now use explicit player/definition/readiness checks instead of a confirmation coroutine. PlayerSpawner reports entry readiness to SceneTransitionCoordinator; Hub heal waits for pending restoration. See SceneRuntimeSaveStructure.
- Unity PlayMode: 92 passed, 0 failed (Logs/SceneRestoreReady.xml). Includes real ProtoTypeHub to ProceduralShadowCorridor transition with a captured half-heart deficit, delayed item readiness, missing HP snapshot, forced timeout, retry without duplicate equip, invalid no-fade scene, route/BGM and GAS regressions. The isolated prefab test uses an empty upgrade profile.
- No standalone or manual portal playtest. Unsupported save IDs or missing scene services can require correcting content before retry succeeds.
