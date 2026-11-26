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

internal enum DemonKingPatternPreviewCueKind
{
    Body,
    Vfx,
    EgoSword,
    Shape
}

internal enum DemonKingEgoSwordPreviewMode
{
    Held,
    ThrowSpin,
    RecallSpin,
    Fixed,
    VerticalTrack,
    VerticalCommit,
    CrossLaserWarning,
    CrossLaserFire
}

internal readonly struct EgoSwordPreviewPose
{
    public static EgoSwordPreviewPose Hidden => new(Vector3.zero, 0f, showSpin: false);

    public Vector3 LocalPosition { get; }
    public float RotationDeg { get; }
    public bool ShowSpin { get; }

    public EgoSwordPreviewPose(Vector3 localPosition, float rotationDeg, bool showSpin)
    {
        LocalPosition = localPosition;
        RotationDeg = rotationDeg;
        ShowSpin = showSpin;
    }
}

internal sealed class DemonKingPatternPreviewCue
{
    public DemonKingPatternPreviewCueKind Kind { get; private set; }
    public float StartSeconds { get; private set; }
    public float DurationSeconds { get; private set; }
    public float EndSeconds => StartSeconds + DurationSeconds;
    public string BodyClipName { get; private set; }
    public int BodyFrameIndex { get; private set; } = -1;
    public string VfxPrefabName { get; private set; }
    public GameObject VfxPrefabReference { get; private set; }
    public string VfxResourcePath { get; private set; }
    public bool HasSocket { get; private set; }
    public DemonKingVfxSocketId SocketId { get; private set; }
    public Vector2 FallbackLeftOffset { get; private set; }
    public Vector3 VfxScale { get; private set; } = Vector3.one;
    public float VfxRotationDeg { get; private set; }
    public DemonKingEgoSwordPreviewMode EgoSwordMode { get; private set; }
    public DemonKingPatternPreviewShape Shape { get; private set; }

    public string Signature =>
        $"{Kind}:{StartSeconds:0.###}:{DurationSeconds:0.###}:{BodyClipName}:{BodyFrameIndex}:{VfxPrefabName}:{VfxPrefabReference?.GetInstanceID()}:{VfxResourcePath}:{EgoSwordMode}:{Shape?.Label}";

    public bool IsActive(float timelineSeconds)
    {
        return timelineSeconds >= StartSeconds && timelineSeconds < EndSeconds;
    }

    public float ResolveLocalTime(float timelineSeconds)
    {
        return Mathf.Clamp(timelineSeconds - StartSeconds, 0f, Mathf.Max(0.01f, DurationSeconds));
    }

    public float ResolveBodySampleTime(AnimationClip clip, float timelineSeconds, float fallbackPhaseTime)
    {
        if (clip == null)
            return Mathf.Max(0f, fallbackPhaseTime);

        if (BodyFrameIndex == DemonKingPatternPreviewPhase.LastBodyFrameIndex)
            return Mathf.Max(0f, clip.length);

        if (BodyFrameIndex >= 0)
            return BodyFrameIndex / Mathf.Max(0.01f, clip.frameRate);

        float localTime = ResolveLocalTime(timelineSeconds);
        return Mathf.Clamp(localTime, 0f, Mathf.Max(0f, clip.length));
    }

    public static DemonKingPatternPreviewCue Body(DemonKingPatternPreviewPhase phase)
    {
        return new DemonKingPatternPreviewCue
        {
            Kind = DemonKingPatternPreviewCueKind.Body,
            StartSeconds = phase.StartSeconds,
            DurationSeconds = phase.DurationSeconds,
            BodyClipName = phase.BodyClipName,
            BodyFrameIndex = phase.BodyFrameIndex
        };
    }

    public static DemonKingPatternPreviewCue Vfx(DemonKingPatternPreviewPhase phase)
    {
        return new DemonKingPatternPreviewCue
        {
            Kind = DemonKingPatternPreviewCueKind.Vfx,
            StartSeconds = phase.StartSeconds,
            DurationSeconds = phase.DurationSeconds,
            VfxPrefabName = phase.VfxPrefabName,
            VfxPrefabReference = phase.VfxPrefabReference,
            HasSocket = phase.HasSocket,
            SocketId = phase.SocketId,
            FallbackLeftOffset = phase.FallbackLeftOffset,
            VfxScale = phase.VfxScale,
            VfxRotationDeg = phase.VfxRotationDeg
        };
    }

    public static DemonKingPatternPreviewCue Vfx(
        float startSeconds,
        float durationSeconds,
        string prefabName,
        string resourcePath,
        Vector2 fallbackLeftOffset,
        Vector3 scale,
        float rotationDeg,
        DemonKingPatternPreviewShape shape = null,
        GameObject prefabReference = null)
    {
        return new DemonKingPatternPreviewCue
        {
            Kind = DemonKingPatternPreviewCueKind.Vfx,
            StartSeconds = startSeconds,
            DurationSeconds = Mathf.Max(0.01f, durationSeconds),
            VfxPrefabName = prefabName,
            VfxPrefabReference = prefabReference,
            VfxResourcePath = resourcePath,
            FallbackLeftOffset = fallbackLeftOffset,
            VfxScale = scale == Vector3.zero ? Vector3.one : scale,
            VfxRotationDeg = rotationDeg,
            Shape = shape
        };
    }

    public static DemonKingPatternPreviewCue EgoSword(
        float startSeconds,
        float durationSeconds,
        DemonKingEgoSwordPreviewMode mode)
    {
        return new DemonKingPatternPreviewCue
        {
            Kind = DemonKingPatternPreviewCueKind.EgoSword,
            StartSeconds = startSeconds,
            DurationSeconds = Mathf.Max(0.01f, durationSeconds),
            EgoSwordMode = mode
        };
    }

    public static DemonKingPatternPreviewCue ShapeCue(DemonKingPatternPreviewPhase phase)
    {
        return new DemonKingPatternPreviewCue
        {
            Kind = DemonKingPatternPreviewCueKind.Shape,
            StartSeconds = phase.StartSeconds,
            DurationSeconds = phase.DurationSeconds,
            Shape = phase.Shape
        };
    }
}

internal static class DemonKingPatternPreviewPlaybackRunner
{
    public static List<DemonKingPatternPreviewCue> ResolveActiveCues(
        DemonKingPatternPreviewDefinition definition,
        float timelineSeconds)
    {
        return definition != null
            ? definition.ResolveActiveCues(timelineSeconds)
            : new List<DemonKingPatternPreviewCue>();
    }

    public static string BuildSignature(IReadOnlyList<DemonKingPatternPreviewCue> activeCues)
    {
        if (activeCues == null || activeCues.Count == 0)
            return "(empty)";

        return string.Join("|", activeCues.Select(cue => cue.Signature));
    }
}

internal enum DemonKingPatternPreviewShapeKind
{
    None,
    Circle,
    Rectangle,
    Sector
}

internal sealed class DemonKingPatternPreviewShape
{
    public DemonKingPatternPreviewShapeKind Kind { get; private set; }
    public string Label { get; private set; }
    public Vector2 CenterOffset { get; private set; }
    public Vector2 Size { get; private set; }
    public float Radius { get; private set; }
    public float AngleDeg { get; private set; }
    public float RotationDeg { get; private set; }
    public bool HasPlayerAnchor { get; private set; }
    public Vector2 PlayerAnchorOffset { get; private set; }
    public Color Color { get; private set; } = new(1f, 0.75f, 0.15f, 0.8f);

    public static DemonKingPatternPreviewShape Circle(string label, Vector2 centerOffset, float diameter)
    {
        float safeDiameter = Mathf.Max(0.1f, diameter);
        return new DemonKingPatternPreviewShape
        {
            Kind = DemonKingPatternPreviewShapeKind.Circle,
            Label = label,
            CenterOffset = centerOffset,
            Size = new Vector2(safeDiameter, safeDiameter * DemonKingCombatUtil.TopDownCircleWarningYScale),
            Radius = safeDiameter * 0.5f
        };
    }

    public static DemonKingPatternPreviewShape Rectangle(string label, Vector2 centerOffset, Vector2 size, float rotationDeg)
    {
        return new DemonKingPatternPreviewShape
        {
            Kind = DemonKingPatternPreviewShapeKind.Rectangle,
            Label = label,
            CenterOffset = centerOffset,
            Size = new Vector2(Mathf.Max(0.05f, size.x), Mathf.Max(0.05f, size.y)),
            RotationDeg = rotationDeg
        };
    }

    public static DemonKingPatternPreviewShape Sector(
        string label,
        Vector2 originOffset,
        float radius,
        float angleDeg,
        float rotationDeg)
    {
        return new DemonKingPatternPreviewShape
        {
            Kind = DemonKingPatternPreviewShapeKind.Sector,
            Label = label,
            CenterOffset = originOffset,
            Radius = Mathf.Max(0.05f, radius),
            AngleDeg = Mathf.Clamp(angleDeg, 1f, 360f),
            RotationDeg = rotationDeg
        };
    }

    public DemonKingPatternPreviewShape WithPlayerAnchor(Vector2 playerAnchorOffset)
    {
        HasPlayerAnchor = true;
        PlayerAnchorOffset = playerAnchorOffset;
        return this;
    }
}

internal sealed class DemonKingPatternPreviewFieldGroup
{
    public string Title { get; }
    public IReadOnlyList<string> PropertyNames { get; }

    public DemonKingPatternPreviewFieldGroup(string title, params string[] propertyNames)
    {
        Title = title;
        PropertyNames = propertyNames ?? Array.Empty<string>();
    }
}

internal enum DemonKingPatternPreviewMappingSource
{
    PatternAsset,
    EgoSwordActor
}

internal sealed class DemonKingPatternPreviewMappingRow
{
    public string Label { get; }
    public DemonKingPatternPreviewMappingSource Source { get; }
    public string BodyPropertyPath { get; }
    public string VfxPropertyPath { get; }
    public string ObjectVfxPropertyPath { get; }
    public string ResourcePathPropertyPath { get; }

    public DemonKingPatternPreviewMappingRow(
        string label,
        DemonKingPatternPreviewMappingSource source,
        string bodyPropertyPath = null,
        string vfxPropertyPath = null,
        string objectVfxPropertyPath = null,
        string resourcePathPropertyPath = null)
    {
        Label = label;
        Source = source;
        BodyPropertyPath = bodyPropertyPath;
        VfxPropertyPath = vfxPropertyPath;
        ObjectVfxPropertyPath = objectVfxPropertyPath;
        ResourcePathPropertyPath = resourcePathPropertyPath;
    }
}

internal sealed class DemonKingPatternPreviewPhase
{
    public const int LastBodyFrameIndex = int.MaxValue;

    public string Category { get; }
    public string Name { get; }
    public float StartSeconds { get; set; }
    public float DurationSeconds { get; }
    public float EndSeconds => StartSeconds + DurationSeconds;
    public float DefaultPreviewTime { get; private set; }
    public string BodyClipName { get; private set; }
    public string BodyPropertyPath { get; private set; }
    public bool HasEditableBodyCue => !string.IsNullOrWhiteSpace(BodyPropertyPath);
    public int BodyFrameIndex { get; private set; } = -1;
    public string VfxPrefabName { get; private set; }
    public GameObject VfxPrefabReference { get; private set; }
    public bool HasSocket { get; private set; }
    public DemonKingVfxSocketId SocketId { get; private set; }
    public Vector2 FallbackLeftOffset { get; private set; }
    public Vector3 VfxScale { get; private set; } = Vector3.one;
    public float VfxRotationDeg { get; private set; }
    public DemonKingPatternPreviewShape Shape { get; private set; }
    public string Policy { get; private set; } = "No additional preview policy.";
    public string Notes { get; private set; }

    public DemonKingPatternPreviewPhase(string category, string name, float durationSeconds)
    {
        Category = category;
        Name = name;
        DurationSeconds = Mathf.Max(0.01f, durationSeconds);
    }

    public DemonKingPatternPreviewPhase WithBody(string clipName, int frameIndex = -1, string bodyPropertyPath = null)
    {
        BodyClipName = clipName;
        BodyFrameIndex = frameIndex;
        BodyPropertyPath = bodyPropertyPath;
        return this;
    }

    public DemonKingPatternPreviewPhase WithVfx(
        string prefabName,
        DemonKingVfxSocketId socketId,
        Vector2 fallbackLeftOffset = default,
        float rotationDeg = 0f,
        Vector3 scale = default,
        GameObject prefabReference = null)
    {
        VfxPrefabName = prefabName;
        VfxPrefabReference = prefabReference;
        HasSocket = true;
        SocketId = socketId;
        FallbackLeftOffset = fallbackLeftOffset;
        VfxRotationDeg = rotationDeg;
        VfxScale = scale == Vector3.zero ? Vector3.one : scale;
        return this;
    }

    public DemonKingPatternPreviewPhase WithVfx(string prefabName)
    {
        VfxPrefabName = prefabName;
        return this;
    }

    public DemonKingPatternPreviewPhase WithVfx(GameObject prefabReference, string fallbackName)
    {
        VfxPrefabReference = prefabReference;
        VfxPrefabName = prefabReference != null ? prefabReference.name : fallbackName;
        return this;
    }

    public DemonKingPatternPreviewPhase WithShape(DemonKingPatternPreviewShape shape)
    {
        Shape = shape;
        return this;
    }

    public DemonKingPatternPreviewPhase WithPolicy(string policy)
    {
        Policy = policy;
        return this;
    }

    public DemonKingPatternPreviewPhase WithNotes(string notes)
    {
        Notes = notes;
        return this;
    }

    public DemonKingPatternPreviewPhase WithDefaultPreviewTime(float seconds)
    {
        DefaultPreviewTime = Mathf.Clamp(seconds, 0f, DurationSeconds);
        return this;
    }
}

internal sealed class DemonKingPatternPreviewDefinition
{
    private const float LeftRotationDeg = 180f;
    private static readonly Vector2 ForwardLineCenter = new(-2f, 0f);

    public string DisplayName { get; }
    public string Description { get; }
    public List<DemonKingPatternPreviewPhase> Phases { get; } = new();
    public List<DemonKingPatternPreviewCue> Cues { get; } = new();
    public List<DemonKingPatternPreviewFieldGroup> FieldGroups { get; } = new();
    public List<DemonKingPatternPreviewMappingRow> MappingRows { get; } = new();
    public HashSet<string> MappingPropertyPaths { get; } = new(StringComparer.Ordinal);
    public HashSet<string> LegacyNoRuntimeEffectProperties { get; } = new(StringComparer.Ordinal);
    public bool PrefersEgoSwordPreview { get; private set; }
    public float TotalDuration => Phases.Count == 0 ? 0f : Phases[Phases.Count - 1].EndSeconds;

    private DemonKingPatternPreviewDefinition(string displayName, string description)
    {
        DisplayName = displayName;
        Description = description;
    }

    public static DemonKingPatternPreviewDefinition Create(
        ScriptableObject asset,
        SerializedObject serializedObject,
        EgoSwordActor selectedEgoSword = null)
    {
        if (asset == null || serializedObject == null)
            return null;

        if (asset is AbilityLogic_DemonKingPierceCombo)
            return BuildPierceCombo(serializedObject);
        if (asset is AbilityLogic_DemonKingHeavySlash)
            return BuildHeavySlash(serializedObject);
        if (asset is AbilityLogic_DemonKingThrowEgoSword)
            return BuildThrowEgoSword(serializedObject, selectedEgoSword);
        if (asset is AbilityLogic_DemonKingHomingMagic)
            return BuildHomingMagic(serializedObject);
        if (asset is AbilityLogic_DemonKingBombardment)
            return BuildBombardment(serializedObject);
        if (asset is AbilityLogic_DemonKingExplosionJump)
            return BuildExplosionJump(serializedObject);
        if (asset is AbilityLogic_DemonKingRecallEgoSword)
            return BuildRecallEgoSword(serializedObject, selectedEgoSword);
        if (asset is AbilityLogic_DemonKingWallBounceRush)
            return BuildWallBounceRush(serializedObject);
        if (asset is AbilityLogic_DemonKingGroggyRecoverCounter)
            return BuildGroggyRecoverCounter(serializedObject);
        if (asset is AbilityLogic_DemonKingFinalDesperation)
            return BuildFinalDesperation(serializedObject);
        if (asset is AbilityLogic_DemonKingEgoSwordVerticalStrike)
            return BuildEgoSwordVerticalStrike(selectedEgoSword);
        if (asset is AbilityLogic_DemonKingEgoSwordCrossLaser)
            return BuildEgoSwordCrossLaser(selectedEgoSword);

        return null;
    }

    public void AddCue(DemonKingPatternPreviewCue cue)
    {
        if (cue != null)
            Cues.Add(cue);
    }

    public void PreferEgoSword()
    {
        PrefersEgoSwordPreview = true;
    }

    public List<DemonKingPatternPreviewCue> ResolveActiveCues(float timelineSeconds)
    {
        List<DemonKingPatternPreviewCue> active = new();
        for (int i = 0; i < Cues.Count; i++)
        {
            DemonKingPatternPreviewCue cue = Cues[i];
            if (cue != null && cue.IsActive(timelineSeconds))
                active.Add(cue);
        }

        return active;
    }

    private static DemonKingPatternPreviewDefinition BuildPierceCombo(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "PierceCombo",
            "Three-step sword dash pattern. Preview rows expand each tracking warning, lock-on, dash, return, and final hold beat.");
        definition.AddGroup("Timing", "pierceCount", "firstWarningSeconds", "warningStepDecrease", "lockOnSeconds", "lungeSeconds", "returnSeconds", "intervalSeconds", "dashEndPoseHoldSeconds");
        definition.AddGroup("Animation / VFX", "readyAnimation", "dashAnimation", "stabVfx");
        definition.AddGroup("Warning / Hit", "hitWidth", "damage", "knockback");
        definition.AddGroup("SFX / Shake", "dashCommitSound");
        definition.AddMapping("Ready Pose", bodyPropertyPath: "readyAnimation");
        definition.AddMapping("Dash Pose / Stab VFX", bodyPropertyPath: "dashAnimation", vfxPropertyPath: "stabVfx");

        int count = Mathf.Clamp(Int(serializedObject, "pierceCount", 3), 1, 8);
        float firstWarning = Float(serializedObject, "firstWarningSeconds", 1f);
        float warningStep = Float(serializedObject, "warningStepDecrease", 0.2f);
        float lockOn = Float(serializedObject, "lockOnSeconds", 0.25f);
        float lunge = Float(serializedObject, "lungeSeconds", 0.16f);
        float returnSeconds = Float(serializedObject, "returnSeconds", 0.12f);
        float interval = Float(serializedObject, "intervalSeconds", 0.12f);
        float endHold = Float(serializedObject, "dashEndPoseHoldSeconds", 0.1f);
        float hitWidth = Float(serializedObject, "hitWidth", 1.05f);
        float time = 0f;
        for (int i = 0; i < count; i++)
        {
            float warning = Mathf.Max(0.01f, firstWarning - warningStep * i);
            AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Warning", $"Pierce {i + 1} ready", warning)
                .WithBody(BodyName(serializedObject, "readyAnimation", "DarkLord_Sword_DashStabReady"), BodyFrame(serializedObject, "readyAnimation", 0), "readyAnimation")
                .WithShape(DemonKingPatternPreviewShape.Rectangle("Dash warning", ForwardLineCenter, new Vector2(4f, hitWidth), LeftRotationDeg))
                .WithPolicy("DashStabReady first frame is held while the warning and boss facing follow the current target."));
            if (lockOn > 0f)
            {
                AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("LockOn", $"Pierce {i + 1} locked warning", lockOn)
                    .WithBody(BodyName(serializedObject, "readyAnimation", "DarkLord_Sword_DashStabReady"), BodyFrame(serializedObject, "readyAnimation", 0), "readyAnimation")
                    .WithShape(DemonKingPatternPreviewShape.Rectangle("Locked dash warning", ForwardLineCenter, new Vector2(4f, hitWidth), LeftRotationDeg))
                    .WithPolicy("The final target line freezes and uses blink telegraph style before the dash."));
            }
            AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Commit", $"Pierce {i + 1} dash", lunge)
                .WithBody(BodyName(serializedObject, "dashAnimation", "DarkLord_Sword_DashStab"), BodyFrame(serializedObject, "dashAnimation", -1), "dashAnimation")
                .WithVfx(
                    VfxName(serializedObject, "stabVfx", "DemonKingStabVfx"),
                    VfxSocket(serializedObject, "stabVfx", DemonKingVfxSocketId.SwordStabOrigin),
                    VfxFallbackOffset(serializedObject, "stabVfx", Vector2.zero),
                    VfxRotation(serializedObject, "stabVfx"),
                    VfxScale(serializedObject, "stabVfx"),
                    VfxPrefab(serializedObject, "stabVfx"))
                .WithShape(DemonKingPatternPreviewShape.Rectangle("Dash hit", ForwardLineCenter, new Vector2(4f, hitWidth), LeftRotationDeg))
                .WithPolicy("DashStab plays for the actual contact-damage lunge only."));
            if (i < count - 1)
            {
                AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Recover", $"Pierce {i + 1} return", returnSeconds)
                    .WithBody(BodyName(serializedObject, "readyAnimation", "DarkLord_Sword_DashStabReady"), BodyFrame(serializedObject, "readyAnimation", 0), "readyAnimation")
                    .WithPolicy("Recover returns to the ready pose before the next dash."));
                AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Interval", $"Pierce {i + 1} interval", interval)
                    .WithBody(BodyName(serializedObject, "readyAnimation", "DarkLord_Sword_DashStabReady"), BodyFrame(serializedObject, "readyAnimation", 0), "readyAnimation"));
            }
            else
            {
                AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Recover", "Final dash end hold", endHold)
                    .WithBody(BodyName(serializedObject, "readyAnimation", "DarkLord_Sword_DashStabReady"), BodyFrame(serializedObject, "readyAnimation", 0), "readyAnimation"));
            }
        }

        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildHeavySlash(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "HeavySlash",
            "Approach stops before the player, then Slash_1 tracks a player-attached origin before Slash_2 commit and delayed DarkLordExplosion2 line explosions.");
        definition.AddGroup("Movement", "moveSpeedMultiplier", "fallbackMoveSeconds", "stopBeforeTargetDistance");
        definition.AddGroup("Warning / Hit", "trackingWarningSeconds", "lockOnSeconds", "slashCommitDashSeconds", "slashCommitDashEaseOutPower", "slashRadius", "playerAnchorInWarningRadius", "slashAngle", "damage", "knockback");
        definition.AddGroup("Legacy", "warningSeconds");
        definition.AddGroup("Line Explosions", "fallbackLineLength", "lineWidth", "explosionSpacing", "explosionDiameter", "explosionWarningSeconds", "explosionStepInterval", "explosionDamage");
        definition.AddGroup("Animation / VFX", "approachAnimation", "slashWarningAnimation", "slashCommitAnimation", "slashVfx", "lineExplosionVfx", "slashEndPoseHoldSeconds");
        definition.AddGroup("SFX / Shake", "approachSound", "slashCommitSound", "lineExplosionSound", "slashImpactCameraShake", "lineExplosionCameraShake");
        definition.AddMapping("Approach Body", bodyPropertyPath: "approachAnimation");
        definition.AddMapping("Slash Warning Hold", bodyPropertyPath: "slashWarningAnimation");
        definition.AddMapping("Slash Commit / Slash VFX", bodyPropertyPath: "slashCommitAnimation", vfxPropertyPath: "slashVfx");
        definition.AddMapping("Follow-up Line Explosion VFX", vfxPropertyPath: "lineExplosionVfx");

        float time = 0f;
        float move = Float(serializedObject, "fallbackMoveSeconds", 0.35f);
        float trackingWarning = Float(serializedObject, "trackingWarningSeconds", 2f);
        float lockOn = Float(serializedObject, "lockOnSeconds", 0.4f);
        float commitDash = Float(serializedObject, "slashCommitDashSeconds", 0.16f);
        float radius = Float(serializedObject, "slashRadius", 3.9f);
        float playerAnchor = Mathf.Clamp01(Float(serializedObject, "playerAnchorInWarningRadius", 0.5f));
        float angle = Float(serializedObject, "slashAngle", 110f);
        float lineLength = Float(serializedObject, "fallbackLineLength", 40f);
        float lineWidth = Float(serializedObject, "lineWidth", 0.7f);
        float explosionDiameter = Float(serializedObject, "explosionDiameter", 1.35f);
        float explosionStep = Float(serializedObject, "explosionStepInterval", 0.04f);
        float hold = Float(serializedObject, "slashEndPoseHoldSeconds", 0.12f);
        Vector2 slashPreviewOrigin = new(radius * playerAnchor, 0f);

        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Move", "Approach and face target", move)
            .WithBody(BodyName(serializedObject, "approachAnimation", string.Empty), BodyFrame(serializedObject, "approachAnimation", -1), "approachAnimation")
            .WithPolicy("Uses stopBeforeTargetDistance only for the first approach move; slash warning and hit origin are not offset by this value."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Warning", "Slash_1 tracking warning", trackingWarning)
            .WithBody(BodyName(serializedObject, "slashWarningAnimation", "DarkLord_Sword_Slash"), BodyFrame(serializedObject, "slashWarningAnimation", 1), "slashWarningAnimation")
            .WithShape(DemonKingPatternPreviewShape.Sector("Slash sector", slashPreviewOrigin, radius, angle, LeftRotationDeg).WithPlayerAnchor(Vector2.zero))
            .WithPolicy("Slash_1 tracks player position and angle; playerAnchorInWarningRadius controls where the player sits inside the sector before LockOn."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("LockOn", "Blink locked slash warning", Mathf.Max(0.01f, lockOn))
            .WithBody(BodyName(serializedObject, "slashWarningAnimation", "DarkLord_Sword_Slash"), BodyFrame(serializedObject, "slashWarningAnimation", 1), "slashWarningAnimation")
            .WithShape(DemonKingPatternPreviewShape.Sector("Locked slash sector", slashPreviewOrigin, radius, angle, LeftRotationDeg).WithPlayerAnchor(Vector2.zero))
            .WithPolicy("Position and angle freeze for blink warning before the commit dash."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Commit", "Dash to locked SwordSlashOrigin and Slash_2 impact", Mathf.Max(0.01f, commitDash))
            .WithBody(BodyName(serializedObject, "slashCommitAnimation", "DarkLord_Sword_Slash"), BodyFrame(serializedObject, "slashCommitAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "slashCommitAnimation")
            .WithVfx(
                VfxName(serializedObject, "slashVfx", "DarkLordSlashVfx"),
                VfxSocket(serializedObject, "slashVfx", DemonKingVfxSocketId.SwordSlashOrigin),
                VfxFallbackOffset(serializedObject, "slashVfx", Vector2.zero),
                VfxRotation(serializedObject, "slashVfx"),
                VfxScale(serializedObject, "slashVfx"),
                VfxPrefab(serializedObject, "slashVfx"))
            .WithShape(DemonKingPatternPreviewShape.Sector("Slash damage", slashPreviewOrigin, radius, angle, LeftRotationDeg).WithPlayerAnchor(Vector2.zero))
            .WithPolicy("Boss dashes with afterimage so SwordSlashOrigin lands on the locked sector origin while the player stays at the locked anchor point."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Explosion", "Follow-up line explosions", Mathf.Max(0.01f, explosionStep * 6f))
            .WithVfx(VfxPrefab(serializedObject, "lineExplosionVfx"), VfxName(serializedObject, "lineExplosionVfx", "DarkLordExplosion2Vfx"))
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Line explosion lanes", new Vector2(-lineLength * 0.1f, 0f), new Vector2(Mathf.Min(lineLength, 8f), lineWidth), LeftRotationDeg))
            .WithPolicy($"DarkLordExplosion2 repeats at spacing, diameter {explosionDiameter:0.00}."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Recover", "Slash end pose hold", hold)
            .WithBody(BodyName(serializedObject, "slashCommitAnimation", "DarkLord_Sword_Slash"), BodyFrame(serializedObject, "slashCommitAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "slashCommitAnimation"));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildThrowEgoSword(SerializedObject serializedObject, EgoSwordActor selectedEgoSword)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "ThrowEgoSword",
            "Sword throw warning, DarkLord_Sword_Throwing frame timing, then EgoSword appears from the throw origin.");
        definition.PreferEgoSword();
        definition.AddGroup("Timing", "warningSeconds", "throwReleaseDelaySeconds", "throwReactionDelaySeconds", "throwReleaseSpeechSeconds", "throwSpeedMultiplier", "wallBounceCount", "throwEndPoseHoldSeconds");
        definition.AddGroup("Animation", "aimAnimation", "throwAnimation", "throwEndPoseAnimation");
        definition.AddGroup("SFX / Shake", "throwReleaseSound");
        definition.AddMapping("Aim Body", bodyPropertyPath: "aimAnimation");
        definition.AddMapping("Throw Body Clip", bodyPropertyPath: "throwAnimation");
        definition.AddMapping("Throw End Pose Body", bodyPropertyPath: "throwEndPoseAnimation");
        definition.AddMapping(
            "EgoSword Throw Spin VFX",
            vfxPropertyPath: "swordSpinVfx",
            source: DemonKingPatternPreviewMappingSource.EgoSwordActor);
        float time = 0f;
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Warning", "Aim held sword", Float(serializedObject, "warningSeconds", 1.4f))
            .WithBody(BodyName(serializedObject, "aimAnimation", "DarkLord_Sword_Idle"), BodyFrame(serializedObject, "aimAnimation", 0), "aimAnimation")
            .WithPolicy("No EgoSword actor is visible while held; the body owns the sword pose."));
        float throwReleaseDelay = Float(serializedObject, "throwReleaseDelaySeconds", 1.5f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Animation", "Throw wind-up frame", throwReleaseDelay)
            .WithBody(BodyName(serializedObject, "throwAnimation", "DarkLord_Sword_Throwing"), 0, "throwAnimation")
            .WithPolicy("Frame 0 communicates the long throw preparation; release starts when Throw_1 appears."));
        float releaseStart = time;
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Commit", "Throw release frame", 0.5f)
            .WithBody(BodyName(serializedObject, "throwAnimation", "DarkLord_Sword_Throwing"), DemonKingPatternPreviewPhase.LastBodyFrameIndex, "throwAnimation")
            .WithVfx(
                EgoSwordVfxName(selectedEgoSword, "swordSpinVfx", "SwordSpin4FrameVfx"),
                DemonKingVfxSocketId.SwordThrowEffectOrigin,
                prefabReference: EgoSwordVfxPrefab(selectedEgoSword, "swordSpinVfx"))
            .WithPolicy("Throw_1/release frame starts EgoSword throw and spin VFX; EgoSword offsets are reviewed with the marker overlay."));
        definition.AddCue(DemonKingPatternPreviewCue.EgoSword(
            releaseStart,
            Mathf.Max(0.01f, time - releaseStart),
            DemonKingEgoSwordPreviewMode.ThrowSpin));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Recover", "Throw end pose hold", Float(serializedObject, "throwEndPoseHoldSeconds", 0.12f))
            .WithBody(BodyName(serializedObject, "throwEndPoseAnimation", "DarkLord_Sword_Throwing"), BodyFrame(serializedObject, "throwEndPoseAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "throwEndPoseAnimation")
            .WithPolicy("End pose is independent from the throw release clip so it can be tuned separately."));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildHomingMagic(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "HomingMagic",
            "Loads stock Balt VFX above the boss, then consumes the target-side orb for each fired projectile.");
        definition.AddGroup("Projectile", "projectileCount", "moveSeconds", "shotIntervalSeconds", "projectileSpeedMultiplier", "projectileRadius", "projectileDamage", "lifetimeSeconds");
        definition.AddGroup("Stock VFX", "stockOrbVisualPrefab", "firedProjectileVisualPrefab", "stockOrbBaseLocalOffset", "stockOrbSpacing", "stockOrbArcHeight");
        definition.AddGroup("Animation", "castAnimation", "fireAnimation");
        definition.AddGroup("Movement", "orbSpawnRadius", "wallProbeRadius");
        definition.AddGroup("SFX / Shake", "castSound", "fireSound");
        definition.AddMapping("Cast / Stock Body", bodyPropertyPath: "castAnimation", objectVfxPropertyPath: "stockOrbVisualPrefab");
        definition.AddMapping("Fire / Projectile Body", bodyPropertyPath: "fireAnimation", objectVfxPropertyPath: "firedProjectileVisualPrefab");

        float time = 0f;
        int count = Mathf.Clamp(Int(serializedObject, "projectileCount", 5), 1, 10);
        float interval = Float(serializedObject, "shotIntervalSeconds", 0.4f);
        float move = Float(serializedObject, "moveSeconds", 0.18f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Load", "Overhead stock arc", 0.12f)
            .WithBody(BodyName(serializedObject, "castAnimation", "DarkLord_Hand_Balt"), BodyFrame(serializedObject, "castAnimation", 0), "castAnimation")
            .WithVfx(
                ObjectPrefabName(serializedObject, "stockOrbVisualPrefab", "HomingMagicBaltStockVfx"),
                DemonKingVfxSocketId.HomingStockCenter,
                new Vector2(0f, 1.6f),
                prefabReference: ObjectPrefab(serializedObject, "stockOrbVisualPrefab"))
            .WithPolicy("Stock VFX count and arch spacing are pattern-owned."));
        for (int i = 0; i < count; i++)
        {
            AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Fire", $"Consume stock {i + 1}", Mathf.Max(0.01f, interval))
                .WithBody(BodyName(serializedObject, "fireAnimation", "DarkLord_Hand_Balt"), BodyFrame(serializedObject, "fireAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "fireAnimation")
                .WithVfx(
                    ObjectPrefabName(serializedObject, "firedProjectileVisualPrefab", "HomingMagicBaltProjectileVfx"),
                    DemonKingVfxSocketId.HomingStockCenter,
                    new Vector2(0f, 1.6f),
                    prefabReference: ObjectPrefab(serializedObject, "firedProjectileVisualPrefab"))
                .WithPolicy($"Fire projectile, then dash/reposition for about {move:0.00}s."));
        }

        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildBombardment(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "Bombardment",
            "Hand charge, GroggyCounter release impact, one-second release hold, then DarkLordExplosion2 lane strikes.");
        definition.AddGroup("Timing", "strikeCount", "moveSeconds", "warningSeconds", "warningIntervalSeconds", "releaseImpactPoseHoldSeconds");
        definition.AddGroup("Animation / VFX", "chargeAnimation", "releaseAnimation", "postReleaseAnimation", "releaseImpactVfx", "laneExplosionVfx");
        definition.AddGroup("Lane", "sideOffset", "laneWidth", "fallbackMapHeight", "explosionDiameter", "explosionSpacing", "damage");
        definition.AddGroup("SFX / Shake", "chargeSound", "releaseSound", "explosionSound", "bombardmentReleaseImpactCameraShake", "explosionCameraShake");
        definition.AddMapping("Charge Body", bodyPropertyPath: "chargeAnimation");
        definition.AddMapping("Release Body / Impact VFX", bodyPropertyPath: "releaseAnimation", vfxPropertyPath: "releaseImpactVfx");
        definition.AddMapping("Post Release Body", bodyPropertyPath: "postReleaseAnimation");
        definition.AddMapping("Lane Explosion VFX", vfxPropertyPath: "laneExplosionVfx");

        float time = 0f;
        float move = Float(serializedObject, "moveSeconds", 0.5f);
        float warning = Float(serializedObject, "warningSeconds", 0.6f);
        float interval = Float(serializedObject, "warningIntervalSeconds", 0.3f);
        float explosionDiameter = Float(serializedObject, "explosionDiameter", 1.35f);
        int count = Mathf.Clamp(Int(serializedObject, "strikeCount", 6), 1, 12);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Charge", "Hand charge while moving", move)
            .WithBody(BodyName(serializedObject, "chargeAnimation", "DarkLord_Hand_Charge"), BodyFrame(serializedObject, "chargeAnimation", -1), "chargeAnimation")
            .WithPolicy("Charge pose and movement happen before lane release."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Release", "GroggyCounter impact frame", Float(serializedObject, "releaseImpactPoseHoldSeconds", 1f))
            .WithBody(BodyName(serializedObject, "releaseAnimation", "DarkLord_Hand_GroggyCounter"), BodyFrame(serializedObject, "releaseAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "releaseAnimation")
            .WithVfx(
                VfxName(serializedObject, "releaseImpactVfx", "DemonKingImpactVfx"),
                VfxSocket(serializedObject, "releaseImpactVfx", DemonKingVfxSocketId.HandCounterImpact),
                VfxFallbackOffset(serializedObject, "releaseImpactVfx", Vector2.zero),
                VfxRotation(serializedObject, "releaseImpactVfx"),
                VfxScale(serializedObject, "releaseImpactVfx"),
                VfxPrefab(serializedObject, "releaseImpactVfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("Release impact", Vector2.zero, explosionDiameter))
            .WithPolicy("Impact VFX, release sound, shake, and release-frame hold are owned by Bombardment."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Recover", "Post release body", 0.12f)
            .WithBody(BodyName(serializedObject, "postReleaseAnimation", "DarkLord_Hand_Idle"), BodyFrame(serializedObject, "postReleaseAnimation", 0), "postReleaseAnimation")
            .WithPolicy("Body pose after release hold, before lane explosions continue."));
        for (int i = 0; i < count; i++)
        {
            AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Explosion", $"Lane strike {i + 1}", Mathf.Max(0.01f, interval + warning))
                .WithVfx(VfxPrefab(serializedObject, "laneExplosionVfx"), VfxName(serializedObject, "laneExplosionVfx", "DarkLordExplosion2Vfx"))
                .WithShape(DemonKingPatternPreviewShape.Rectangle("Lane explosions", ForwardLineCenter, new Vector2(5f, Float(serializedObject, "laneWidth", 1.6f)), 90f))
                .WithPolicy("Lane strike warning resolves into DarkLordExplosion2 cluster."));
        }

        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildExplosionJump(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "ExplosionJump",
            "JumpAttack first frame is held through travel; last frame, impact, damage, sound, and shake occur on landing.");
        definition.AddGroup("Jump", "travelSeconds", "jumpArcHeight", "jumpMotionProfile", "landingPoseHoldSeconds", "landingFrameSwitchRatio");
        definition.AddGroup("Landing Hit", "impactDiameter", "damage", "knockback");
        definition.AddGroup("Radial Explosion", "radialWarningSeconds", "radialLineWidth", "radialFallbackLength", "radialExplosionDiameter", "radialExplosionSpacing", "radialExplosionStepInterval", "radialDamage");
        definition.AddGroup("Animation / VFX", "jumpTravelAnimation", "jumpLandingAnimation", "landingImpactVfx", "radialExplosionVfx");
        definition.AddGroup("SFX / Shake", "jumpStartSound", "landingImpactSound", "radialExplosionSound", "landingImpactCameraShake", "radialExplosionCameraShake");
        definition.LegacyNoRuntimeEffectProperties.Add("landingFrameSwitchRatio");
        definition.AddMapping("Jump Travel Body", bodyPropertyPath: "jumpTravelAnimation");
        definition.AddMapping("Landing Body / Impact VFX", bodyPropertyPath: "jumpLandingAnimation", vfxPropertyPath: "landingImpactVfx");
        definition.AddMapping("Radial Explosion VFX", vfxPropertyPath: "radialExplosionVfx");

        float time = 0f;
        float travel = Float(serializedObject, "travelSeconds", 0.7f);
        float impactDiameter = Float(serializedObject, "impactDiameter", 3.2f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Warning", "Jump travel / landing warning", travel)
            .WithBody(BodyName(serializedObject, "jumpTravelAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "jumpTravelAnimation", 0), "jumpTravelAnimation")
            .WithShape(DemonKingPatternPreviewShape.Circle("Landing warning", Vector2.zero, impactDiameter))
            .WithPolicy("JumpAttack_0 is held while the root follows the serialized jumpMotionProfile."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Commit", "Landing impact frame", Float(serializedObject, "landingPoseHoldSeconds", 0.14f))
            .WithBody(BodyName(serializedObject, "jumpLandingAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "jumpLandingAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "jumpLandingAnimation")
            .WithVfx(
                VfxName(serializedObject, "landingImpactVfx", "DemonKingImpactVfx"),
                VfxSocket(serializedObject, "landingImpactVfx", DemonKingVfxSocketId.FootLandingImpact),
                VfxFallbackOffset(serializedObject, "landingImpactVfx", Vector2.zero),
                VfxRotation(serializedObject, "landingImpactVfx"),
                VfxScale(serializedObject, "landingImpactVfx"),
                VfxPrefab(serializedObject, "landingImpactVfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("Landing impact", Vector2.zero, impactDiameter))
            .WithPolicy("JumpAttack_1/last frame switches exactly when impact VFX and hit callback commit."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Explosion", "Radial explosion wave", Float(serializedObject, "radialWarningSeconds", 0.6f))
            .WithVfx(VfxPrefab(serializedObject, "radialExplosionVfx"), VfxName(serializedObject, "radialExplosionVfx", "DemonKingExplosionVfx"))
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Radial lines", ForwardLineCenter, new Vector2(5f, Float(serializedObject, "radialLineWidth", 1.3f)), LeftRotationDeg)));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildRecallEgoSword(SerializedObject serializedObject, EgoSwordActor selectedEgoSword)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "RecallEgoSword",
            "SwordRecover first frame is held while EgoSword lifts like VerticalStrike, then returns to the DemonKing socket with spin VFX.");
        definition.PreferEgoSword();
        definition.AddGroup("Timing", "recallSpeedMultiplier", "timeoutSeconds", "recoverEndPoseHoldSeconds", "postRecallPatternDelaySeconds", "recallSpeechStepIntervalSeconds", "recallSpeechDurationSeconds");
        definition.AddGroup("Animation", "recoverAnimation", "recoverCompleteAnimation");
        definition.AddGroup("SFX / Shake", "recallStartSound", "recallCompleteSound");
        definition.AddMapping("Recover Body Clip", bodyPropertyPath: "recoverAnimation");
        definition.AddMapping("Recover Complete Body", bodyPropertyPath: "recoverCompleteAnimation");
        definition.AddMapping(
            "EgoSword Recall Spin VFX",
            vfxPropertyPath: "swordSpinVfx",
            source: DemonKingPatternPreviewMappingSource.EgoSwordActor);
        float time = 0f;
        float recallDuration = Float(serializedObject, "timeoutSeconds", 2.5f);
        float recallLiftSeconds = EgoSwordFloat(selectedEgoSword, "recallLiftSeconds", 0.16f);
        float recallLiftHoldSeconds = EgoSwordFloat(selectedEgoSword, "recallLiftHoldSeconds", 0.18f);
        float recallReturnMinimumSeconds = EgoSwordFloat(selectedEgoSword, "recallReturnMinimumSeconds", 0.35f);
        float returnDuration = Mathf.Max(
            recallReturnMinimumSeconds,
            recallDuration - recallLiftSeconds - recallLiftHoldSeconds);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Lift", "Lift sword before return", recallLiftSeconds)
            .WithBody(BodyName(serializedObject, "recoverAnimation", "DarkLord_Hand_SwordRecover"), 0, "recoverAnimation")
            .WithPolicy("First frame remains held while EgoSword rises before flying back; spin starts on return."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Hold", "Hover before return", recallLiftHoldSeconds)
            .WithBody(BodyName(serializedObject, "recoverAnimation", "DarkLord_Hand_SwordRecover"), 0, "recoverAnimation")
            .WithPolicy("Lifted sword waits briefly in the air before return movement starts."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Return", "Fly to return socket", returnDuration)
            .WithBody(BodyName(serializedObject, "recoverAnimation", "DarkLord_Hand_SwordRecover"), 0, "recoverAnimation")
            .WithVfx(
                EgoSwordVfxName(selectedEgoSword, "swordSpinVfx", "SwordSpin4FrameVfx"),
                DemonKingVfxSocketId.SwordThrowEffectOrigin,
                prefabReference: EgoSwordVfxPrefab(selectedEgoSword, "swordSpinVfx"))
            .WithPolicy("EgoSword returns to SwordThrowReturnOrigin while spin follows position only."));
        definition.AddCue(DemonKingPatternPreviewCue.EgoSword(
            0f,
            recallLiftSeconds + recallLiftHoldSeconds + returnDuration,
            DemonKingEgoSwordPreviewMode.RecallSpin));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Complete", "Recover final frame", Float(serializedObject, "recoverEndPoseHoldSeconds", 0.16f))
            .WithBody(BodyName(serializedObject, "recoverCompleteAnimation", "DarkLord_Hand_SwordRecover"), BodyFrame(serializedObject, "recoverCompleteAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "recoverCompleteAnimation")
            .WithPolicy("Final frame shows the sword returned before sword idle recovery."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Post Recall Delay", "Delay before next pattern", Float(serializedObject, "postRecallPatternDelaySeconds", 0.6f))
            .WithBody(BodyName(serializedObject, "recoverCompleteAnimation", "DarkLord_Hand_SwordRecover"), BodyFrame(serializedObject, "recoverCompleteAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "recoverCompleteAnimation")
            .WithPolicy("Ability remains active briefly so the next DemonKing pattern does not start immediately after recall."));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildWallBounceRush(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "WallBounceRush",
            "HP50 set piece after sword throw: hand-only warning, linear rushes with endpoint pause, charge loop/disappear VFX, then final jump landing.");
        definition.AddGroup("Rush", "wallBounceCount", "warningSeconds", "retreatSeconds", "fallbackRushDistance", "minimumVisibleRushDistance", "minimumRushSeconds", "shortRushRetargetMaxAngle", "shortRushRetargetStepDegrees", "rushSpeedMultiplier", "chargeDisappearStartProgress", "chargeVfxFlipX", "rushEndPoseHoldSeconds");
        definition.AddGroup("Hit", "hitWidth", "damage", "knockback");
        definition.AddGroup("Final Jump", "finalJumpSeconds", "finalImpactDiameter", "finalImpactDamage", "finalJumpArcHeight", "finalJumpMotionProfile", "finalLandingPoseHoldSeconds", "finalLandingFrameSwitchRatio");
        definition.AddGroup("Animation / VFX", "handRushAnimation", "endpointPauseAnimation", "chargeLoopVfx", "finalJumpTravelAnimation", "finalJumpLandingAnimation", "finalLandingImpactVfx", "finalLandingExplosionVfx");
        definition.AddGroup("SFX / Shake", "rushStartSound", "rushEndpointSound", "finalLandingSound", "rushEndpointCameraShake", "finalLandingCameraShake");
        definition.LegacyNoRuntimeEffectProperties.Add("finalLandingFrameSwitchRatio");
        definition.AddMapping("Hand Rush Body / Charge VFX", bodyPropertyPath: "handRushAnimation", vfxPropertyPath: "chargeLoopVfx");
        definition.AddMapping("Charge Disappear / Endpoint Pause Body", bodyPropertyPath: "endpointPauseAnimation");
        definition.AddMapping("Final Jump Travel Body", bodyPropertyPath: "finalJumpTravelAnimation");
        definition.AddMapping("Final Landing Body / Impact VFX", bodyPropertyPath: "finalJumpLandingAnimation", vfxPropertyPath: "finalLandingImpactVfx");
        definition.AddMapping("Final Landing Extra Explosion VFX", vfxPropertyPath: "finalLandingExplosionVfx");

        float time = 0f;
        float warning = Float(serializedObject, "warningSeconds", 0.6f);
        float hitWidth = Float(serializedObject, "hitWidth", 1.6f);
        float endpointHold = Mathf.Max(0.1f, Float(serializedObject, "rushEndPoseHoldSeconds", 0.1f));
        int count = Mathf.Clamp(Int(serializedObject, "wallBounceCount", 4), 1, 10);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Warning", "Retreat and rush warning", warning + Float(serializedObject, "retreatSeconds", 0.16f))
            .WithBody(BodyName(serializedObject, "handRushAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "handRushAnimation", 0), "handRushAnimation")
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Rush warning", ForwardLineCenter, new Vector2(5f, hitWidth), LeftRotationDeg))
            .WithPolicy("Charge is hand-only because WallBounceRush is selected after ThrowEgoSword drops the sword."));
        for (int i = 0; i < count; i++)
        {
            AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Rush", $"Wall rush {i + 1}", 0.2f)
                .WithBody(BodyName(serializedObject, "handRushAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "handRushAnimation", 0), "handRushAnimation")
                .WithVfx(
                    VfxName(serializedObject, "chargeLoopVfx", "DemonChargeEffectVfx"),
                    VfxSocket(serializedObject, "chargeLoopVfx", DemonKingVfxSocketId.ChargeLoop),
                    VfxFallbackOffset(serializedObject, "chargeLoopVfx", Vector2.zero),
                    VfxRotation(serializedObject, "chargeLoopVfx"),
                    VfxScale(serializedObject, "chargeLoopVfx"),
                    VfxPrefab(serializedObject, "chargeLoopVfx"))
                .WithShape(DemonKingPatternPreviewShape.Rectangle("Rush hit", ForwardLineCenter, new Vector2(5f, hitWidth), LeftRotationDeg))
                .WithPolicy("Linear rush movement uses no easing; Charge VFX follows in Loop and switches to Disappear at chargeDisappearStartProgress."));
            AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Endpoint", $"Endpoint pause {i + 1}", endpointHold)
                .WithBody(BodyName(serializedObject, "endpointPauseAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "endpointPauseAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "endpointPauseAnimation")
                .WithVfx(
                    VfxName(serializedObject, "chargeLoopVfx", "DemonChargeEffectVfx"),
                    VfxSocket(serializedObject, "chargeLoopVfx", DemonKingVfxSocketId.ChargeLoop),
                    VfxFallbackOffset(serializedObject, "chargeLoopVfx", Vector2.zero),
                    VfxRotation(serializedObject, "chargeLoopVfx"),
                    VfxScale(serializedObject, "chargeLoopVfx"),
                    VfxPrefab(serializedObject, "chargeLoopVfx"))
                .WithPolicy("Endpoint keeps the body pause, endpoint sound/shake, and at least 0.1s pause after the earlier Charge Disappear transition."));
        }

        float finalImpactDiameter = Float(serializedObject, "finalImpactDiameter", 3.4f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Final Jump", "Final jump travel", Float(serializedObject, "finalJumpSeconds", 0.5f))
            .WithBody(BodyName(serializedObject, "finalJumpTravelAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "finalJumpTravelAnimation", 0), "finalJumpTravelAnimation")
            .WithShape(DemonKingPatternPreviewShape.Circle("Final landing warning", Vector2.zero, finalImpactDiameter))
            .WithPolicy("Final jump uses finalJumpMotionProfile."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Commit", "Final landing impact", Float(serializedObject, "finalLandingPoseHoldSeconds", 0.14f))
            .WithBody(BodyName(serializedObject, "finalJumpLandingAnimation", "DarkLord_Hand_JumpAttack"), BodyFrame(serializedObject, "finalJumpLandingAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "finalJumpLandingAnimation")
            .WithVfx(
                VfxName(serializedObject, "finalLandingImpactVfx", "DemonKingImpactVfx"),
                VfxSocket(serializedObject, "finalLandingImpactVfx", DemonKingVfxSocketId.FootLandingImpact),
                VfxFallbackOffset(serializedObject, "finalLandingImpactVfx", Vector2.zero),
                VfxRotation(serializedObject, "finalLandingImpactVfx"),
                VfxScale(serializedObject, "finalLandingImpactVfx"),
                VfxPrefab(serializedObject, "finalLandingImpactVfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("Final landing impact", Vector2.zero, finalImpactDiameter)));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildGroggyRecoverCounter(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "GroggyRecoverCounter",
            "Groggy pose is held during dim/eye flash, then Sword or Hand GroggyCounter commits to different VFX.");
        definition.AddGroup("Timing", "attackDelaySeconds", "dimFadeOutRatio", "eyeFlashHoldRatio", "counterEndPoseHoldSeconds", "minimumImpactPoseHoldSeconds");
        definition.AddGroup("Hit", "explosionDiameter", "damage", "knockback");
        definition.AddGroup("Sword Visual", "swordVisual");
        definition.AddGroup("Hand Visual", "handVisual");
        definition.AddGroup("Legacy Eye Flash Fallback", "dimTargetAlpha", "eyeFlashLocalOffset", "eyeFlashSize");
        definition.AddGroup("SFX / Shake", "warningPingSound", "counterImpactSound", "counterImpactCameraShake");
        definition.AddMapping("Sword Groggy Pose", bodyPropertyPath: "swordVisual.groggyPoseAnimation");
        definition.AddMapping("Sword Counter / VFX", bodyPropertyPath: "swordVisual.counterAnimation", vfxPropertyPath: "swordVisual.counterImpactVfx");
        definition.AddMapping("Hand Groggy Pose", bodyPropertyPath: "handVisual.groggyPoseAnimation");
        definition.AddMapping("Hand Counter / VFX", bodyPropertyPath: "handVisual.counterAnimation", vfxPropertyPath: "handVisual.counterImpactVfx");

        float attackDelay = Float(serializedObject, "attackDelaySeconds", 0.4f);
        float dim = attackDelay * Float(serializedObject, "dimFadeOutRatio", 0.45f);
        float eye = attackDelay * Float(serializedObject, "eyeFlashHoldRatio", 0.2f);
        float impactDiameter = Float(serializedObject, "explosionDiameter", 5.4f);
        float hold = Mathf.Max(
            Float(serializedObject, "counterEndPoseHoldSeconds", 0.12f),
            Float(serializedObject, "minimumImpactPoseHoldSeconds", 0.5f));
        float time = 0f;
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Groggy", "Groggy dim hold", dim)
            .WithBody(BodyName(serializedObject, "handVisual.groggyPoseAnimation", "DarkLord_Hand_Groggy"), BodyFrame(serializedObject, "handVisual.groggyPoseAnimation", 0), "handVisual.groggyPoseAnimation")
            .WithPolicy("Current Sword/Hand Groggy pose is held; it should not oscillate."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Eye", "Eye flash hold", eye)
            .WithBody(BodyName(serializedObject, "handVisual.groggyPoseAnimation", "DarkLord_Hand_Groggy"), BodyFrame(serializedObject, "handVisual.groggyPoseAnimation", 0), "handVisual.groggyPoseAnimation")
            .WithVfx("DemonKingEyeLightVfx", DemonKingVfxSocketId.EyeFlash, new Vector2(0f, 0.75f))
            .WithPolicy("Eye flash VFX and warning ping happen while Groggy pose remains held."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Sword Branch", "Sword GroggyCounter impact", hold)
            .WithBody(BodyName(serializedObject, "swordVisual.counterAnimation", "DarkLord_Sword_GroggyCounter"), BodyFrame(serializedObject, "swordVisual.counterAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "swordVisual.counterAnimation")
            .WithVfx(
                VfxName(serializedObject, "swordVisual.counterImpactVfx", "DarkLordGroggyReleaseVfx"),
                VfxSocket(serializedObject, "swordVisual.counterImpactVfx", DemonKingVfxSocketId.SwordCounterOrigin),
                VfxFallbackOffset(serializedObject, "swordVisual.counterImpactVfx", Vector2.zero),
                VfxRotation(serializedObject, "swordVisual.counterImpactVfx"),
                VfxScale(serializedObject, "swordVisual.counterImpactVfx"),
                VfxPrefab(serializedObject, "swordVisual.counterImpactVfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("Sword counter", Vector2.zero, impactDiameter))
            .WithPolicy("Sword-held counter keeps the sword release VFX."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Hand Branch", "Hand GroggyCounter impact", hold)
            .WithBody(BodyName(serializedObject, "handVisual.counterAnimation", "DarkLord_Hand_GroggyCounter"), BodyFrame(serializedObject, "handVisual.counterAnimation", DemonKingPatternPreviewPhase.LastBodyFrameIndex), "handVisual.counterAnimation")
            .WithVfx(
                VfxName(serializedObject, "handVisual.counterImpactVfx", "DemonKingImpactVfx"),
                VfxSocket(serializedObject, "handVisual.counterImpactVfx", DemonKingVfxSocketId.HandCounterImpact),
                VfxFallbackOffset(serializedObject, "handVisual.counterImpactVfx", Vector2.zero),
                VfxRotation(serializedObject, "handVisual.counterImpactVfx"),
                VfxScale(serializedObject, "handVisual.counterImpactVfx"),
                VfxPrefab(serializedObject, "handVisual.counterImpactVfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("Hand counter", Vector2.zero, impactDiameter))
            .WithPolicy("Hand-state counter uses DemonKingImpact, then restores combat idle."));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildFinalDesperation(SerializedObject serializedObject)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "FinalDesperation",
            "10% pose, opening knockback, repeated DarkLordExplosion2 bombs, and alternating laser warning/fire rows.");
        definition.AddGroup("Opening", "moveToCenterSeconds", "openingKnockbackDiameter", "openingKnockbackDamage", "openingKnockback");
        definition.AddGroup("Animation", "openingMoveAnimation", "finalPoseAnimation");
        definition.AddGroup("Bombs", "bombIntervalSeconds", "bombWarningSeconds", "bombDiameter", "bombDamage", "bombOffsetRange", "bombExplosionVfx");
        definition.AddGroup("Laser", "laserWarningSeconds", "laserAttackSeconds", "laserWidth", "laserVfxRayOriginOffset", "fallbackLaserLength", "laserDamage", "laserVfxPrefabOverride", "laserVfxResourcePath");
        definition.AddGroup("SFX / Shake", "startSound", "bombExplosionSound", "laserWarningSound", "laserFireSound", "openingCameraShake", "bombExplosionCameraShake");
        definition.AddMapping("Opening Move Body", bodyPropertyPath: "openingMoveAnimation");
        definition.AddMapping("10% Final Pose", bodyPropertyPath: "finalPoseAnimation");
        definition.AddMapping("Bomb Explosion VFX", vfxPropertyPath: "bombExplosionVfx");
        definition.AddMapping("Laser VFX", objectVfxPropertyPath: "laserVfxPrefabOverride", resourcePathPropertyPath: "laserVfxResourcePath");

        float time = 0f;
        float bombDiameter = Float(serializedObject, "bombDiameter", 2.1f);
        float laserWidth = Float(serializedObject, "laserWidth", 0.75f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Opening", "Center move", Float(serializedObject, "moveToCenterSeconds", 0.6f))
            .WithBody(BodyName(serializedObject, "openingMoveAnimation", string.Empty), BodyFrame(serializedObject, "openingMoveAnimation", -1), "openingMoveAnimation")
            .WithShape(DemonKingPatternPreviewShape.Circle("Opening knockback", Vector2.zero, Float(serializedObject, "openingKnockbackDiameter", 40f)))
            .WithPolicy("Optional opening move body cue; DarkLord_10Percent starts after center settlement."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Opening", "10% pose commit", 0.12f)
            .WithBody(BodyName(serializedObject, "finalPoseAnimation", "DarkLord_10Percent"), BodyFrame(serializedObject, "finalPoseAnimation", 0), "finalPoseAnimation")
            .WithPolicy("Final pose, start sound, opening shake, and health clamp release commit together."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Bomb", "10% bomb explosion", Float(serializedObject, "bombWarningSeconds", 0.4f))
            .WithBody(BodyName(serializedObject, "finalPoseAnimation", "DarkLord_10Percent"), BodyFrame(serializedObject, "finalPoseAnimation", 0), "finalPoseAnimation")
            .WithVfx(VfxPrefab(serializedObject, "bombExplosionVfx"), VfxName(serializedObject, "bombExplosionVfx", "DarkLordExplosion2Vfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("Bomb", new Vector2(-1.5f, 0.5f), bombDiameter))
            .WithPolicy("Bombs use DarkLordExplosion2 and their own explosion sound/shake."));
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Laser Warning", "Laser warning pair", Float(serializedObject, "laserWarningSeconds", 1f))
            .WithBody(BodyName(serializedObject, "finalPoseAnimation", "DarkLord_10Percent"), BodyFrame(serializedObject, "finalPoseAnimation", 0), "finalPoseAnimation")
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Laser warning", ForwardLineCenter, new Vector2(6f, laserWidth), LeftRotationDeg)));
        float laserFireStart = time;
        float laserAttackSeconds = Float(serializedObject, "laserAttackSeconds", 1f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Laser Fire", "Laser fire pair", laserAttackSeconds)
            .WithBody(BodyName(serializedObject, "finalPoseAnimation", "DarkLord_10Percent"), BodyFrame(serializedObject, "finalPoseAnimation", 0), "finalPoseAnimation")
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Laser damage", ForwardLineCenter, new Vector2(6f, laserWidth), LeftRotationDeg))
            .WithPolicy("Animated EgoSword laser VFX owns active damage where available."));
        string laserResourcePath = String(serializedObject, "laserVfxResourcePath", "DemonKing/DemonKingEgoLaserVfx");
        GameObject laserPrefabOverride = ObjectPrefab(serializedObject, "laserVfxPrefabOverride");
        definition.AddCue(DemonKingPatternPreviewCue.Vfx(
            laserFireStart,
            laserAttackSeconds,
            laserPrefabOverride != null ? laserPrefabOverride.name : "DemonKingEgoLaserVfx",
            laserResourcePath,
            Vector2.zero,
            Vector3.one,
            0f,
            DemonKingPatternPreviewShape.Rectangle("Laser damage", ForwardLineCenter, new Vector2(6f, laserWidth), LeftRotationDeg),
            laserPrefabOverride));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildEgoSwordVerticalStrike(EgoSwordActor selectedEgoSword)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "EgoSwordVerticalStrike",
            "Dropped EgoSword subpattern. Detailed movement values remain on EgoSwordActor, not this wrapper asset.");
        definition.PreferEgoSword();
        definition.AddMapping(
            "Vertical Attack VFX",
            vfxPropertyPath: "verticalAttackVfx",
            source: DemonKingPatternPreviewMappingSource.EgoSwordActor);
        definition.AddMapping(
            "Vertical Impact VFX",
            vfxPropertyPath: "verticalImpactVfx",
            source: DemonKingPatternPreviewMappingSource.EgoSwordActor);
        float time = 0f;
        float trackSeconds = EgoSwordFloat(selectedEgoSword, "verticalTrackSeconds", 1.5f);
        float liftSeconds = EgoSwordFloat(selectedEgoSword, "verticalStrikeLiftSeconds", 0.1f);
        float liftHeight = EgoSwordFloat(selectedEgoSword, "verticalStrikeLiftHeight", 0.45f);
        float dropSeconds = EgoSwordFloat(selectedEgoSword, "verticalStrikeDropSeconds", 0.16f);
        float diameter = EgoSwordFloat(selectedEgoSword, "verticalStrikeDiameter", 2.3f);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Track", "Sword hover tracking", trackSeconds)
            .WithPolicy("Tune travel/hover/planting offsets from the EgoSword tab."));
        definition.AddCue(DemonKingPatternPreviewCue.EgoSword(
            0f,
            trackSeconds,
            DemonKingEgoSwordPreviewMode.VerticalTrack));
        float commitStart = time;
        float commitDuration = Mathf.Max(0.01f, (liftHeight > 0f ? liftSeconds : 0f) + dropSeconds);
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Commit", "Vertical strike impact", commitDuration)
            .WithVfx(
                EgoSwordVfxName(selectedEgoSword, "verticalAttackVfx", "EgoSwordAttackVfx"),
                DemonKingVfxSocketId.SwordThrowEffectOrigin,
                prefabReference: EgoSwordVfxPrefab(selectedEgoSword, "verticalAttackVfx"))
            .WithShape(DemonKingPatternPreviewShape.Circle("EgoSword impact", Vector2.zero, diameter)));
        definition.AddCue(DemonKingPatternPreviewCue.EgoSword(
            commitStart,
            commitDuration,
            DemonKingEgoSwordPreviewMode.VerticalCommit));
        return definition;
    }

    private static DemonKingPatternPreviewDefinition BuildEgoSwordCrossLaser(EgoSwordActor selectedEgoSword)
    {
        DemonKingPatternPreviewDefinition definition = new(
            "EgoSwordCrossLaser",
            "Dropped EgoSword laser subpattern. Laser cadence and origin offsets are tuned on EgoSwordActor.");
        definition.PreferEgoSword();
        definition.AddMapping(
            "Sword Spin VFX",
            vfxPropertyPath: "swordSpinVfx",
            source: DemonKingPatternPreviewMappingSource.EgoSwordActor);
        definition.AddMapping(
            "Laser VFX",
            objectVfxPropertyPath: "laserVfxPrefab",
            resourcePathPropertyPath: "laserVfxResourcePath",
            source: DemonKingPatternPreviewMappingSource.EgoSwordActor);
        float time = 0f;
        float warningSeconds = EgoSwordFloat(selectedEgoSword, "laserWarningSeconds", 1f)
            * Mathf.Clamp(EgoSwordFloat(selectedEgoSword, "laserTempoMultiplier", 0.75f), 0.1f, 1f);
        float attackSeconds = EgoSwordFloat(selectedEgoSword, "laserAttackDurationSeconds", 1f)
            * Mathf.Clamp(EgoSwordFloat(selectedEgoSword, "laserTempoMultiplier", 0.75f), 0.1f, 1f);
        float laserWidth = EgoSwordFloat(selectedEgoSword, "laserWidth", 0.75f);
        float laserLength = Mathf.Min(EgoSwordFloat(selectedEgoSword, "fallbackMapLaserLength", 40f), 8f);
        string laserResourcePath = EgoSwordString(selectedEgoSword, "laserVfxResourcePath", "DemonKing/DemonKingEgoLaserVfx");
        GameObject laserPrefab = EgoSwordObjectPrefab(selectedEgoSword, "laserVfxPrefab");
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Warning", "Cross laser warning", warningSeconds)
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Laser warning", ForwardLineCenter, new Vector2(laserLength, laserWidth), LeftRotationDeg)));
        definition.AddCue(DemonKingPatternPreviewCue.EgoSword(
            0f,
            warningSeconds,
            DemonKingEgoSwordPreviewMode.CrossLaserWarning));
        float fireStart = time;
        AddPhase(definition, ref time, new DemonKingPatternPreviewPhase("Fire", "Cross laser fire", attackSeconds)
            .WithShape(DemonKingPatternPreviewShape.Rectangle("Laser damage", ForwardLineCenter, new Vector2(laserLength, laserWidth), LeftRotationDeg)));
        definition.AddCue(DemonKingPatternPreviewCue.EgoSword(
            fireStart,
            attackSeconds,
            DemonKingEgoSwordPreviewMode.CrossLaserFire));
        definition.AddCue(DemonKingPatternPreviewCue.Vfx(
            fireStart,
            attackSeconds,
            laserPrefab != null ? laserPrefab.name : "DemonKingEgoLaserVfx",
            laserResourcePath,
            Vector2.zero,
            Vector3.one,
            0f,
            DemonKingPatternPreviewShape.Rectangle("Laser damage", ForwardLineCenter, new Vector2(laserLength, laserWidth), LeftRotationDeg),
            laserPrefab));
        definition.AddCue(DemonKingPatternPreviewCue.Vfx(
            fireStart,
            attackSeconds,
            laserPrefab != null ? laserPrefab.name : "DemonKingEgoLaserVfx",
            laserResourcePath,
            Vector2.zero,
            Vector3.one,
            90f,
            DemonKingPatternPreviewShape.Rectangle("Laser damage vertical", Vector2.zero, new Vector2(laserLength, laserWidth), 90f),
            laserPrefab));
        return definition;
    }

    private void AddGroup(string title, params string[] propertyNames)
    {
        FieldGroups.Add(new DemonKingPatternPreviewFieldGroup(title, propertyNames));
    }

    private void AddMapping(
        string label,
        string bodyPropertyPath = null,
        string vfxPropertyPath = null,
        string objectVfxPropertyPath = null,
        string resourcePathPropertyPath = null,
        DemonKingPatternPreviewMappingSource source = DemonKingPatternPreviewMappingSource.PatternAsset)
    {
        MappingRows.Add(new DemonKingPatternPreviewMappingRow(
            label,
            source,
            bodyPropertyPath,
            vfxPropertyPath,
            objectVfxPropertyPath,
            resourcePathPropertyPath));

        if (source != DemonKingPatternPreviewMappingSource.PatternAsset)
            return;

        AddMappingPropertyPath(bodyPropertyPath);
        AddMappingPropertyPath(vfxPropertyPath);
        AddMappingPropertyPath(objectVfxPropertyPath);
        AddMappingPropertyPath(resourcePathPropertyPath);
    }

    private void AddMappingPropertyPath(string propertyPath)
    {
        if (string.IsNullOrWhiteSpace(propertyPath))
            return;

        MappingPropertyPaths.Add(propertyPath);
        int nestedSeparator = propertyPath.IndexOf('.');
        if (nestedSeparator > 0)
            MappingPropertyPaths.Add(propertyPath.Substring(0, nestedSeparator));
    }

    public int ResolvePhaseIndex(float timelineSeconds)
    {
        if (Phases.Count == 0)
            return -1;

        for (int i = 0; i < Phases.Count; i++)
        {
            DemonKingPatternPreviewPhase phase = Phases[i];
            if (timelineSeconds >= phase.StartSeconds && timelineSeconds < phase.EndSeconds)
                return i;
        }

        return Phases.Count - 1;
    }

    private static void AddPhase(
        DemonKingPatternPreviewDefinition definition,
        ref float startSeconds,
        DemonKingPatternPreviewPhase phase)
    {
        phase.StartSeconds = startSeconds;
        definition.Phases.Add(phase);
        if (!string.IsNullOrEmpty(phase.BodyClipName))
            definition.AddCue(DemonKingPatternPreviewCue.Body(phase));
        if (!string.IsNullOrEmpty(phase.VfxPrefabName))
            definition.AddCue(DemonKingPatternPreviewCue.Vfx(phase));
        if (phase.Shape != null)
            definition.AddCue(DemonKingPatternPreviewCue.ShapeCue(phase));
        startSeconds += phase.DurationSeconds;
    }

    private static int Int(SerializedObject serializedObject, string propertyName, int fallback)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            return fallback;

        return property.propertyType == SerializedPropertyType.Integer ? property.intValue : fallback;
    }

    private static float Float(SerializedObject serializedObject, string propertyName, float fallback)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            return fallback;

        return property.propertyType switch
        {
            SerializedPropertyType.Float => property.floatValue,
            SerializedPropertyType.Integer => property.intValue,
            _ => fallback
        };
    }

    private static float EgoSwordFloat(EgoSwordActor egoSword, string propertyName, float fallback)
    {
        if (egoSword == null)
            return fallback;

        SerializedObject serializedSword = new(egoSword);
        SerializedProperty property = serializedSword.FindProperty(propertyName);
        return property != null && property.propertyType == SerializedPropertyType.Float
            ? property.floatValue
            : fallback;
    }

    private static string EgoSwordString(EgoSwordActor egoSword, string propertyName, string fallback)
    {
        if (egoSword == null)
            return fallback;

        SerializedObject serializedSword = new(egoSword);
        SerializedProperty property = serializedSword.FindProperty(propertyName);
        return !string.IsNullOrWhiteSpace(property?.stringValue)
            ? property.stringValue
            : fallback;
    }

    private static string String(SerializedObject serializedObject, string propertyName, string fallback)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        return !string.IsNullOrWhiteSpace(property?.stringValue)
            ? property.stringValue
            : fallback;
    }

    private static string EgoSwordVfxName(EgoSwordActor egoSword, string propertyPath, string fallback)
    {
        if (egoSword == null)
            return fallback;

        SerializedObject serializedSword = new(egoSword);
        return VfxName(serializedSword, propertyPath, fallback);
    }

    private static GameObject EgoSwordVfxPrefab(EgoSwordActor egoSword, string propertyPath)
    {
        if (egoSword == null)
            return null;

        SerializedObject serializedSword = new(egoSword);
        return VfxPrefab(serializedSword, propertyPath);
    }

    private static GameObject EgoSwordObjectPrefab(EgoSwordActor egoSword, string propertyName)
    {
        if (egoSword == null)
            return null;

        SerializedObject serializedSword = new(egoSword);
        SerializedProperty property = serializedSword.FindProperty(propertyName);
        return property?.objectReferenceValue switch
        {
            GameObject gameObject => gameObject,
            Component component => component.gameObject,
            _ => null
        };
    }

    private static string BodyName(SerializedObject serializedObject, string propertyPath, string fallback)
    {
        SerializedProperty clipProperty = serializedObject.FindProperty($"{propertyPath}.clip");
        if (clipProperty?.objectReferenceValue is AnimationClip clip && clip != null)
            return clip.name;

        SerializedProperty fallbackProperty = serializedObject.FindProperty($"{propertyPath}.fallbackStateName");
        return !string.IsNullOrWhiteSpace(fallbackProperty?.stringValue)
            ? fallbackProperty.stringValue
            : fallback;
    }

    private static int BodyFrame(SerializedObject serializedObject, string propertyPath, int fallback)
    {
        SerializedProperty sampleModeProperty = serializedObject.FindProperty($"{propertyPath}.sampleMode");
        if (sampleModeProperty != null
            && sampleModeProperty.enumValueIndex == (int)DemonKingBodyFrameSampleMode.HoldLastFrame)
        {
            return DemonKingPatternPreviewPhase.LastBodyFrameIndex;
        }

        SerializedProperty frameProperty = serializedObject.FindProperty($"{propertyPath}.frameIndex");
        return frameProperty != null && frameProperty.propertyType == SerializedPropertyType.Integer
            ? frameProperty.intValue
            : fallback;
    }

    private static string VfxName(SerializedObject serializedObject, string propertyPath, string fallback)
    {
        SerializedProperty prefabProperty = serializedObject.FindProperty($"{propertyPath}.prefabOverride");
        if (prefabProperty?.objectReferenceValue is GameObject prefab && prefab != null)
            return prefab.name;

        SerializedProperty fallbackKindProperty = serializedObject.FindProperty($"{propertyPath}.fallbackKind");
        if (fallbackKindProperty == null)
            return fallback;

        return (DemonKingBuiltInVfxKind)fallbackKindProperty.enumValueIndex switch
        {
            DemonKingBuiltInVfxKind.Explosion => "DemonKingExplosionVfx",
            DemonKingBuiltInVfxKind.DarkLordExplosion2 => "DarkLordExplosion2Vfx",
            DemonKingBuiltInVfxKind.Impact => "DemonKingImpactVfx",
            DemonKingBuiltInVfxKind.GroggyRelease => "DarkLordGroggyReleaseVfx",
            DemonKingBuiltInVfxKind.EyeFlash => "DemonKingEyeLightVfx",
            DemonKingBuiltInVfxKind.Stab => "DemonKingStabVfx",
            DemonKingBuiltInVfxKind.Slash => "DarkLordSlashVfx",
            DemonKingBuiltInVfxKind.ChargeLoop => "DemonChargeEffectVfx",
            DemonKingBuiltInVfxKind.ChargeDisappear => "DemonChargeEffectVfx",
            DemonKingBuiltInVfxKind.SwordSpin => "SwordSpin4FrameVfx",
            DemonKingBuiltInVfxKind.EgoSwordAttack => "EgoSwordAttackVfx",
            DemonKingBuiltInVfxKind.HomingStock => "HomingMagicBaltStockVfx",
            DemonKingBuiltInVfxKind.HomingProjectile => "HomingMagicBaltProjectileVfx",
            _ => fallback
        };
    }

    private static GameObject VfxPrefab(SerializedObject serializedObject, string propertyPath)
    {
        SerializedProperty prefabProperty = serializedObject.FindProperty($"{propertyPath}.prefabOverride");
        return prefabProperty?.objectReferenceValue as GameObject;
    }

    private static string ObjectPrefabName(SerializedObject serializedObject, string propertyPath, string fallback)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyPath);
        return property?.objectReferenceValue is GameObject prefab && prefab != null
            ? prefab.name
            : fallback;
    }

    private static GameObject ObjectPrefab(SerializedObject serializedObject, string propertyPath)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyPath);
        return property?.objectReferenceValue as GameObject;
    }

    private static DemonKingVfxSocketId VfxSocket(SerializedObject serializedObject, string propertyPath, DemonKingVfxSocketId fallback)
    {
        SerializedProperty socketProperty = serializedObject.FindProperty($"{propertyPath}.socketId");
        return socketProperty != null
            ? (DemonKingVfxSocketId)socketProperty.enumValueIndex
            : fallback;
    }

    private static Vector2 VfxFallbackOffset(SerializedObject serializedObject, string propertyPath, Vector2 fallback)
    {
        SerializedProperty offsetProperty = serializedObject.FindProperty($"{propertyPath}.fallbackLeftOffset");
        return offsetProperty != null && offsetProperty.propertyType == SerializedPropertyType.Vector2
            ? offsetProperty.vector2Value
            : fallback;
    }

    private static Vector3 VfxScale(SerializedObject serializedObject, string propertyPath)
    {
        SerializedProperty scaleProperty = serializedObject.FindProperty($"{propertyPath}.scale");
        if (scaleProperty == null || scaleProperty.propertyType != SerializedPropertyType.Vector3)
            return Vector3.one;

        Vector3 scale = scaleProperty.vector3Value;
        return scale == Vector3.zero ? Vector3.one : scale;
    }

    private static float VfxRotation(SerializedObject serializedObject, string propertyPath)
    {
        SerializedProperty rotationProperty = serializedObject.FindProperty($"{propertyPath}.rotationOffsetDeg");
        return rotationProperty != null && rotationProperty.propertyType == SerializedPropertyType.Float
            ? rotationProperty.floatValue
            : 0f;
    }
}



