using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public enum DemonKingBodyFrameSampleMode
{
    PlayFromStart,
    HoldFirstFrame,
    HoldFrame,
    HoldLastFrame
}

public enum DemonKingBuiltInVfxKind
{
    None,
    Explosion,
    DarkLordExplosion2,
    Impact,
    GroggyRelease,
    EyeFlash,
    Stab,
    Slash,
    ChargeLoop,
    ChargeDisappear,
    SwordSpin,
    EgoSwordAttack,
    HomingStock,
    HomingProjectile
}

// 책임: 마왕 몸체 애니메이션 클립과 fallback state/sample 방식을 직렬화해 패턴 로직에 전달한다.
[Serializable]
public struct DemonKingBodyAnimationRef
{
    [SerializeField] private AnimationClip clip;
    [SerializeField] private DemonKingBodyFrameSampleMode sampleMode;
    [SerializeField] private int frameIndex;
    [SerializeField] private string fallbackStateName;

    public AnimationClip Clip => clip;
    public DemonKingBodyFrameSampleMode SampleMode => sampleMode;
    public int FrameIndex => Mathf.Max(0, frameIndex);
    public string FallbackStateName => fallbackStateName;
    public string StateName => clip != null ? clip.name : fallbackStateName;

    public static DemonKingBodyAnimationRef State(
        string fallbackStateName,
        DemonKingBodyFrameSampleMode sampleMode = DemonKingBodyFrameSampleMode.PlayFromStart,
        int frameIndex = 0)
    {
        return new DemonKingBodyAnimationRef
        {
            clip = null,
            sampleMode = sampleMode,
            frameIndex = Mathf.Max(0, frameIndex),
            fallbackStateName = fallbackStateName
        };
    }
}

// 책임: 마왕 패턴 VFX의 prefab override, built-in fallback, socket, 크기/회전 설정을 보관한다.
[Serializable]
public struct DemonKingVfxCueRef
{
    [SerializeField] private GameObject prefabOverride;
    [SerializeField] private DemonKingBuiltInVfxKind fallbackKind;
    [SerializeField] private DemonKingVfxSocketId socketId;
    [SerializeField] private Vector2 fallbackLeftOffset;
    [SerializeField] private Vector2 targetSize;
    [SerializeField] private Vector3 scale;
    [SerializeField] private float rotationOffsetDeg;
    [SerializeField] private bool flipX;
    [SerializeField] private bool leaveFragment;

    public GameObject PrefabOverride => prefabOverride;
    public DemonKingBuiltInVfxKind FallbackKind => fallbackKind;
    public DemonKingVfxSocketId SocketId => socketId;
    public Vector2 FallbackLeftOffset => fallbackLeftOffset;
    public Vector2 TargetSize => targetSize;
    public Vector3 Scale => scale == Vector3.zero ? Vector3.one : scale;
    public float RotationOffsetDeg => rotationOffsetDeg;
    public bool FlipX => flipX;
    public bool LeaveFragment => leaveFragment;
    public bool IsConfigured => prefabOverride != null || fallbackKind != DemonKingBuiltInVfxKind.None;

    public Vector2 ResolveTargetSize(float fallbackDiameter)
    {
        return targetSize.sqrMagnitude > 0.0001f
            ? targetSize
            : new Vector2(fallbackDiameter, fallbackDiameter);
    }

    public Vector2 ResolveScaledTargetSize(float fallbackDiameter)
    {
        Vector2 resolvedSize = ResolveTargetSize(fallbackDiameter);
        Vector3 resolvedScale = Scale;
        return new Vector2(
            resolvedSize.x * Mathf.Max(0.01f, Mathf.Abs(resolvedScale.x)),
            resolvedSize.y * Mathf.Max(0.01f, Mathf.Abs(resolvedScale.y)));
    }

    public Vector2 ResolveOptionalScaledTargetSize(float fallbackDiameter)
    {
        Vector3 resolvedScale = Scale;
        bool hasExplicitSize = targetSize.sqrMagnitude > 0.0001f;
        bool hasExplicitScale =
            Mathf.Abs(resolvedScale.x - 1f) > 0.001f ||
            Mathf.Abs(resolvedScale.y - 1f) > 0.001f;
        if (!hasExplicitSize && !hasExplicitScale)
            return Vector2.zero;

        return ResolveScaledTargetSize(fallbackDiameter);
    }

    public static DemonKingVfxCueRef BuiltIn(
        DemonKingBuiltInVfxKind fallbackKind,
        DemonKingVfxSocketId socketId,
        Vector2 fallbackLeftOffset,
        Vector2 targetSize,
        float rotationOffsetDeg = 0f,
        bool leaveFragment = true)
    {
        return new DemonKingVfxCueRef
        {
            prefabOverride = null,
            fallbackKind = fallbackKind,
            socketId = socketId,
            fallbackLeftOffset = fallbackLeftOffset,
            targetSize = targetSize,
            scale = Vector3.one,
            rotationOffsetDeg = rotationOffsetDeg,
            flipX = false,
            leaveFragment = leaveFragment
        };
    }
}

// 책임: groggy 회복 반격의 검/손 분기별 자세, 반격 애니메이션, 충격 VFX 설정을 보관한다.
[Serializable]
public struct GroggyCounterBranchVisual
{
    [SerializeField] private DemonKingBodyAnimationRef groggyPoseAnimation;
    [SerializeField] private DemonKingBodyAnimationRef counterAnimation;
    [SerializeField] private DemonKingVfxCueRef counterImpactVfx;
    [SerializeField] private DemonKingVfxSocketId eyeFlashSocket;
    [SerializeField] private Vector2 eyeFlashFallbackLeftOffset;
    [SerializeField] private Vector2 eyeFlashSize;

    public DemonKingBodyAnimationRef GroggyPoseAnimation => groggyPoseAnimation;
    public DemonKingBodyAnimationRef CounterAnimation => counterAnimation;
    public DemonKingVfxCueRef CounterImpactVfx => counterImpactVfx;
    public DemonKingVfxSocketId EyeFlashSocket => eyeFlashSocket;
    public Vector2 EyeFlashFallbackLeftOffset => eyeFlashFallbackLeftOffset;
    public Vector2 EyeFlashSize => eyeFlashSize.sqrMagnitude > 0.0001f ? eyeFlashSize : new Vector2(2.2f, 2.2f);

    public static GroggyCounterBranchVisual SwordDefault()
    {
        return new GroggyCounterBranchVisual
        {
            groggyPoseAnimation = DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordGroggyState, DemonKingBodyFrameSampleMode.HoldFirstFrame),
            counterAnimation = DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordGroggyCounterState),
            counterImpactVfx = DemonKingVfxCueRef.BuiltIn(
                DemonKingBuiltInVfxKind.GroggyRelease,
                DemonKingVfxSocketId.SwordCounterOrigin,
                new Vector2(0f, -0.5f),
                new Vector2(5.5f, 5.5f),
                leaveFragment: false),
            eyeFlashSocket = DemonKingVfxSocketId.EyeFlashSecondary,
            eyeFlashFallbackLeftOffset = new Vector2(-0.15f, 0.75f),
            eyeFlashSize = new Vector2(2.2f, 2.2f)
        };
    }

    public static GroggyCounterBranchVisual HandDefault()
    {
        return new GroggyCounterBranchVisual
        {
            groggyPoseAnimation = DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandGroggyState, DemonKingBodyFrameSampleMode.HoldFirstFrame),
            counterAnimation = DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandGroggyCounterState),
            counterImpactVfx = DemonKingVfxCueRef.BuiltIn(
                DemonKingBuiltInVfxKind.Impact,
                DemonKingVfxSocketId.HandCounterImpact,
                new Vector2(0f, -0.5f),
                new Vector2(5.5f, 5.5f),
                leaveFragment: true),
            eyeFlashSocket = DemonKingVfxSocketId.EyeFlash,
            eyeFlashFallbackLeftOffset = new Vector2(0f, 0.7f),
            eyeFlashSize = new Vector2(2.2f, 2.2f)
        };
    }
}

// 책임: 마왕 보스 능력들이 공유하는 타겟, 이동, 경고, 피해, 연출 유틸리티를 제공한다.
public abstract class AbilityLogic_DemonKingBase : AbilityLogic
{
    private static readonly RaycastHit2D[] WallHitBuffer = new RaycastHit2D[12];
    protected static readonly Color AttackSquareColor = new(1f, 0.75f, 0.15f, 0.55f);

    [System.Serializable]
    public struct JumpMotionProfile
    {
        [Range(0.01f, 1f)] public float travelEndNormalized;
        [Range(0.01f, 1f)] public float holdEndNormalized;
        [Range(0.01f, 1f)] public float preDropEndNormalized;
        [Range(0f, 1f)] public float preDropHeightScale;
        [Min(0.01f)] public float travelEaseOutPower;
        [Min(0.01f)] public float landingDropSharpness;

        public static JumpMotionProfile Default => new()
        {
            travelEndNormalized = 0.28f,
            holdEndNormalized = 0.86f,
            preDropEndNormalized = 0.96f,
            preDropHeightScale = 0.9f,
            travelEaseOutPower = 2.2f,
            landingDropSharpness = 0.22f
        };

        public JumpMotionProfile Normalized()
        {
            float travelEnd = Mathf.Clamp(travelEndNormalized, 0.01f, 0.98f);
            float holdEnd = Mathf.Clamp(holdEndNormalized, travelEnd, 0.99f);
            float preDropEnd = Mathf.Clamp(preDropEndNormalized, holdEnd, 0.999f);
            return new JumpMotionProfile
            {
                travelEndNormalized = travelEnd,
                holdEndNormalized = holdEnd,
                preDropEndNormalized = preDropEnd,
                preDropHeightScale = Mathf.Clamp01(preDropHeightScale),
                travelEaseOutPower = Mathf.Max(0.01f, travelEaseOutPower),
                landingDropSharpness = Mathf.Max(0.01f, landingDropSharpness)
            };
        }
    }

    // 책임: 선형 공격 구역의 중심, 크기, 회전값을 피해/경고 처리에 전달한다.
    protected readonly struct LineArea
    {
        public Vector2 Center { get; }
        public Vector2 Size { get; }
        public float RotationDeg { get; }
        public float Length => Size.x;

        public LineArea(Vector2 center, Vector2 size, float rotationDeg)
        {
            Center = center;
            Size = size;
            RotationDeg = rotationDeg;
        }
    }

    protected static DemonKingController GetDemonKing(AbilitySystem system)
    {
        return system != null ? system.GetComponent<DemonKingController>() : null;
    }

    protected static void SpeakPattern(
        DemonKingController demon,
        BossSpeechSituationEnum situation,
        float duration = 2f)
    {
        if (demon != null)
            demon.TrySpeakPattern(situation, duration);
    }

    protected static void SpeakPatternAt(
        DemonKingController demon,
        BossSpeechSituationEnum situation,
        Func<Vector3> anchorPositionResolver,
        Vector3 offsetDelta,
        float duration = 2f)
    {
        if (demon != null && anchorPositionResolver != null)
            demon.TrySpeakPatternAt(situation, duration, anchorPositionResolver, offsetDelta);
    }

    protected static void SpeakPatternAt(
        DemonKingController demon,
        BossSpeechSituationEnum situation,
        Func<Vector3> anchorPositionResolver,
        Func<Quaternion> anchorRotationResolver,
        Vector3 offsetDelta,
        float duration = 2f)
    {
        if (demon != null && anchorPositionResolver != null && anchorRotationResolver != null)
            demon.TrySpeakPatternAt(situation, duration, anchorPositionResolver, anchorRotationResolver, offsetDelta);
    }

    protected static void SpeakPatternAt(
        DemonKingController demon,
        BossSpeechSituationEnum situation,
        Transform anchor,
        Vector3 offsetDelta,
        float duration = 2f)
    {
        if (demon != null && anchor != null)
            demon.TrySpeakPatternAt(situation, duration, anchor, offsetDelta);
    }

    protected static string ResolveBodyStateName(DemonKingBodyAnimationRef animationRef, string fallbackStateName)
    {
        string stateName = animationRef.StateName;
        return string.IsNullOrWhiteSpace(stateName) ? fallbackStateName : stateName;
    }

    protected static bool PlayBodyAnimation(
        DemonKingController demon,
        DemonKingBodyAnimationRef animationRef,
        string fallbackStateName,
        bool allowDuringGroggy = false,
        bool allowDuringFinalDesperation = false,
        bool oncePerPattern = false)
    {
        if (demon == null)
            return false;

        string stateName = ResolveBodyStateName(animationRef, fallbackStateName);
        if (string.IsNullOrWhiteSpace(stateName))
            return false;

        return animationRef.SampleMode switch
        {
            DemonKingBodyFrameSampleMode.HoldFirstFrame => oncePerPattern
                ? demon.HoldPatternAnimationFirstFrameOncePerPattern(stateName, allowDuringGroggy, allowDuringFinalDesperation)
                : demon.HoldPatternAnimationFirstFrame(stateName, allowDuringGroggy, allowDuringFinalDesperation),
            DemonKingBodyFrameSampleMode.HoldFrame => demon.HoldPatternAnimationFrame(
                stateName,
                animationRef.FrameIndex,
                allowDuringGroggy,
                allowDuringFinalDesperation),
            DemonKingBodyFrameSampleMode.HoldLastFrame => demon.HoldPatternAnimationLastFrame(
                stateName,
                allowDuringGroggy,
                allowDuringFinalDesperation),
            _ => oncePerPattern
                ? demon.PlayPatternAnimationOncePerPattern(stateName, allowDuringGroggy, allowDuringFinalDesperation)
                : demon.PlayPatternAnimation(stateName, allowDuringGroggy, allowDuringFinalDesperation)
        };
    }

    protected static bool HoldBodyAnimationLastFrame(
        DemonKingController demon,
        DemonKingBodyAnimationRef animationRef,
        string fallbackStateName,
        bool allowDuringGroggy = false,
        bool allowDuringFinalDesperation = false)
    {
        return demon != null
            && demon.HoldPatternAnimationLastFrame(
                ResolveBodyStateName(animationRef, fallbackStateName),
                allowDuringGroggy,
                allowDuringFinalDesperation);
    }

    protected static float ResolveBodyAnimationLastFrameDelay(
        DemonKingController demon,
        DemonKingBodyAnimationRef animationRef,
        string fallbackStateName,
        float fallbackSeconds = 0.08333334f)
    {
        if (demon == null)
            return Mathf.Max(0f, fallbackSeconds);

        return demon.ResolvePatternAnimationLastFrameStartDelay(
            ResolveBodyStateName(animationRef, fallbackStateName),
            fallbackSeconds);
    }

    protected static void ShowRectangleWarning(
        DemonKingController demon,
        Vector2 center,
        Vector2 size,
        float rotationDeg,
        float duration)
    {
        demon.GetTelegraphService()?.SpawnDetachedView(
            AttackTelegraphSpecUtility.WithThinWarningOutline(
                AttackTelegraphSpec.CreateRectangle(center, size, rotationDeg, duration, demon.DefaultWarningStyle)));
    }

    protected static void ShowCircleWarning(
        DemonKingController demon,
        Vector2 center,
        float diameter,
        float duration)
    {
        demon.GetTelegraphService()?.SpawnDetachedView(
            AttackTelegraphSpecUtility.WithThinWarningOutline(
                DemonKingCombatUtil.CreateTopDownCircleWarningSpec(demon, center, diameter, duration)));
    }

    protected static void ShowSectorWarning(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float radius,
        float angleDeg,
        float duration)
    {
        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        demon.GetTelegraphService()?.SpawnDetachedView(
            AttackTelegraphSpecUtility.WithThinWarningOutline(
                AttackTelegraphSpec.CreateSector(
                    origin,
                    radius,
                    angleDeg,
                    DemonKingCombatUtil.RotationDeg(safeDirection),
                    duration,
                    demon.DefaultWarningStyle)));
    }

    protected static IAttackTelegraphHandle ShowSectorWarningView(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float radius,
        float angleDeg,
        float duration,
        AttackTelegraphStyle style = null)
    {
        if (demon == null)
            return null;

        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        AttackTelegraphSpec spec = AttackTelegraphSpec.CreateSector(
            origin,
            radius,
            angleDeg,
            DemonKingCombatUtil.RotationDeg(safeDirection),
            duration,
            style != null ? style : demon.DefaultWarningStyle);
        return demon.GetTelegraphService()?.SpawnDetachedView(
            AttackTelegraphSpecUtility.WithThinWarningOutline(spec).WithManualRelease());
    }

    protected static void UpdateSectorWarning(
        IAttackTelegraphHandle view,
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float radius,
        float angleDeg,
        float duration,
        AttackTelegraphStyle style = null)
    {
        if (view == null || demon == null)
            return;

        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        view.UpdateGeometry(AttackTelegraphSpecUtility.WithThinWarningOutline(
            AttackTelegraphSpec.CreateSector(
                origin,
                radius,
                angleDeg,
                DemonKingCombatUtil.RotationDeg(safeDirection),
                duration,
                style != null ? style : demon.DefaultWarningStyle)));
    }

    protected static AttackTelegraphStyle CreateRuntimeWarningStyle(
        AttackTelegraphStyle source,
        bool blinkFromStart)
    {
        AttackTelegraphStyle style = ScriptableObject.CreateInstance<AttackTelegraphStyle>();
        if (source != null)
        {
            style.fillColorStart = source.fillColorStart;
            style.fillColorEnd = source.fillColorEnd;
            style.borderColorStart = source.borderColorStart;
            style.borderColorEnd = source.borderColorEnd;
            style.progressCurve = source.progressCurve;
            style.blinkFrequency = source.blinkFrequency;
            style.blinkAlphaMin = source.blinkAlphaMin;
            style.scaleFillWithProgress = source.scaleFillWithProgress;
            style.fillScaleStart = source.fillScaleStart;
            style.fillScaleEnd = source.fillScaleEnd;
            style.fillAnchor = source.fillAnchor;
        }

        style.blinkStartNormalized = blinkFromStart ? 0f : 1f;
        if (!blinkFromStart)
            style.blinkFrequency = 0f;
        return style;
    }

    protected static void PlayPatternSound(
        DemonKingController demon,
        SoundRef sound,
        Vector2 position,
        UnityEngine.Object sourceObject,
        GameObject target = null)
    {
        if (demon == null || !sound.IsSet)
            return;

        SoundPlaybackUtility.Play(
            sound,
            instigator: demon.gameObject,
            causer: demon.gameObject,
            target: target != null ? target : demon.CurrentTarget != null ? demon.CurrentTarget.gameObject : null,
            position: position,
            sourceObject: sourceObject != null ? sourceObject : demon);
    }

    protected static void PlayPatternShake(
        DemonKingController demon,
        CameraShakeHook shake,
        Vector2 direction,
        string debugReason)
    {
        if (demon == null)
            return;

        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
        shake.TryPlay(demon.gameObject, safeDirection, debugReason: debugReason);
    }

    protected static bool TryPlayTimedCircleDamage(
        DemonKingAnimationClipVisual visual,
        DemonKingController demon,
        Vector2 center,
        float diameter,
        float damage,
        float knockback,
        SoundRef impactSound,
        CameraShakeHook impactCameraShake,
        UnityEngine.Object sourceObject,
        string debugReason,
        bool useTopDownEllipseFallback = false)
    {
        if (demon == null)
            return false;

        CombatHitPayload payload = DemonKingCombatUtil.MakePayload(
            demon,
            demon.DefaultDamageEffect,
            damage,
            knockback);
        bool presentationPlayed = false;
        void PlayPresentationOnce()
        {
            if (presentationPlayed)
                return;

            presentationPlayed = true;
            PlayPatternSound(demon, impactSound, center, sourceObject);
            PlayPatternShake(demon, impactCameraShake, Vector2.down, debugReason);
        }

        bool timed = DemonKingPatternVfx.TryPlayCircleTimedHit(
            visual,
            demon,
            diameter,
            payload,
            null,
            PlayPresentationOnce);
        if (timed)
            return true;

        PlayPresentationOnce();
        if (useTopDownEllipseFallback)
        {
            DemonKingCombatUtil.ApplyTopDownEllipseDamage(
                demon,
                center,
                diameter,
                demon.DefaultDamageEffect,
                damage,
                knockbackImpulse: knockback);
        }
        else
        {
            DemonKingCombatUtil.ApplyCircleDamage(
                demon,
                center,
                diameter * 0.5f,
                demon.DefaultDamageEffect,
                damage,
                knockbackImpulse: knockback);
        }

        return false;
    }

    protected static IEnumerator RunLungeContactDamage(
        DemonKingController demon,
        AbilityMotionController2D motion,
        Vector2 start,
        Vector2 direction,
        float distance,
        float duration,
        float hitWidth,
        float damage,
        float knockback,
        AbilitySpec spec,
        bool showAttackPrimitive = true,
        float lungeEaseOutPower = 2f,
        Action<float> onTravelProgress = null)
    {
        demon?.BeginBodyAfterimage();

        if (motion != null)
            motion.StartLunge(start, direction, distance, duration, lungeEaseOutPower);
        else
            demon.transform.position = start + direction * distance;

        try
        {
            if (showAttackPrimitive)
            {
                DemonKingPrimitiveVisual.SpawnSquare(
                    start + direction * (distance * 0.5f),
                    new Vector2(Mathf.Max(0.1f, distance), hitWidth),
                    DemonKingCombatUtil.RotationDeg(direction),
                    duration,
                    AttackSquareColor,
                    "DemonKing_LungeSquareAttack");
            }

            HashSet<GameObject> damagedTargets = new();
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (IsAbilityCancelled(spec))
                    yield break;

                if (onTravelProgress != null)
                {
                    float progress = distance > 0.0001f
                        ? Vector2.Dot((Vector2)demon.transform.position - start, direction) / distance
                        : 1f;
                    onTravelProgress(Mathf.Clamp01(progress));
                }

                Vector2 center = (Vector2)demon.transform.position + direction * 0.6f;
                DemonKingCombatUtil.ApplyRectangleDamage(
                    demon,
                    center,
                    new Vector2(1.25f, hitWidth),
                    DemonKingCombatUtil.RotationDeg(direction),
                    demon.DefaultDamageEffect,
                    damage,
                    damagedTargets,
                    knockback);

                elapsed += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
        }
        finally
        {
            demon?.StopBodyAfterimage();
        }
    }

    protected static IEnumerator RunParabolicPatternJump(
        DemonKingController demon,
        Vector2 start,
        Vector2 target,
        float duration,
        float arcHeight,
        JumpMotionProfile jumpMotionProfile,
        float landingFrameSwitchRatio,
        AbilitySpec spec)
    {
        return RunParabolicPatternJump(
            demon,
            start,
            target,
            duration,
            arcHeight,
            jumpMotionProfile,
            landingFrameSwitchRatio,
            spec,
            DemonKingBodyAnimationRef.State(
                DemonKingController.DarkLordHandJumpAttackState,
                DemonKingBodyFrameSampleMode.HoldFirstFrame),
            DemonKingController.DarkLordHandJumpAttackState);
    }

    protected static IEnumerator RunParabolicPatternJump(
        DemonKingController demon,
        Vector2 start,
        Vector2 target,
        float duration,
        float arcHeight,
        JumpMotionProfile jumpMotionProfile,
        float landingFrameSwitchRatio,
        AbilitySpec spec,
        DemonKingBodyAnimationRef travelAnimation,
        string travelFallbackState)
    {
        if (demon == null)
            yield break;

        float safeDuration = Mathf.Max(0.01f, duration);
        float safeArcHeight = Mathf.Max(0f, arcHeight);
        JumpMotionProfile safeProfile = jumpMotionProfile.Normalized();
        _ = landingFrameSwitchRatio;
        PlayBodyAnimation(
            demon,
            travelAnimation,
            string.IsNullOrWhiteSpace(travelFallbackState)
                ? DemonKingController.DarkLordHandJumpAttackState
                : travelFallbackState);

        demon.BeginSafeJump();
        try
        {
            float elapsed = 0f;
            while (elapsed < safeDuration)
            {
                if (IsAbilityCancelled(spec)) yield break;
                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / safeDuration);
                float horizontalProgress = ResolveDemonKingJumpGroundProgress(normalizedTime, safeProfile);
                Vector2 groundPosition = Vector2.Lerp(start, target, horizontalProgress);
                float height = ResolveDemonKingJumpHeight(normalizedTime, safeArcHeight, safeProfile);
                demon.SetSafeJumpPose(groundPosition, height);
                yield return null;
            }
            demon.CompleteSafeJump();
        }
        finally { demon.CancelSafeJump(); }
    }

    private static float ResolveDemonKingJumpGroundProgress(float normalizedTime, JumpMotionProfile profile)
    {
        float clampedTime = Mathf.Clamp01(normalizedTime);
        if (clampedTime >= profile.travelEndNormalized)
            return 1f;

        float travelProgress = Mathf.Clamp01(clampedTime / profile.travelEndNormalized);
        return 1f - Mathf.Pow(1f - travelProgress, profile.travelEaseOutPower);
    }

    private static float ResolveDemonKingJumpHeight(float normalizedTime, float maxHeight, JumpMotionProfile profile)
    {
        float safeHeight = Mathf.Max(0f, maxHeight);
        if (safeHeight <= 0f)
            return 0f;

        float clampedTime = Mathf.Clamp01(normalizedTime);
        if (clampedTime <= profile.travelEndNormalized)
        {
            float travelProgress = Mathf.Clamp01(clampedTime / profile.travelEndNormalized);
            float easedProgress = 1f - Mathf.Pow(1f - travelProgress, profile.travelEaseOutPower);
            return Mathf.Lerp(0f, safeHeight, easedProgress);
        }

        if (clampedTime <= profile.holdEndNormalized)
            return safeHeight;

        if (clampedTime <= profile.preDropEndNormalized)
        {
            float preDropProgress = Mathf.InverseLerp(
                profile.holdEndNormalized,
                profile.preDropEndNormalized,
                clampedTime);
            return Mathf.Lerp(safeHeight, safeHeight * profile.preDropHeightScale, preDropProgress);
        }

        float dropProgress = Mathf.InverseLerp(profile.preDropEndNormalized, 1f, clampedTime);
        float easedDrop = Mathf.Pow(Mathf.Clamp01(dropProgress), profile.landingDropSharpness);
        return Mathf.Lerp(safeHeight * profile.preDropHeightScale, 0f, easedDrop);
    }

    protected static IAttackTelegraphHandle ShowLineWarning(
        DemonKingController demon,
        Vector2 start,
        Vector2 end,
        float width,
        float duration,
        AttackTelegraphStyle style = null)
    {
        Vector2 delta = end - start;
        float length = Mathf.Max(0.1f, delta.magnitude);
        Vector2 direction = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.right;
        Vector2 center = start + direction * (length * 0.5f);
        AttackTelegraphSpec spec = AttackTelegraphSpec.CreateRectangle(
            center,
            new Vector2(length, width),
            DemonKingCombatUtil.RotationDeg(direction),
            duration,
            style != null ? style : demon.DefaultWarningStyle);

        return demon.GetTelegraphService()?.SpawnDetachedView(
            AttackTelegraphSpecUtility.WithThinWarningOutline(spec).WithManualRelease());
    }

    protected static void UpdateLineWarning(
        IAttackTelegraphHandle view,
        DemonKingController demon,
        Vector2 start,
        Vector2 end,
        float width,
        float duration,
        AttackTelegraphStyle style = null)
    {
        if (view == null)
            return;

        Vector2 delta = end - start;
        float length = Mathf.Max(0.1f, delta.magnitude);
        Vector2 direction = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.right;
        Vector2 center = start + direction * (length * 0.5f);
        view.UpdateGeometry(AttackTelegraphSpecUtility.WithThinWarningOutline(
            AttackTelegraphSpec.CreateRectangle(
                center,
                new Vector2(length, width),
                DemonKingCombatUtil.RotationDeg(direction),
                duration,
                style != null ? style : demon.DefaultWarningStyle)));
    }

    // Projectile warnings continue through the target to the first wall.
    protected static Vector2 ResolveProjectileWarningEnd(DemonKingController demon, Vector2 origin, Vector2 target, float range = 40f)
    {
        Vector2 delta = target - origin;
        Vector2 direction = delta.sqrMagnitude > 0.0001f ? delta.normalized : demon.GetDirectionToTargetOrFacing(origin);
        return origin + direction * ResolveWallDistance(demon, origin, direction, range);
    }

    protected static LineArea ResolveForwardLineArea(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float width,
        float fallbackLength = 40f)
    {
        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        float length = ResolveWallDistance(demon, origin, safeDirection, fallbackLength);
        Vector2 center = origin + safeDirection * (length * 0.5f);
        return new LineArea(center, new Vector2(Mathf.Max(0.1f, length), width), DemonKingCombatUtil.RotationDeg(safeDirection));
    }

    protected static LineArea ResolveFullLineArea(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float width,
        float fallbackLength = 40f)
    {
        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        float forward = ResolveWallDistance(demon, origin, safeDirection, fallbackLength * 0.5f);
        float backward = ResolveWallDistance(demon, origin, -safeDirection, fallbackLength * 0.5f);
        float length = Mathf.Max(0.1f, forward + backward);
        Vector2 center = origin + safeDirection * ((forward - backward) * 0.5f);
        return new LineArea(center, new Vector2(length, width), DemonKingCombatUtil.RotationDeg(safeDirection));
    }

    protected static float ResolveWallDistance(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float fallbackDistance)
    {
        if (demon == null)
            return fallbackDistance;

        ContactFilter2D filter = new();
        filter.SetLayerMask(demon.WallMask);
        filter.useLayerMask = true;
        filter.useTriggers = false;

        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        int hitCount = Physics2D.Raycast(origin, safeDirection, filter, WallHitBuffer, fallbackDistance);
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = WallHitBuffer[i];
            if (hit.collider == null || hit.collider.isTrigger)
                continue;

            nearestDistance = Mathf.Min(nearestDistance, hit.distance);
        }

        return float.IsInfinity(nearestDistance) ? fallbackDistance : Mathf.Max(0.1f, nearestDistance);
    }

    protected static float ResolveWallStoppedDistance(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float fallbackDistance,
        float bodyCastRadius,
        float skinWidth)
    {
        if (demon == null)
            return Mathf.Max(0.1f, fallbackDistance);

        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        float safeFallback = Mathf.Max(0.1f, fallbackDistance);
        float safeRadius = Mathf.Max(0.01f, bodyCastRadius);
        float safeSkin = Mathf.Max(0f, skinWidth);

        if (TryResolveWallProbeStoppedDistance(demon, origin, safeDirection, safeFallback, safeSkin, out float probeDistance))
            return probeDistance;

        ContactFilter2D filter = new();
        filter.SetLayerMask(demon.WallMask);
        filter.useLayerMask = true;
        filter.useTriggers = false;

        int hitCount = Physics2D.CircleCast(origin, safeRadius, safeDirection, filter, WallHitBuffer, safeFallback);
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = WallHitBuffer[i];
            if (hit.collider == null || hit.collider.isTrigger)
                continue;

            nearestDistance = Mathf.Min(nearestDistance, hit.distance);
        }

        if (float.IsInfinity(nearestDistance))
            return safeFallback;

        return Mathf.Clamp(nearestDistance - safeSkin, 0.1f, safeFallback);
    }

    private static bool TryResolveWallProbeStoppedDistance(
        DemonKingController demon,
        Vector2 origin,
        Vector2 direction,
        float fallbackDistance,
        float skinWidth,
        out float stoppedDistance)
    {
        stoppedDistance = 0f;
        Collider2D probe = demon != null ? demon.WallRushCollisionProbe : null;
        if (probe == null || !probe.enabled || !probe.gameObject.activeInHierarchy)
            return false;

        Vector2 rootPosition = demon.transform.position;
        if ((rootPosition - origin).sqrMagnitude > 0.01f)
            return false;

        ContactFilter2D filter = new();
        filter.SetLayerMask(demon.WallMask);
        filter.useLayerMask = true;
        filter.useTriggers = false;

        int hitCount = probe.Cast(direction, filter, WallHitBuffer, fallbackDistance);
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = WallHitBuffer[i];
            if (hit.collider == null || hit.collider.isTrigger)
                continue;

            nearestDistance = Mathf.Min(nearestDistance, hit.distance);
        }

        if (float.IsInfinity(nearestDistance))
            return false;

        stoppedDistance = Mathf.Clamp(nearestDistance - skinWidth, 0.1f, fallbackDistance);
        return true;
    }

    protected static float SecondsForSpeed(float distance, float speed, float fallbackSeconds)
    {
        if (distance <= 0f || speed <= 0f)
            return fallbackSeconds;

        return Mathf.Max(0.01f, distance / speed);
    }

    protected static IAttackTelegraphHandle ShowLineAreaWarning(
        DemonKingController demon,
        LineArea line,
        float duration,
        bool applyAdditionalWallClipping = true,
        bool manualRelease = false)
    {
        AttackTelegraphSpec spec = AttackTelegraphSpec.CreateRectangle(
            line.Center,
            line.Size,
            line.RotationDeg,
            duration,
            demon.DefaultWarningStyle);

        if (manualRelease)
            spec = spec.WithManualRelease();

        return demon.GetTelegraphService()?.SpawnDetachedView(
            applyAdditionalWallClipping
                ? AttackTelegraphSpecUtility.WithThinWarningOutline(spec)
                : AttackTelegraphSpecUtility.WithThinWarningOutlineOnly(spec));
    }

    protected static void UpdateLineAreaWarning(
        IAttackTelegraphHandle view,
        DemonKingController demon,
        LineArea line,
        float duration,
        bool applyAdditionalWallClipping = true)
    {
        AttackTelegraphSpec spec = AttackTelegraphSpec.CreateRectangle(
            line.Center,
            line.Size,
            line.RotationDeg,
            duration,
            demon.DefaultWarningStyle);

        view?.UpdateGeometry(
            applyAdditionalWallClipping
                ? AttackTelegraphSpecUtility.WithThinWarningOutline(spec)
                : AttackTelegraphSpecUtility.WithThinWarningOutlineOnly(spec));
    }

    protected static void ApplyLineAreaDamage(
        DemonKingController demon,
        LineArea line,
        float damage,
        HashSet<GameObject> damagedTargets = null,
        float knockback = 0f,
        DemonKingCombatUtil.DamageCooldownRegistry damageCooldowns = null,
        float damageIntervalSeconds = 0f)
    {
        DemonKingCombatUtil.ApplyRectangleDamage(
            demon,
            line.Center,
            line.Size,
            line.RotationDeg,
            demon.DefaultDamageEffect,
            damage,
            damagedTargets,
            knockback,
            damageCooldowns,
            damageIntervalSeconds);
    }

    protected static List<Vector2> CreateLineAreaExplosionPoints(LineArea line, float spacing)
    {
        List<Vector2> points = new();
        float safeSpacing = Mathf.Max(0.1f, spacing);
        int pointCount = Mathf.Max(1, Mathf.CeilToInt(line.Length / safeSpacing) + 1);
        Vector2 direction = DirectionFromRotation(line.RotationDeg);
        Vector2 start = line.Center - direction * (line.Length * 0.5f);
        Vector2 end = line.Center + direction * (line.Length * 0.5f);

        for (int i = 0; i < pointCount; i++)
        {
            float t = pointCount == 1 ? 0.5f : i / (float)(pointCount - 1);
            points.Add(Vector2.Lerp(start, end, t));
        }

        return points;
    }

    protected static Vector2 DirectionFromRotation(float rotationDeg)
    {
        float radians = rotationDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)).normalized;
    }
}
