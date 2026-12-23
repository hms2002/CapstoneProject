using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>Projects the run-owned first weapon-swap hint into an authored overhead prompt.</summary>
[DisallowMultipleComponent]
public sealed class WeaponSwapHintPresenter : MonoBehaviour
{
    private const float ReadableFontSize = 26f;
    private const float AmmoGap = 8f;

    [SerializeField] private RectTransform prompt;
    [SerializeField] private Image keyIcon;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private GameObject levelUpPrompt;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.4f, 0f);
    [SerializeField] private Vector2 uiOffset = new Vector2(-40f, 0f);

    private Canvas promptCanvas;
    private Transform boundPlayer;
    private WeaponInventory2D inventory;
    private OddIronAmmoWorldHUD ammoHud;
    private LocalizeStringEvent suspendedPromptBinding;
    private float authoredPromptWidth;
    private float authoredTextWidth;
    private TMP_FontAsset renderedFont;
    private KeyCode renderedKey;
    private bool hasRenderedKey;

    private void Awake()
    {
        promptCanvas = prompt != null ? prompt.GetComponentInParent<Canvas>() : null;
        authoredPromptWidth = prompt != null ? prompt.rect.width : 0f;
        if (promptText != null)
        {
            authoredTextWidth = promptText.rectTransform.rect.width;
            LocalizeTmpFontEvent.FitWithinAuthoredSize(promptText);
        }
        SetVisible(false);
    }

    private void OnEnable()
    {
        // The fixed caption would replace the key label when the prompt reopens.
        if (promptText != null && promptText.TryGetComponent(out LocalizeStringEvent binding) && binding.enabled)
        {
            suspendedPromptBinding = binding;
            binding.enabled = false;
        }
        hasRenderedKey = false;
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        SetVisible(false);
        if (suspendedPromptBinding != null)
        {
            suspendedPromptBinding.enabled = true;
            suspendedPromptBinding = null;
        }
    }

    private void HandleLocaleChanged(Locale _) => hasRenderedKey = false;

    private void LateUpdate()
    {
        Transform player = PlayerRuntimeRegistry.GetPlayerTransform();
        if (boundPlayer != player)
        {
            boundPlayer = player;
            inventory = player != null ? player.GetComponent<WeaponInventory2D>() : null;
            ammoHud = player != null ? player.GetComponentInChildren<OddIronAmmoWorldHUD>(true) : null;
        }

        GamePlayData run = RunSessionStore.Data;
        bool ready = run != null && run.weaponSwapHintUnlocked &&
                     !run.weaponSwapHintCompleted && inventory != null &&
                     inventory.HasWeapon(0) && inventory.HasWeapon(1) &&
                     inventory.IsSlotAccessible(0) && inventory.IsSlotAccessible(1);
        if (!ready || player == null || !player.gameObject.activeInHierarchy || !TryPosition(player))
        {
            SetVisible(false);
            return;
        }

        SetVisible(true);
        RefreshBinding();
        float blend = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 2.4f);
        if (promptText != null)
            promptText.color = Color.HSVToRGB(Mathf.Lerp(0.23f, 0.38f, blend), 0.62f, 1f);
    }

    private bool TryPosition(Transform player)
    {
        Camera camera = Camera.main;
        if (prompt == null || promptCanvas == null || camera == null ||
            prompt.parent is not RectTransform parent)
            return false;
        Vector3 screen = camera.WorldToScreenPoint(player.position + worldOffset);
        if (screen.z <= 0f || !camera.pixelRect.Contains((Vector2)screen))
            return false;
        Canvas canvas = promptCanvas.rootCanvas;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && uiCamera == null)
            return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 position))
            return false;

        position += uiOffset;
        if (ammoHud != null && ammoHud.TryGetWorldTop(out Vector3 ammoTop) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, camera.WorldToScreenPoint(ammoTop),
                uiCamera, out Vector2 ammoPosition))
        {
            // Keep both key styles on the same baseline, with room for the downward hover.
            position.y = Mathf.Max(position.y, ammoPosition.y + AmmoGap - prompt.rect.yMin);
        }
        position.y += 4f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 2.4f);
        prompt.localPosition = position;
        return true;
    }

    private void RefreshBinding()
    {
        InputBindingService input = InputBindingService.EnsureInstance();
        KeyCode key = input.GetKey(InputActionId.SwapWeapon);
        if (hasRenderedKey && key == renderedKey && (promptText == null || promptText.font == renderedFont))
            return;
        // Retry the authored fallback after localization finishes initializing.
        hasRenderedKey = LocalizationSettings.InitializationOperation.IsDone;
        renderedKey = key;
        InputGlyphPresentation glyph = input.GetKeyGlyph(key);
        if (keyIcon != null)
        {
            keyIcon.sprite = glyph.Icon;
            keyIcon.gameObject.SetActive(glyph.HasIcon);
        }
        if (promptText == null)
            return;

        renderedFont = promptText.font;
        string actionLabel = input.GetActionLabel(InputActionId.SwapWeapon);
        promptText.text = glyph.HasIcon ? actionLabel : $"[{glyph.DisplayLabel}] {actionLabel}";

        // Widen both the row and the label so the layout stays centered without scaling the key image.
        float baseWidth = glyph.HasIcon ? authoredTextWidth : authoredPromptWidth;
        float targetSize = Mathf.Clamp(ReadableFontSize, promptText.fontSizeMin, promptText.fontSizeMax);
        float targetWidth = Mathf.Ceil(promptText.preferredWidth * targetSize / promptText.fontSizeMax);
        float extraWidth = Mathf.Max(0f, targetWidth - baseWidth);
        prompt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, authoredPromptWidth + extraWidth);
        promptText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, baseWidth + extraWidth);
    }

    private void SetVisible(bool visible)
    {
        if (prompt != null && prompt.gameObject.activeSelf != visible)
            prompt.gameObject.SetActive(visible);
        if (visible && prompt != null)
            PlayerOverheadPromptLayout.Place(this, prompt, promptCanvas, PlayerOverheadPromptLayout.WeaponSwap);
        else
            PlayerOverheadPromptLayout.Remove(this);
    }
}
