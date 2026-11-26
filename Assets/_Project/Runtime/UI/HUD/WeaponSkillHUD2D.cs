using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityGAS;

/// <summary>
/// 책임 :
/// - 현재 장착 무기의 Skill1, Skill2 쿨다운/충전 HUD를 플레이어 상태에 맞춰 갱신한다.
/// - 플레이어 등록/해제와 무기 장착 변경에 반응해 HUD 표시 대상을 안전하게 동기화한다.
/// </summary>
public class WeaponSkillHUD2D : MonoBehaviour, IDefaultHudVisibilityTarget
{
    /// <summary>
    /// 책임 :
    /// - 무기 HUD의 개별 스킬 슬롯이 사용하는 비주얼 참조를 묶는다.
    /// - 기본 상태와 시전 중 상태를 슬롯 단위로 전환할 수 있게 한다.
    /// - 각 슬롯이 어떤 입력 액션의 글리프를 표시할지 함께 보관한다.
    /// </summary>
    [System.Serializable]
    public class SkillSlotUI
    {
        [Tooltip("가능하면 슬롯 루트 오브젝트를 직접 연결합니다. 비어 있으면 icon 등의 부모에서 추론합니다.")]
        public GameObject root;
        [Tooltip("켜져 있으면 이 슬롯은 현재 입력 바인딩 글리프를 표시합니다.")]
        public bool useInputGuide;
        [Tooltip("이 슬롯이 표시할 입력 액션입니다. 아이콘 가이드가 있으면 InputBindingService를 통해 현재 바인딩 이미지를 읽습니다.")]
        public InputActionId inputActionId = InputActionId.PrimaryAttack;
        public Image icon;
        [Tooltip("입력 키 가이드 루트입니다. 비어 있으면 inputGuideIcon의 오브젝트를 직접 사용합니다.")]
        public GameObject inputGuideRoot;
        [Tooltip("InputGlyphDatabase에서 가져온 현재 바인딩 아이콘을 표시할 Image입니다.")]
        public Image inputGuideIcon;
        [Tooltip("스킬 시전/실행 중 기존 아이콘 위에 얹을 강조 비주얼입니다.")]
        public GameObject activeOverlay;
        [Tooltip("activeOverlay 안의 Image를 직접 연결하면, 현재 스킬 아이콘 스프라이트를 자동 동기화합니다.")]
        public Image activeOverlayImage;
        public Image cooldownFill;   // fillAmount = remaining/total (Image Type Filled 필요)
        [Tooltip("선택. 지정하면 Bloom 같은 활성 지속시간 표시는 cooldownFill 대신 이 Image를 사용합니다.")]
        public Image activeDurationFill;
        [Header("Ready Flash")]
        [Tooltip("선택. 쿨타임 완료 순간에 반짝일 별도 글로우 Image입니다. 비워두면 icon 자체를 색/스케일로 반짝입니다.")]
        public Image readyFlashImage;
        [Tooltip("쿨타임 완료 반짝임 지속 시간입니다.")]
        public float readyFlashDuration = 0.22f;
        [Tooltip("쿨타임 완료 반짝임 색입니다. readyFlashImage를 쓰면 이 색으로 글로우를 표시합니다.")]
        public Color readyFlashColor = new Color(1f, 0.95f, 0.55f, 1f);
        [Tooltip("readyFlashImage가 없을 때 아이콘을 얼마나 크게 튕길지 정합니다.")]
        public float readyFlashScale = 1.16f;
        public TMP_Text cooldownText; // 선택(초 표기)
        public TMP_Text chargeText;   // 선택(예: 2/3)

        [System.NonSerialized] public bool cooldownFillConfigCaptured;
        [System.NonSerialized] public Image.Type cooldownFillType;
        [System.NonSerialized] public Image.FillMethod cooldownFillMethod;
        [System.NonSerialized] public int cooldownFillOrigin;
        [System.NonSerialized] public bool cooldownFillVisibilityWarningLogged;
        [System.NonSerialized] public bool readyStateInitialized;
        [System.NonSerialized] public bool wasReady;
        [System.NonSerialized] public int lastChargeCount = -1;
        [System.NonSerialized] public float readyFlashRemaining;
        [System.NonSerialized] public bool readyFlashScaleCaptured;
        [System.NonSerialized] public Vector3 readyFlashBaseScale;
        [System.NonSerialized] public bool readyFlashColorCaptured;
        [System.NonSerialized] public Color readyFlashBaseIconColor;
        [System.NonSerialized] public Material readyFlashOriginalMaterial;
        [System.NonSerialized] public Material readyFlashMaterialInstance;
        [System.NonSerialized] internal Material readyFlashIdleMaterial;
        [System.NonSerialized] internal Shader readyFlashIdleShader;
        [System.NonSerialized] internal Texture readyFlashIdleTexture;
        [System.NonSerialized] internal bool readyFlashIdleMaterialLeased;
        [System.NonSerialized] internal HudDisplayTextCache cooldownDisplayText = new();
        [System.NonSerialized] internal HudDisplayTextCache chargeDisplayText = new();
    }

    [Header("Refs")]
    [SerializeField] private WeaponInventory2D inventory;
    [SerializeField] private AbilitySystem abilitySystem;
    [SerializeField] private WeaponEquipController weaponEquipController;

    [Header("Visibility")]
    [SerializeField] private GameObject hudRoot;

    [Header("UI Slots")]
    public SkillSlotUI attackUI;
    public SkillSlotUI skill1UI;
    public SkillSlotUI skill2UI;

    [Header("Casting Visual")]
    [SerializeField] private Color normalIconColor = Color.white;
    [SerializeField] private Color activeIconColor = new Color(1f, 0.92f, 0.55f, 1f);
    [SerializeField] private float activePulseSpeed = 8f;
    [SerializeField] private float activePulseStrength = 0.18f;

    private PlayerCombatInput2D combatInput;
    private bool weaponInputBlocked;
    private bool IsWeaponInputBlocked => inventory != null && combatInput != null && combatInput.IsWeaponInputBlocked;

    private CanvasGroup hudCanvasGroup;
    private Graphic[] hudGraphics;
    private AbilityDefinition attackDef;
    private AbilityDefinition skill1Def;
    private AbilityDefinition skill2Def;
    private WeaponAbilitySelector abilitySelector;
    private InputBindingService cachedInputBindingService;
    private readonly WeaponSkillHudTooltipPresenter tooltipPresenter = new();

    private void Awake()
    {
        if (hudRoot == null)
            hudRoot = gameObject;

        hudCanvasGroup = hudRoot.GetComponent<CanvasGroup>();
        if (hudRoot == gameObject && hudCanvasGroup == null)
            hudGraphics = hudRoot.GetComponentsInChildren<Graphic>(includeInactive: true);

        TryResolvePlayerRefs();
        RebuildSelector();
        RefreshVisibility();
    }

    private void OnEnable()
    {
        PlayerRuntimeRegistry.PlayerRegistered += HandlePlayerRegistered;
        PlayerRuntimeRegistry.PlayerUnregistered += HandlePlayerUnregistered;

        TryResolvePlayerRefs();
        RebuildSelector();
        BindInventoryEvents();
        RefreshAbilityRefs();
        RefreshVisibility();
    }

    private void OnDisable()
    {
        tooltipPresenter.Hide();
        WeaponSkillHudSlotPresenter.CancelReadyFlash(attackUI);
        WeaponSkillHudSlotPresenter.CancelReadyFlash(skill1UI);
        WeaponSkillHudSlotPresenter.CancelReadyFlash(skill2UI);
        PlayerRuntimeRegistry.PlayerRegistered -= HandlePlayerRegistered;
        PlayerRuntimeRegistry.PlayerUnregistered -= HandlePlayerUnregistered;
        UnbindInventoryEvents();
    }


    private void HandlePlayerRegistered(PlayerInteractor2D player)
    {
        UnbindInventoryEvents();
        TryResolvePlayerRefs(player);
        RebuildSelector();
        BindInventoryEvents();
        RefreshAbilityRefs();
        RefreshVisibility();
    }

    private void HandlePlayerUnregistered(PlayerInteractor2D player)
    {
        if (player == null)
            return;

        if (inventory != null && inventory.gameObject == player.gameObject)
        {
            UnbindInventoryEvents();
            inventory = null;
            abilitySystem = null;
            weaponEquipController = null;
            abilitySelector = null;
            RefreshAbilityRefs();
            RefreshVisibility();
        }
    }

    private void TryResolvePlayerRefs(PlayerInteractor2D player = null)
    {
        if (player == null)
        {
            player = PlayerRuntimeRegistry.CurrentPlayer != null
                ? PlayerRuntimeRegistry.CurrentPlayer
            : PlayerInteractor2D.Instance;
        }

        if (player != null)
        {
            inventory = player.GetComponent<WeaponInventory2D>();
            abilitySystem = player.GetComponent<AbilitySystem>();
            weaponEquipController = player.GetComponentInChildren<WeaponEquipController>(true);
        }

        if (inventory == null) inventory = FindFirstObjectByType<WeaponInventory2D>();
        if (abilitySystem == null && inventory != null) abilitySystem = inventory.GetComponent<AbilitySystem>();
        if (abilitySystem == null) abilitySystem = FindFirstObjectByType<AbilitySystem>();
        if (weaponEquipController == null && inventory != null)
            weaponEquipController = inventory.EquipController;
        if (weaponEquipController == null && inventory != null)
            weaponEquipController = inventory.GetComponentInChildren<WeaponEquipController>(true);
        if (weaponEquipController == null && abilitySystem != null)
            weaponEquipController = abilitySystem.GetComponentInChildren<WeaponEquipController>(true);
        if (weaponEquipController == null)
            weaponEquipController = FindFirstObjectByType<WeaponEquipController>();
        combatInput = inventory != null ? inventory.GetComponent<PlayerCombatInput2D>() : null;
    }

    private void RebuildSelector()
    {
        abilitySelector = inventory != null
            ? new WeaponAbilitySelector(inventory, weaponEquipController)
            : null;
    }

    private void BindInventoryEvents()
    {
        if (inventory == null)
            return;

        inventory.OnEquippedChanged -= HandleEquippedChanged;
        inventory.OnInventoryChanged -= HandleInventoryChanged;
        inventory.OnEquippedChanged += HandleEquippedChanged;
        inventory.OnInventoryChanged += HandleInventoryChanged;
    }

    private void UnbindInventoryEvents()
    {
        if (inventory == null)
            return;

        inventory.OnEquippedChanged -= HandleEquippedChanged;
        inventory.OnInventoryChanged -= HandleInventoryChanged;
    }

    private void HandleEquippedChanged(int prevIdx, int newIdx, WeaponDefinition prevW, WeaponDefinition newW)
    {
        RebuildSelector();
        RefreshAbilityRefs();
    }

    private void HandleInventoryChanged()
    {
        RebuildSelector();
        RefreshAbilityRefs();
    }

    private void RefreshAbilityRefs()
    {
        tooltipPresenter.Hide();
        if (inventory == null)
        {
            attackDef = skill1Def = skill2Def = null;
            ApplySlot(attackUI, null);
            ApplySlot(skill1UI, null);
            ApplySlot(skill2UI, null);
            RefreshVisibility();
            return;
        }

        attackDef = null;
        skill1Def = abilitySelector != null
            ? abilitySelector.ResolveAbility(WeaponAbilitySlot.Skill1)
            : inventory.GetActiveAbility(WeaponAbilitySlot.Skill1);
        skill2Def = abilitySelector != null
            ? abilitySelector.ResolveAbility(WeaponAbilitySlot.Skill2)
            : inventory.GetActiveAbility(WeaponAbilitySlot.Skill2);

        ApplySlot(attackUI, attackDef);
        ApplySlot(skill1UI, skill1Def);
        ApplySlot(skill2UI, skill2Def);
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        weaponInputBlocked = IsWeaponInputBlocked;
        if (hudRoot == null)
            return;

        bool hasPlayerRefs = inventory != null && abilitySystem != null && !weaponInputBlocked;
        if (hudRoot != gameObject)
        {
            if (hudRoot.activeSelf != hasPlayerRefs)
                hudRoot.SetActive(hasPlayerRefs);
            return;
        }

        if (hudCanvasGroup != null)
        {
            hudCanvasGroup.alpha = hasPlayerRefs ? 1f : 0f;
            hudCanvasGroup.interactable = hasPlayerRefs;
            hudCanvasGroup.blocksRaycasts = hasPlayerRefs;
            return;
        }

        if (hudGraphics == null)
            hudGraphics = hudRoot.GetComponentsInChildren<Graphic>(includeInactive: true);

        for (int i = 0; i < hudGraphics.Length; i++)
        {
            if (hudGraphics[i] == null)
                continue;

            if (hudGraphics[i].gameObject == gameObject)
                continue;

            hudGraphics[i].enabled = hasPlayerRefs;
        }
    }

    private void ApplySlot(SkillSlotUI ui, AbilityDefinition def)
    {
        WeaponSkillHudSlotPresenter.ApplySlot(ui, def, normalIconColor, GetInputBindingService());
    }

    private void Update()
    {
        if (weaponInputBlocked != IsWeaponInputBlocked)
            RefreshAbilityRefs();
        tooltipPresenter.Update(inventory, !weaponInputBlocked && abilitySystem != null, skill1UI, skill1Def, skill2UI, skill2Def);
        if (weaponInputBlocked)
            return;

        if (abilitySystem == null) return;

        UpdateDynamicIcon(skill1UI, WeaponAbilitySlot.Skill1, skill1Def);
        UpdateDynamicIcon(skill2UI, WeaponAbilitySlot.Skill2, skill2Def);
        UpdateCooldownAndCharge(skill1UI, WeaponAbilitySlot.Skill1, skill1Def);
        UpdateCooldownAndCharge(skill2UI, WeaponAbilitySlot.Skill2, skill2Def);
        UpdateCastingVisual(skill1UI, skill1Def);
        UpdateCastingVisual(skill2UI, skill2Def);
    }

    private void HandleBindingChanged(InputActionId action)
    {
        InputBindingService input = GetInputBindingService();
        WeaponSkillHudSlotPresenter.RefreshInputGuideIcon(attackUI, input);
        WeaponSkillHudSlotPresenter.RefreshInputGuideIcon(skill1UI, input);
        WeaponSkillHudSlotPresenter.RefreshInputGuideIcon(skill2UI, input);
    }

    private void OnDestroy()
    {
        if (cachedInputBindingService != null)
            cachedInputBindingService.BindingChanged -= HandleBindingChanged;
        WeaponSkillHudSlotPresenter.ReleaseReadyFlashMaterial(attackUI);
        WeaponSkillHudSlotPresenter.ReleaseReadyFlashMaterial(skill1UI);
        WeaponSkillHudSlotPresenter.ReleaseReadyFlashMaterial(skill2UI);
    }

    private void UpdateDynamicIcon(SkillSlotUI ui, WeaponAbilitySlot slot, AbilityDefinition def)
    {
        WeaponSkillHudSlotPresenter.UpdateDynamicIcon(ui, slot, def, ResolveHudIconOverrideProvider());
    }

    private IWeaponAbilityHudIconOverrideProvider ResolveHudIconOverrideProvider()
    {
        WeaponAbilityRuntimeState runtimeState = weaponEquipController != null
            ? weaponEquipController.GetCurrentWeaponRuntimeState()
            : null;

        return runtimeState as IWeaponAbilityHudIconOverrideProvider;
    }

    private IWeaponAbilityHudDurationOverrideProvider ResolveHudDurationOverrideProvider()
    {
        WeaponAbilityRuntimeState runtimeState = weaponEquipController != null
            ? weaponEquipController.GetCurrentWeaponRuntimeState()
            : null;

        if (runtimeState is IWeaponAbilityHudDurationOverrideProvider weaponProvider)
            return weaponProvider;

        return abilitySystem != null
            ? abilitySystem.GetComponent<IWeaponAbilityHudDurationOverrideProvider>()
            : null;
    }

    /// <summary>
    /// 책임 :
    /// - 현재 AbilitySystem의 캐스팅/실행 상태를 슬롯 정의와 비교해 시전 중 비주얼을 전환한다.
    /// - 별도 대체 오브젝트가 없으면 기본 비주얼만 유지한다.
    /// </summary>
    private void UpdateCastingVisual(SkillSlotUI ui, AbilityDefinition def)
    {
        WeaponSkillHudSlotPresenter.UpdateCastingVisual(
            ui,
            def,
            abilitySystem,
            normalIconColor,
            activeIconColor,
            activePulseSpeed,
            activePulseStrength);
    }

    /// <summary>
    /// 책임 :
    /// - HUD가 사용하는 입력 바인딩 서비스 참조를 한 번만 확보해 반복 조회 비용을 줄인다.
    /// - 서비스 생성은 bootstrap에 맡겨 플레이어 해제 중 HUD 갱신이 서비스를 재생성하지 않게 한다.
    /// </summary>
    private InputBindingService GetInputBindingService()
    {
        if (cachedInputBindingService != InputBindingService.Instance)
        {
            if (cachedInputBindingService != null)
                cachedInputBindingService.BindingChanged -= HandleBindingChanged;
            cachedInputBindingService = InputBindingService.Instance;
            // Keep this data-only subscription while disabled; OnDestroy releases it.
            if (cachedInputBindingService != null)
                cachedInputBindingService.BindingChanged += HandleBindingChanged;
        }

        return cachedInputBindingService;
    }
    private void UpdateCooldownAndCharge(SkillSlotUI ui, WeaponAbilitySlot slot, AbilityDefinition def)
    {
        WeaponSkillHudSlotPresenter.UpdateCooldownAndCharge(
            ui,
            slot,
            def,
            abilitySystem,
            ResolveHudDurationOverrideProvider());
    }


}
