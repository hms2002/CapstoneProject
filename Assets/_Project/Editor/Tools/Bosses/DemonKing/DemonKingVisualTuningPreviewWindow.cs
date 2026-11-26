using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CapstonePresentation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityGAS;

using Object = UnityEngine.Object;

internal sealed partial class DemonKingVisualTuningPreviewWindow : EditorWindow
{
    private const string DarkLordAnimationFolder = "Assets/_Project/Art/Sprites/Bosses/DarkLord";
    private const string DemonKingVfxFolder = "Assets/_Project/Resources/DemonKing/Vfx";
    private const string DemonKingAbilityLogicFolder =
        "Assets/_Project/Data/Abilities/Strategies/Bosses/DemonKing";
    private const int DefaultPreviewTextureSize = 512;
    private const float PreviewDepth = -10f;
    private const float MarkerRadius = 5f;
    private const float WindowPadding = 4f;
    private const float SplitterSize = 5f;
    private const float TopMinHeight = 260f;
    private const float PreviewMinWidth = 360f;
    private const float PatternControlsMinWidth = 320f;
    private const float TimelineMinWidth = 360f;
    private const float AdvancedToolsMinWidth = 300f;
    private const float RuntimePatternRunnerMinWidth = 320f;
    private const float BottomMinHeight = 160f;
    private const float PatternControlsDefaultWidth = 380f;
    private const float BottomDefaultHeight = 220f;
    private const float AdvancedToolsDefaultWidth = 340f;
    private const float RuntimePatternRunnerDefaultWidth = 360f;
    private const string PatternControlsWidthPrefKey = "DemonKingVisualTuningPreview.PatternControlsWidth";
    private const string BottomPaneHeightPrefKey = "DemonKingVisualTuningPreview.BottomPaneHeight";
    private const string AdvancedToolsWidthPrefKey = "DemonKingVisualTuningPreview.AdvancedToolsWidth";
    private const string RuntimePatternRunnerWidthPrefKey = "DemonKingVisualTuningPreview.RuntimePatternRunnerWidth";

    private static readonly Vector3 PreviewOrigin = new(14000f, 14000f, 0f);
    private static readonly Color PreviewBackground = new(0.075f, 0.075f, 0.085f, 1f);
    private static readonly Color BodyMarkerColor = new(0.9f, 0.9f, 0.9f, 0.78f);
    private static readonly Color HeldMarkerColor = new(0.25f, 0.85f, 1f, 1f);
    private static readonly Color ThrowMarkerColor = new(1f, 0.85f, 0.15f, 1f);
    private static readonly Color RecallMarkerColor = new(0.45f, 1f, 0.35f, 1f);
    private static readonly Color HitWindowColor = new(1f, 0.25f, 0.16f, 0.85f);

    private enum ToolTab
    {
        Preview,
        Composite,
        Animation,
        VfxHitTiming,
        Pattern,
        EgoSword,
        Sockets
    }

    private enum PreviewSubject
    {
        Composite,
        BodyClip,
        VfxPrefab,
        EgoSwordOffsets,
        SocketMap
    }

    private enum RuntimePatternPlaybackMode
    {
        OneShot,
        Loop
    }

    private readonly List<AnimationClip> darkLordClips = new();
    private readonly List<AnimationClip> vfxClips = new();
    private readonly List<GameObject> vfxPrefabs = new();
    private readonly List<ScriptableObject> abilityLogicAssets = new();
    private readonly List<SpriteFrameRow> clipRows = new();

    private ToolTab selectedTab = ToolTab.Preview;
    private PreviewSubject previewSubject = PreviewSubject.BodyClip;
    private AnimationClip selectedAnimationClip;
    private GameObject selectedVfxPrefab;
    private ScriptableObject selectedAbilityLogicAsset;
    private EgoSwordActor selectedEgoSword;
    private DemonKingVfxSocketMap selectedSocketMap;
    private Vector2 inspectorScroll;
    private Vector2 frameScroll;
    private Vector2 patternTimelineScroll;
    private Vector2 patternControlsScroll;
    private Vector2 runtimePatternRunnerScroll;
    private Vector2 serializedScroll;
    private ScriptableObject lastPatternWorkbenchAsset;
    private bool layoutPrefsLoaded;
    private float patternControlsPaneWidth;
    private float bottomPaneHeight;
    private float advancedToolsPaneWidth;
    private float runtimePatternRunnerPaneWidth;

    private Camera previewCamera;
    private RenderTexture previewTexture;
    private GameObject previewRoot;
    private GameObject previewInstance;
    private SpriteRenderer bodyPreviewRenderer;
    private SpriteRenderer egoSwordPreviewRenderer;
    private Animator[] previewAnimators = Array.Empty<Animator>();
    private ParticleSystem[] previewParticleSystems = Array.Empty<ParticleSystem>();
    private TopDownDebrisBounceEmitter2D[] previewDebrisEmitters = Array.Empty<TopDownDebrisBounceEmitter2D>();
    private double lastEditorTime;
    private bool previewPlaying = true;
    private bool loopPreview = true;
    private bool previewFacingLeft = true;
    private float previewTime;
    private float previewSpeed = 1f;
    private float previewCameraSize = 3.5f;
    private bool compositeShowBody = true;
    private bool compositeShowVfx = true;
    private bool compositeShowSockets = true;
    private bool compositeShowEgoSword = true;
    private DemonKingVfxSocketId compositeVfxSocket = DemonKingVfxSocketId.HandCounterImpact;
    private Vector2 compositeFallbackLeftOffset = Vector2.zero;
    private Vector3 compositeVfxPreviewScale = Vector3.one;
    private float compositeVfxRotationDeg;
    private int patternSelectedPhaseIndex;
    private int patternAppliedPhaseIndex = -1;
    private float patternTimelineTime;
    private float patternLastAppliedTimelineTime;
    private float patternPhasePreviewTime;
    private int patternPreviewBodyFrameIndex = -1;
    private bool patternShowWarningShape = true;
    private bool showFullPatternSerialized;
    private DemonKingController runtimePatternDemonKing;
    private Transform runtimePatternTarget;
    private bool runtimePatternCancelCurrentBeforeRun = true;
    private bool runtimePatternSelectedOnly = true;
    private bool runtimePatternPlayerInvulnerable = true;
    private RuntimePatternPlaybackMode runtimePatternPlaybackMode = RuntimePatternPlaybackMode.OneShot;
    private bool runtimePatternLivePreviewEnabled;
    private bool runtimePatternLivePreviewFrameTarget = true;
    private bool runtimePatternLivePreviewUseGameCameraMask = true;
    private float runtimePatternLivePreviewCameraSize = 5.5f;
    private float runtimePatternLivePreviewPadding = 1.25f;
    private AbilitySystem runtimePatternAbilitySystem;
    private AbilityDefinition runtimePatternAbilityDefinition;
    private string runtimePatternStatus;
    private double runtimePatternStartedAt;
    private DemonKingController runtimePatternIsolatedDemon;
    private bool runtimePatternShouldRestoreBossCombat;
    private TagSystem runtimePatternInvulnerableTagSystem;
    private GameplayTag runtimePatternInvulnerableTag;
    private bool runtimePatternInvulnerableApplied;
    private DemonKingPatternPreviewShape activePatternPreviewShape;
    private DemonKingPatternPreviewPhase activePatternPreviewPhase;
    private readonly List<DemonKingPatternPreviewShape> activePatternPreviewShapes = new();
    private DemonKingPatternPreviewCue activeBodyPreviewCue;
    private DemonKingPatternPreviewCue activeEgoSwordPreviewCue;
    private Transform activeEgoSwordSpinPreviewTransform;
    private string activePatternPreviewSignature;
    private bool patternPreviewNeedsRebuild = true;

    private float stagedFrameRate = 12f;
    private bool stagedLoopTime;
    private float stagedClipLength = 1f;
    private bool clipRowsDirty;
    private AnimationClip loadedClipRowsFor;

    private int stagedEnableHitFrame = 1;
    private int stagedDisableHitFrame = 2;

    private sealed class SpriteFrameRow
    {
        public float Time;
        public Sprite Sprite;
    }

    [MenuItem("Tools/DemonKing/Visual Tuning Preview")]
    private static void Open()
    {
        GetWindow<DemonKingVisualTuningPreviewWindow>("DemonKing Visual Tuning");
    }

    private void OnEnable()
    {
        float topMinimumWidth = PreviewMinWidth + PatternControlsMinWidth + SplitterSize;
        float bottomMinimumWidth = TimelineMinWidth
            + AdvancedToolsMinWidth
            + RuntimePatternRunnerMinWidth
            + SplitterSize * 2f;
        float minimumWidth = Mathf.Max(topMinimumWidth, bottomMinimumWidth) + WindowPadding * 2f;
        float minimumHeight = TopMinHeight
            + BottomMinHeight
            + SplitterSize
            + EditorGUIUtility.singleLineHeight
            + WindowPadding * 3f
            + 4f;
        minSize = new Vector2(minimumWidth, minimumHeight);
        LoadLayoutPrefs();
        RefreshAssetLists();
        EnsureDefaultSelections();
        EnsurePreviewCamera();
        EditorApplication.update += TickPreview;
        RestartPreview();
    }

    private void OnDisable()
    {
        EditorApplication.update -= TickPreview;
        CleanupRuntimePatternAbility(cancelExecution: true);
        DestroyPreviewInstance();
        DestroyPreviewCamera();
        ReleasePreviewTexture();
    }

    private void OnSelectionChange()
    {
        Object active = Selection.activeObject;
        if (active is GameObject gameObject)
        {
            EgoSwordActor sword = gameObject.GetComponentInChildren<EgoSwordActor>(true);
            if (sword != null)
            {
                selectedEgoSword = sword;
                patternPreviewNeedsRebuild = true;
            }

            DemonKingVfxSocketMap socketMap = gameObject.GetComponentInChildren<DemonKingVfxSocketMap>(true);
            if (socketMap != null)
            {
                selectedSocketMap = socketMap;
                patternPreviewNeedsRebuild = true;
            }
        }
        else if (active is EgoSwordActor sword)
        {
            selectedEgoSword = sword;
            patternPreviewNeedsRebuild = true;
        }
        else if (active is DemonKingVfxSocketMap socketMap)
        {
            selectedSocketMap = socketMap;
            patternPreviewNeedsRebuild = true;
        }

        Repaint();
    }

    private void OnGUI()
    {
        EnsureLayoutPrefsLoaded();

        Rect contentRect = new(
            WindowPadding,
            WindowPadding,
            Mathf.Max(1f, position.width - WindowPadding * 2f),
            Mathf.Max(1f, position.height - WindowPadding * 2f));

        float headerHeight = EditorGUIUtility.singleLineHeight + 4f;
        Rect headerRect = new(contentRect.x, contentRect.y, contentRect.width, headerHeight);
        GUILayout.BeginArea(headerRect);
        DrawHeader();
        GUILayout.EndArea();

        Rect bodyRect = new(
            contentRect.x,
            headerRect.yMax + WindowPadding,
            contentRect.width,
            Mathf.Max(1f, contentRect.yMax - headerRect.yMax - WindowPadding));

        ClampLayoutPanes(bodyRect);

        Rect bottomRect = new(bodyRect.x, bodyRect.yMax - bottomPaneHeight, bodyRect.width, bottomPaneHeight);
        Rect heightSplitterRect = new(bodyRect.x, bottomRect.y - SplitterSize, bodyRect.width, SplitterSize);
        Rect topRect = new(bodyRect.x, bodyRect.y, bodyRect.width, Mathf.Max(1f, heightSplitterRect.y - bodyRect.y));

        DrawTopWorkbenchPanes(topRect);
        DrawSplitter(
            heightSplitterRect,
            MouseCursor.ResizeVertical,
            delta =>
            {
                bottomPaneHeight -= delta.y;
                ClampLayoutPanes(bodyRect);
            },
            () => EditorPrefs.SetFloat(BottomPaneHeightPrefKey, bottomPaneHeight));
        DrawBottomWorkbenchPanes(bottomRect);
    }

    private void DrawTopWorkbenchPanes(Rect topRect)
    {
        Rect controlsRect = new(
            topRect.xMax - patternControlsPaneWidth,
            topRect.y,
            patternControlsPaneWidth,
            topRect.height);
        Rect widthSplitterRect = new(controlsRect.x - SplitterSize, topRect.y, SplitterSize, topRect.height);
        Rect previewPaneRect = new(
            topRect.x,
            topRect.y,
            Mathf.Max(1f, widthSplitterRect.x - topRect.x),
            topRect.height);

        GUILayout.BeginArea(previewPaneRect);
        Rect previewRect = GUILayoutUtility.GetRect(
            DefaultPreviewTextureSize,
            DefaultPreviewTextureSize,
            GUILayout.ExpandWidth(true),
            GUILayout.ExpandHeight(true));
        EnsurePreviewTexture(previewRect);
        RenderPreview();
        DrawPreviewTexture(previewRect);
        GUILayout.EndArea();

        DrawSplitter(
            widthSplitterRect,
            MouseCursor.ResizeHorizontal,
            delta =>
            {
                patternControlsPaneWidth -= delta.x;
                ClampHorizontalPane(ref patternControlsPaneWidth, topRect.width, PreviewMinWidth, PatternControlsMinWidth);
            },
            () => EditorPrefs.SetFloat(PatternControlsWidthPrefKey, patternControlsPaneWidth));

        GUILayout.BeginArea(controlsRect, GUIContent.none, EditorStyles.helpBox);
        patternControlsScroll = EditorGUILayout.BeginScrollView(patternControlsScroll);
        DrawPatternControlPanel();
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawBottomWorkbenchPanes(Rect bottomRect)
    {
        Rect runtimeRect = new(
            bottomRect.xMax - runtimePatternRunnerPaneWidth,
            bottomRect.y,
            runtimePatternRunnerPaneWidth,
            bottomRect.height);
        Rect runtimeSplitterRect = new(runtimeRect.x - SplitterSize, bottomRect.y, SplitterSize, bottomRect.height);
        Rect advancedRect = new(
            runtimeSplitterRect.x - advancedToolsPaneWidth,
            bottomRect.y,
            advancedToolsPaneWidth,
            bottomRect.height);
        Rect widthSplitterRect = new(advancedRect.x - SplitterSize, bottomRect.y, SplitterSize, bottomRect.height);
        Rect timelineRect = new(
            bottomRect.x,
            bottomRect.y,
            Mathf.Max(1f, widthSplitterRect.x - bottomRect.x),
            bottomRect.height);

        GUILayout.BeginArea(timelineRect, GUIContent.none, EditorStyles.helpBox);
        DrawPatternTimelinePanel();
        GUILayout.EndArea();

        DrawSplitter(
            widthSplitterRect,
            MouseCursor.ResizeHorizontal,
            delta =>
            {
                advancedToolsPaneWidth -= delta.x;
                ClampBottomPaneWidths(bottomRect.width);
            },
            () => EditorPrefs.SetFloat(AdvancedToolsWidthPrefKey, advancedToolsPaneWidth));

        GUILayout.BeginArea(advancedRect, GUIContent.none, EditorStyles.helpBox);
        EditorGUILayout.LabelField("Advanced Asset Tools", EditorStyles.boldLabel);
        DrawAdvancedAssetTools();
        GUILayout.EndArea();

        DrawSplitter(
            runtimeSplitterRect,
            MouseCursor.ResizeHorizontal,
            delta =>
            {
                runtimePatternRunnerPaneWidth -= delta.x;
                ClampBottomPaneWidths(bottomRect.width);
            },
            () => EditorPrefs.SetFloat(RuntimePatternRunnerWidthPrefKey, runtimePatternRunnerPaneWidth));

        GUILayout.BeginArea(runtimeRect, GUIContent.none, EditorStyles.helpBox);
        runtimePatternRunnerScroll = EditorGUILayout.BeginScrollView(runtimePatternRunnerScroll);
        DrawRuntimePatternExecutionPanel();
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void LoadLayoutPrefs()
    {
        patternControlsPaneWidth = EditorPrefs.GetFloat(PatternControlsWidthPrefKey, PatternControlsDefaultWidth);
        bottomPaneHeight = EditorPrefs.GetFloat(BottomPaneHeightPrefKey, BottomDefaultHeight);
        advancedToolsPaneWidth = EditorPrefs.GetFloat(AdvancedToolsWidthPrefKey, AdvancedToolsDefaultWidth);
        runtimePatternRunnerPaneWidth = EditorPrefs.GetFloat(RuntimePatternRunnerWidthPrefKey, RuntimePatternRunnerDefaultWidth);
        layoutPrefsLoaded = true;
    }

    private void EnsureLayoutPrefsLoaded()
    {
        if (!layoutPrefsLoaded)
            LoadLayoutPrefs();
    }

    private void ClampLayoutPanes(Rect bodyRect)
    {
        float maxBottomHeight = Mathf.Max(BottomMinHeight, bodyRect.height - TopMinHeight - SplitterSize);
        if (bodyRect.height < TopMinHeight + BottomMinHeight + SplitterSize)
        {
            float available = Mathf.Max(1f, bodyRect.height - SplitterSize);
            float bottomRatio = BottomMinHeight / (TopMinHeight + BottomMinHeight);
            bottomPaneHeight = Mathf.Max(1f, available * bottomRatio);
        }
        else
        {
            bottomPaneHeight = Mathf.Clamp(bottomPaneHeight, BottomMinHeight, maxBottomHeight);
        }

        ClampHorizontalPane(ref patternControlsPaneWidth, bodyRect.width, PreviewMinWidth, PatternControlsMinWidth);
        ClampBottomPaneWidths(bodyRect.width);
    }

    private void ClampBottomPaneWidths(float totalWidth)
    {
        float availableWidth = Mathf.Max(1f, totalWidth - SplitterSize * 2f);
        float minimumTotalWidth = TimelineMinWidth + AdvancedToolsMinWidth + RuntimePatternRunnerMinWidth;
        if (availableWidth <= minimumTotalWidth)
        {
            advancedToolsPaneWidth = Mathf.Max(
                1f,
                availableWidth * (AdvancedToolsMinWidth / minimumTotalWidth));
            runtimePatternRunnerPaneWidth = Mathf.Max(
                1f,
                availableWidth * (RuntimePatternRunnerMinWidth / minimumTotalWidth));
            return;
        }

        runtimePatternRunnerPaneWidth = Mathf.Clamp(
            runtimePatternRunnerPaneWidth,
            RuntimePatternRunnerMinWidth,
            availableWidth - TimelineMinWidth - AdvancedToolsMinWidth);

        float remainingAfterRuntime = availableWidth - runtimePatternRunnerPaneWidth;
        advancedToolsPaneWidth = Mathf.Clamp(
            advancedToolsPaneWidth,
            AdvancedToolsMinWidth,
            remainingAfterRuntime - TimelineMinWidth);
    }

    private static void ClampHorizontalPane(
        ref float rightPaneWidth,
        float totalWidth,
        float leftMinWidth,
        float rightMinWidth)
    {
        float availableWidth = Mathf.Max(1f, totalWidth - SplitterSize);
        float minimumTotalWidth = leftMinWidth + rightMinWidth;
        if (availableWidth <= minimumTotalWidth)
        {
            rightPaneWidth = Mathf.Max(1f, availableWidth * (rightMinWidth / minimumTotalWidth));
            return;
        }

        rightPaneWidth = Mathf.Clamp(rightPaneWidth, rightMinWidth, availableWidth - leftMinWidth);
    }

    private static void DrawSplitter(
        Rect rect,
        MouseCursor cursor,
        Action<Vector2> onDrag,
        Action onDragEnd)
    {
        int controlId = GUIUtility.GetControlID(
            "DemonKingVisualTuningPreviewSplitter".GetHashCode(),
            FocusType.Passive,
            rect);
        EditorGUIUtility.AddCursorRect(rect, cursor, controlId);
        EditorGUI.DrawRect(rect, new Color(0.18f, 0.18f, 0.18f, 1f));

        Event current = Event.current;
        switch (current.GetTypeForControl(controlId))
        {
            case EventType.MouseDown:
                if (current.button == 0 && rect.Contains(current.mousePosition))
                {
                    GUIUtility.hotControl = controlId;
                    current.Use();
                }
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl == controlId)
                {
                    onDrag?.Invoke(current.delta);
                    GUI.changed = true;
                    current.Use();
                }
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl == controlId)
                {
                    GUIUtility.hotControl = 0;
                    onDragEnd?.Invoke();
                    current.Use();
                }
                break;
        }
    }

    private void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(70f)))
            {
                RefreshAssetLists();
                EnsureDefaultSelections();
                RestartPreview();
            }

            GUILayout.Space(8f);
            GUILayout.Label("Pattern Asset", GUILayout.Width(82f));
            EditorGUI.BeginChangeCheck();
            selectedAbilityLogicAsset = (ScriptableObject)EditorGUILayout.ObjectField(
                selectedAbilityLogicAsset,
                typeof(ScriptableObject),
                allowSceneObjects: false,
                GUILayout.Width(230f));
            if (EditorGUI.EndChangeCheck())
                OnPatternAssetChanged();

            GUILayout.FlexibleSpace();

            if (GUILayout.Button(previewPlaying ? "Pause" : "Play", EditorStyles.toolbarButton, GUILayout.Width(58f)))
                previewPlaying = !previewPlaying;

            if (GUILayout.Button("Restart", EditorStyles.toolbarButton, GUILayout.Width(66f)))
            {
                if (TryCreateCurrentPatternDefinition(out DemonKingPatternPreviewDefinition definition))
                    RestartPatternTimeline(definition);
                else
                    RestartPreview();
            }

            loopPreview = GUILayout.Toggle(loopPreview, "Loop", EditorStyles.toolbarButton, GUILayout.Width(48f));
            GUILayout.Label("Speed", GUILayout.Width(42f));
            previewSpeed = GUILayout.HorizontalSlider(previewSpeed, 0.05f, 3f, GUILayout.Width(90f));
            GUILayout.Label(previewSpeed.ToString("0.00", CultureInfo.InvariantCulture), GUILayout.Width(34f));
            GUILayout.Label("Time", GUILayout.Width(32f));
            if (TryCreateCurrentPatternDefinition(out DemonKingPatternPreviewDefinition headerDefinition))
            {
                EditorGUI.BeginChangeCheck();
                patternTimelineTime = GUILayout.HorizontalSlider(
                    patternTimelineTime,
                    0f,
                    Mathf.Max(0.01f, headerDefinition.TotalDuration),
                    GUILayout.Width(130f));
                if (EditorGUI.EndChangeCheck())
                {
                    patternAppliedPhaseIndex = -1;
                    ApplyPatternTimelineTime(headerDefinition, restartOnPhaseChange: true);
                }
            }
            else
            {
                previewTime = GUILayout.HorizontalSlider(previewTime, 0f, Mathf.Max(0.01f, ResolvePreviewLength()), GUILayout.Width(130f));
            }
        }
    }

    private void DrawAdvancedAssetTools()
    {
        selectedTab = (ToolTab)GUILayout.Toolbar((int)selectedTab, Enum.GetNames(typeof(ToolTab)));
        inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll, GUILayout.ExpandHeight(true));
        switch (selectedTab)
        {
            case ToolTab.Preview:
                DrawPreviewTab();
                break;
            case ToolTab.Composite:
                DrawCompositeTab();
                break;
            case ToolTab.Animation:
                DrawAnimationTab();
                break;
            case ToolTab.VfxHitTiming:
                DrawVfxTab();
                break;
            case ToolTab.Pattern:
                DrawPatternTab();
                break;
            case ToolTab.EgoSword:
                DrawEgoSwordTab();
                break;
            case ToolTab.Sockets:
                DrawSocketTab();
                break;
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawPreviewTexture(Rect previewRect)
    {
        if (previewTexture != null)
            EditorGUI.DrawPreviewTexture(previewRect, previewTexture, null, ScaleMode.ScaleToFit);
        else
            EditorGUI.HelpBox(previewRect, "Preview texture is not available.", MessageType.Warning);

        if (IsLiveRuntimePreviewVisible())
        {
            DrawLiveRuntimePreviewOverlay(previewRect);
            return;
        }

        Handles.BeginGUI();
        DrawPreviewOverlays(previewRect);
        Handles.EndGUI();
    }

    private void DrawPreviewTab()
    {
        EditorGUILayout.LabelField("Playback", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        previewSpeed = EditorGUILayout.Slider("Speed", previewSpeed, 0.05f, 3f);
        previewCameraSize = EditorGUILayout.Slider("Camera Size", previewCameraSize, 0.8f, 8f);
        loopPreview = EditorGUILayout.Toggle("Loop", loopPreview);
        previewFacingLeft = EditorGUILayout.Toggle("Left Facing Baseline", previewFacingLeft);
        previewTime = EditorGUILayout.Slider("Time", previewTime, 0f, Mathf.Max(0.01f, ResolvePreviewLength()));
        if (EditorGUI.EndChangeCheck())
            ApplyBodyFramePreview();

        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "Preview uses hidden temporary instances and does not mutate scene or prefab contents. Use each tab's Apply button to save changes.",
            MessageType.Info);
    }

    private void DrawCompositeTab()
    {
        EditorGUILayout.LabelField("Composite Preview", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Composite mode overlays the selected body clip, one selected VFX prefab, socket markers, and EgoSword markers in the same preview space. It is still an authoring preview, not a full pattern coroutine simulation.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        compositeShowBody = EditorGUILayout.Toggle("Show Body Clip", compositeShowBody);
        using (new EditorGUI.DisabledScope(!compositeShowBody))
        {
            selectedAnimationClip = (AnimationClip)EditorGUILayout.ObjectField(
                "Body Clip",
                selectedAnimationClip,
                typeof(AnimationClip),
                allowSceneObjects: false);
        }

        compositeShowVfx = EditorGUILayout.Toggle("Show VFX", compositeShowVfx);
        using (new EditorGUI.DisabledScope(!compositeShowVfx))
        {
            selectedVfxPrefab = (GameObject)EditorGUILayout.ObjectField(
                "VFX Prefab",
                selectedVfxPrefab,
                typeof(GameObject),
                allowSceneObjects: false);
            compositeVfxSocket = (DemonKingVfxSocketId)EditorGUILayout.EnumPopup("VFX Socket", compositeVfxSocket);
            compositeFallbackLeftOffset = EditorGUILayout.Vector2Field("Fallback Left Offset", compositeFallbackLeftOffset);
            compositeVfxPreviewScale = EditorGUILayout.Vector3Field("Preview VFX Scale", compositeVfxPreviewScale);
            compositeVfxRotationDeg = EditorGUILayout.FloatField("Preview VFX Rotation", compositeVfxRotationDeg);
        }

        compositeShowSockets = EditorGUILayout.Toggle("Show Socket Markers", compositeShowSockets);
        using (new EditorGUI.DisabledScope(!compositeShowSockets))
        {
            selectedSocketMap = (DemonKingVfxSocketMap)EditorGUILayout.ObjectField(
                "Socket Map",
                selectedSocketMap,
                typeof(DemonKingVfxSocketMap),
                allowSceneObjects: true);
        }

        compositeShowEgoSword = EditorGUILayout.Toggle("Show EgoSword Markers", compositeShowEgoSword);
        using (new EditorGUI.DisabledScope(!compositeShowEgoSword))
        {
            selectedEgoSword = (EgoSwordActor)EditorGUILayout.ObjectField(
                "EgoSword",
                selectedEgoSword,
                typeof(EgoSwordActor),
                allowSceneObjects: true);
        }

        if (EditorGUI.EndChangeCheck())
        {
            previewSubject = PreviewSubject.Composite;
            LoadClipRows(selectedAnimationClip);
            LoadTimedHitFramesFromPrefab();
            RestartPreview();
        }

        if (GUILayout.Button("Show Composite Preview"))
        {
            previewSubject = PreviewSubject.Composite;
            RestartPreview();
        }
    }

    private void DrawAnimationTab()
    {
        EditorGUILayout.LabelField("Body / VFX Animation Clip", EditorStyles.boldLabel);
        DrawAnimationClipSelector();
        if (selectedAnimationClip == null)
        {
            EditorGUILayout.HelpBox("Select a DarkLord or DemonKing VFX AnimationClip.", MessageType.Info);
            return;
        }

        EnsureClipRowsLoaded();

        EditorGUI.BeginChangeCheck();
        stagedFrameRate = EditorGUILayout.FloatField("Frame Rate", Mathf.Max(0.01f, stagedFrameRate));
        stagedLoopTime = EditorGUILayout.Toggle("Loop Time", stagedLoopTime);
        stagedClipLength = EditorGUILayout.FloatField("Clip Length", Mathf.Max(0.01f, stagedClipLength));
        if (EditorGUI.EndChangeCheck())
            clipRowsDirty = true;

        EditorGUILayout.Space(4f);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Add Frame", GUILayout.Width(92f)))
            {
                float nextTime = clipRows.Count > 0
                    ? clipRows[clipRows.Count - 1].Time + 1f / Mathf.Max(0.01f, stagedFrameRate)
                    : 0f;
                clipRows.Add(new SpriteFrameRow
                {
                    Time = nextTime,
                    Sprite = clipRows.Count > 0 ? clipRows[clipRows.Count - 1].Sprite : null
                });
                stagedClipLength = Mathf.Max(stagedClipLength, nextTime + 1f / Mathf.Max(0.01f, stagedFrameRate));
                clipRowsDirty = true;
            }

            using (new EditorGUI.DisabledScope(!clipRowsDirty))
            {
                if (GUILayout.Button("Revert", GUILayout.Width(80f)))
                    LoadClipRows(selectedAnimationClip);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUI.DisabledScope(!clipRowsDirty))
            {
                if (GUILayout.Button("Apply Clip", GUILayout.Width(96f)))
                    ApplyClipRows();
            }
        }

        DrawFrameRows();
    }

    private void DrawVfxTab()
    {
        EditorGUILayout.LabelField("VFX Prefab / Hit Timing", EditorStyles.boldLabel);
        DrawVfxPrefabSelector();
        if (selectedVfxPrefab == null)
        {
            EditorGUILayout.HelpBox("Select a Resources/DemonKing/Vfx prefab.", MessageType.Info);
            return;
        }

        EditorGUI.BeginChangeCheck();
        Vector3 nextRootScale = EditorGUILayout.Vector3Field("Root Scale", selectedVfxPrefab.transform.localScale);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(selectedVfxPrefab.transform, "Tune DemonKing VFX Root Scale");
            selectedVfxPrefab.transform.localScale = nextRootScale;
            EditorUtility.SetDirty(selectedVfxPrefab);
            SavePrefabAssetIfPersistent(selectedVfxPrefab);
            RestartPreview();
        }

        DrawTimedHitEffectEditor(selectedVfxPrefab);
        DrawVfxColliderEditor(selectedVfxPrefab);
    }

    private void DrawEgoSwordTab()
    {
        EditorGUILayout.LabelField("EgoSword Actor", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        selectedEgoSword = (EgoSwordActor)EditorGUILayout.ObjectField(
            "Target",
            selectedEgoSword,
            typeof(EgoSwordActor),
            allowSceneObjects: true);
        if (EditorGUI.EndChangeCheck())
            previewSubject = PreviewSubject.EgoSwordOffsets;

        if (selectedEgoSword == null)
        {
            EditorGUILayout.HelpBox("Select an EgoSwordActor from the scene, prefab stage, or prefab asset.", MessageType.Info);
            return;
        }

        SerializedObject serializedSword = new(selectedEgoSword);
        DrawSerializedObjectEditor(serializedSword, "Apply EgoSword", true);
    }

    private void DrawSocketTab()
    {
        EditorGUILayout.LabelField("DemonKing VFX Socket Map", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        selectedSocketMap = (DemonKingVfxSocketMap)EditorGUILayout.ObjectField(
            "Target",
            selectedSocketMap,
            typeof(DemonKingVfxSocketMap),
            allowSceneObjects: true);
        if (EditorGUI.EndChangeCheck())
            previewSubject = PreviewSubject.SocketMap;

        if (selectedSocketMap == null)
        {
            EditorGUILayout.HelpBox("Select a DemonKingVfxSocketMap. Offsets are authored against the left-facing DarkLord baseline.", MessageType.Info);
            return;
        }

        SerializedObject serializedSocketMap = new(selectedSocketMap);
        DrawSerializedObjectEditor(serializedSocketMap, "Apply Socket Map", true);
    }

    private void DrawAnimationClipSelector()
    {
        EditorGUI.BeginChangeCheck();
        selectedAnimationClip = (AnimationClip)EditorGUILayout.ObjectField(
            "Clip",
            selectedAnimationClip,
            typeof(AnimationClip),
            allowSceneObjects: false);
        if (EditorGUI.EndChangeCheck())
        {
            LoadClipRows(selectedAnimationClip);
            previewSubject = PreviewSubject.BodyClip;
            RestartPreview();
        }

        string[] names = darkLordClips.Concat(vfxClips).Select(clip => clip != null ? clip.name : "(null)").ToArray();
        int currentIndex = Mathf.Max(0, darkLordClips.Concat(vfxClips).ToList().IndexOf(selectedAnimationClip));
        if (names.Length > 0)
        {
            int nextIndex = EditorGUILayout.Popup("Known Clips", currentIndex, names);
            AnimationClip nextClip = darkLordClips.Concat(vfxClips).ElementAtOrDefault(nextIndex);
            if (nextClip != null && nextClip != selectedAnimationClip)
            {
                selectedAnimationClip = nextClip;
                LoadClipRows(selectedAnimationClip);
                previewSubject = PreviewSubject.BodyClip;
                RestartPreview();
            }
        }
    }

    private void DrawVfxPrefabSelector()
    {
        EditorGUI.BeginChangeCheck();
        selectedVfxPrefab = (GameObject)EditorGUILayout.ObjectField(
            "Prefab",
            selectedVfxPrefab,
            typeof(GameObject),
            allowSceneObjects: false);
        if (EditorGUI.EndChangeCheck())
        {
            previewSubject = PreviewSubject.VfxPrefab;
            LoadTimedHitFramesFromPrefab();
            RestartPreview();
        }

        string[] names = vfxPrefabs.Select(prefab => prefab != null ? prefab.name : "(null)").ToArray();
        int currentIndex = Mathf.Max(0, vfxPrefabs.IndexOf(selectedVfxPrefab));
        if (names.Length > 0)
        {
            int nextIndex = EditorGUILayout.Popup("Known Prefabs", currentIndex, names);
            GameObject nextPrefab = vfxPrefabs.ElementAtOrDefault(nextIndex);
            if (nextPrefab != null && nextPrefab != selectedVfxPrefab)
            {
                selectedVfxPrefab = nextPrefab;
                previewSubject = PreviewSubject.VfxPrefab;
                LoadTimedHitFramesFromPrefab();
                RestartPreview();
            }
        }
    }

    private void DrawAbilityLogicSelector()
    {
        bool changed = false;
        EditorGUI.BeginChangeCheck();
        selectedAbilityLogicAsset = (ScriptableObject)EditorGUILayout.ObjectField(
            "Asset",
            selectedAbilityLogicAsset,
            typeof(ScriptableObject),
            allowSceneObjects: false);
        if (EditorGUI.EndChangeCheck())
            changed = true;

        string[] names = abilityLogicAssets.Select(asset => asset != null ? asset.name : "(null)").ToArray();
        int currentIndex = Mathf.Max(0, abilityLogicAssets.IndexOf(selectedAbilityLogicAsset));
        if (names.Length > 0)
        {
            int nextIndex = EditorGUILayout.Popup("Known Assets", currentIndex, names);
            ScriptableObject nextAsset = abilityLogicAssets.ElementAtOrDefault(nextIndex);
            if (nextAsset != null && nextAsset != selectedAbilityLogicAsset)
            {
                selectedAbilityLogicAsset = nextAsset;
                changed = true;
            }
        }

        if (changed)
            OnPatternAssetChanged();
    }

    private void DrawFrameRows()
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Sprite Frames", EditorStyles.boldLabel);
        frameScroll = EditorGUILayout.BeginScrollView(frameScroll, GUILayout.MinHeight(160f));

        for (int i = 0; i < clipRows.Count; i++)
        {
            SpriteFrameRow row = clipRows[i];
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(i.ToString(CultureInfo.InvariantCulture), GUILayout.Width(24f));

                EditorGUI.BeginChangeCheck();
                row.Time = EditorGUILayout.FloatField(row.Time, GUILayout.Width(72f));
                row.Sprite = (Sprite)EditorGUILayout.ObjectField(row.Sprite, typeof(Sprite), false);
                if (EditorGUI.EndChangeCheck())
                    clipRowsDirty = true;

                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    clipRows.RemoveAt(i);
                    clipRowsDirty = true;
                    i--;
                }
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawTimedHitEffectEditor(GameObject prefab)
    {
        TimedAnimatedHitEffect2D timedHit = prefab.GetComponentInChildren<TimedAnimatedHitEffect2D>(true);
        if (timedHit == null)
        {
            EditorGUILayout.HelpBox("No TimedAnimatedHitEffect2D found. This VFX will preview visuals only.", MessageType.Info);
            return;
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Timed Hit Effect", EditorStyles.boldLabel);
        SerializedObject timedHitObject = new(timedHit);
        SerializedProperty referenceClipProperty = timedHitObject.FindProperty("referenceClip");
        SerializedProperty targetLayersProperty = timedHitObject.FindProperty("targetLayers");
        SerializedProperty applyOnceProperty = timedHitObject.FindProperty("applyOnlyOncePerEffect");
        SerializedProperty destroyProperty = timedHitObject.FindProperty("destroyOnFinished");

        timedHitObject.Update();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(referenceClipProperty);
        EditorGUILayout.PropertyField(targetLayersProperty);
        EditorGUILayout.PropertyField(applyOnceProperty);
        EditorGUILayout.PropertyField(destroyProperty);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(timedHit, "Tune DemonKing Timed Hit Effect");
            timedHitObject.ApplyModifiedProperties();
            MarkEditedObjectDirty(timedHit);
            SavePrefabAssetIfPersistent(prefab);
            RestartPreview();
        }

        AnimationClip clip = referenceClipProperty.objectReferenceValue as AnimationClip;
        if (clip == null)
            clip = ResolveFirstAnimatorClip(prefab);
        if (clip == null)
        {
            EditorGUILayout.HelpBox("Assign a reference clip or AnimatorController clip before editing hit event frames.", MessageType.Warning);
            return;
        }

        EditorGUILayout.ObjectField("Event Clip", clip, typeof(AnimationClip), false);
        EditorGUI.BeginChangeCheck();
        stagedEnableHitFrame = EditorGUILayout.IntField("Enable Hit Frame", Mathf.Max(0, stagedEnableHitFrame));
        stagedDisableHitFrame = EditorGUILayout.IntField("Disable Hit Frame", Mathf.Max(stagedEnableHitFrame + 1, stagedDisableHitFrame));
        if (EditorGUI.EndChangeCheck())
            stagedDisableHitFrame = Mathf.Max(stagedEnableHitFrame + 1, stagedDisableHitFrame);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Read Events", GUILayout.Width(100f)))
                LoadTimedHitFramesFromClip(clip);

            if (GUILayout.Button("Apply Events", GUILayout.Width(108f)))
                ApplyTimedHitEvents(clip);
        }
    }

    private void DrawVfxColliderEditor(GameObject prefab)
    {
        Collider2D[] colliders = prefab.GetComponentsInChildren<Collider2D>(true);
        if (colliders == null || colliders.Length == 0)
            return;

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Hit Colliders", EditorStyles.boldLabel);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider2D collider = colliders[i];
            if (collider == null)
                continue;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.ObjectField("Collider", collider, typeof(Collider2D), true);
                SerializedObject colliderObject = new(collider);
                colliderObject.Update();
                DrawColliderProperties(colliderObject, collider);
                if (colliderObject.ApplyModifiedProperties())
                {
                    EditorUtility.SetDirty(collider);
                    EditorUtility.SetDirty(prefab);
                    SavePrefabAssetIfPersistent(prefab);
                    RestartPreview();
                }
            }
        }
    }

    private static void DrawColliderProperties(SerializedObject colliderObject, Collider2D collider)
    {
        SerializedProperty isTrigger = colliderObject.FindProperty("m_IsTrigger");
        SerializedProperty offset = colliderObject.FindProperty("m_Offset");
        if (isTrigger != null)
            EditorGUILayout.PropertyField(isTrigger, new GUIContent("Is Trigger"));
        if (offset != null)
            EditorGUILayout.PropertyField(offset);

        switch (collider)
        {
            case CircleCollider2D:
                EditorGUILayout.PropertyField(colliderObject.FindProperty("m_Radius"));
                break;
            case BoxCollider2D:
                EditorGUILayout.PropertyField(colliderObject.FindProperty("m_Size"));
                break;
            case CapsuleCollider2D:
                EditorGUILayout.PropertyField(colliderObject.FindProperty("m_Size"));
                EditorGUILayout.PropertyField(colliderObject.FindProperty("m_Direction"));
                break;
            case PolygonCollider2D:
                EditorGUILayout.HelpBox("Polygon points remain authored in the normal Inspector/Sprite Editor for v1.", MessageType.Info);
                break;
        }
    }

    private void DrawSerializedObjectEditor(SerializedObject serializedObject, string applyLabel, bool sceneObjectsAllowed)
    {
        if (serializedObject == null || serializedObject.targetObject == null)
            return;

        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        serializedScroll = EditorGUILayout.BeginScrollView(serializedScroll, GUILayout.MinHeight(220f));
        SerializedProperty iterator = serializedObject.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.propertyPath == "m_Script")
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(iterator, true);
                continue;
            }

            EditorGUILayout.PropertyField(iterator, true);
        }
        EditorGUILayout.EndScrollView();

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(serializedObject.targetObject, applyLabel);
            serializedObject.ApplyModifiedProperties();
            MarkEditedObjectDirty(serializedObject.targetObject);
            RestartPreview();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Save Assets", GUILayout.Width(96f)))
                SavePrefabAssetIfNeeded(serializedObject.targetObject);

            GUILayout.FlexibleSpace();
            if (!sceneObjectsAllowed)
                EditorGUILayout.LabelField("Asset-only", GUILayout.Width(72f));
            else
                EditorGUILayout.LabelField("Undo-enabled live edit", GUILayout.Width(140f));
        }
    }

    private void EnsureClipRowsLoaded()
    {
        if (loadedClipRowsFor != selectedAnimationClip)
            LoadClipRows(selectedAnimationClip);
    }

    private void LoadClipRows(AnimationClip clip)
    {
        loadedClipRowsFor = clip;
        clipRows.Clear();
        clipRowsDirty = false;
        if (clip == null)
            return;

        stagedFrameRate = Mathf.Max(0.01f, clip.frameRate);
        stagedLoopTime = AnimationUtility.GetAnimationClipSettings(clip).loopTime;
        stagedClipLength = Mathf.Max(0.01f, clip.length);

        EditorCurveBinding binding = ResolveSpriteBinding(clip);
        if (string.IsNullOrEmpty(binding.propertyName))
            return;

        ObjectReferenceKeyframe[] keyframes = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        if (keyframes == null)
            return;

        foreach (ObjectReferenceKeyframe keyframe in keyframes.OrderBy(keyframe => keyframe.time))
        {
            clipRows.Add(new SpriteFrameRow
            {
                Time = Mathf.Max(0f, keyframe.time),
                Sprite = keyframe.value as Sprite
            });
        }
    }

    private void ApplyClipRows()
    {
        if (selectedAnimationClip == null)
            return;

        ObjectReferenceKeyframe[] keyframes = clipRows
            .Where(row => row != null && row.Sprite != null)
            .OrderBy(row => Mathf.Max(0f, row.Time))
            .Select(row => new ObjectReferenceKeyframe
            {
                time = Mathf.Max(0f, row.Time),
                value = row.Sprite
            })
            .ToArray();

        if (keyframes.Length == 0)
        {
            EditorUtility.DisplayDialog("DemonKing Visual Tuning", "Cannot apply an animation clip with no sprite frames.", "OK");
            return;
        }

        Undo.RecordObject(selectedAnimationClip, "Tune DemonKing Animation Clip");
        selectedAnimationClip.frameRate = Mathf.Max(0.01f, stagedFrameRate);
        foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(selectedAnimationClip))
        {
            if (binding.type == typeof(SpriteRenderer) && binding.propertyName == "m_Sprite")
                AnimationUtility.SetObjectReferenceCurve(selectedAnimationClip, binding, null);
        }

        AnimationUtility.SetObjectReferenceCurve(selectedAnimationClip, CreateSpriteBinding(), keyframes);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(selectedAnimationClip);
        settings.loopTime = stagedLoopTime;
        SetClipStopTimeIfAvailable(
            settings,
            Mathf.Max(stagedClipLength, keyframes[keyframes.Length - 1].time + 1f / selectedAnimationClip.frameRate));
        AnimationUtility.SetAnimationClipSettings(selectedAnimationClip, settings);

        EditorUtility.SetDirty(selectedAnimationClip);
        AssetDatabase.SaveAssets();
        LoadClipRows(selectedAnimationClip);
        RestartPreview();
    }

    private void LoadTimedHitFramesFromPrefab()
    {
        AnimationClip clip = ResolveSelectedVfxReferenceClip();
        if (clip != null)
            LoadTimedHitFramesFromClip(clip);
    }

    private void LoadTimedHitFramesFromClip(AnimationClip clip)
    {
        if (clip == null)
            return;

        float frameRate = Mathf.Max(0.01f, clip.frameRate);
        AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);
        AnimationEvent enableEvent = events.FirstOrDefault(evt => evt.functionName == nameof(TimedAnimatedHitEffect2D.EnableHitCollision));
        AnimationEvent disableEvent = events.FirstOrDefault(evt => evt.functionName == nameof(TimedAnimatedHitEffect2D.DisableHitCollision));

        stagedEnableHitFrame = Mathf.Max(0, Mathf.RoundToInt(enableEvent.time * frameRate));
        stagedDisableHitFrame = Mathf.Max(stagedEnableHitFrame + 1, Mathf.RoundToInt(disableEvent.time * frameRate));
    }

    private void ApplyTimedHitEvents(AnimationClip clip)
    {
        if (clip == null)
            return;

        Undo.RecordObject(clip, "Tune DemonKing Timed Hit Events");
        float frameRate = Mathf.Max(0.01f, clip.frameRate);
        float enableTime = Mathf.Max(0, stagedEnableHitFrame) / frameRate;
        float disableTime = Mathf.Max(stagedEnableHitFrame + 1, stagedDisableHitFrame) / frameRate;

        List<AnimationEvent> events = AnimationUtility.GetAnimationEvents(clip)
            .Where(evt => evt.functionName != nameof(TimedAnimatedHitEffect2D.EnableHitCollision)
                && evt.functionName != nameof(TimedAnimatedHitEffect2D.DisableHitCollision))
            .ToList();

        events.Add(new AnimationEvent
        {
            time = enableTime,
            functionName = nameof(TimedAnimatedHitEffect2D.EnableHitCollision)
        });
        events.Add(new AnimationEvent
        {
            time = disableTime,
            functionName = nameof(TimedAnimatedHitEffect2D.DisableHitCollision)
        });

        AnimationUtility.SetAnimationEvents(clip, events.OrderBy(evt => evt.time).ToArray());
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        RestartPreview();
    }

    private Sprite ResolveSpriteAtTime(AnimationClip clip, float time)
    {
        if (clip == null)
            return null;

        List<SpriteFrameRow> rows = clip == selectedAnimationClip && clipRows.Count > 0
            ? clipRows
            : ResolveClipRows(clip);
        if (rows.Count == 0)
            return null;

        SpriteFrameRow selected = rows[0];
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Time <= time)
                selected = rows[i];
            else
                break;
        }

        return selected.Sprite;
    }

    private static List<SpriteFrameRow> ResolveClipRows(AnimationClip clip)
    {
        List<SpriteFrameRow> rows = new();
        if (clip == null)
            return rows;

        EditorCurveBinding binding = ResolveSpriteBinding(clip);
        if (string.IsNullOrEmpty(binding.propertyName))
            return rows;

        ObjectReferenceKeyframe[] keyframes = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        if (keyframes == null)
            return rows;

        rows.AddRange(keyframes
            .OrderBy(keyframe => keyframe.time)
            .Select(keyframe => new SpriteFrameRow
            {
                Time = Mathf.Max(0f, keyframe.time),
                Sprite = keyframe.value as Sprite
            }));
        return rows;
    }

    private float ResolvePreviewLength()
    {
        switch (previewSubject)
        {
            case PreviewSubject.Composite:
                float compositeLength = 0.1f;
                if (compositeShowBody && selectedAnimationClip != null)
                    compositeLength = Mathf.Max(compositeLength, selectedAnimationClip.length);
                if (compositeShowVfx)
                {
                    AnimationClip compositeVfxClip = ResolveSelectedVfxReferenceClip();
                    if (compositeVfxClip != null)
                        compositeLength = Mathf.Max(compositeLength, compositeVfxClip.length);
                }

                return compositeLength;
            case PreviewSubject.VfxPrefab:
                AnimationClip vfxClip = ResolveSelectedVfxReferenceClip();
                return Mathf.Max(0.1f, vfxClip != null ? vfxClip.length : 1f);
            case PreviewSubject.BodyClip:
                return Mathf.Max(0.1f, selectedAnimationClip != null ? selectedAnimationClip.length : stagedClipLength);
            default:
                return Mathf.Max(0.1f, selectedAnimationClip != null ? selectedAnimationClip.length : 1f);
        }
    }

    private AnimationClip ResolveSelectedVfxReferenceClip()
    {
        if (selectedVfxPrefab == null)
            return null;

        TimedAnimatedHitEffect2D timedHit = selectedVfxPrefab.GetComponentInChildren<TimedAnimatedHitEffect2D>(true);
        if (timedHit != null)
        {
            SerializedObject timedHitObject = new(timedHit);
            AnimationClip referenceClip = timedHitObject.FindProperty("referenceClip")?.objectReferenceValue as AnimationClip;
            if (referenceClip != null)
                return referenceClip;
        }

        return ResolveFirstAnimatorClip(selectedVfxPrefab);
    }

    private static AnimationClip ResolveFirstAnimatorClip(GameObject root)
    {
        if (root == null)
            return null;

        Animator animator = root.GetComponentInChildren<Animator>(true);
        RuntimeAnimatorController controller = animator != null ? animator.runtimeAnimatorController : null;
        AnimationClip[] clips = controller != null ? controller.animationClips : null;
        return clips != null && clips.Length > 0 ? clips[0] : null;
    }

    private static EditorCurveBinding ResolveSpriteBinding(AnimationClip clip)
    {
        if (clip == null)
            return default;

        return AnimationUtility.GetObjectReferenceCurveBindings(clip)
            .FirstOrDefault(binding =>
                binding.type == typeof(SpriteRenderer)
                && binding.propertyName == "m_Sprite");
    }

    private static EditorCurveBinding CreateSpriteBinding()
    {
        return new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = string.Empty,
            propertyName = "m_Sprite"
        };
    }

    private static string ResolveDefaultStateName(RuntimeAnimatorController controller)
    {
        if (controller is AnimatorController animatorController
            && animatorController.layers != null
            && animatorController.layers.Length > 0)
        {
            AnimatorState defaultState = animatorController.layers[0].stateMachine.defaultState;
            if (defaultState != null)
                return defaultState.name;

            ChildAnimatorState[] states = animatorController.layers[0].stateMachine.states;
            if (states != null && states.Length > 0 && states[0].state != null)
                return states[0].state.name;
        }

        return "Play";
    }

    private void RefreshAssetLists()
    {
        darkLordClips.Clear();
        vfxClips.Clear();
        vfxPrefabs.Clear();
        abilityLogicAssets.Clear();

        darkLordClips.AddRange(FindAssetsAt<AnimationClip>(DarkLordAnimationFolder)
            .Where(clip => clip != null)
            .OrderBy(clip => clip.name, StringComparer.Ordinal));
        vfxClips.AddRange(FindAssetsAt<AnimationClip>(DemonKingVfxFolder)
            .Where(clip => clip != null)
            .OrderBy(clip => clip.name, StringComparer.Ordinal));
        vfxPrefabs.AddRange(FindPrefabsAt(DemonKingVfxFolder)
            .Where(prefab => prefab != null)
            .OrderBy(prefab => prefab.name, StringComparer.Ordinal));
        abilityLogicAssets.AddRange(FindScriptableAssetsAt(DemonKingAbilityLogicFolder, "AL_DemonKing_")
            .Where(asset => asset != null && asset.name.StartsWith("AL_DemonKing_", StringComparison.Ordinal))
            .OrderBy(asset => asset.name, StringComparer.Ordinal));
    }

    private void EnsureDefaultSelections()
    {
        if (selectedAnimationClip == null)
        {
            selectedAnimationClip = darkLordClips.FirstOrDefault(clip => clip.name == "DarkLord_Sword_Idle")
                ?? darkLordClips.FirstOrDefault();
            LoadClipRows(selectedAnimationClip);
        }

        if (selectedVfxPrefab == null)
        {
            selectedVfxPrefab = vfxPrefabs.FirstOrDefault(prefab => prefab.name == "DemonKingImpactVfx")
                ?? vfxPrefabs.FirstOrDefault();
            LoadTimedHitFramesFromPrefab();
        }

        if (selectedAbilityLogicAsset == null)
            selectedAbilityLogicAsset = abilityLogicAssets.FirstOrDefault();
    }

    private static IEnumerable<T> FindAssetsAt<T>(string folder) where T : Object
    {
        if (!AssetDatabase.IsValidFolder(folder))
            return Array.Empty<T>();

        return AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .Select(path => AssetDatabase.LoadAssetAtPath<T>(path))
            .Where(asset => asset != null);
    }

    private static IEnumerable<GameObject> FindPrefabsAt(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
            return Array.Empty<GameObject>();

        return AssetDatabase.FindAssets("t:Prefab", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path))
            .Where(prefab => prefab != null);
    }

    private static IEnumerable<ScriptableObject> FindScriptableAssetsAt(string folder, string nameFilter)
    {
        if (!AssetDatabase.IsValidFolder(folder))
            return Array.Empty<ScriptableObject>();

        return AssetDatabase.FindAssets(nameFilter, new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .Select(path => AssetDatabase.LoadAssetAtPath<ScriptableObject>(path))
            .Where(asset => asset != null);
    }

    private static void SetClipStopTimeIfAvailable(AnimationClipSettings settings, float stopTime)
    {
        if (settings == null)
            return;

        Type settingsType = typeof(AnimationClipSettings);
        PropertyInfo property = settingsType.GetProperty(
            "stopTime",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property != null && property.CanWrite)
        {
            property.SetValue(settings, stopTime);
            return;
        }

        FieldInfo field = settingsType.GetField(
            "stopTime",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? settingsType.GetField(
                "m_StopTime",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        field?.SetValue(settings, stopTime);
    }

    private static void SavePrefabAssetIfNeeded(Object target)
    {
        if (target == null)
            return;

        GameObject root = target switch
        {
            Component component => component.gameObject,
            GameObject gameObject => gameObject,
            _ => null
        };

        if (root != null)
            SavePrefabAssetIfPersistent(root);
        else
            AssetDatabase.SaveAssets();
    }

    private static void MarkEditedObjectDirty(Object target)
    {
        if (target == null)
            return;

        EditorUtility.SetDirty(target);
        if (target is Component component)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(component))
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            if (!EditorUtility.IsPersistent(component) && component.gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
        }
        else if (target is GameObject gameObject)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(gameObject))
                PrefabUtility.RecordPrefabInstancePropertyModifications(gameObject);
            if (!EditorUtility.IsPersistent(gameObject) && gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
    }

    private static void SavePrefabAssetIfPersistent(GameObject gameObject)
    {
        if (gameObject == null)
            return;

        if (EditorUtility.IsPersistent(gameObject))
        {
            string assetPath = AssetDatabase.GetAssetPath(gameObject);
            GameObject prefabRoot = !string.IsNullOrEmpty(assetPath)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(assetPath)
                : gameObject;
            if (prefabRoot != null)
                PrefabUtility.SavePrefabAsset(prefabRoot);
        }

        AssetDatabase.SaveAssets();
    }
}
