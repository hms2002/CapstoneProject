using CapstoneAudio;
using UnityEngine;
using UnityGAS;

/// <summary>
/// 제물 비용 타입에 따라 석상 비주얼을 전환하고, 지불 성공 후 석상 애니메이션 이벤트로 숏컷 개방을 완료합니다.
/// </summary>
// 책임: 석상 제물 비용 판정, 시각 상태 전환, 애니메이션 이벤트 기반 숏컷 개방을 처리한다.
public class StatueShortcut : TemporaryShortcut
{
    private static readonly SoundRef OfferMagicStoneSound = SoundRef.FromKey("sound_player_OfferMagicstone");
    private static readonly SoundRef OfferBloodSound = SoundRef.FromKey("sound_player_OfferBlood");

    public enum CostType
    {
        MagicStone,
        HP
    }

    private static readonly int OutlineEnabledID = Shader.PropertyToID("_OutlineEnabled");
    private static readonly int OfferTriggerID = Animator.StringToHash("Offer");
    private static readonly int OfferingStateID = Animator.StringToHash("OfferingState");

    private const string InsufficientOfferingMessage = "제물이 부족합니다";
    private const int OfferingStateEmpty = 0;
    private const int OfferingStateFilling = 1;
    private const int OfferingStateFilled = 2;

    /// <summary>
    /// 책임: 석상 비용 타입 하나에 대응하는 본체 스프라이트와 AnimatorController 세트를 보관합니다.
    /// </summary>
    [System.Serializable]
    private struct StatueVisualProfile
    {
        [SerializeField] private Sprite statueSprite;
        [SerializeField] private RuntimeAnimatorController animatorController;

        public Sprite StatueSprite => statueSprite;
        public RuntimeAnimatorController AnimatorController => animatorController;
    }

    [Header("비용 설정")]
    [SerializeField] private CostType costType;
    [SerializeField] private int costAmount = 100;
    [SerializeField] private bool allowLethalPayment;

    [Header("HP 비용 설정")]
    [SerializeField] private AttributeDefinition healthAttribute;

    [Header("월드 표시")]
    [SerializeField] private GameObject requirementRoot;
    [SerializeField] private SpriteRenderer requirementIconRenderer;
    [SerializeField] private Component requirementAmountText;
    [SerializeField] private GameObject interactPromptRoot;
    [SerializeField] private GameObject activatedRoot;
    [SerializeField] private Sprite magicStoneIcon;
    [SerializeField] private Sprite hpIcon;

    [Header("석상 애니메이션")]
    [SerializeField] private Animator statueAnimator;
    [SerializeField] private bool waitForOfferingFillAnimationEvent = true;

    [Header("비용 타입별 비주얼")]
    [SerializeField] private SpriteRenderer statueRenderer;
    [SerializeField] private StatueVisualProfile magicStoneVisual;
    [SerializeField] private StatueVisualProfile hpVisual;

    [Header("하이라이트")]
    [SerializeField] private SpriteRenderer highlightRenderer;
    [SerializeField] private GameObject highlightTarget;
    [SerializeField] private GameObject doorGuidanceArrow;

    private MaterialPropertyBlock propBlock;
    private bool interactionHighlighted;
    private bool doorGuidanceActive;
    private DoorObject subscribedDoor;
    private Vector3 guidanceArrowPosition;
    private bool waitingForOfferingFill;
    private IPlayerInteractor pendingSuccessPlayer;

    protected override void Awake()
    {
        base.Awake();

        propBlock = new MaterialPropertyBlock();
        ApplyCostTypeVisual();
        RefreshVisualState();
        OnUnHighlight();
        if (doorGuidanceArrow != null)
        {
            guidanceArrowPosition = doorGuidanceArrow.transform.localPosition;
            doorGuidanceArrow.SetActive(false);
        }
    }

    private void OnEnable()
    {
        subscribedDoor = targetDoor;
        if (subscribedDoor != null)
            subscribedDoor.InteractionRejected += HandleDoorInteractionRejected;
    }

    private void OnDisable()
    {
        if (subscribedDoor != null)
            subscribedDoor.InteractionRejected -= HandleDoorInteractionRejected;
        subscribedDoor = null;
        interactionHighlighted = false;
        ClearDoorGuidance();
    }

    private void HandleDoorInteractionRejected(DoorObject door)
    {
        if (door != targetDoor || costType != CostType.MagicStone || IsActivated || waitingForOfferingFill)
            return;

        doorGuidanceActive = true;
        RefreshHighlight();
        if (doorGuidanceArrow != null)
            doorGuidanceArrow.SetActive(true);
    }

    private void LateUpdate()
    {
        if (!doorGuidanceActive)
            return;
        if (targetDoor == null || !targetDoor.isActiveAndEnabled || IsActivated || waitingForOfferingFill)
        {
            ClearDoorGuidance();
            return;
        }

        if (doorGuidanceArrow != null)
            doorGuidanceArrow.transform.localPosition = guidanceArrowPosition +
                Vector3.up * (Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI / 0.6f)) * 0.2f);
    }

    private void ClearDoorGuidance()
    {
        doorGuidanceActive = false;
        if (doorGuidanceArrow != null)
        {
            doorGuidanceArrow.SetActive(false);
            doorGuidanceArrow.transform.localPosition = guidanceArrowPosition;
        }
        RefreshHighlight();
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        ApplyCostTypeVisual();
    }

    public override void OnPlayerNearby()
    {
        base.OnPlayerNearby();
        RefreshVisualState();
    }

    public override void OnPlayerLeave()
    {
        base.OnPlayerLeave();
        RefreshVisualState();
    }

    public override void OnHighlight()
    {
        interactionHighlighted = true;
        RefreshHighlight();
    }

    public override void OnUnHighlight()
    {
        interactionHighlighted = false;
        RefreshHighlight();
    }

    private void RefreshHighlight()
    {
        bool visible = (interactionHighlighted || doorGuidanceActive) && !IsActivated && !waitingForOfferingFill;
        if (highlightRenderer != null)
        {
            propBlock ??= new MaterialPropertyBlock();
            highlightRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(OutlineEnabledID, visible ? 1f : 0f);
            highlightRenderer.SetPropertyBlock(propBlock);
        }

        if (highlightTarget != null)
            highlightTarget.SetActive(visible);
    }

    public override bool CanInteract(IPlayerInteractor player)
    {
        RefreshVisualState();
        return !waitingForOfferingFill && base.CanInteract(player);
    }

    protected override bool CheckCondition(IPlayerInteractor player)
    {
        switch (costType)
        {
            case CostType.MagicStone:
                return CurrencyManager.Instance != null && CurrencyManager.Instance.GetMagicStone() >= costAmount;

            case CostType.HP:
                var attributeSet = player != null ? player.Transform.GetComponent<AttributeSet>() : null;
                if (attributeSet == null || healthAttribute == null)
                    return false;

                float currentHp = attributeSet.GetAttributeValue(healthAttribute);
                return allowLethalPayment ? currentHp >= costAmount : currentHp > costAmount;

            default:
                return false;
        }
    }

    protected override void ConsumeCondition(IPlayerInteractor player)
    {
        switch (costType)
        {
            case CostType.MagicStone:
                CurrencyManager.Instance?.SpendMagicStone(costAmount);
                PlayPaymentSound(OfferMagicStoneSound, player);
                break;

            case CostType.HP:
                var attributeSet = player != null ? player.Transform.GetComponent<AttributeSet>() : null;
                if (attributeSet != null && healthAttribute != null)
                {
                    float previousHp = attributeSet.GetAttributeValue(healthAttribute);
                    attributeSet.TryModifyAttributeValue(healthAttribute, -costAmount, this, UnityGAS.AttributeChangeReason.Cost);
                    PlayPaymentSound(OfferBloodSound, player);
                    if (attributeSet.GetAttributeValue(healthAttribute) < previousHp)
                    {
                        // The offering remains an HP cost; reuse combat feedback without applying damage twice.
                        GameObject target = attributeSet.gameObject;
                        target.GetComponent<IHitFeedbackReceiver2D>()?.OnHitFeedback(
                            new HitFeedbackPayload(gameObject, 0f, 0f));
                        CombatHitAudioPlayback.PlayImpact(
                            system: null, spec: null, damageEffect: null, target: target, causer: gameObject);
                    }
                }
                break;
        }
    }

    /// <summary>석상 지불이 성공했을 때 플레이어 위치 기준으로 지불 사운드를 재생합니다.</summary>
    private void PlayPaymentSound(SoundRef sound, IPlayerInteractor player)
    {
        GameObject instigator = player != null && player.Transform != null
            ? player.Transform.gameObject
            : null;

        SoundPlaybackUtility.Play(sound, instigator: instigator, causer: gameObject, position: transform.position, sourceObject: this);
    }

    protected override bool TryBeginDeferredSuccess(IPlayerInteractor player)
    {
        if (!waitForOfferingFillAnimationEvent || statueAnimator == null)
            return false;

        waitingForOfferingFill = true;
        pendingSuccessPlayer = player;
        ClearDoorGuidance();

        if (requirementRoot != null)
            requirementRoot.SetActive(false);

        if (interactPromptRoot != null)
            interactPromptRoot.SetActive(false);

        if (highlightTarget != null)
            highlightTarget.SetActive(false);

        statueAnimator.SetInteger(OfferingStateID, OfferingStateFilling);
        statueAnimator.ResetTrigger(OfferTriggerID);
        statueAnimator.SetTrigger(OfferTriggerID);

        return true;
    }

    public void CompleteOfferingFillAnimation()
    {
        if (!waitingForOfferingFill)
            return;

        IPlayerInteractor player = pendingSuccessPlayer;
        waitingForOfferingFill = false;
        pendingSuccessPlayer = null;

        if (statueAnimator != null)
            statueAnimator.SetInteger(OfferingStateID, OfferingStateFilled);

        CompleteSuccessfulInteraction(player);
    }

    protected override void OnSuccess()
    {
        base.OnSuccess();
        ClearDoorGuidance();
        RefreshVisualState();
        OnUnHighlight();
    }

    public override string GetInteractDescription()
    {
        if (IsActivated)
            return string.Empty;

        return costType == CostType.MagicStone
            ? GameText.Format("code.statueshortcut.001988760f", "마정석 {0}개 바치기", costAmount)
            : GameText.Format("code.statueshortcut.5e8d92c449", "체력 {0} 바치기", costAmount);
    }

    protected override void OnFail(IPlayerInteractor player)
    {
        base.OnFail(player);
        WarningPopupPlayback.ShowMessage(GameText.Get("interaction.statueshortcut.insufficientofferingmessage", InsufficientOfferingMessage));
    }

    private bool IsActivated => targetDoor != null && targetDoor.IsOpen;

    private void RefreshVisualState()
    {
        bool activated = IsActivated;

        if (requirementRoot != null)
            requirementRoot.SetActive(!activated);

        if (interactPromptRoot != null)
            interactPromptRoot.SetActive(false);

        if (activatedRoot != null)
            activatedRoot.SetActive(activated);

        if (highlightTarget != null && activated)
            highlightTarget.SetActive(false);

        if (statueAnimator != null && !waitingForOfferingFill)
            statueAnimator.SetInteger(OfferingStateID, activated ? OfferingStateFilled : OfferingStateEmpty);
    }

    private void ApplyCostTypeVisual()
    {
        TextPresentationBinding.TrySetText(requirementAmountText, costAmount.ToString());

        StatueVisualProfile visual = costType == CostType.MagicStone ? magicStoneVisual : hpVisual;

        if (requirementIconRenderer != null)
            requirementIconRenderer.sprite = costType == CostType.MagicStone ? magicStoneIcon : hpIcon;

        if (statueRenderer != null && visual.StatueSprite != null)
            statueRenderer.sprite = visual.StatueSprite;

        if (statueAnimator != null && visual.AnimatorController != null)
            statueAnimator.runtimeAnimatorController = visual.AnimatorController;
    }
}
