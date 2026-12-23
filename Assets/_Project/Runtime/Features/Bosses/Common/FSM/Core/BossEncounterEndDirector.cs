using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 책임:
/// - 보스전 클리어 조건, 최종 사망 연출, 보상/포털 활성화를 씬 단위로 조율한다.
/// - 개별 보스 사망과 보스전 종료를 분리해 단일보스와 분열/다중 보스가 같은 종료 파이프라인을 쓰게 한다.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Capstone/Boss/Boss Encounter End Director")]
public sealed class BossEncounterEndDirector : MonoBehaviour
{
    private static readonly List<BossEncounterEndDirector> ActiveDirectors = new();

    /// <summary>
    /// 조우 전체의 클리어 조건이 확정됐을 때 한 번 발생한다.
    /// 개별 보스 사망이 아닌 encounter 단위 신호이므로, 분열/다중 보스의 최종 승리 기록에 사용한다.
    /// </summary>
    public static event System.Action<BossEncounterEndDirector, BossControllerBase> EncounterCompleted;

    [Header("Clear")]
    [SerializeField] private BossEncounterClearCondition clearCondition;
    [SerializeField] private bool suppressManagedBossAutomaticRewards = true;

    [Header("Final Presentation")]
    [SerializeField] private BossDeathPresentation finalDeathPresentation;
    [SerializeField] private bool useFinalDeathPresentation = true;
    [SerializeField, Min(0f)] private float rewardDelayAfterClearSeconds = 0f;

    [Header("Rewards")]
    [SerializeField] private CorridorBossRouteSetSO routeSet;
    [SerializeField] private bool isFinalRouteSet;
    [SerializeField] private TreasureChest treasureChest;
    [SerializeField] private GameObject exitPortal;
    [SerializeField] private bool hideAuthoredObjectsOnStart = true;

    [Header("Experience Reward")]
    [SerializeField] private ExperiencePickup2D experiencePickupPrefab;
    [SerializeField, Min(0)] private int stageOneBossExperience = 120;
    [SerializeField, Min(0)] private int stageTwoBossExperience = 150;
    [SerializeField, Min(0)] private int stageThreeBossExperience = 180;
    [SerializeField, Min(1)] private int experiencePerPickup = 5;
    [SerializeField, Min(1)] private int maximumExperiencePickupCount = 30;
    [SerializeField, Min(0f)] private float experiencePickupScatterRadius = 1.2f;

    [Header("Run Gold Reward")]
    [SerializeField] private GoldPickup2D goldPickupPrefab;
    [SerializeField, Min(0)] private int baseGoldReward = 50;

    [Header("Debug")]
    [SerializeField] private bool logDebug;

    private NPCData trackedDialogueNpc;
    private bool hasCompleted;
    private Coroutine completionRoutine;

    public static bool SuppressesAutomaticRewardReady(BossControllerBase boss)
    {
        if (boss == null)
            return false;

        for (int i = 0; i < ActiveDirectors.Count; i++)
        {
            BossEncounterEndDirector director = ActiveDirectors[i];
            if (director != null && director.SuppressesRewardsFor(boss))
                return true;
        }

        return false;
    }

    /// <summary>
    /// 책임 : 현재 보스를 관리하는 encounter가 명시한 테마 RouteSet과 최종보스 여부를 진행 시스템에 제공한다.
    /// </summary>
    public static bool TryResolveRouteContext(
        BossControllerBase boss,
        out CorridorBossRouteSetSO resolvedRouteSet,
        out bool resolvedIsFinalRouteSet)
    {
        resolvedRouteSet = null;
        resolvedIsFinalRouteSet = false;
        if (boss == null)
            return false;

        for (int i = 0; i < ActiveDirectors.Count; i++)
        {
            BossEncounterEndDirector director = ActiveDirectors[i];
            if (director == null ||
                director.clearCondition == null ||
                !director.clearCondition.ControlsBoss(boss) ||
                director.routeSet == null)
                continue;

            resolvedRouteSet = director.routeSet;
            resolvedIsFinalRouteSet = director.isFinalRouteSet;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 지정한 보스가 이 encounter의 클리어 조건에 포함되는지 반환한다.
    /// </summary>
    public bool ControlsBoss(BossControllerBase boss)
    {
        ResolveReferences();
        return clearCondition != null && clearCondition.ControlsBoss(boss);
    }

    internal static void TrackDialogueOutcome(BossControllerBase boss, NPCData npc)
    {
        if (boss == null || npc == null)
            return;

        // 분열 후 원래 보스가 사라질 수 있으므로 전투 시작 시 조우 전체에 연결한다.
        foreach (BossEncounterEndDirector director in ActiveDirectors)
        {
            if (director == null || director.hasCompleted || director.gameObject.scene != boss.gameObject.scene ||
                !director.ControlsBoss(boss))
                continue;

            if (director.trackedDialogueNpc == null)
            {
                director.trackedDialogueNpc = npc;
                RunSessionStore.OnRunEnded += director.HandleRunEnded;
            }
            return;
        }
    }

    private NPCData StopTrackingDialogueOutcome()
    {
        RunSessionStore.OnRunEnded -= HandleRunEnded;
        NPCData npc = trackedDialogueNpc;
        trackedDialogueNpc = null;
        return npc;
    }

    private void HandleRunEnded(RunEndReason reason)
    {
        NPCData npc = StopTrackingDialogueOutcome();
        if (reason == RunEndReason.Defeat && !hasCompleted)
            BossDialogueProgressStore.RegisterDefeat(npc);
    }

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        if (!hideAuthoredObjectsOnStart)
            return;

        if (treasureChest != null)
        {
            LogDebug($"Hiding authored chest on start: {treasureChest.name}.");
            treasureChest.gameObject.SetActive(false);
        }

        if (exitPortal != null)
        {
            LogDebug($"Hiding authored portal on start: {exitPortal.name}.");
            exitPortal.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (!ActiveDirectors.Contains(this))
            ActiveDirectors.Add(this);
    }

    private void OnDisable()
    {
        ActiveDirectors.Remove(this);
        StopTrackingDialogueOutcome();

        if (completionRoutine != null)
        {
            StopCoroutine(completionRoutine);
            completionRoutine = null;
        }
    }

    private void Update()
    {
        if (hasCompleted)
            return;

        ResolveReferences();
        if (clearCondition == null || !clearCondition.IsCleared)
            return;

        hasCompleted = true;
        BossDialogueProgressStore.RegisterVictory(StopTrackingDialogueOutcome());
        completionRoutine = StartCoroutine(CompleteEncounterRoutine());
    }

    private void ResolveReferences()
    {
        if (clearCondition == null)
            clearCondition = GetComponent<BossEncounterClearCondition>();
    }

    private bool SuppressesRewardsFor(BossControllerBase boss)
    {
        return suppressManagedBossAutomaticRewards &&
               ControlsBoss(boss);
    }

    private IEnumerator CompleteEncounterRoutine()
    {
        BossControllerBase rewardBoss = clearCondition != null ? clearCondition.RewardBoss : null;
        // Split bosses finish the run stage only when the entire encounter clears.
        if (suppressManagedBossAutomaticRewards)
            RunProgressPlayback.NotifyBossDefeated(rewardBoss);

        EncounterCompleted?.Invoke(this, rewardBoss);

        if (rewardDelayAfterClearSeconds > 0f)
            yield return new WaitForSeconds(rewardDelayAfterClearSeconds);
        LogDebug($"Clear condition completed. RewardBoss={(rewardBoss != null ? rewardBoss.name : "None")}.");
        BossRewardContext context = BuildRewardContext(rewardBoss);
        Vector3 rewardOrigin = clearCondition != null ? clearCondition.RewardOrigin : transform.position;
        // Terminal endings snapshot run currency before returning to this routine.
        if (context.IsFinalRouteSet)
        {
            HandleRewards(context, rewardOrigin);
            context.MarkPortalHandled();
        }
        bool usedCustomFinalePresentation = false;

        if (clearCondition is IBossEncounterFinalePresentationProvider finaleProvider &&
            finaleProvider.TryCreateFinalePresentationRoutine(this, out IEnumerator finaleRoutine) &&
            finaleRoutine != null)
        {
            usedCustomFinalePresentation = true;
            yield return finaleRoutine;
        }

        BossDeathPresentation presentation = ResolveFinalDeathPresentation(rewardBoss);
        if (!usedCustomFinalePresentation && useFinalDeathPresentation && presentation != null)
        {
            presentation.Bind(rewardBoss);
            if (presentation.IsRunning || presentation.TryBeginDeathSequence(false))
            {
                while (presentation != null && presentation.IsRunning)
                    yield return null;
            }

            if (presentation != null && presentation.CompletedViaTerminalEnding)
            {
                LogDebug("Encounter completed through terminal ending sequence.");
                completionRoutine = null;
                yield break;
            }
        }

        LogRewardContext(context);

        if (!context.IsFinalRouteSet)
        {
            // Start all normal-boss rewards and the portal reveal in the same frame.
            HandleGoldReward(rewardOrigin);
            HandleExperienceReward(context, rewardOrigin);
            HandleRewards(context, rewardOrigin);
            HandlePortal(context);
        }
        LogDebug("Encounter completed.");
        completionRoutine = null;
    }

    private BossDeathPresentation ResolveFinalDeathPresentation(BossControllerBase rewardBoss)
    {
        if (finalDeathPresentation != null)
            return finalDeathPresentation;

        return rewardBoss != null ? rewardBoss.GetComponent<BossDeathPresentation>() : null;
    }

    private BossRewardContext BuildRewardContext(BossControllerBase rewardBoss)
    {
        BossRewardModifierAggregate modifiers = RunModifierService.CurrentRewardSnapshot.BossRewardModifiers;
        return BossRunProgressPolicy.Evaluate(
            new BossRunProgressRequest(
                rewardBoss,
                RunRoutePlayback.Backend,
                modifiers,
                routeSet,
                isFinalRouteSet)).ToRewardContext();
    }

    private void HandleRewards(BossRewardContext context, Vector3 rewardOrigin)
    {
        if (context == null || context.RewardsHandled)
            return;

        if (context.IsFinalRouteSet)
        {
            if (BossRewardSpawnService.GrantFinalMagicStoneReward(context, this))
                context.MarkRewardsHandled();

            return;
        }

        if (treasureChest == null)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning("[BossEncounterEndDirector] TreasureChest is not assigned.", this);
            return;
        }

        LogDebug(
            $"Activating treasure chest '{treasureChest.name}' at '{treasureChest.gameObject.name}'. " +
            $"BeforeActiveSelf={treasureChest.gameObject.activeSelf}.");

        bool activated = BossRewardSpawnService.ActivateTreasureChest(new BossRewardActivationRequest(
            context,
            context.SpecialRewardPreset,
            treasureChest,
            rewardOrigin,
            this));

        if (!activated)
        {
            LogDebug($"Treasure chest activation returned false for '{treasureChest.name}'.");
            return;
        }

        treasureChest.PlayRewardReveal();
        LogDebug(
            $"Treasure chest '{treasureChest.name}' activated. " +
            $"AfterActiveSelf={treasureChest.gameObject.activeSelf}.");
        context.MarkRewardsHandled();
    }

    private void HandleGoldReward(Vector3 origin)
    {
        if (!RunSessionStore.IsRunActive || goldPickupPrefab == null || baseGoldReward <= 0)
            return;

        int total = Random.Range(Mathf.CeilToInt(baseGoldReward * 0.85f),
            Mathf.FloorToInt(baseGoldReward * 1.15f) + 1);
        RelicKillRewardMultiplierRuntime rewardMultiplier =
            PlayerRuntimeRegistry.GetPlayerComponent<RelicKillRewardMultiplierRuntime>();
        if (rewardMultiplier != null)
            total = rewardMultiplier.ApplyGoldReward(total);

        int count = Mathf.Min(8, total);
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = Random.insideUnitCircle * experiencePickupScatterRadius;
            GoldPickup2D pickup = Instantiate(goldPickupPrefab, origin + (Vector3)offset, Quaternion.identity);
            pickup.Initialize(total / count + (i < total % count ? 1 : 0));
        }
    }

    private void HandleExperienceReward(BossRewardContext context, Vector3 rewardOrigin)
    {
        if (context == null || context.IsFinalRouteSet || experiencePickupPrefab == null || !RunSessionStore.IsRunActive)
            return;

        int stageExperience = ResolveNormalStageBossExperience(ResolveNormalBossStageIndex(context));
        if (stageExperience <= 0)
            return;

        RelicKillRewardMultiplierRuntime rewardMultiplier =
            PlayerRuntimeRegistry.GetPlayerComponent<RelicKillRewardMultiplierRuntime>();
        if (rewardMultiplier != null)
            stageExperience = rewardMultiplier.ApplyExperienceReward(stageExperience);

        int spawnedCount = ExperiencePickupDropSpawner.SpawnDistributed(
            experiencePickupPrefab,
            rewardOrigin,
            stageExperience,
            experiencePerPickup,
            maximumExperiencePickupCount,
            experiencePickupScatterRadius);
        LogDebug(
            $"Spawned boss experience. Stage={RunRoutePlayback.CurrentStageIndexOrInvalid + 1}, " +
            $"TotalExperience={stageExperience}, PickupCount={spawnedCount}.");
    }

    private int ResolveNormalStageBossExperience(int stageIndex)
    {
        return stageIndex switch
        {
            0 => stageOneBossExperience,
            1 => stageTwoBossExperience,
            2 => stageThreeBossExperience,
            _ => 0
        };
    }

    private static int ResolveNormalBossStageIndex(BossRewardContext context)
    {
        int routeStageIndex = RunRoutePlayback.CurrentStageIndexOrInvalid;
        if (routeStageIndex >= 0)
            return routeStageIndex;

        GamePlayData data = RunSessionStore.Data;
        if (data?.defeatedBossIds == null)
            return 0;

        int clearedBeforeCurrent = data.defeatedBossIds.Count;
        string currentBossId = context?.RouteSet != null
            ? context.RouteSet.StableThemeId
            : null;
        if (!string.IsNullOrWhiteSpace(currentBossId) &&
            data.defeatedBossIds.Contains(currentBossId))
        {
            clearedBeforeCurrent--;
        }

        return Mathf.Clamp(clearedBeforeCurrent, 0, 2);
    }

    private void HandlePortal(BossRewardContext context)
    {
        if (context == null || context.PortalHandled)
            return;

        if (exitPortal == null)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning("[BossEncounterEndDirector] Exit portal is not assigned.", this);
            return;
        }

        exitPortal.SetActive(true);
        RestorePortalVisibilityAndInteraction(exitPortal);
        PlayPortalRevealPresentation(exitPortal);
        LogDebug($"Portal '{exitPortal.name}' activated.");
        context.MarkPortalHandled();
    }

    private static void PlayPortalRevealPresentation(GameObject root)
    {
        if (root == null)
            return;

        BossRewardObjectRevealPresentation presentation =
            root.GetComponent<BossRewardObjectRevealPresentation>();
        if (presentation == null)
            presentation = root.GetComponentInChildren<BossRewardObjectRevealPresentation>(true);

        presentation?.PlayReveal();
    }

    private static void RestorePortalVisibilityAndInteraction(GameObject portalRoot)
    {
        if (portalRoot == null)
            return;

        Renderer[] renderers = portalRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = true;
        }

        Collider2D[] colliders = portalRoot.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = true;
        }

        ScenePortal[] scenePortals = portalRoot.GetComponentsInChildren<ScenePortal>(true);
        for (int i = 0; i < scenePortals.Length; i++)
        {
            if (scenePortals[i] != null)
                scenePortals[i].enabled = true;
        }
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void LogDebug(string message)
    {
        if (logDebug)
            CapstoneDiagnostics.EditorOnlyLog.Log($"[BossEncounterEndDirector] {message}", this);
    }

    private void LogRewardContext(BossRewardContext context)
    {
        if (!logDebug)
            return;

        RunRouteCatalogSO activeCatalog = RunRoutePlayback.ActiveRouteCatalog;
        string catalogName = activeCatalog != null
            ? activeCatalog.name
            : "None";
        bool hasActivePlan = RunRoutePlayback.HasActivePlan;
        int currentStageIndex = RunRoutePlayback.CurrentStageIndexOrInvalid;
        int totalStageCount = RunRoutePlayback.TotalStageCount;

        LogDebug(
            $"Reward context. RouteSet={ResolveRouteSetName(context)}, " +
            $"IsFinalRouteSet={(context != null && context.IsFinalRouteSet)}, " +
            $"HasActivePlan={hasActivePlan}, Stage={currentStageIndex + 1}/{totalStageCount}, " +
            $"Catalog={catalogName}, RouteSetKey={(context != null ? context.RouteSetKey : 0)}.");
    }

    private static string ResolveRouteSetName(BossRewardContext context)
    {
        return context != null && context.RouteSet != null ? context.RouteSet.name : "None";
    }
}
