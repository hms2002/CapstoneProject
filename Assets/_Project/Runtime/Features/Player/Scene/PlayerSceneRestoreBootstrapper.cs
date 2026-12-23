using UnityEngine;
using UnityEngine.SceneManagement;

// 책임: 현재 씬의 등록된 플레이어에 저장 상태를 적용하고 검증 성공 시에만 완료한다.
[DisallowMultipleComponent]
public sealed class PlayerSceneRestoreBootstrapper : MonoBehaviour
{
    [SerializeField] private MonoBehaviour resolverSource;
    [SerializeField] private MonoBehaviour weaponRuntimeRestorerSource;
    [SerializeField] private MonoBehaviour relicRuntimeRestorerSource;
    [SerializeField, Min(0.1f)] private float maxWaitSeconds = 5f;
    [SerializeField, Min(0.05f)] private float retryInterval = 0.1f;
    [SerializeField] private bool restoreOnStart = true;

    // 책임: 준비 대기와 적용 후 검증을 구분하여 재시도 시 장비를 중복 장착하지 않는다.
    public enum RestorePhase { Idle, Waiting, Applying, Verifying, Completed, Failed }
    public RestorePhase Phase { get; private set; }
    public string Failure { get; private set; } = string.Empty;
    private PlayerRuntimeState applied;
    private float deadline;
    private float nextCheck;
    private bool started;
    private bool busy;
    private PlayerRuntimeState observedRequest;
    private bool reportedFailure;
    private string waitingFor;

    private void OnEnable()
    {
        PlayerRuntimeRegistry.RegistrationCompleted += OnRegistered;
        if (started && Phase != RestorePhase.Completed) RetryRestore();
    }

    private void OnDisable()
    {
        PlayerRuntimeRegistry.RegistrationCompleted -= OnRegistered;
    }

    private void Start()
    {
        started = true;
        if (restoreOnStart || (PlayerRuntimeRegistry.ReadyPlayer != null && PlayerRuntimeRegistry.ReadyPlayer.gameObject == gameObject))
            RetryRestore();
    }

    private void OnRegistered(PlayerInteractor2D player)
    {
        if (started && player != null && player.gameObject == gameObject)
            RetryRestore();
    }

    private void Update()
    {
        if ((Phase == RestorePhase.Waiting || Phase == RestorePhase.Verifying) &&
            Time.unscaledTime >= nextCheck)
            TryRestorePendingState();
    }

    public void RetryRestore()
    {
        if (busy || Phase == RestorePhase.Completed) return;
        // A verification retry alone cannot repair a changed inventory. Re-equip only on explicit retry.
        if (Phase == RestorePhase.Failed && applied != null &&
            PlayerSceneRestorePlanner.TryGatherPlayerComponents(gameObject, this, out var context) &&
            !PlayerSceneRestorePlanner.MatchesPendingEquipmentState(applied, context))
            applied = null;
        Failure = string.Empty;
        deadline = Time.unscaledTime + Mathf.Max(.1f, maxWaitSeconds);
        Phase = RestorePhase.Waiting;
        TryRestorePendingState();
    }

    public bool TryRestorePendingState() => TryRestorePendingState(gameObject);

    public bool TryRestorePendingState(GameObject player)
    {
        if (busy || player != gameObject || !isActiveAndEnabled || Phase == RestorePhase.Completed)
            return false;

        var state = RunSessionStore.PeekPendingPlayerState();
        if (state == null)
        {
            Phase = RestorePhase.Idle;
            applied = null;
            return false;
        }

        if (!PlayerSceneRestorePlanner.IsRestoreAllowedForCurrentScene()) return false;

        if (Phase == RestorePhase.Idle || Phase == RestorePhase.Failed)
        {
            Failure = string.Empty;
            deadline = Time.unscaledTime + Mathf.Max(.1f, maxWaitSeconds);
        }
        busy = true;
        try
        {
            if (!ReferenceEquals(observedRequest, state))
            {
                observedRequest = state;
                reportedFailure = false;
                GameplayStatistics.Count(GameplayStat.SYS_RESTORE_REQUEST);
            }
            if (!ReferenceEquals(applied, state)) applied = null;
            if (TryComplete(player, state)) return true;
            Phase = applied == null ? RestorePhase.Waiting : RestorePhase.Verifying;
            nextCheck = Time.unscaledTime + Mathf.Max(.05f, retryInterval);
            if (Time.unscaledTime >= deadline)
                Fail(waitingFor);
        }
        catch (System.Exception error)
        {
            Fail(waitingFor);
            Debug.LogException(error, this);
        }
        finally { busy = false; }
        return false;
    }

    private void Fail(string step)
    {
        if (!reportedFailure) GameplayStatistics.Count(GameplayStat.SYS_RESTORE_FAILED);
        reportedFailure = true;
        Phase = RestorePhase.Failed;
        Failure = $"플레이어 복원을 완료하지 못했습니다. 확인 단계: {step}";
        CapstoneDiagnostics.EditorOnlyLog.LogWarning(Failure, this);
    }

    private bool TryComplete(GameObject player, PlayerRuntimeState state)
    {
        waitingFor = "씬 및 플레이어 등록";
        var current = PlayerRuntimeRegistry.ReadyPlayer;
        if (!started || current == null || current.gameObject != player ||
            player.scene != SceneManager.GetActiveScene() || !PlayerSceneRestorePlanner.IsRestoreAllowedForCurrentScene())
            return false;

        waitingFor = "레벨업 특성";
        if (!RunLevelRewards.AreEffectsReady(current)) return false;

        if (applied == null)
        {
            waitingFor = "아이템 데이터 및 장비";
            if (!PlayerSceneRestorePlanner.IsItemRestoreReady()) return false;
            IPlayerRuntimeResolver resolver = player.GetComponent<PlayerRuntimeResolverBridge>();
            resolver ??= resolverSource as IPlayerRuntimeResolver;
            if (resolver == null) return false;
            waitingFor = "장비 정의 및 인벤토리";
            var request = new PlayerRuntimeRestoreRequest(player, state);
            var result = PlayerSceneRestoreExecutionService.CreateResult(request, resolver, this);
            if (!result.Succeeded) return false;
            waitingFor = "GAS 컴포넌트";
            if (result.Context.attributeSet == null ||
                result.Context.effectRunner == null || result.Context.abilitySystem == null ||
                result.Context.tagSystem == null) return false;

            waitingFor = "영구 강화";
            if (!PlayerHealthRestoreUtility.TryPrepareHealthDeficitRestore(player)) return false;
            if (!ReferenceEquals(state, RunSessionStore.PeekPendingPlayerState()) ||
                current != PlayerRuntimeRegistry.ReadyPlayer) return false;

            waitingFor = "무기 및 유물 적용";
            IWeaponRuntimeStateRestorer weapon = player.GetComponent<WeaponAbilityRuntimeStateBridge>();
            IRelicRuntimeStateRestorer relic = player.GetComponent<RelicRuntimeStateBridge>();
            weapon ??= weaponRuntimeRestorerSource as IWeaponRuntimeStateRestorer;
            relic ??= relicRuntimeRestorerSource as IRelicRuntimeStateRestorer;
            if ((weapon == null && state.weaponRuntimeStates?.Count > 0) ||
                (relic == null && state.relicRuntimeStates?.Count > 0)) return false;

            Phase = RestorePhase.Applying;
            PlayerRuntimeRestoreCoordinator.RestoreAll(state, result.Context, resolver, weapon, relic, this);
            applied = state;
        }

        waitingFor = "장비 일치 및 체력";
        Phase = RestorePhase.Verifying;
        if (!PlayerSceneRestoreConfirmationService.TryConfirm(state, player, this)) return false;

        applied = null;
        if (SceneDomainNamePolicy.IsHubSceneName(player.scene.name))
        {
            bool heal = RunSessionStore.ConsumePendingHubReturnFullHeal();
            heal |= RunSessionStore.ConsumePendingHubLoadFullHeal();
            if (heal) PlayerHealthRestoreUtility.FillLinkedHealthToMax(player, player);
        }
        if (reportedFailure) GameplayStatistics.Count(GameplayStat.SYS_RESTORE_RECOVERED);
        observedRequest = null;
        Phase = RestorePhase.Completed;
        return true;
    }
}
