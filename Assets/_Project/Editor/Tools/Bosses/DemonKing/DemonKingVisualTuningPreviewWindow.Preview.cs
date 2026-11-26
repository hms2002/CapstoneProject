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
    private void TickPreview()
    {
        TickRuntimePatternExecution();

        double now = EditorApplication.timeSinceStartup;
        float deltaTime = lastEditorTime > 0d ? Mathf.Min((float)(now - lastEditorTime), 0.05f) : 0f;
        lastEditorTime = now;

        if (previewPlaying)
        {
            if (TryCreateCurrentPatternDefinition(out DemonKingPatternPreviewDefinition definition))
            {
                patternTimelineTime += deltaTime * Mathf.Max(0.01f, previewSpeed);
                float length = Mathf.Max(0.01f, definition.TotalDuration);
                if (patternTimelineTime > length)
                {
                    if (loopPreview)
                    {
                        patternTimelineTime %= length;
                        patternAppliedPhaseIndex = -1;
                    }
                    else
                    {
                        patternTimelineTime = length;
                    }
                }

                ApplyPatternTimelineTime(definition, restartOnPhaseChange: true);
            }
            else
            {
                previewTime += deltaTime * Mathf.Max(0.01f, previewSpeed);
                float length = ResolvePreviewLength();
                if (length > 0.01f && previewTime > length)
                {
                    if (loopPreview)
                        previewTime %= length;
                    else
                        previewTime = length;
                }

                StepPreviewInstance(deltaTime * Mathf.Max(0.01f, previewSpeed));
                ApplyBodyFramePreview();
            }
        }

        RenderPreview();
        Repaint();
    }

    private void RestartPreview()
    {
        if (previewSubject == PreviewSubject.Composite
            && TryCreateCurrentPatternDefinition(out DemonKingPatternPreviewDefinition patternDefinition))
        {
            patternPreviewNeedsRebuild = true;
            ApplyPatternTimelineTime(patternDefinition, restartOnPhaseChange: true);
            return;
        }

        DestroyPreviewInstance();
        EnsurePreviewCamera();
        lastEditorTime = EditorApplication.timeSinceStartup;
        previewTime = 0f;

        switch (previewSubject)
        {
            case PreviewSubject.Composite:
                CreateCompositePreviewInstance();
                break;
            case PreviewSubject.VfxPrefab:
                CreateVfxPreviewInstance();
                break;
            case PreviewSubject.BodyClip:
            case PreviewSubject.EgoSwordOffsets:
            case PreviewSubject.SocketMap:
                CreateBodyPreviewInstance();
                break;
        }

        ApplyBodyFramePreview();
        RenderPreview();
    }

    private void CreateBodyPreviewInstance()
    {
        EnsurePreviewRoot();
        previewInstance = CreateBodyPreviewObject("DemonKing_BodyClipPreview");
    }

    private GameObject CreateBodyPreviewObject(string objectName)
    {
        GameObject body = new(objectName)
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        body.transform.SetParent(previewRoot.transform, false);
        body.transform.localPosition = Vector3.zero;
        bodyPreviewRenderer = body.AddComponent<SpriteRenderer>();
        bodyPreviewRenderer.sortingOrder = 1;
        return body;
    }

    private void CreateVfxPreviewInstance()
    {
        EnsurePreviewRoot();
        if (selectedVfxPrefab == null)
            return;

        previewInstance = CreateVfxPreviewObject(Vector3.zero, Vector3.one, 0f);
    }

    private void CreateCompositePreviewInstance()
    {
        EnsurePreviewRoot();

        GameObject body = null;
        if (compositeShowBody)
            body = CreateBodyPreviewObject("DemonKing_CompositeBodyPreview");

        GameObject vfx = null;
        if (compositeShowVfx && selectedVfxPrefab != null)
        {
            Vector3 localOffset = ResolveCompositeVfxLocalOffset();
            vfx = CreateVfxPreviewObject(localOffset, compositeVfxPreviewScale, compositeVfxRotationDeg);
        }

        GameObject sword = null;
        if (compositeShowEgoSword && selectedEgoSword != null)
            sword = CreateEgoSwordSpritePreviewObject();

        previewInstance = body != null ? body : vfx != null ? vfx : sword;
    }

    private GameObject CreateEgoSwordSpritePreviewObject()
    {
        SpriteRenderer sourceRenderer = selectedEgoSword != null
            ? selectedEgoSword.GetComponentInChildren<SpriteRenderer>(true)
            : null;
        if (sourceRenderer == null || sourceRenderer.sprite == null)
            return null;

        GameObject sword = new("EgoSword_SpritePreview")
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        sword.transform.SetParent(previewRoot.transform, false);
        sword.transform.localPosition = ResolveEgoSwordPreviewLocalOffset();
        sword.transform.localRotation = Quaternion.identity;
        sword.transform.localScale = sourceRenderer.transform.localScale;
        egoSwordPreviewRenderer = sword.AddComponent<SpriteRenderer>();
        egoSwordPreviewRenderer.sprite = sourceRenderer.sprite;
        egoSwordPreviewRenderer.flipX = sourceRenderer.flipX;
        egoSwordPreviewRenderer.flipY = sourceRenderer.flipY;
        egoSwordPreviewRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
        egoSwordPreviewRenderer.sortingOrder = Mathf.Max(2, sourceRenderer.sortingOrder);
        egoSwordPreviewRenderer.color = sourceRenderer.color;
        return sword;
    }

    private GameObject CreateEgoSwordCuePreviewObject(DemonKingPatternPreviewCue cue, float localTime)
    {
        if (cue == null)
            return null;

        EgoSwordPreviewPose pose = ResolveEgoSwordPreviewPose(cue, localTime);
        GameObject sword = CreateEgoSwordSpritePreviewObject();
        if (sword != null)
        {
            sword.transform.localPosition = pose.LocalPosition;
            sword.transform.localRotation = Quaternion.Euler(0f, 0f, pose.RotationDeg);
        }

        if (pose.ShowSpin)
        {
            GameObject spinPrefab = ResolveVfxPrefab("SwordSpin4FrameVfx");
            if (spinPrefab != null)
            {
                GameObject spin = CreateVfxPreviewObject(
                    spinPrefab,
                    pose.LocalPosition,
                    Vector3.one,
                    0f,
                    startPlaybackComponents: false);
                SimulatePreviewObject(spin, localTime);
                activeEgoSwordSpinPreviewTransform = spin != null ? spin.transform : null;
            }
        }

        return sword;
    }

    private void UpdateEgoSwordCuePreviewPose()
    {
        if (activeEgoSwordPreviewCue == null)
            return;

        float localTime = activeEgoSwordPreviewCue.ResolveLocalTime(patternTimelineTime);
        EgoSwordPreviewPose pose = ResolveEgoSwordPreviewPose(activeEgoSwordPreviewCue, localTime);
        if (egoSwordPreviewRenderer != null)
        {
            Transform swordTransform = egoSwordPreviewRenderer.transform;
            swordTransform.localPosition = pose.LocalPosition;
            swordTransform.localRotation = Quaternion.Euler(0f, 0f, pose.RotationDeg);
        }

        if (activeEgoSwordSpinPreviewTransform != null)
        {
            activeEgoSwordSpinPreviewTransform.localPosition = pose.LocalPosition;
            activeEgoSwordSpinPreviewTransform.localRotation = Quaternion.identity;
        }
    }

    private EgoSwordPreviewPose ResolveEgoSwordPreviewPose(DemonKingPatternPreviewCue cue, float localTime)
    {
        if (cue == null)
            return EgoSwordPreviewPose.Hidden;

        float duration = Mathf.Max(0.01f, cue.DurationSeconds);
        float t = Mathf.Clamp01(localTime / duration);
        Vector3 held = ReadEgoSwordVector3("heldOffset", new Vector3(0.85f, 0.1f, 0f));
        Vector3 throwOrigin = ReadEgoSwordVector3("throwOriginLocalOffset", held);
        Vector3 recallTarget = ReadEgoSwordVector3("recallTargetLocalOffset", held);
        float flyingRotation = ReadEgoSwordFloat("flyingRotationDegreesPerSecond", 720f);
        float throwRotation = ReadEgoSwordFloat("throwInitialRotation", 0f);
        float recallRotation = ReadEgoSwordFloat("recallInitialRotation", 0f);
        float recallLiftHeight = ReadEgoSwordFloat("recallLiftHeight", 2.2f);
        float recallLiftSeconds = ReadEgoSwordFloat("recallLiftSeconds", 0.16f);
        float recallLiftHoldSeconds = ReadEgoSwordFloat("recallLiftHoldSeconds", 0.18f);
        float recallReturnMinimumSeconds = ReadEgoSwordFloat("recallReturnMinimumSeconds", 0.35f);
        float hoverHeight = ReadEgoSwordFloat("verticalHoverHeight", 2.2f);
        float liftSeconds = ReadEgoSwordFloat("verticalStrikeLiftSeconds", 0.1f);
        float liftHeight = ReadEgoSwordFloat("verticalStrikeLiftHeight", 0.45f);
        float dropSeconds = ReadEgoSwordFloat("verticalStrikeDropSeconds", 0.16f);

        Vector3 droppedPoint = new(-1.8f, -0.1f, -0.04f);
        if (!previewFacingLeft)
        {
            held.x = -held.x;
            throwOrigin.x = -throwOrigin.x;
            recallTarget.x = -recallTarget.x;
            droppedPoint.x = -droppedPoint.x;
        }

        return cue.EgoSwordMode switch
        {
            DemonKingEgoSwordPreviewMode.ThrowSpin => new EgoSwordPreviewPose(
                Vector3.Lerp(throwOrigin, droppedPoint, t),
                throwRotation + flyingRotation * localTime,
                showSpin: true),
            DemonKingEgoSwordPreviewMode.RecallSpin => ResolveRecallSpinPose(
                localTime,
                duration,
                droppedPoint,
                recallTarget,
                recallLiftHeight,
                recallLiftSeconds,
                recallLiftHoldSeconds,
                recallReturnMinimumSeconds,
                recallRotation,
                flyingRotation),
            DemonKingEgoSwordPreviewMode.VerticalTrack => new EgoSwordPreviewPose(
                Vector3.Lerp(droppedPoint, new Vector3(0f, hoverHeight, -0.04f), Mathf.SmoothStep(0f, 1f, t)),
                flyingRotation * localTime,
                showSpin: false),
            DemonKingEgoSwordPreviewMode.VerticalCommit => ResolveVerticalStrikeCommitPose(
                localTime,
                liftSeconds,
                liftHeight,
                dropSeconds,
                hoverHeight,
                flyingRotation),
            DemonKingEgoSwordPreviewMode.CrossLaserWarning => new EgoSwordPreviewPose(Vector3.zero, 0f, showSpin: false),
            DemonKingEgoSwordPreviewMode.CrossLaserFire => new EgoSwordPreviewPose(Vector3.zero, 0f, showSpin: false),
            DemonKingEgoSwordPreviewMode.Fixed => new EgoSwordPreviewPose(droppedPoint, 0f, showSpin: false),
            _ => new EgoSwordPreviewPose(held, 0f, showSpin: false)
        };
    }

    private static EgoSwordPreviewPose ResolveVerticalStrikeCommitPose(
        float localTime,
        float liftSeconds,
        float liftHeight,
        float dropSeconds,
        float hoverHeight,
        float flyingRotationDegreesPerSecond)
    {
        Vector3 hover = new(0f, hoverHeight, -0.04f);
        Vector3 apex = hover + Vector3.up * Mathf.Max(0f, liftHeight);
        Vector3 ground = new(0f, 0f, -0.04f);
        if (liftHeight > 0f && liftSeconds > 0f && localTime < liftSeconds)
        {
            float liftT = Mathf.Clamp01(localTime / Mathf.Max(0.01f, liftSeconds));
            return new EgoSwordPreviewPose(
                Vector3.Lerp(hover, apex, Mathf.SmoothStep(0f, 1f, liftT)),
                flyingRotationDegreesPerSecond * localTime,
                showSpin: false);
        }

        float dropT = Mathf.Clamp01((localTime - Mathf.Max(0f, liftSeconds)) / Mathf.Max(0.01f, dropSeconds));
        return new EgoSwordPreviewPose(
            Vector3.Lerp(apex, ground, dropT * dropT),
            flyingRotationDegreesPerSecond * localTime,
            showSpin: false);
    }

    private static EgoSwordPreviewPose ResolveRecallSpinPose(
        float localTime,
        float duration,
        Vector3 droppedPoint,
        Vector3 recallTarget,
        float liftHeight,
        float liftSeconds,
        float liftHoldSeconds,
        float returnMinimumSeconds,
        float recallInitialRotation,
        float flyingRotationDegreesPerSecond)
    {
        Vector3 liftedPoint = droppedPoint + Vector3.up * Mathf.Max(0f, liftHeight);
        float safeLiftSeconds = Mathf.Max(0f, liftSeconds);
        if (safeLiftSeconds > 0.001f && localTime < safeLiftSeconds)
        {
            float liftT = Mathf.Clamp01(localTime / safeLiftSeconds);
            float easedLiftT = 1f - Mathf.Pow(1f - liftT, 3f);
            return new EgoSwordPreviewPose(
                Vector3.Lerp(droppedPoint, liftedPoint, easedLiftT),
                recallInitialRotation,
                showSpin: false);
        }

        float safeLiftHoldSeconds = Mathf.Max(0f, liftHoldSeconds);
        if (localTime < safeLiftSeconds + safeLiftHoldSeconds)
        {
            return new EgoSwordPreviewPose(
                liftedPoint,
                recallInitialRotation,
                showSpin: false);
        }

        float returnStartTime = safeLiftSeconds + safeLiftHoldSeconds;
        float returnSeconds = Mathf.Max(0.01f, Mathf.Max(returnMinimumSeconds, duration - returnStartTime));
        float returnT = Mathf.Clamp01((localTime - returnStartTime) / returnSeconds);
        return new EgoSwordPreviewPose(
            Vector3.Lerp(liftedPoint, recallTarget, returnT),
            recallInitialRotation + flyingRotationDegreesPerSecond * Mathf.Max(0f, localTime - returnStartTime),
            showSpin: true);
    }

    private Vector3 ReadEgoSwordVector3(string propertyName, Vector3 fallback)
    {
        if (selectedEgoSword == null)
            return fallback;

        SerializedObject serializedSword = new(selectedEgoSword);
        SerializedProperty property = serializedSword.FindProperty(propertyName);
        if (property == null)
            return fallback;

        if (property.propertyType == SerializedPropertyType.Vector3)
            return property.vector3Value;
        if (property.propertyType == SerializedPropertyType.Vector2)
            return property.vector2Value;
        return fallback;
    }

    private float ReadEgoSwordFloat(string propertyName, float fallback)
    {
        if (selectedEgoSword == null)
            return fallback;

        SerializedObject serializedSword = new(selectedEgoSword);
        SerializedProperty property = serializedSword.FindProperty(propertyName);
        return property != null && property.propertyType == SerializedPropertyType.Float
            ? property.floatValue
            : fallback;
    }

    private GameObject CreateVfxPreviewObject(Vector3 localPosition, Vector3 localScaleMultiplier, float localRotationDeg)
    {
        return CreateVfxPreviewObject(
            selectedVfxPrefab,
            localPosition,
            localScaleMultiplier,
            localRotationDeg,
            startPlaybackComponents: true);
    }

    private GameObject CreateVfxPreviewObject(
        GameObject prefab,
        Vector3 localPosition,
        Vector3 localScaleMultiplier,
        float localRotationDeg,
        bool startPlaybackComponents)
    {
        if (prefab == null)
            return null;

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);
        if (instance == null)
            return null;

        instance.name = $"{prefab.name}_Preview";
        instance.transform.SetParent(previewRoot.transform, false);
        instance.transform.localPosition = localPosition;
        instance.transform.localRotation = Quaternion.Euler(0f, 0f, localRotationDeg);
        instance.transform.localScale = Vector3.Scale(instance.transform.localScale, localScaleMultiplier);
        SetHideFlagsRecursive(instance.transform, HideFlags.HideAndDontSave);
        instance.SetActive(true);

        if (startPlaybackComponents)
        {
            CachePreviewPlaybackComponents();
            StartPreviewPlaybackComponents();
        }

        return instance;
    }

    private void CachePreviewPlaybackComponents()
    {
        if (previewRoot == null)
            return;

        previewAnimators = previewRoot.GetComponentsInChildren<Animator>(true);
        previewParticleSystems = previewRoot.GetComponentsInChildren<ParticleSystem>(true);
        previewDebrisEmitters = previewRoot.GetComponentsInChildren<TopDownDebrisBounceEmitter2D>(true);
    }

    private void StartPreviewPlaybackComponents()
    {
        for (int i = 0; i < previewAnimators.Length; i++)
        {
            Animator animator = previewAnimators[i];
            if (animator == null)
                continue;

            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            string stateName = ResolveDefaultStateName(animator.runtimeAnimatorController);
            if (!string.IsNullOrEmpty(stateName))
            {
                animator.Play(Animator.StringToHash(stateName), 0, 0f);
                animator.Update(0f);
            }
        }

        for (int i = 0; i < previewDebrisEmitters.Length; i++)
            previewDebrisEmitters[i]?.RestartEditorPreview();
    }

    private Vector3 ResolveCompositeVfxLocalOffset()
    {
        if (selectedSocketMap != null)
            return selectedSocketMap.ResolveLocalOffset(compositeVfxSocket, compositeFallbackLeftOffset, previewFacingLeft);

        Vector3 offset = compositeFallbackLeftOffset;
        if (!previewFacingLeft)
            offset.x = -offset.x;

        return offset;
    }

    private Vector3 ResolveEgoSwordPreviewLocalOffset()
    {
        if (selectedEgoSword == null)
            return Vector3.zero;

        string propertyName = "heldOffset";
        if (activePatternPreviewPhase != null)
        {
            string name = activePatternPreviewPhase.Name;
            string category = activePatternPreviewPhase.Category;
            if (name.IndexOf("throw", StringComparison.OrdinalIgnoreCase) >= 0
                || category.IndexOf("throw", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("release", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                propertyName = "throwOriginLocalOffset";
            }
            else if (name.IndexOf("recall", StringComparison.OrdinalIgnoreCase) >= 0
                     || category.IndexOf("recall", StringComparison.OrdinalIgnoreCase) >= 0
                     || name.IndexOf("recover", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                propertyName = "recallTargetLocalOffset";
            }
        }

        SerializedObject sword = new(selectedEgoSword);
        SerializedProperty property = sword.FindProperty(propertyName);
        Vector3 offset = Vector3.zero;
        if (property != null)
        {
            if (property.propertyType == SerializedPropertyType.Vector3)
                offset = property.vector3Value;
            else if (property.propertyType == SerializedPropertyType.Vector2)
                offset = property.vector2Value;
        }
        if (!previewFacingLeft)
            offset.x = -offset.x;
        offset.z = -0.04f;
        return offset;
    }

    private void StepPreviewInstance(float deltaTime)
    {
        if (previewInstance == null)
            return;

        for (int i = 0; i < previewAnimators.Length; i++)
        {
            Animator animator = previewAnimators[i];
            if (animator != null && animator.enabled)
                animator.Update(deltaTime);
        }

        for (int i = 0; i < previewParticleSystems.Length; i++)
        {
            ParticleSystem particleSystem = previewParticleSystems[i];
            if (particleSystem != null)
                particleSystem.Simulate(deltaTime, withChildren: true, restart: false);
        }

        for (int i = 0; i < previewDebrisEmitters.Length; i++)
            previewDebrisEmitters[i]?.StepEditorPreview(deltaTime);
    }

    private void ApplyBodyFramePreview()
    {
        if (bodyPreviewRenderer == null)
            return;

        AnimationClip clip = selectedAnimationClip;
        float bodySampleTime = previewTime;
        if (previewSubject == PreviewSubject.Composite && activeBodyPreviewCue != null)
        {
            clip = ResolveDarkLordClip(activeBodyPreviewCue.BodyClipName);
            bodySampleTime = activeBodyPreviewCue.ResolveBodySampleTime(
                clip,
                patternTimelineTime,
                fallbackPhaseTime: patternPhasePreviewTime);
        }
        else if (previewSubject == PreviewSubject.Composite && patternPreviewBodyFrameIndex >= 0 && clip != null)
        {
            bodySampleTime = ResolvePatternBodySampleTime(clip);
        }

        Sprite sprite = ResolveSpriteAtTime(clip, bodySampleTime);
        if (sprite == null && clipRows.Count > 0)
            sprite = clipRows[0].Sprite;

        bodyPreviewRenderer.sprite = sprite;
        bodyPreviewRenderer.flipX = !previewFacingLeft;
    }

    private void DrawPreviewOverlays(Rect previewRect)
    {
        if (previewCamera == null || previewRect.width <= 0f || previewRect.height <= 0f)
            return;

        DrawCenterMarker(previewRect);
        if (previewSubject == PreviewSubject.VfxPrefab
            || (previewSubject == PreviewSubject.Composite && compositeShowVfx))
            DrawHitWindowOverlay(previewRect);
        if (previewSubject == PreviewSubject.EgoSwordOffsets
            || (previewSubject == PreviewSubject.Composite && compositeShowEgoSword))
            DrawEgoSwordOverlay(previewRect);
        if (previewSubject == PreviewSubject.SocketMap
            || (previewSubject == PreviewSubject.Composite && compositeShowSockets))
            DrawSocketOverlay(previewRect);
        if (previewSubject == PreviewSubject.Composite && compositeShowVfx)
            DrawCompositeVfxSocketOverlay(previewRect);
        if (previewSubject == PreviewSubject.Composite && patternShowWarningShape)
        {
            if (activePatternPreviewShapes.Count > 0)
            {
                for (int i = 0; i < activePatternPreviewShapes.Count; i++)
                    DrawPatternPreviewShapeOverlay(previewRect, activePatternPreviewShapes[i]);
            }
            else if (activePatternPreviewShape != null)
            {
                DrawPatternPreviewShapeOverlay(previewRect, activePatternPreviewShape);
            }
        }
    }

    private void DrawCenterMarker(Rect previewRect)
    {
        DrawMarker(previewRect, PreviewOrigin, BodyMarkerColor, "Body");
    }

    private void DrawHitWindowOverlay(Rect previewRect)
    {
        AnimationClip clip = ResolveSelectedVfxReferenceClip();
        if (clip == null || clip.frameRate <= 0f)
            return;

        float enableTime = stagedEnableHitFrame / clip.frameRate;
        float disableTime = stagedDisableHitFrame / clip.frameRate;
        if (previewTime < enableTime || previewTime > disableTime)
            return;

        Vector3 centerWorld = PreviewOrigin;
        if (previewSubject == PreviewSubject.Composite)
            centerWorld += ResolveCompositeVfxLocalOffset();

        Vector2 center = WorldToPreviewGui(centerWorld, previewRect);
        Handles.color = HitWindowColor;
        Handles.DrawWireDisc(center, Vector3.forward, MarkerRadius * 2.1f);
        Handles.Label(center + new Vector2(8f, -22f), "Hit Window");
    }

    private void DrawEgoSwordOverlay(Rect previewRect)
    {
        if (selectedEgoSword == null)
            return;

        SerializedObject sword = new(selectedEgoSword);
        DrawVectorMarker(sword, "heldOffset", previewRect, HeldMarkerColor, "Held");
        DrawVectorMarker(sword, "throwOriginLocalOffset", previewRect, ThrowMarkerColor, "Throw");
        DrawVectorMarker(sword, "recallTargetLocalOffset", previewRect, RecallMarkerColor, "Recall");
    }

    private void DrawSocketOverlay(Rect previewRect)
    {
        if (selectedSocketMap == null)
            return;

        SerializedObject socketMap = new(selectedSocketMap);
        SerializedProperty sockets = socketMap.FindProperty("sockets");
        if (sockets == null || !sockets.isArray)
            return;

        for (int i = 0; i < sockets.arraySize; i++)
        {
            SerializedProperty entry = sockets.GetArrayElementAtIndex(i);
            if (entry == null)
                continue;

            SerializedProperty enabledProperty = entry.FindPropertyRelative("enabled");
            if (enabledProperty != null && !enabledProperty.boolValue)
                continue;

            SerializedProperty idProperty = entry.FindPropertyRelative("id");
            SerializedProperty offsetProperty = entry.FindPropertyRelative("leftFacingLocalOffset");
            SerializedProperty colorProperty = entry.FindPropertyRelative("gizmoColor");
            if (offsetProperty == null)
                continue;

            Vector2 offset = offsetProperty.vector2Value;
            if (!previewFacingLeft)
                offset.x = -offset.x;

            Color color = colorProperty != null ? colorProperty.colorValue : Color.white;
            string label = idProperty != null ? idProperty.enumDisplayNames[idProperty.enumValueIndex] : $"Socket {i}";
            DrawMarker(previewRect, PreviewOrigin + (Vector3)offset, color, label);
        }
    }

    private void DrawCompositeVfxSocketOverlay(Rect previewRect)
    {
        Vector3 offset = ResolveCompositeVfxLocalOffset();
        DrawMarker(previewRect, PreviewOrigin + offset, HitWindowColor, "Composite VFX");
    }

    private void DrawPatternPreviewShapeOverlay(Rect previewRect, DemonKingPatternPreviewShape shape)
    {
        if (shape == null || shape.Kind == DemonKingPatternPreviewShapeKind.None)
            return;

        Handles.color = shape.Color;
        switch (shape.Kind)
        {
            case DemonKingPatternPreviewShapeKind.Circle:
                DrawPatternCircle(previewRect, shape);
                break;
            case DemonKingPatternPreviewShapeKind.Rectangle:
                DrawPatternRectangle(previewRect, shape);
                break;
            case DemonKingPatternPreviewShapeKind.Sector:
                DrawPatternSector(previewRect, shape);
                break;
        }

        if (shape.HasPlayerAnchor)
            DrawMarker(previewRect, PreviewOrigin + (Vector3)shape.PlayerAnchorOffset, new Color(0.25f, 0.8f, 1f, 0.95f), "Player Anchor");
    }

    private void DrawPatternCircle(Rect previewRect, DemonKingPatternPreviewShape shape)
    {
        Vector3 center = PreviewOrigin + (Vector3)shape.CenterOffset;
        Vector2 radii = shape.Size.sqrMagnitude > 0.0001f
            ? shape.Size * 0.5f
            : Vector2.one * shape.Radius;
        List<Vector3> points = new();
        for (int i = 0; i <= 48; i++)
        {
            float angle = i / 48f * Mathf.PI * 2f;
            Vector3 world = center + new Vector3(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y, 0f);
            points.Add(WorldToPreviewGui(world, previewRect));
        }

        Handles.DrawAAPolyLine(2f, points.ToArray());
        Handles.Label(WorldToPreviewGui(center, previewRect) + new Vector2(8f, -36f), shape.Label);
    }

    private void DrawPatternRectangle(Rect previewRect, DemonKingPatternPreviewShape shape)
    {
        Vector2 half = shape.Size * 0.5f;
        Quaternion rotation = Quaternion.Euler(0f, 0f, shape.RotationDeg);
        Vector3 center = PreviewOrigin + (Vector3)shape.CenterOffset;
        Vector3[] corners =
        {
            center + rotation * new Vector3(-half.x, -half.y, 0f),
            center + rotation * new Vector3(half.x, -half.y, 0f),
            center + rotation * new Vector3(half.x, half.y, 0f),
            center + rotation * new Vector3(-half.x, half.y, 0f)
        };

        Vector3[] guiCorners = corners
            .Select(corner => (Vector3)WorldToPreviewGui(corner, previewRect))
            .ToArray();
        Handles.DrawAAPolyLine(2f, guiCorners.Concat(new[] { guiCorners[0] }).ToArray());
        Handles.Label((Vector2)guiCorners[0] + new Vector2(8f, -18f), shape.Label);
    }

    private void DrawPatternSector(Rect previewRect, DemonKingPatternPreviewShape shape)
    {
        Vector3 origin = PreviewOrigin + (Vector3)shape.CenterOffset;
        List<Vector3> points = new()
        {
            WorldToPreviewGui(origin, previewRect)
        };
        float halfAngle = shape.AngleDeg * 0.5f;
        for (int i = 0; i <= 24; i++)
        {
            float t = i / 24f;
            float angle = shape.RotationDeg - halfAngle + shape.AngleDeg * t;
            Vector2 direction = new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            points.Add(WorldToPreviewGui(origin + (Vector3)(direction * shape.Radius), previewRect));
        }

        points.Add(WorldToPreviewGui(origin, previewRect));
        Handles.DrawAAPolyLine(2f, points.ToArray());
        Handles.Label((Vector2)points[0] + new Vector2(8f, -36f), shape.Label);
    }

    private void DrawVectorMarker(SerializedObject serializedObject, string propertyName, Rect previewRect, Color color, string label)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            return;

        Vector3 localOffset = property.vector3Value;
        if (!previewFacingLeft)
            localOffset.x = -localOffset.x;

        DrawMarker(previewRect, PreviewOrigin + localOffset, color, label);
    }

    private void DrawMarker(Rect previewRect, Vector3 world, Color color, string label)
    {
        Vector2 guiPosition = WorldToPreviewGui(world, previewRect);
        Handles.color = color;
        Handles.DrawSolidDisc(guiPosition, Vector3.forward, MarkerRadius);
        Handles.Label(guiPosition + new Vector2(7f, -18f), label);
    }

    private Vector2 WorldToPreviewGui(Vector3 world, Rect previewRect)
    {
        Vector3 viewport = previewCamera.WorldToViewportPoint(world);
        return new Vector2(
            previewRect.x + viewport.x * previewRect.width,
            previewRect.yMax - viewport.y * previewRect.height);
    }

    private void EnsurePreviewCamera()
    {
        if (previewCamera != null)
            return;

        GameObject cameraObject = new("DemonKingVisualTuningPreviewCamera")
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        previewCamera = cameraObject.AddComponent<Camera>();
        previewCamera.enabled = false;
        previewCamera.orthographic = true;
        previewCamera.nearClipPlane = 0.01f;
        previewCamera.farClipPlane = 40f;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = PreviewBackground;
        previewCamera.transform.position = PreviewOrigin + new Vector3(0f, 0f, PreviewDepth);
    }

    private void EnsurePreviewRoot()
    {
        if (previewRoot != null)
            return;

        previewRoot = new GameObject("DemonKingVisualTuningPreviewRoot")
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        previewRoot.transform.position = PreviewOrigin;
    }

    private void EnsurePreviewTexture(Rect previewRect)
    {
        int width = Mathf.Max(1, Mathf.RoundToInt(previewRect.width));
        int height = Mathf.Max(1, Mathf.RoundToInt(previewRect.height));
        if (previewTexture != null && previewTexture.width == width && previewTexture.height == height)
            return;

        ReleasePreviewTexture();
        previewTexture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32)
        {
            hideFlags = HideFlags.HideAndDontSave,
            antiAliasing = 1
        };
    }

    private void RenderPreview()
    {
        EnsurePreviewCamera();
        if (previewTexture == null)
            EnsurePreviewTexture(new Rect(0f, 0f, DefaultPreviewTextureSize, DefaultPreviewTextureSize));
        if (previewCamera == null || previewTexture == null)
            return;

        if (TryRenderLiveRuntimePreview())
            return;

        previewCamera.transform.position = PreviewOrigin + new Vector3(0f, 0f, PreviewDepth);
        previewCamera.transform.rotation = Quaternion.identity;
        previewCamera.orthographicSize = previewCameraSize;
        previewCamera.cullingMask = ~0;
        previewCamera.targetTexture = previewTexture;
        previewCamera.Render();
    }

    private bool TryRenderLiveRuntimePreview()
    {
        if (!TryResolveLiveRuntimePreviewFrame(
                out _,
                out _,
                out Vector3 center,
                out float cameraSize))
        {
            return false;
        }

        Camera gameCamera = Camera.main;
        previewCamera.transform.position = new Vector3(center.x, center.y, PreviewDepth);
        previewCamera.transform.rotation = Quaternion.identity;
        previewCamera.orthographic = true;
        previewCamera.orthographicSize = cameraSize;
        previewCamera.nearClipPlane = gameCamera != null ? gameCamera.nearClipPlane : 0.01f;
        previewCamera.farClipPlane = gameCamera != null ? Mathf.Max(gameCamera.farClipPlane, 40f) : 40f;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = PreviewBackground;
        previewCamera.cullingMask = runtimePatternLivePreviewUseGameCameraMask && gameCamera != null
            ? gameCamera.cullingMask
            : ~0;
        previewCamera.targetTexture = previewTexture;
        previewCamera.Render();

        return true;
    }

    private bool TryResolveLiveRuntimePreviewFrame(
        out DemonKingController demon,
        out Transform target,
        out Vector3 center,
        out float cameraSize)
    {
        demon = null;
        target = null;
        center = PreviewOrigin;
        cameraSize = runtimePatternLivePreviewCameraSize;

        if (!runtimePatternLivePreviewEnabled || !EditorApplication.isPlaying)
            return false;

        demon = ResolveRuntimePatternDemonKing();
        if (demon == null)
            return false;

        target = runtimePatternTarget != null && runtimePatternTarget.gameObject.activeInHierarchy
            ? runtimePatternTarget
            : null;
        if (target == null)
        {
            GameObject targetObject = ResolveRuntimePatternTarget(demon);
            target = targetObject != null ? targetObject.transform : null;
        }

        Vector3 demonPosition = demon.transform.position;
        center = demonPosition;
        cameraSize = Mathf.Max(0.1f, runtimePatternLivePreviewCameraSize);

        if (runtimePatternLivePreviewFrameTarget && target != null && target != demon.transform)
        {
            Vector3 targetPosition = target.position;
            center = (demonPosition + targetPosition) * 0.5f;
            Vector3 delta = targetPosition - demonPosition;
            float aspect = previewTexture != null && previewTexture.height > 0
                ? Mathf.Max(0.1f, previewTexture.width / (float)previewTexture.height)
                : 1f;
            float verticalSize = Mathf.Abs(delta.y) * 0.5f + runtimePatternLivePreviewPadding;
            float horizontalSize = Mathf.Abs(delta.x) * 0.5f / aspect + runtimePatternLivePreviewPadding;
            cameraSize = Mathf.Max(cameraSize, verticalSize, horizontalSize);
        }

        return true;
    }

    private bool IsLiveRuntimePreviewVisible()
    {
        return runtimePatternLivePreviewEnabled
            && EditorApplication.isPlaying
            && runtimePatternDemonKing != null
            && runtimePatternDemonKing.isActiveAndEnabled;
    }

    private void DrawLiveRuntimePreviewOverlay(Rect previewRect)
    {
        string demonName = runtimePatternDemonKing != null ? runtimePatternDemonKing.name : "(none)";
        string targetName = runtimePatternTarget != null ? runtimePatternTarget.name : "(none)";
        Rect overlayRect = new(previewRect.x + 8f, previewRect.y + 8f, 260f, 64f);
        GUI.Box(overlayRect, GUIContent.none, EditorStyles.helpBox);
        GUI.Label(
            new Rect(overlayRect.x + 8f, overlayRect.y + 5f, overlayRect.width - 16f, 18f),
            "Live Runtime Preview",
            EditorStyles.boldLabel);
        GUI.Label(
            new Rect(overlayRect.x + 8f, overlayRect.y + 25f, overlayRect.width - 16f, 18f),
            $"DemonKing: {demonName}");
        GUI.Label(
            new Rect(overlayRect.x + 8f, overlayRect.y + 39f, overlayRect.width - 16f, 18f),
            $"Target: {targetName}",
            EditorStyles.miniLabel);
    }

    private void DestroyPreviewInstance()
    {
        if (previewInstance != null)
        {
            Object.DestroyImmediate(previewInstance);
            previewInstance = null;
        }

        if (previewRoot != null)
        {
            Object.DestroyImmediate(previewRoot);
            previewRoot = null;
        }

        bodyPreviewRenderer = null;
        egoSwordPreviewRenderer = null;
        activeBodyPreviewCue = null;
        activeEgoSwordPreviewCue = null;
        activeEgoSwordSpinPreviewTransform = null;
        activePatternPreviewSignature = null;
        activePatternPreviewShapes.Clear();
        previewAnimators = Array.Empty<Animator>();
        previewParticleSystems = Array.Empty<ParticleSystem>();
        previewDebrisEmitters = Array.Empty<TopDownDebrisBounceEmitter2D>();
    }

    private void DestroyPreviewCamera()
    {
        if (previewCamera == null)
            return;

        GameObject cameraObject = previewCamera.gameObject;
        previewCamera.targetTexture = null;
        previewCamera = null;
        Object.DestroyImmediate(cameraObject);
    }

    private void ReleasePreviewTexture()
    {
        if (previewTexture == null)
            return;

        previewTexture.Release();
        Object.DestroyImmediate(previewTexture);
        previewTexture = null;
    }

    private static void SetHideFlagsRecursive(Transform root, HideFlags hideFlags)
    {
        if (root == null)
            return;

        root.gameObject.hideFlags = hideFlags;
        foreach (Transform child in root)
            SetHideFlagsRecursive(child, hideFlags);
    }
}
