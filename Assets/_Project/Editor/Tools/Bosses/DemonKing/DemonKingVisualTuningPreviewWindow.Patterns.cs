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

internal sealed partial class DemonKingVisualTuningPreviewWindow
{
    private void DrawPatternTab()
    {
        EditorGUILayout.LabelField("Pattern Workbench", EditorStyles.boldLabel);
        DrawAbilityLogicSelector();
        if (selectedAbilityLogicAsset == null)
        {
            EditorGUILayout.HelpBox("Select an AL_DemonKing_* asset.", MessageType.Info);
            return;
        }

        SerializedObject serializedAsset = new(selectedAbilityLogicAsset);
        serializedAsset.Update();
        if (lastPatternWorkbenchAsset != selectedAbilityLogicAsset)
        {
            lastPatternWorkbenchAsset = selectedAbilityLogicAsset;
            patternSelectedPhaseIndex = 0;
            patternPhasePreviewTime = 0f;
            serializedScroll = Vector2.zero;
        }

        DemonKingPatternPreviewDefinition definition = CreatePatternPreviewDefinition(serializedAsset);
        if (definition == null)
        {
            EditorGUILayout.HelpBox(
                "This AL asset has no DemonKing pattern preview definition yet. Full serialized editing remains available below.",
                MessageType.Info);
        }
        else
        {
            DrawPatternWorkbench(serializedAsset, definition);
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Full Serialized Asset", EditorStyles.boldLabel);
        DrawSerializedObjectEditor(serializedAsset, "Apply Pattern Asset", false);
    }

    private void DrawPatternControlPanel()
    {
        EditorGUILayout.LabelField("Pattern Workbench", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        DrawAbilityLogicSelector();
        if (EditorGUI.EndChangeCheck())
            OnPatternAssetChanged();

        if (selectedAbilityLogicAsset == null)
        {
            EditorGUILayout.HelpBox("Select an AL_DemonKing_* asset. The selected pattern drives the preview target automatically.", MessageType.Info);
            return;
        }

        SerializedObject serializedAsset = new(selectedAbilityLogicAsset);
        serializedAsset.Update();
        ResetPatternWorkbenchIfAssetChanged();

        DemonKingPatternPreviewDefinition definition = CreatePatternPreviewDefinition(serializedAsset);
        if (definition == null)
        {
            EditorGUILayout.HelpBox("No pattern preview definition exists for this AL yet.", MessageType.Info);
            DrawSerializedObjectEditor(serializedAsset, "Apply Pattern Asset", false);
            return;
        }

        EditorGUILayout.HelpBox(definition.Description, MessageType.Info);
        DrawPatternEgoSwordSelector(definition);
        DrawPatternMappingControls(serializedAsset, definition);
        DrawPatternQuickControls(serializedAsset, definition);

        definition = CreatePatternPreviewDefinition(serializedAsset);
        if (definition != null && definition.Phases.Count > 0)
        {
            patternSelectedPhaseIndex = Mathf.Clamp(patternSelectedPhaseIndex, 0, definition.Phases.Count - 1);
            DemonKingPatternPreviewPhase selectedPhase = definition.Phases[patternSelectedPhaseIndex];
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Current Phase", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(selectedPhase.Name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Body", string.IsNullOrEmpty(selectedPhase.BodyClipName) ? "(none)" : selectedPhase.BodyClipName);
                EditorGUILayout.LabelField("Body Field", string.IsNullOrEmpty(selectedPhase.BodyPropertyPath) ? "(none)" : selectedPhase.BodyPropertyPath);
                EditorGUILayout.LabelField("VFX", string.IsNullOrEmpty(selectedPhase.VfxPrefabName) ? "(none)" : selectedPhase.VfxPrefabName);
                EditorGUILayout.LabelField("Socket", selectedPhase.HasSocket ? selectedPhase.SocketId.ToString() : "(none)");
                EditorGUILayout.LabelField("Policy", selectedPhase.Policy);
                if (!string.IsNullOrEmpty(selectedPhase.Notes))
                    EditorGUILayout.HelpBox(selectedPhase.Notes, MessageType.None);
            }
        }

        showFullPatternSerialized = EditorGUILayout.Foldout(showFullPatternSerialized, "Full Serialized Asset", true);
        if (showFullPatternSerialized)
            DrawSerializedObjectEditor(serializedAsset, "Apply Pattern Asset", false);
    }

    private void DrawPatternEgoSwordSelector(DemonKingPatternPreviewDefinition definition)
    {
        bool wantsEgoSword = definition != null && definition.PrefersEgoSwordPreview;
        if (!wantsEgoSword && selectedEgoSword == null)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("EgoSword Preview", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            selectedEgoSword = (EgoSwordActor)EditorGUILayout.ObjectField(
                "EgoSword Actor",
                selectedEgoSword,
                typeof(EgoSwordActor),
                allowSceneObjects: true);
            if (EditorGUI.EndChangeCheck())
            {
                patternPreviewNeedsRebuild = true;
                RestartPreview();
            }

            if (selectedEgoSword == null)
            {
                EditorGUILayout.HelpBox(
                    "Select the scene EgoSwordActor to preview sword sprite, spin, vertical strike, and laser positioning. Marker-only preview is used until one is assigned.",
                    MessageType.Warning);
            }
            else
            {
                EditorGUILayout.LabelField("Source", selectedEgoSword.name);
                DrawSelectedEgoSwordSpeechOffset();
            }
        }
    }

    private void DrawSelectedEgoSwordSpeechOffset()
    {
        if (selectedEgoSword == null)
            return;

        SerializedObject serializedSword = new(selectedEgoSword);
        serializedSword.Update();
        SerializedProperty speechOffsetProperty = serializedSword.FindProperty("egoSwordSpeechOffsetDelta");
        if (speechOffsetProperty == null)
            return;

        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(
            speechOffsetProperty,
            new GUIContent("Speech Offset Delta"));
        if (!EditorGUI.EndChangeCheck())
            return;

        Undo.RecordObject(selectedEgoSword, "Tune EgoSword Speech Offset");
        serializedSword.ApplyModifiedProperties();
        MarkEditedObjectDirty(selectedEgoSword);
        patternPreviewNeedsRebuild = true;
        RestartPreview();
    }

    private DemonKingPatternPreviewDefinition CreatePatternPreviewDefinition(SerializedObject serializedAsset)
    {
        DemonKingPatternPreviewDefinition definition =
            DemonKingPatternPreviewDefinition.Create(selectedAbilityLogicAsset, serializedAsset, selectedEgoSword);
        return definition;
    }

    private void DrawPatternTimelinePanel()
    {
        if (selectedAbilityLogicAsset == null)
        {
            EditorGUILayout.HelpBox("Pattern timeline appears after selecting an AL_DemonKing_* asset.", MessageType.Info);
            return;
        }

        SerializedObject serializedAsset = new(selectedAbilityLogicAsset);
        serializedAsset.Update();
        ResetPatternWorkbenchIfAssetChanged();
        DemonKingPatternPreviewDefinition definition = CreatePatternPreviewDefinition(serializedAsset);
        if (definition == null || definition.Phases.Count == 0)
        {
            EditorGUILayout.HelpBox("This pattern has no timeline descriptor.", MessageType.Info);
            return;
        }

        float totalDuration = Mathf.Max(0.01f, definition.TotalDuration);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label($"{definition.DisplayName} Timeline", EditorStyles.boldLabel, GUILayout.Width(180f));
            if (GUILayout.Button(previewPlaying ? "Pause" : "Play", GUILayout.Width(62f)))
                previewPlaying = !previewPlaying;
            if (GUILayout.Button("Restart", GUILayout.Width(70f)))
                RestartPatternTimeline(definition);
            loopPreview = GUILayout.Toggle(loopPreview, "Loop", GUILayout.Width(52f));
            patternShowWarningShape = GUILayout.Toggle(patternShowWarningShape, "Warning/Hit", GUILayout.Width(92f));
            GUILayout.Label("Speed", GUILayout.Width(42f));
            previewSpeed = EditorGUILayout.Slider(previewSpeed, 0.05f, 3f, GUILayout.Width(150f));
            GUILayout.Label($"{patternTimelineTime:0.00}s / {totalDuration:0.00}s", GUILayout.Width(116f));
            GUILayout.FlexibleSpace();
        }

        EditorGUI.BeginChangeCheck();
        patternTimelineTime = EditorGUILayout.Slider(patternTimelineTime, 0f, totalDuration);
        if (EditorGUI.EndChangeCheck())
        {
            patternAppliedPhaseIndex = -1;
            ApplyPatternTimelineTime(definition, restartOnPhaseChange: true);
        }

        patternTimelineScroll = EditorGUILayout.BeginScrollView(patternTimelineScroll);
        for (int i = 0; i < definition.Phases.Count; i++)
        {
            DemonKingPatternPreviewPhase phase = definition.Phases[i];
            bool selected = i == patternSelectedPhaseIndex;
            string label = $"{phase.StartSeconds:0.00}-{phase.EndSeconds:0.00}s  [{phase.Category}] {phase.Name}";
            GUIStyle style = selected ? EditorStyles.miniButtonMid : EditorStyles.toolbarButton;
            if (GUILayout.Toggle(selected, label, style) != selected)
            {
                patternSelectedPhaseIndex = i;
                patternTimelineTime = phase.StartSeconds + Mathf.Clamp(phase.DefaultPreviewTime, 0f, Mathf.Max(0.01f, phase.DurationSeconds));
                ApplyPatternTimelineTime(definition, restartOnPhaseChange: true);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawPatternWorkbench(SerializedObject serializedAsset, DemonKingPatternPreviewDefinition definition)
    {
        if (definition == null)
            return;

        EditorGUILayout.HelpBox(definition.Description, MessageType.Info);
        DrawPatternMappingControls(serializedAsset, definition);
        DrawPatternQuickControls(serializedAsset, definition);

        definition = CreatePatternPreviewDefinition(serializedAsset);
        if (definition == null || definition.Phases.Count == 0)
            return;

        patternSelectedPhaseIndex = Mathf.Clamp(patternSelectedPhaseIndex, 0, definition.Phases.Count - 1);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Phase Timeline", EditorStyles.boldLabel);
        patternShowWarningShape = EditorGUILayout.Toggle("Show Warning / Hit Shape", patternShowWarningShape);

        patternTimelineScroll = EditorGUILayout.BeginScrollView(patternTimelineScroll, GUILayout.MinHeight(118f), GUILayout.MaxHeight(190f));
        for (int i = 0; i < definition.Phases.Count; i++)
        {
            DemonKingPatternPreviewPhase phase = definition.Phases[i];
            bool selected = i == patternSelectedPhaseIndex;
            string label = $"{phase.StartSeconds:0.00}s - {phase.EndSeconds:0.00}s  [{phase.Category}]  {phase.Name}";
            if (GUILayout.Toggle(selected, label, "Button") != selected)
            {
                patternSelectedPhaseIndex = i;
                patternPhasePreviewTime = Mathf.Clamp(phase.DefaultPreviewTime, 0f, Mathf.Max(0.01f, phase.DurationSeconds));
                ApplyPatternPreviewPhase(phase, restartPreview: true);
            }
        }

        EditorGUILayout.EndScrollView();

        DemonKingPatternPreviewPhase selectedPhase = definition.Phases[patternSelectedPhaseIndex];
        activePatternPreviewShape = patternShowWarningShape ? selectedPhase.Shape : null;
        EditorGUI.BeginChangeCheck();
        patternPhasePreviewTime = EditorGUILayout.Slider(
            "Phase Preview Time",
            Mathf.Clamp(patternPhasePreviewTime, 0f, Mathf.Max(0.01f, selectedPhase.DurationSeconds)),
            0f,
            Mathf.Max(0.01f, selectedPhase.DurationSeconds));
        if (EditorGUI.EndChangeCheck())
            ApplyPatternPreviewPhase(selectedPhase, restartPreview: true);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(selectedPhase.Name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Body", string.IsNullOrEmpty(selectedPhase.BodyClipName) ? "(none)" : selectedPhase.BodyClipName);
            EditorGUILayout.LabelField("Body Field", string.IsNullOrEmpty(selectedPhase.BodyPropertyPath) ? "(none)" : selectedPhase.BodyPropertyPath);
            EditorGUILayout.LabelField("VFX", string.IsNullOrEmpty(selectedPhase.VfxPrefabName) ? "(none)" : selectedPhase.VfxPrefabName);
            EditorGUILayout.LabelField("Socket", selectedPhase.HasSocket ? selectedPhase.SocketId.ToString() : "(none)");
            EditorGUILayout.LabelField("Policy", selectedPhase.Policy);
            if (!string.IsNullOrEmpty(selectedPhase.Notes))
                EditorGUILayout.HelpBox(selectedPhase.Notes, MessageType.None);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Preview Selected Phase", GUILayout.Width(160f)))
                ApplyPatternPreviewPhase(selectedPhase, restartPreview: true);

            if (GUILayout.Button("Open Composite Tab", GUILayout.Width(140f)))
            {
                ApplyPatternPreviewPhase(selectedPhase, restartPreview: true);
                selectedTab = ToolTab.Composite;
            }
        }
    }

    private void DrawPatternMappingControls(SerializedObject serializedAsset, DemonKingPatternPreviewDefinition definition)
    {
        if (serializedAsset == null || definition == null || definition.MappingRows.Count == 0)
            return;

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Animation / VFX Mapping", EditorStyles.boldLabel);
        DrawBodyCueCoverageDiagnostics(definition);
        for (int i = 0; i < definition.MappingRows.Count; i++)
        {
            DemonKingPatternPreviewMappingRow row = definition.MappingRows[i];
            SerializedObject targetObject = ResolveMappingSerializedObject(row);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(row.Label, EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.LabelField(
                        row.Source == DemonKingPatternPreviewMappingSource.EgoSwordActor ? "EgoSwordActor" : "AL Asset",
                        EditorStyles.miniLabel,
                        GUILayout.Width(92f));
                }

                if (targetObject == null)
                {
                    EditorGUILayout.HelpBox("Select an EgoSwordActor to edit this mapping.", MessageType.Warning);
                    continue;
                }

                targetObject.Update();
                EditorGUI.BeginChangeCheck();
                DrawBodyAnimationMapping(targetObject, row.BodyPropertyPath);
                DrawVfxCueMapping(targetObject, row.VfxPropertyPath);
                DrawMappingProperty(targetObject, row.ObjectVfxPropertyPath, "VFX Prefab Override");
                DrawMappingProperty(targetObject, row.ResourcePathPropertyPath, "Resources Path");
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(targetObject.targetObject, "Tune DemonKing Pattern Mapping");
                    targetObject.ApplyModifiedProperties();
                    MarkEditedObjectDirty(targetObject.targetObject);
                    if (serializedAsset.targetObject == targetObject.targetObject)
                        serializedAsset.Update();
                    patternPreviewNeedsRebuild = true;
                    RestartPreview();
                }
            }
        }
    }

    private static void DrawBodyCueCoverageDiagnostics(DemonKingPatternPreviewDefinition definition)
    {
        if (definition == null || definition.Phases.Count == 0)
            return;

        List<string> missing = new();
        for (int i = 0; i < definition.Phases.Count; i++)
        {
            DemonKingPatternPreviewPhase phase = definition.Phases[i];
            if (phase == null
                || string.IsNullOrWhiteSpace(phase.BodyClipName)
                || phase.HasEditableBodyCue)
            {
                continue;
            }

            string key = $"[{phase.Category}] {phase.Name}: {phase.BodyClipName}";
            if (!missing.Contains(key))
                missing.Add(key);
        }

        if (missing.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "Body Cue Coverage: every previewed body pose in this pattern is connected to an editable BodyAnimationRef field.",
                MessageType.Info);
            return;
        }

        EditorGUILayout.HelpBox(
            "Body Cue Coverage missing editable fields:\n" + string.Join("\n", missing),
            MessageType.Warning);
    }

    private SerializedObject ResolveMappingSerializedObject(DemonKingPatternPreviewMappingRow row)
    {
        if (row == null)
            return null;

        if (row.Source == DemonKingPatternPreviewMappingSource.EgoSwordActor)
            return selectedEgoSword != null ? new SerializedObject(selectedEgoSword) : null;

        return selectedAbilityLogicAsset != null ? new SerializedObject(selectedAbilityLogicAsset) : null;
    }

    private static void DrawBodyAnimationMapping(SerializedObject serializedObject, string propertyPath)
    {
        if (serializedObject == null || string.IsNullOrWhiteSpace(propertyPath))
            return;

        SerializedProperty property = serializedObject.FindProperty(propertyPath);
        if (property == null)
        {
            EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(propertyPath), "Missing serialized body animation field");
            return;
        }

        EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(propertyPath), EditorStyles.miniBoldLabel);
        EditorGUI.indentLevel++;
        DrawRelativeProperty(property, "clip", "Clip");
        DrawRelativeProperty(property, "sampleMode", "Sample Mode");
        DrawRelativeProperty(property, "frameIndex", "Frame Index");
        DrawRelativeProperty(property, "fallbackStateName", "Fallback State");
        EditorGUI.indentLevel--;
    }

    private static void DrawVfxCueMapping(SerializedObject serializedObject, string propertyPath)
    {
        if (serializedObject == null || string.IsNullOrWhiteSpace(propertyPath))
            return;

        SerializedProperty property = serializedObject.FindProperty(propertyPath);
        if (property == null)
        {
            EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(propertyPath), "Missing serialized VFX cue field");
            return;
        }

        EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(propertyPath), EditorStyles.miniBoldLabel);
        EditorGUI.indentLevel++;
        DrawRelativeProperty(property, "prefabOverride", "Prefab Override");
        DrawRelativeProperty(property, "fallbackKind", "Fallback Kind");
        DrawRelativeProperty(property, "socketId", "Socket");
        DrawRelativeProperty(property, "fallbackLeftOffset", "Fallback Left Offset");
        DrawRelativeProperty(property, "targetSize", "Target Size");
        DrawRelativeProperty(property, "scale", "Scale");
        DrawRelativeProperty(property, "rotationOffsetDeg", "Rotation Offset");
        DrawRelativeProperty(property, "flipX", "Flip X");
        DrawRelativeProperty(property, "leaveFragment", "Leave Fragment");
        EditorGUI.indentLevel--;
    }

    private static void DrawRelativeProperty(SerializedProperty parent, string relativePath, string label)
    {
        SerializedProperty property = parent?.FindPropertyRelative(relativePath);
        if (property != null)
            EditorGUILayout.PropertyField(property, new GUIContent(label));
    }

    private static void DrawMappingProperty(SerializedObject serializedObject, string propertyPath, string label)
    {
        if (serializedObject == null || string.IsNullOrWhiteSpace(propertyPath))
            return;

        SerializedProperty property = serializedObject.FindProperty(propertyPath);
        if (property != null)
            EditorGUILayout.PropertyField(property, new GUIContent(label));
    }

    private void DrawPatternQuickControls(SerializedObject serializedAsset, DemonKingPatternPreviewDefinition definition)
    {
        if (serializedAsset == null || definition == null)
            return;

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Pattern Quick Controls", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        foreach (DemonKingPatternPreviewFieldGroup group in definition.FieldGroups)
        {
            List<string> visibleProperties = group.PropertyNames
                .Where(propertyName => !definition.MappingPropertyPaths.Contains(propertyName)
                    && serializedAsset.FindProperty(propertyName) != null)
                .ToList();
            if (visibleProperties.Count == 0)
                continue;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(group.Title, EditorStyles.boldLabel);
                foreach (string propertyName in visibleProperties)
                {
                    SerializedProperty property = serializedAsset.FindProperty(propertyName);
                    if (property == null)
                        continue;

                    bool legacyNoRuntimeEffect = definition.LegacyNoRuntimeEffectProperties.Contains(propertyName);
                    GUIContent label = new(
                        legacyNoRuntimeEffect
                            ? $"{ObjectNames.NicifyVariableName(propertyName)} (legacy/no runtime effect)"
                            : ObjectNames.NicifyVariableName(propertyName));
                    using (new EditorGUI.DisabledScope(legacyNoRuntimeEffect))
                        EditorGUILayout.PropertyField(property, label, includeChildren: true);
                }
            }
        }

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(serializedAsset.targetObject, "Tune DemonKing Pattern Quick Controls");
            serializedAsset.ApplyModifiedProperties();
            MarkEditedObjectDirty(serializedAsset.targetObject);
            RestartPreview();
        }
    }

    private void DrawRuntimePatternExecutionPanel()
    {
        EditorGUILayout.Space(6f);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Actual Pattern Runner", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Play Mode only. Runs the selected AL through the live DemonKing AbilitySystem so sockets, VFX, warnings, movement, and cleanup use the same runtime code as the fight.",
                EditorApplication.isPlaying ? MessageType.Info : MessageType.Warning);

            runtimePatternDemonKing = (DemonKingController)EditorGUILayout.ObjectField(
                "Runtime DemonKing",
                runtimePatternDemonKing,
                typeof(DemonKingController),
                true);
            runtimePatternTarget = (Transform)EditorGUILayout.ObjectField(
                "Runtime Target",
                runtimePatternTarget,
                typeof(Transform),
                true);
            runtimePatternCancelCurrentBeforeRun = EditorGUILayout.ToggleLeft(
                "Cancel current DemonKing ability before run",
                runtimePatternCancelCurrentBeforeRun);
            bool previousSelectedOnly = runtimePatternSelectedOnly;
            bool previousPlayerInvulnerable = runtimePatternPlayerInvulnerable;
            runtimePatternSelectedOnly = EditorGUILayout.ToggleLeft(
                "Use selected pattern only during test",
                runtimePatternSelectedOnly);
            runtimePatternPlayerInvulnerable = EditorGUILayout.ToggleLeft(
                "Make player invulnerable during test",
                runtimePatternPlayerInvulnerable);
            if (previousSelectedOnly && !runtimePatternSelectedOnly)
                RestoreRuntimePatternSelectedOnly();
            if (previousPlayerInvulnerable && !runtimePatternPlayerInvulnerable)
                ReleaseRuntimePatternPlayerInvulnerability();
            runtimePatternPlaybackMode = (RuntimePatternPlaybackMode)EditorGUILayout.EnumPopup(
                "Playback Mode",
                runtimePatternPlaybackMode);

            EditorGUILayout.Space(4f);
            runtimePatternLivePreviewEnabled = EditorGUILayout.ToggleLeft(
                "Show live scene in preview window",
                runtimePatternLivePreviewEnabled);
            using (new EditorGUI.DisabledScope(!runtimePatternLivePreviewEnabled))
            {
                runtimePatternLivePreviewFrameTarget = EditorGUILayout.ToggleLeft(
                    "Auto-frame target with DemonKing",
                    runtimePatternLivePreviewFrameTarget);
                runtimePatternLivePreviewUseGameCameraMask = EditorGUILayout.ToggleLeft(
                    "Use Game Camera culling mask",
                    runtimePatternLivePreviewUseGameCameraMask);
                runtimePatternLivePreviewCameraSize = EditorGUILayout.Slider(
                    "Live Camera Size",
                    runtimePatternLivePreviewCameraSize,
                    1f,
                    14f);
                runtimePatternLivePreviewPadding = EditorGUILayout.Slider(
                    "Frame Padding",
                    runtimePatternLivePreviewPadding,
                    0f,
                    5f);
                if (!EditorApplication.isPlaying)
                    EditorGUILayout.HelpBox("Live preview appears here after entering Play Mode.", MessageType.Info);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Find Live DemonKing"))
                    runtimePatternDemonKing = Object.FindAnyObjectByType<DemonKingController>(FindObjectsInactive.Exclude);

                if (GUILayout.Button("Use Selection"))
                    AssignRuntimePatternSelection();
            }

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh Runtime State"))
                    RefreshRuntimePatternState();

                if (GUILayout.Button("Move Player To Center"))
                    MoveRuntimePatternPlayerToCenter();
            }

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || selectedAbilityLogicAsset == null))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Run Actual Pattern"))
                    RunSelectedPatternActual();

                if (GUILayout.Button("Cancel Actual Pattern"))
                {
                    CleanupRuntimePatternAbility(cancelExecution: true);
                    runtimePatternStatus = "Actual pattern runner cancelled and cleaned up.";
                }
            }

            if (!string.IsNullOrWhiteSpace(runtimePatternStatus))
                EditorGUILayout.HelpBox(runtimePatternStatus, MessageType.None);
        }
    }

    private void AssignRuntimePatternSelection()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
            return;

        DemonKingController demon = selected.GetComponentInParent<DemonKingController>();
        if (demon == null)
            demon = selected.GetComponentInChildren<DemonKingController>(true);

        if (demon != null)
        {
            runtimePatternDemonKing = demon;
            return;
        }

        runtimePatternTarget = selected.transform;
    }

    private void RunSelectedPatternActual()
    {
        StartRuntimePatternActivation(loopRestart: false);
    }

    private void RefreshRuntimePatternState()
    {
        if (!EditorApplication.isPlaying)
        {
            runtimePatternStatus = "Enter Play Mode before refreshing runtime state.";
            return;
        }

        DemonKingController demon = ResolveRuntimePatternDemonKing();
        if (demon == null)
        {
            runtimePatternStatus = "No live DemonKingController found to refresh.";
            return;
        }

        CleanupRuntimePatternAbility(cancelExecution: true);
        demon.RefreshWorkbenchRuntimeState();
        runtimePatternStatus = $"Refreshed runtime state for '{demon.name}'.";
    }

    private void MoveRuntimePatternPlayerToCenter()
    {
        if (!EditorApplication.isPlaying)
        {
            runtimePatternStatus = "Enter Play Mode before moving the player.";
            return;
        }

        DemonKingController demon = ResolveRuntimePatternDemonKing();
        GameObject player = ResolveRuntimePatternPlayer(runtimePatternTarget != null ? runtimePatternTarget.gameObject : null);
        if (player == null)
        {
            runtimePatternStatus = "No live Player object found to move.";
            return;
        }

        Vector3 center = demon != null ? demon.ArenaCenterPosition : Vector3.zero;
        player.GetComponent<MovementMotor2D>()?.StopAllMotion();
        if (player.TryGetComponent(out Rigidbody2D body))
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        player.transform.position = new Vector3(center.x, center.y, player.transform.position.z);
        runtimePatternTarget = player.transform;
        runtimePatternStatus = demon != null
            ? $"Moved player to '{demon.name}' arena center."
            : "Moved player to world origin because no live DemonKing was found.";
    }

    private bool StartRuntimePatternActivation(bool loopRestart)
    {
        if (!EditorApplication.isPlaying)
        {
            runtimePatternStatus = "Enter Play Mode before running an actual pattern.";
            return false;
        }

        if (selectedAbilityLogicAsset is not AbilityLogic logic)
        {
            runtimePatternStatus = "Selected asset is not an AbilityLogic.";
            return false;
        }

        DemonKingController demon = ResolveRuntimePatternDemonKing();
        if (demon == null)
        {
            runtimePatternStatus = "No live DemonKingController found. Assign one or click Find Live DemonKing in Play Mode.";
            return false;
        }

        AbilitySystem abilitySystem = demon.GetComponent<AbilitySystem>();
        if (abilitySystem == null)
        {
            runtimePatternStatus = $"'{demon.name}' has no AbilitySystem.";
            return false;
        }

        GameObject target = ResolveRuntimePatternTarget(demon);

        if (!loopRestart)
            CleanupRuntimePatternAbility(cancelExecution: true);

        if (!loopRestart && runtimePatternCancelCurrentBeforeRun)
        {
            abilitySystem.ResetTransientRuntimeState();
        }
        else if (abilitySystem.IsBusy)
        {
            runtimePatternStatus = "DemonKing AbilitySystem is busy. Enable cancel-before-run or wait for the current ability to finish.";
            return false;
        }

        BeginRuntimePatternTestSession(demon, target);

        AbilityDefinition runtimeAbility = ScriptableObject.CreateInstance<AbilityDefinition>();
        runtimeAbility.hideFlags = HideFlags.HideAndDontSave;
        runtimeAbility.abilityName = $"Workbench Actual - {selectedAbilityLogicAsset.name}";
        runtimeAbility.logic = logic;
        runtimeAbility.executionPolicy = AbilityDefinition.ExecutionPolicy.ExclusiveQueued;
        runtimeAbility.cooldown = 0f;
        runtimeAbility.castTime = 0f;
        runtimeAbility.recoveryTime = 0f;
        runtimeAbility.canCastWhileMoving = true;
        runtimeAbility.interruptible = true;
        runtimeAbility.requireTargetObject = false;

        AbilitySpec spec = abilitySystem.GiveAbility(runtimeAbility);
        if (!abilitySystem.TryActivateAbility(spec, target))
        {
            abilitySystem.TakeAbility(runtimeAbility);
            DestroyImmediate(runtimeAbility);
            if (!loopRestart)
                CleanupRuntimePatternTestSession();
            runtimePatternStatus = "Actual pattern activation was rejected by the live AbilitySystem.";
            return false;
        }

        runtimePatternAbilitySystem = abilitySystem;
        runtimePatternAbilityDefinition = runtimeAbility;
        runtimePatternStartedAt = EditorApplication.timeSinceStartup;
        string modeLabel = runtimePatternPlaybackMode == RuntimePatternPlaybackMode.Loop ? "Looping" : "Running";
        runtimePatternStatus = $"{modeLabel} actual pattern on '{demon.name}' from '{selectedAbilityLogicAsset.name}'.";
        return true;
    }

    private DemonKingController ResolveRuntimePatternDemonKing()
    {
        if (runtimePatternDemonKing != null && runtimePatternDemonKing.isActiveAndEnabled)
            return runtimePatternDemonKing;

        runtimePatternDemonKing = Object.FindAnyObjectByType<DemonKingController>(FindObjectsInactive.Exclude);
        return runtimePatternDemonKing;
    }

    private GameObject ResolveRuntimePatternTarget(DemonKingController demon)
    {
        if (runtimePatternTarget != null && runtimePatternTarget.gameObject.activeInHierarchy)
            return runtimePatternTarget.gameObject;

        if (demon != null && demon.CurrentTarget != null)
        {
            runtimePatternTarget = demon.CurrentTarget;
            return demon.CurrentTarget.gameObject;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            runtimePatternTarget = player.transform;
            return player;
        }

        return null;
    }

    private void BeginRuntimePatternTestSession(DemonKingController demon, GameObject target)
    {
        if (runtimePatternSelectedOnly)
            BeginRuntimePatternSelectedOnly(demon);

        if (runtimePatternPlayerInvulnerable)
            ApplyRuntimePatternPlayerInvulnerability(target);
    }

    private void BeginRuntimePatternSelectedOnly(DemonKingController demon)
    {
        if (demon == null)
            return;

        if (runtimePatternIsolatedDemon == demon)
            return;

        RestoreRuntimePatternSelectedOnly();
        runtimePatternIsolatedDemon = demon;
        runtimePatternShouldRestoreBossCombat = demon.IsCombatActive;
        if (demon.IsCombatActive)
            demon.SetCombatActive(false);
    }

    private void RestoreRuntimePatternSelectedOnly()
    {
        DemonKingController demon = runtimePatternIsolatedDemon;
        bool shouldRestore = runtimePatternShouldRestoreBossCombat;
        runtimePatternIsolatedDemon = null;
        runtimePatternShouldRestoreBossCombat = false;

        if (!EditorApplication.isPlaying || demon == null || !shouldRestore || demon.IsDead)
            return;

        demon.SetCombatActive(true);
    }

    private void ApplyRuntimePatternPlayerInvulnerability(GameObject preferredTarget)
    {
        if (runtimePatternInvulnerableApplied)
            return;

        GameObject player = ResolveRuntimePatternPlayer(preferredTarget);
        if (player == null)
            return;

        TagSystem tagSystem = player.GetComponent<TagSystem>();
        if (tagSystem == null)
            return;

        runtimePatternInvulnerableTag ??= Resources.Load<GameplayTag>("Tags/State.Invulnerable");
        if (runtimePatternInvulnerableTag == null)
            return;

        tagSystem.AddTag(runtimePatternInvulnerableTag, 1);
        runtimePatternInvulnerableTagSystem = tagSystem;
        runtimePatternInvulnerableApplied = true;
    }

    private static GameObject ResolveRuntimePatternPlayer(GameObject preferredTarget)
    {
        if (preferredTarget != null && preferredTarget.CompareTag("Player"))
            return preferredTarget;

        try
        {
            return GameObject.FindGameObjectWithTag("Player");
        }
        catch (UnityException)
        {
            return null;
        }
    }

    private void ReleaseRuntimePatternPlayerInvulnerability()
    {
        if (!runtimePatternInvulnerableApplied)
            return;

        if (runtimePatternInvulnerableTagSystem != null && runtimePatternInvulnerableTag != null)
            runtimePatternInvulnerableTagSystem.RemoveTag(runtimePatternInvulnerableTag, 1);

        runtimePatternInvulnerableTagSystem = null;
        runtimePatternInvulnerableApplied = false;
    }

    private void CleanupRuntimePatternTestSession()
    {
        ReleaseRuntimePatternPlayerInvulnerability();
        RestoreRuntimePatternSelectedOnly();
    }

    private void TickRuntimePatternExecution()
    {
        if (runtimePatternAbilityDefinition == null)
            return;

        if (!EditorApplication.isPlaying)
        {
            CleanupRuntimePatternAbility(cancelExecution: false);
            runtimePatternStatus = "Play Mode ended; actual pattern runner cleaned up.";
            return;
        }

        if (runtimePatternAbilitySystem == null)
        {
            CleanupRuntimePatternAbility(cancelExecution: false);
            runtimePatternStatus = "Actual pattern runner lost its AbilitySystem and cleaned up.";
            return;
        }

        AbilitySpec spec = runtimePatternAbilitySystem.FindSpec(runtimePatternAbilityDefinition);
        bool isCurrent = spec != null &&
            (runtimePatternAbilitySystem.CurrentExecSpec == spec || runtimePatternAbilitySystem.CurrentCastSpec == spec);
        if (spec == null || isCurrent)
            return;

        double elapsed = EditorApplication.timeSinceStartup - runtimePatternStartedAt;
        runtimePatternAbilitySystem.TakeAbility(runtimePatternAbilityDefinition);
        DestroyImmediate(runtimePatternAbilityDefinition);
        runtimePatternAbilityDefinition = null;
        runtimePatternAbilitySystem = null;

        if (runtimePatternPlaybackMode == RuntimePatternPlaybackMode.Loop && EditorApplication.isPlaying)
        {
            runtimePatternStatus = $"Actual pattern completed in {elapsed:0.00}s; restarting loop.";
            if (!StartRuntimePatternActivation(loopRestart: true))
                CleanupRuntimePatternTestSession();
            return;
        }

        CleanupRuntimePatternTestSession();
        runtimePatternStatus = $"Actual pattern completed in {elapsed:0.00}s.";
    }

    private void CleanupRuntimePatternAbility(bool cancelExecution)
    {
        AbilityDefinition ability = runtimePatternAbilityDefinition;
        AbilitySystem abilitySystem = runtimePatternAbilitySystem;

        runtimePatternAbilityDefinition = null;
        runtimePatternAbilitySystem = null;

        if (abilitySystem != null && ability != null)
        {
            AbilitySpec spec = abilitySystem.FindSpec(ability);
            if (cancelExecution && spec != null &&
                (abilitySystem.CurrentExecSpec == spec || abilitySystem.CurrentCastSpec == spec))
            {
                abilitySystem.ResetTransientRuntimeState();
            }

            abilitySystem.TakeAbility(ability);
        }

        if (ability != null)
            DestroyImmediate(ability);

        CleanupRuntimePatternTestSession();
    }

    private void OnPatternAssetChanged()
    {
        lastPatternWorkbenchAsset = null;
        patternSelectedPhaseIndex = 0;
        patternAppliedPhaseIndex = -1;
        patternTimelineTime = 0f;
        patternLastAppliedTimelineTime = 0f;
        patternPhasePreviewTime = 0f;
        patternPreviewNeedsRebuild = true;
        serializedScroll = Vector2.zero;
        previewSubject = PreviewSubject.Composite;
        RestartPreview();
    }

    private void ResetPatternWorkbenchIfAssetChanged()
    {
        if (lastPatternWorkbenchAsset == selectedAbilityLogicAsset)
            return;

        lastPatternWorkbenchAsset = selectedAbilityLogicAsset;
        patternSelectedPhaseIndex = 0;
        patternAppliedPhaseIndex = -1;
        patternTimelineTime = 0f;
        patternLastAppliedTimelineTime = 0f;
        patternPhasePreviewTime = 0f;
        patternPreviewNeedsRebuild = true;
        serializedScroll = Vector2.zero;
    }

    private void RestartPatternTimeline(DemonKingPatternPreviewDefinition definition)
    {
        patternTimelineTime = 0f;
        patternLastAppliedTimelineTime = 0f;
        patternSelectedPhaseIndex = 0;
        patternAppliedPhaseIndex = -1;
        patternPreviewNeedsRebuild = true;
        ApplyPatternTimelineTime(definition, restartOnPhaseChange: true);
    }

    private void ApplyPatternTimelineTime(DemonKingPatternPreviewDefinition definition, bool restartOnPhaseChange)
    {
        if (definition == null || definition.Phases.Count == 0)
            return;

        float totalDuration = Mathf.Max(0.01f, definition.TotalDuration);
        patternTimelineTime = Mathf.Clamp(patternTimelineTime, 0f, totalDuration);
        float previousTimelineTime = patternLastAppliedTimelineTime;
        int nextPhaseIndex = definition.ResolvePhaseIndex(patternTimelineTime);
        if (nextPhaseIndex < 0 || nextPhaseIndex >= definition.Phases.Count)
            return;

        DemonKingPatternPreviewPhase phase = definition.Phases[nextPhaseIndex];
        patternSelectedPhaseIndex = nextPhaseIndex;
        patternPhasePreviewTime = Mathf.Clamp(
            patternTimelineTime - phase.StartSeconds,
            0f,
            Mathf.Max(0.01f, phase.DurationSeconds));

        bool phaseChanged = patternAppliedPhaseIndex != nextPhaseIndex;
        patternAppliedPhaseIndex = nextPhaseIndex;
        bool timeMovedBackward = patternTimelineTime < previousTimelineTime;
        bool forceRebuild = patternPreviewNeedsRebuild || timeMovedBackward || (restartOnPhaseChange && phaseChanged);
        ApplyPatternVisualTimeline(definition, previousTimelineTime, forceRebuild);

        patternLastAppliedTimelineTime = patternTimelineTime;
    }

    private void ApplyPatternVisualTimeline(
        DemonKingPatternPreviewDefinition definition,
        float previousTimelineTime,
        bool forceRebuild)
    {
        if (definition == null)
            return;

        previewSubject = PreviewSubject.Composite;
        compositeShowSockets = true;
        compositeShowEgoSword = definition.PrefersEgoSwordPreview || selectedEgoSword != null;
        activePatternPreviewShapes.Clear();
        activeBodyPreviewCue = null;
        activeEgoSwordPreviewCue = null;

        List<DemonKingPatternPreviewCue> activeCues =
            DemonKingPatternPreviewPlaybackRunner.ResolveActiveCues(definition, patternTimelineTime);
        string signature = DemonKingPatternPreviewPlaybackRunner.BuildSignature(activeCues);
        bool signatureChanged = !string.Equals(signature, activePatternPreviewSignature, StringComparison.Ordinal);
        bool shouldRebuild = forceRebuild || signatureChanged || previewRoot == null;

        if (shouldRebuild)
        {
            RebuildPatternPreviewAtTime(activeCues, patternTimelineTime);
            activePatternPreviewSignature = signature;
            patternPreviewNeedsRebuild = false;
        }
        else
        {
            StepPreviewInstance(Mathf.Max(0f, patternTimelineTime - previousTimelineTime));
            SelectActiveBodyCue(activeCues);
            SelectActiveEgoSwordCue(activeCues);
            UpdateEgoSwordCuePreviewPose();
        }

        if (patternShowWarningShape)
        {
            for (int i = 0; i < activeCues.Count; i++)
            {
                DemonKingPatternPreviewCue cue = activeCues[i];
                if (cue.Kind == DemonKingPatternPreviewCueKind.Shape && cue.Shape != null)
                    activePatternPreviewShapes.Add(cue.Shape);
            }
        }

        activePatternPreviewShape = activePatternPreviewShapes.Count > 0 ? activePatternPreviewShapes[0] : null;
        ApplyBodyFramePreview();
        UpdateEgoSwordCuePreviewPose();
        RenderPreview();
    }

    private void RebuildPatternPreviewAtTime(
        IReadOnlyList<DemonKingPatternPreviewCue> activeCues,
        float timelineSeconds)
    {
        DestroyPreviewInstance();
        EnsurePreviewCamera();
        EnsurePreviewRoot();

        GameObject firstPreviewObject = null;
        SelectActiveBodyCue(activeCues);
        SelectActiveEgoSwordCue(activeCues);

        for (int i = 0; i < activeCues.Count; i++)
        {
            DemonKingPatternPreviewCue cue = activeCues[i];
            float localTime = cue.ResolveLocalTime(timelineSeconds);
            switch (cue.Kind)
            {
                case DemonKingPatternPreviewCueKind.Body:
                    if (bodyPreviewRenderer == null)
                    {
                        GameObject body = CreateBodyPreviewObject("DemonKing_PatternBodyPreview");
                        firstPreviewObject ??= body;
                    }
                    break;
                case DemonKingPatternPreviewCueKind.Vfx:
                    GameObject vfxPrefab = ResolveVfxPrefab(cue);
                    if (vfxPrefab != null)
                    {
                        GameObject vfx = CreateVfxPreviewObject(
                            vfxPrefab,
                            ResolvePreviewCueLocalPosition(cue),
                            cue.VfxScale,
                            cue.VfxRotationDeg,
                            startPlaybackComponents: false);
                        if (vfx != null)
                        {
                            ConfigureSpecialPreviewVfx(vfx, cue);
                            SimulatePreviewObject(vfx, localTime);
                            firstPreviewObject ??= vfx;
                        }
                    }
                    break;
                case DemonKingPatternPreviewCueKind.EgoSword:
                    GameObject sword = CreateEgoSwordCuePreviewObject(cue, localTime);
                    firstPreviewObject ??= sword;
                    break;
            }
        }

        previewInstance = firstPreviewObject;
        CachePreviewPlaybackComponents();
    }

    private void SelectActiveBodyCue(IReadOnlyList<DemonKingPatternPreviewCue> activeCues)
    {
        activeBodyPreviewCue = activeCues?.FirstOrDefault(cue => cue.Kind == DemonKingPatternPreviewCueKind.Body);
        if (activeBodyPreviewCue != null)
        {
            AnimationClip clip = ResolveDarkLordClip(activeBodyPreviewCue.BodyClipName);
            if (clip != null && selectedAnimationClip != clip)
            {
                selectedAnimationClip = clip;
                LoadClipRows(selectedAnimationClip);
            }
        }
    }

    private void SelectActiveEgoSwordCue(IReadOnlyList<DemonKingPatternPreviewCue> activeCues)
    {
        activeEgoSwordPreviewCue = activeCues?.FirstOrDefault(cue => cue.Kind == DemonKingPatternPreviewCueKind.EgoSword);
    }

    private Vector3 ResolvePreviewCueLocalPosition(DemonKingPatternPreviewCue cue)
    {
        if (cue == null)
            return Vector3.zero;

        if (cue.HasSocket && selectedSocketMap != null)
            return selectedSocketMap.ResolveLocalOffset(cue.SocketId, cue.FallbackLeftOffset, previewFacingLeft);

        Vector3 offset = cue.FallbackLeftOffset;
        if (!previewFacingLeft)
            offset.x = -offset.x;
        return offset;
    }

    private GameObject ResolveVfxPrefab(DemonKingPatternPreviewCue cue)
    {
        if (cue == null)
            return null;

        if (cue.VfxPrefabReference != null)
            return cue.VfxPrefabReference;

        GameObject prefab = ResolveVfxPrefab(cue.VfxPrefabName);
        if (prefab != null)
            return prefab;

        if (!string.IsNullOrWhiteSpace(cue.VfxResourcePath))
            prefab = Resources.Load<GameObject>(cue.VfxResourcePath);

        if (prefab == null && !string.IsNullOrWhiteSpace(cue.VfxPrefabName))
            prefab = Resources.Load<GameObject>($"DemonKing/Vfx/{cue.VfxPrefabName}");

        if (prefab == null && !string.IsNullOrWhiteSpace(cue.VfxPrefabName))
            prefab = Resources.Load<GameObject>($"DemonKing/{cue.VfxPrefabName}");

        return prefab;
    }

    private void ConfigureSpecialPreviewVfx(GameObject vfx, DemonKingPatternPreviewCue cue)
    {
        if (vfx == null || cue == null)
            return;

        DemonKingEgoLaserVfx laser = vfx.GetComponentInChildren<DemonKingEgoLaserVfx>(true);
        if (laser == null)
            return;

        Vector3 rotatedDirection = Quaternion.Euler(0f, 0f, cue.VfxRotationDeg)
            * (previewFacingLeft ? Vector3.left : Vector3.right);
        Vector2 direction = rotatedDirection;
        float length = cue.Shape != null && cue.Shape.Size.x > 0.01f ? cue.Shape.Size.x : 6f;
        float width = cue.Shape != null && cue.Shape.Size.y > 0.01f ? cue.Shape.Size.y : 0.75f;
        laser.Play(vfx.transform.position, direction, length, width, cue.DurationSeconds);
    }

    private void SimulatePreviewObject(GameObject root, float localTime)
    {
        if (root == null)
            return;

        Animator[] animators = root.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
                continue;

            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            string stateName = ResolveDefaultStateName(animator.runtimeAnimatorController);
            if (!string.IsNullOrEmpty(stateName))
                animator.Play(Animator.StringToHash(stateName), 0, 0f);
            animator.Update(0f);
            if (localTime > 0f)
                animator.Update(localTime);
        }

        ParticleSystem[] particleSystems = root.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            ParticleSystem particleSystem = particleSystems[i];
            if (particleSystem != null)
                particleSystem.Simulate(Mathf.Max(0f, localTime), withChildren: true, restart: true);
        }

        TopDownDebrisBounceEmitter2D[] debrisEmitters = root.GetComponentsInChildren<TopDownDebrisBounceEmitter2D>(true);
        for (int i = 0; i < debrisEmitters.Length; i++)
        {
            TopDownDebrisBounceEmitter2D emitter = debrisEmitters[i];
            if (emitter == null)
                continue;

            emitter.RestartEditorPreview();
            if (localTime > 0f)
                emitter.StepEditorPreview(localTime);
        }
    }

    private bool TryCreateCurrentPatternDefinition(out DemonKingPatternPreviewDefinition definition)
    {
        definition = null;
        if (selectedAbilityLogicAsset == null)
            return false;

        SerializedObject serializedAsset = new(selectedAbilityLogicAsset);
        serializedAsset.Update();
        definition = CreatePatternPreviewDefinition(serializedAsset);
        return definition != null && definition.Phases.Count > 0;
    }

    private void ApplyPatternPreviewPhase(DemonKingPatternPreviewPhase phase, bool restartPreview)
    {
        if (phase == null)
            return;

        if (TryCreateCurrentPatternDefinition(out DemonKingPatternPreviewDefinition definition))
        {
            int phaseIndex = definition.Phases.IndexOf(phase);
            if (phaseIndex < 0)
                phaseIndex = definition.ResolvePhaseIndex(phase.StartSeconds);

            patternSelectedPhaseIndex = Mathf.Clamp(phaseIndex, 0, definition.Phases.Count - 1);
            patternPhasePreviewTime = Mathf.Clamp(patternPhasePreviewTime, 0f, Mathf.Max(0.01f, phase.DurationSeconds));
            patternTimelineTime = phase.StartSeconds + patternPhasePreviewTime;
            if (restartPreview)
                patternPreviewNeedsRebuild = true;
            ApplyPatternTimelineTime(definition, restartOnPhaseChange: restartPreview);
            return;
        }

        previewSubject = PreviewSubject.Composite;
        compositeShowBody = !string.IsNullOrEmpty(phase.BodyClipName);
        compositeShowVfx = !string.IsNullOrEmpty(phase.VfxPrefabName);
        compositeShowSockets = true;
        compositeShowEgoSword = true;
        activePatternPreviewShape = patternShowWarningShape ? phase.Shape : null;
        activePatternPreviewPhase = phase;
        patternPreviewBodyFrameIndex = phase.BodyFrameIndex;

        AnimationClip bodyClip = ResolveDarkLordClip(phase.BodyClipName);
        if (bodyClip != null)
        {
            selectedAnimationClip = bodyClip;
            LoadClipRows(selectedAnimationClip);
        }
        else if (!string.IsNullOrEmpty(phase.BodyClipName))
        {
            compositeShowBody = false;
        }

        GameObject vfxPrefab = ResolveVfxPrefab(phase.VfxPrefabName);
        if (vfxPrefab != null)
        {
            selectedVfxPrefab = vfxPrefab;
            LoadTimedHitFramesFromPrefab();
        }
        else if (!string.IsNullOrEmpty(phase.VfxPrefabName))
        {
            compositeShowVfx = false;
        }

        if (phase.HasSocket)
        {
            compositeVfxSocket = phase.SocketId;
            compositeFallbackLeftOffset = phase.FallbackLeftOffset;
        }

        compositeVfxPreviewScale = phase.VfxScale;
        compositeVfxRotationDeg = phase.VfxRotationDeg;

        if (restartPreview)
            RestartPreview();

        previewTime = ResolvePatternPhaseClipTime(phase);
        if (restartPreview && previewTime > 0f)
            StepPreviewInstance(previewTime);
        ApplyBodyFramePreview();
        RenderPreview();
    }

    private float ResolvePatternPhaseClipTime(DemonKingPatternPreviewPhase phase)
    {
        if (phase == null)
            return 0f;

        if (patternPreviewBodyFrameIndex >= 0 && selectedAnimationClip != null)
            return ResolvePatternBodySampleTime(selectedAnimationClip);

        return Mathf.Clamp(patternPhasePreviewTime, 0f, Mathf.Max(0.01f, phase.DurationSeconds));
    }

    private float ResolvePatternBodySampleTime(AnimationClip clip)
    {
        if (clip == null)
            return 0f;

        if (patternPreviewBodyFrameIndex == DemonKingPatternPreviewPhase.LastBodyFrameIndex)
            return Mathf.Max(0f, clip.length);

        return patternPreviewBodyFrameIndex / Mathf.Max(0.01f, clip.frameRate);
    }

    private AnimationClip ResolveDarkLordClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;

        return darkLordClips.FirstOrDefault(clip => clip != null && clip.name == clipName)
            ?? vfxClips.FirstOrDefault(clip => clip != null && clip.name == clipName);
    }

    private GameObject ResolveVfxPrefab(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName))
            return null;

        return vfxPrefabs.FirstOrDefault(prefab => prefab != null && prefab.name == prefabName);
    }
}
