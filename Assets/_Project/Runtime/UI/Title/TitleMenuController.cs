using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

[DisallowMultipleComponent]
// Responsibility: coordinates title scene menu panels, input locks, and scene launch flow.
public sealed class TitleMenuController : MonoBehaviour
{
    private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";
    private const float LaunchPreloadTimeoutSeconds = 30f;

    [Header("Main Menu")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private CanvasGroup mainMenuCanvasGroup;
    [SerializeField] private UIChainDropPresentation mainMenuPresentation;
    [SerializeField] private TitleLanguageMenuUI languageMenu;

    [Header("Panels")]
    [SerializeField] private TitleProfileSlotPanelUI profileSlotPanel;
    [SerializeField] private SettingsPanelUI settingsPanel;
    [SerializeField] private KeyBindingPanelUI keyBindingPanel;

    [Header("Intro")]
    [SerializeField] private TitleIntroPlayer introPlayer;
    [SerializeField] private bool playIntroForNewProfile = true;

    [Header("Flow")]
    [SerializeField] private bool openMainMenuOnStart = true;
    [SerializeField] private bool lockMainMenuWhileSlotPanelOpen = true;
    [SerializeField, Min(0f)] private float mainMenuInputUnlockDelay = 0.18f;

    [Header("Presentation")]
    [SerializeField] private bool adaptSceneCanvasToPresentationViewport = true;
    [SerializeField] private PresentationCanvasAdapter presentationCanvasAdapter;

    private bool listenersBound;
    private bool isLoading;
    private bool mainMenuLockedBySettingsPanel;
    private Coroutine mainMenuUnlockCoroutine;
    private ButtonNavigationGroup keyboardNavigation;
    private Button reportButton;
    private TMPro.TextMeshProUGUI reportText;
    private GameLanguageOption? reportLanguage;
    private TMPro.TMP_FontAsset reportFont;
    private float nextReportFontCheck;
    private const string ReportUrl = "https://docs.google.com/forms/d/e/1FAIpQLSeGRhhOFP4Gw2I2svR7NLoYqveB4CmBXQJBlm-ItVdYvk91ew/viewform?usp=pp_url";

    private void Awake()
    {
        SceneDomainCoordinator.EnsureInstance();
        ResolveReferences();
        EnsurePresentationCanvasAdapter();
        EnsureUiInputReady();
        BindListeners();
        if (languageMenu != null) CreateReportButton();
        keyboardNavigation = new ButtonNavigationGroup(false, newGameButton, settingsButton, quitButton,
            languageMenu != null ? languageMenu.ToggleButton : null, reportButton);
        TitleProfileSlotService.EnsureInstance();
    }

    private void Start()
    {
        ResolveReferences();
        EnsurePresentationCanvasAdapter();

        if (profileSlotPanel != null && profileSlotPanel.gameObject.activeSelf)
            profileSlotPanel.gameObject.SetActive(false);

        EnsureUiInputReady();
        SetMainMenuInteractable(true);

        if (openMainMenuOnStart)
        {
            mainMenuPresentation?.PlayOpen(playSound: false);
            StartMainMenuUnlockLead();
        }
    }

    private void OnEnable()
    {
        MouseCursorService.EnsureInstance().SetDomain(this, MouseCursorDomain.SystemUi, priority: 0);
    }

    private void OnDisable()
    {
        MouseCursorService.Instance?.ClearDomain(this);
        StopMainMenuUnlockLead();
        keyboardNavigation?.Reset();
    }

    private void LateUpdate()
    {
        bool inputAllowed = !isLoading && !IsIntroActive && mainMenuUnlockCoroutine == null &&
                            !mainMenuLockedBySettingsPanel &&
                            (profileSlotPanel == null || !profileSlotPanel.gameObject.activeSelf) &&
                            (settingsPanel == null || !settingsPanel.gameObject.activeSelf) &&
                            (keyBindingPanel == null || !keyBindingPanel.gameObject.activeSelf) &&
                            (SceneTransitionCoordinator.Instance == null || !SceneTransitionCoordinator.Instance.IsTransitionActive) &&
                            (LoadingOverlayController.Instance == null || !LoadingOverlayController.Instance.IsActiveLoadingPresentation);
        languageMenu?.RefreshInput(inputAllowed);
        bool menuAvailable = inputAllowed && (languageMenu == null || !languageMenu.IsOpen);
        if (reportButton != null)
        {
            if (menuAvailable) RefreshReportLabel();
            bool visible = menuAvailable && reportFont != null;
            if (reportButton.gameObject.activeSelf != visible)
                reportButton.gameObject.SetActive(visible);
        }
        keyboardNavigation?.Refresh(menuAvailable);
    }

    private void RefreshReportLabel()
    {
        var language = GameSettingsService.Instance?.DisplayedLanguage ?? GameLanguageOption.Korean;
        if (reportLanguage == language && reportFont != null && reportText.font == reportFont) return;
        if (Time.unscaledTime < nextReportFontCheck) return;
        nextReportFontCheck = Time.unscaledTime + 0.25f;

        // Retain the last readable label until both the translation and its glyphs are ready.
        string caption = GameText.Get("title.bug_report", null);
        var font = languageMenu.GetNativeFont(language);
        if (string.IsNullOrEmpty(caption) || font == null) return;
        foreach (char c in caption)
            if (!char.IsWhiteSpace(c) && !font.HasCharacter(c, searchFallbacks: true, tryAddCharacter: true))
                return;

        reportText.font = reportFont = font;
        reportText.text = caption;
        reportLanguage = language;
        nextReportFontCheck = 0f;
    }

    private void CreateReportButton()
    {
        var root = new GameObject("BugReportButton", typeof(RectTransform));
        root.SetActive(false);
        root.layer = languageMenu.gameObject.layer;
        var rect = (RectTransform)root.transform;
        rect.SetParent(languageMenu.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.right;
        rect.anchoredPosition = new Vector2(-32f, 24f);
        rect.sizeDelta = new Vector2(214f, 60f);
        var panel = root.AddComponent<Image>();
        panel.sprite = languageMenu.OptionBackground;
        panel.type = Image.Type.Sliced;
        if (panel.sprite == null) panel.color = new Color(.16f, .11f, .24f, .95f);

        var label = new GameObject("Label", typeof(RectTransform));
        label.layer = root.layer;
        var labelRect = (RectTransform)label.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(12f, 4f);
        labelRect.offsetMax = -labelRect.offsetMin;
        reportText = label.AddComponent<TMPro.TextMeshProUGUI>();
        reportText.fontSize = 29f;
        reportText.alignment = TMPro.TextAlignmentOptions.Midline;
        reportFont = languageMenu.GetNativeFont(GameLanguageOption.Korean);
        if (reportFont != null)
        {
            reportText.font = reportFont;
            reportText.text = "버그 제보";
        }
        reportText.raycastTarget = false;
        reportButton = root.AddComponent<Button>();
        reportButton.targetGraphic = reportText;
        var colors = reportButton.colors;
        colors.highlightedColor = colors.selectedColor = new Color(1f, .8f, .35f);
        colors.pressedColor = new Color(1f, .62f, .2f);
        reportButton.colors = colors;
        reportButton.onClick.AddListener(OpenReport);
    }

    private void OpenReport()
    {
        if (!isActiveAndEnabled || isLoading || !reportButton.isActiveAndEnabled) return;
        string language = reportLanguage switch
        {
            GameLanguageOption.English => "English",
            GameLanguageOption.Japanese => "日本語",
            GameLanguageOption.SimplifiedChinese => "简体中文",
            GameLanguageOption.TraditionalChinese => "繁體中文",
            _ => "한국어"
        };
        Application.OpenURL(ReportUrl + "&entry.1618433545=" + System.Uri.EscapeDataString(language)
            + "&entry.984326341=" + System.Uri.EscapeDataString(Application.version));
    }

    private void Update()
    {
        RefreshSettingsPanelInputLock();

        if (!Input.GetKeyDown(KeyCode.Escape) || isLoading || IsIntroActive)
            return;

        ResolveReferences();

        if (languageMenu != null && languageMenu.TryHandleCloseRequest())
            return;

        if (profileSlotPanel != null && profileSlotPanel.TryHandleCloseRequest())
            return;

        if (keyBindingPanel != null && keyBindingPanel.TryHandleCloseRequest())
            return;

        if (settingsPanel != null && settingsPanel.IsActive)
            settingsPanel.CloseUI();
    }

    private void ResolveReferences()
    {
        Scene activeScene = SceneManager.GetActiveScene();

        if (profileSlotPanel == null || profileSlotPanel.gameObject.scene != activeScene)
            profileSlotPanel = FindSceneComponent<TitleProfileSlotPanelUI>(activeScene);

        if (settingsPanel == null || settingsPanel.gameObject.scene != activeScene)
            settingsPanel = FindSceneComponent<SettingsPanelUI>(activeScene);

        if (keyBindingPanel == null || keyBindingPanel.gameObject.scene != activeScene)
            keyBindingPanel = FindSceneComponent<KeyBindingPanelUI>(activeScene);

        if (introPlayer == null || introPlayer.gameObject.scene != activeScene)
            introPlayer = FindSceneComponent<TitleIntroPlayer>(activeScene);

        if (mainMenuCanvasGroup == null)
            mainMenuCanvasGroup = GetComponentInChildren<CanvasGroup>(true);

        if (mainMenuPresentation == null)
            mainMenuPresentation = GetComponentInChildren<UIChainDropPresentation>(true);
    }

    private void BindListeners()
    {
        if (listenersBound)
            return;

        if (newGameButton != null)
            newGameButton.onClick.AddListener(HandleNewGamePressed);

        if (settingsButton != null)
            settingsButton.onClick.AddListener(HandleSettingsPressed);

        if (quitButton != null)
            quitButton.onClick.AddListener(HandleQuitPressed);

        listenersBound = true;
    }

    private void HandleNewGamePressed()
    {
        ResolveReferences();
        keyboardNavigation?.Suspend();
        OpenSlotPanel();
    }

    private void HandleSettingsPressed()
    {
        ResolveReferences();
        if (settingsPanel == null)
            return;

        keyboardNavigation?.Suspend();
        StopMainMenuUnlockLead();
        mainMenuLockedBySettingsPanel = true;
        SetMainMenuInteractable(false);
        settingsPanel.OpenUI();
    }

    private void HandleQuitPressed()
    {
        Application.Quit();
    }

    private void OpenSlotPanel()
    {
        ResolveReferences();
        if (profileSlotPanel == null)
            return;

        StopMainMenuUnlockLead();
        SetMainMenuInteractable(!lockMainMenuWhileSlotPanelOpen);
        profileSlotPanel.Open(HandleSlotSelected, HandleSlotPanelClosed);
    }

    private void HandleSlotPanelClosed()
    {
        if (isLoading || IsIntroActive)
            return;

        SetMainMenuInteractable(true);
        StartMainMenuUnlockLead();
    }

    private void HandleSlotSelected(int slotIndex)
    {
        if (isLoading || IsIntroActive)
            return;

        TitleProfileSlotService service = TitleProfileSlotService.EnsureInstance();
        if (service == null)
            return;

        if (!service.TryCreateLaunchRequest(slotIndex, out TitleProfileLaunchRequest request))
            return;

        StartCoroutine(CoLaunchFromSlot(request));
    }

    private bool ShouldPlayIntroBeforeLaunch(TitleProfileLaunchRequest request)
    {
        return playIntroForNewProfile &&
               request.Action == TitleProfileLaunchAction.StartNewRun &&
               introPlayer != null;
    }

    private IEnumerator CoLaunchFromSlot(TitleProfileLaunchRequest request)
    {
        isLoading = true;
        StopMainMenuUnlockLead();
        SetMainMenuInteractable(false);
        SetProfileSlotPanelInteractionBlocked(true);

        LoadingOverlayController loadingOverlay = LoadingOverlayController.EnsureInstance();
        loadingOverlay?.BeginManagedPresentation(showImmediately: true);
        yield return null;

        if (!TitleProfileLaunchService.PreparePreloadWindow(request, GameDataManager.Instance))
        {
            AbortLaunch(loadingOverlay);
            yield break;
        }

        yield return WaitForLaunchPreload();

        if (ShouldPlayIntroBeforeLaunch(request))
            yield return PlayIntroBeforeLaunch(loadingOverlay);

        TitleProfileLaunchResult launchResult =
            TitleProfileLaunchService.PrepareLaunch(request, GameDataManager.Instance);
        if (!launchResult.Succeeded)
        {
            AbortLaunch(loadingOverlay);
            yield break;
        }

        yield return LoadPreparedScene(launchResult.TargetSceneName, loadingOverlay);
    }

    private IEnumerator WaitForLaunchPreload()
    {
        float elapsed = 0f;
        while (PresentationPreloadService.GetPendingProviderOperationCount() > 0)
        {
            if (elapsed >= LaunchPreloadTimeoutSeconds)
            {
                CapstoneDiagnostics.EditorOnlyLog.LogWarning(
                    "[TitleMenuController] Timed out waiting for title launch preload. Continuing launch.",
                    this);
                break;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator PlayIntroBeforeLaunch(LoadingOverlayController loadingOverlay)
    {
        bool introCompleted = false;
        bool didStartIntro =
            introPlayer != null &&
            introPlayer.TryPlay(() => introCompleted = true, keepViewVisibleOnCompleted: true);
        if (!didStartIntro)
            yield break;

        // Keep the slot screen covered until the intro's black background is opaque.
        while (introPlayer != null && introPlayer.IsPlaying && !introPlayer.IsViewOpaque)
            yield return null;
        if (introPlayer != null && introPlayer.IsViewOpaque)
            loadingOverlay?.ForceHidePresentation();

        while (!introCompleted && introPlayer != null && introPlayer.IsPlaying)
            yield return null;
    }

    private IEnumerator LoadPreparedScene(string targetSceneName, LoadingOverlayController loadingOverlay)
    {
        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            AbortLaunch(loadingOverlay);
            yield break;
        }

        SceneTransitionCoordinator transitionCoordinator = SceneTransitionCoordinator.EnsureInstance();
        if (transitionCoordinator == null || !transitionCoordinator.TryLoadScene(targetSceneName))
        {
            AbortLaunch(loadingOverlay);
            yield break;
        }

        Scene titleScene = gameObject.scene;
        while (transitionCoordinator != null && transitionCoordinator.IsTransitionActive)
            yield return null;

        // On success this scene-local controller is destroyed. A surviving title means load failed.
        if (titleScene.isLoaded && gameObject.scene == titleScene)
            AbortLaunch(loadingOverlay);
    }

    private void AbortLaunch(LoadingOverlayController loadingOverlay)
    {
        loadingOverlay?.ForceHidePresentation();
        introPlayer?.HideViewImmediate();
        isLoading = false;
        SetProfileSlotPanelInteractionBlocked(false);
        SetMainMenuInteractable(true);
    }

    private bool IsIntroActive => introPlayer != null && introPlayer.IsPlaying;

    private void SetProfileSlotPanelInteractionBlocked(bool blocked)
    {
        if (profileSlotPanel == null)
            return;

        profileSlotPanel.SetInteractionBlocked(blocked);
    }

    private void SetMainMenuInteractable(bool enabled)
    {
        if (mainMenuCanvasGroup == null)
            return;

        mainMenuCanvasGroup.interactable = enabled;
        mainMenuCanvasGroup.blocksRaycasts = enabled;
    }

    private void RefreshSettingsPanelInputLock()
    {
        if (!mainMenuLockedBySettingsPanel)
            return;

        ResolveReferences();
        if (settingsPanel != null && settingsPanel.gameObject.activeSelf)
            return;

        mainMenuLockedBySettingsPanel = false;
        StartMainMenuUnlockLead();
    }

    private void EnsureUiInputReady()
    {
        EnsurePresentationCanvasAdapter();
        EnsureEventSystemExists();
        EnsureCanvasRaycasterExists();
    }

    private void EnsurePresentationCanvasAdapter()
    {
        if (!adaptSceneCanvasToPresentationViewport)
            return;

        Canvas sceneCanvas = ResolveSceneCanvas();
        if (sceneCanvas == null)
            return;

        if (presentationCanvasAdapter == null || presentationCanvasAdapter.gameObject != sceneCanvas.gameObject)
            presentationCanvasAdapter = sceneCanvas.GetComponent<PresentationCanvasAdapter>();

        if (presentationCanvasAdapter == null)
            presentationCanvasAdapter = sceneCanvas.gameObject.AddComponent<PresentationCanvasAdapter>();

        presentationCanvasAdapter.ApplyNow(true);
    }

    private Canvas ResolveSceneCanvas()
    {
        Canvas ownCanvas = GetComponentInParent<Canvas>();
        if (ownCanvas != null)
            return ownCanvas;

        Scene activeScene = SceneManager.GetActiveScene();
        Canvas[] sceneCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneCanvases.Length; i++)
        {
            Canvas canvas = sceneCanvases[i];
            if (canvas == null || canvas.gameObject.scene != activeScene)
                continue;

            return canvas;
        }

        return null;
    }

    private void EnsureEventSystemExists()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        EventSystem[] existingEventSystems =
            FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        EventSystem activeSceneEventSystem = null;
        for (int i = 0; i < existingEventSystems.Length; i++)
        {
            EventSystem candidate = existingEventSystems[i];
            if (candidate == null)
                continue;

            if (candidate.gameObject.scene == activeScene)
            {
                activeSceneEventSystem = candidate;
                break;
            }
        }

        if (activeSceneEventSystem == null)
        {
            for (int i = 0; i < existingEventSystems.Length; i++)
            {
                EventSystem candidate = existingEventSystems[i];
                if (candidate == null)
                    continue;

                if (!string.Equals(candidate.gameObject.scene.name, DontDestroyOnLoadSceneName, System.StringComparison.Ordinal))
                    continue;

                Destroy(candidate.gameObject);
            }

            GameObject eventSystemObject = new GameObject("EventSystem");
            SceneManager.MoveGameObjectToScene(eventSystemObject, activeScene);
            activeSceneEventSystem = eventSystemObject.AddComponent<EventSystem>();
        }

        if (!activeSceneEventSystem.gameObject.activeSelf)
            activeSceneEventSystem.gameObject.SetActive(true);

#if ENABLE_INPUT_SYSTEM
        if (activeSceneEventSystem.GetComponent<InputSystemUIInputModule>() == null)
            activeSceneEventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
#else
        if (activeSceneEventSystem.GetComponent<StandaloneInputModule>() == null)
            activeSceneEventSystem.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }

    private void EnsureCanvasRaycasterExists()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        Canvas[] sceneCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneCanvases.Length; i++)
        {
            Canvas canvas = sceneCanvases[i];
            if (canvas == null || canvas.gameObject.scene != activeScene)
                continue;

            if (canvas.GetComponent<GraphicRaycaster>() != null)
                continue;

            canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    private void StartMainMenuUnlockLead()
    {
        if (mainMenuInputUnlockDelay <= 0f)
        {
            ForceUnlockMainMenuIfPossible();
            return;
        }

        StopMainMenuUnlockLead();
        mainMenuUnlockCoroutine = StartCoroutine(MainMenuUnlockRoutine());
    }

    private void StopMainMenuUnlockLead()
    {
        if (mainMenuUnlockCoroutine == null)
            return;

        StopCoroutine(mainMenuUnlockCoroutine);
        mainMenuUnlockCoroutine = null;
    }

    private System.Collections.IEnumerator MainMenuUnlockRoutine()
    {
        float elapsed = 0f;
        while (elapsed < mainMenuInputUnlockDelay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        mainMenuUnlockCoroutine = null;
        ForceUnlockMainMenuIfPossible();
    }

    private void ForceUnlockMainMenuIfPossible()
    {
        if (isLoading)
            return;

        if (profileSlotPanel != null && profileSlotPanel.IsActive)
            return;

        if (settingsPanel != null && settingsPanel.IsActive)
            return;

        SetMainMenuInteractable(true);
    }
    private static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        T[] candidates = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < candidates.Length; i++)
        {
            T candidate = candidates[i];
            if (candidate == null || candidate.gameObject.scene != scene)
                continue;

            return candidate;
        }

        return null;
    }
}
