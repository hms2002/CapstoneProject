using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingWallBounceRush : AbilityLogic_DemonKingWallBounceRush
{
}

// 책임: 마왕의 벽 반사 돌진 경로 계산, 경고, 돌진 피해 처리를 실행한다.
public class AbilityLogic_DemonKingWallBounceRush : AbilityLogic_DemonKingBase
{
    [SerializeField, Min(1)] private int wallBounceCount = 4;
    [SerializeField, Min(0f)] private float warningSeconds = 2f;
    [SerializeField, Min(0.01f)] private float retreatSeconds = 0.16f;
    [SerializeField, Min(0.1f)] private float fallbackRushDistance = 40f;
    [SerializeField, Min(0.01f)] private float wallRushBodyCastRadius = 0.8f;
    [SerializeField, Min(0f)] private float wallStopSkinWidth = 0.08f;
    [SerializeField, Min(0.1f)] private float minimumVisibleRushDistance = 5f;
    [SerializeField, Min(0.01f)] private float minimumRushSeconds = 0.18f;
    [SerializeField, Range(0f, 90f)] private float shortRushRetargetMaxAngle = 65f;
    [SerializeField, Range(1f, 45f)] private float shortRushRetargetStepDegrees = 15f;
    [SerializeField, Min(0.1f)] private float rushSpeedMultiplier = 5f;
    [SerializeField, Min(0.1f)] private float hitWidth = 1.6f;
    [SerializeField, Min(0f)] private float damage = 1f;
    [SerializeField, Min(0f)] private float knockback = 12f;
    [SerializeField, Min(0.01f)] private float finalJumpSeconds = 0.5f;
    [SerializeField, Min(0.1f)] private float finalImpactDiameter = 3.4f;
    [SerializeField, Min(0f)] private float finalImpactDamage = 2f;
    [SerializeField, Min(0f)] private float finalJumpArcHeight = 1.35f;
    [SerializeField, Range(0f, 1f)] private float finalLandingFrameSwitchRatio = 0.78f;
    [SerializeField] private JumpMotionProfile finalJumpMotionProfile = JumpMotionProfile.Default;
    [SerializeField, Min(0f)] private float rushEndPoseHoldSeconds = 0.1f;
    [SerializeField, Min(0f)] private float finalLandingPoseHoldSeconds = 0.14f;
    [SerializeField, Range(0f, 1f)] private float chargeDisappearStartProgress = 0.9f;
    [SerializeField] private bool chargeVfxFlipX = true;
    [SerializeField] private DemonKingBodyAnimationRef handRushAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandJumpAttackState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef endpointPauseAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandJumpAttackState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private DemonKingBodyAnimationRef finalJumpTravelAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandJumpAttackState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef finalJumpLandingAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandJumpAttackState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private DemonKingVfxCueRef chargeLoopVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.ChargeLoop, DemonKingVfxSocketId.ChargeLoop, Vector2.zero, Vector2.zero, leaveFragment: false);
    [HideInInspector]
    [SerializeField] private DemonKingVfxCueRef chargeDisappearVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.ChargeDisappear, DemonKingVfxSocketId.ChargeDisappear, Vector2.zero, Vector2.zero, leaveFragment: false);
    [SerializeField] private DemonKingVfxCueRef finalLandingImpactVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Impact, DemonKingVfxSocketId.FootLandingImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private DemonKingVfxCueRef finalLandingExplosionVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Explosion, DemonKingVfxSocketId.FootLandingImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private SoundRef rushStartSound;
    [SerializeField] private SoundRef rushEndpointSound;
    [SerializeField] private SoundRef finalLandingSound;
    [SerializeField] private CameraShakeHook rushEndpointCameraShake = CameraShakeHook.Create(0.08f, 1f, 0.18f, 0.08f);
    [SerializeField] private CameraShakeHook finalLandingCameraShake = CameraShakeHook.Create(0.18f, 1f, 0.35f, 0.04f);

    // 책임: 벽 돌진 후보 경로의 방향과 거리, 끝점을 보관한다.
    private readonly struct WallRushTrajectory
    {
        public WallRushTrajectory(Vector2 direction, float distance)
        {
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Distance = Mathf.Max(0.1f, distance);
        }

        public Vector2 Direction { get; }
        public float Distance { get; }
        public Vector2 EndpointFrom(Vector2 start) => start + Direction * Distance;
    }

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingWallBounceRush);

        AbilityMotionController2D motion = demon.GetComponent<AbilityMotionController2D>();
        EntityCollisionProfile2D collisionProfile = demon.GetComponent<EntityCollisionProfile2D>();
        collisionProfile?.SetBodyCollisionMode(EntityCollisionProfile2D.BodyCollisionMode.PassThroughActors);
        demon.PushFaceTargetLock();
        demon.PushThresholdStaggerGuard();
        IAttackTelegraphHandle warningView = null;
        DemonKingAnimationClipVisual chargeLoop = null;

        try
        {
            Vector2 retreatStart = demon.transform.position;
            Vector2 awayFromPlayer = -demon.GetDirectionToTargetOrFacing(retreatStart);
            float retreatDistance = ResolveWallStoppedDistance(
                demon,
                retreatStart,
                awayFromPlayer,
                demon.PlayerDashDistanceReference,
                wallRushBodyCastRadius,
                wallStopSkinWidth);
            demon.FacePatternDirection(-awayFromPlayer);
            PlayBodyAnimation(demon, handRushAnimation, DemonKingController.DarkLordHandJumpAttackState);
            demon.BeginBodyAfterimage();
            try
            {
                if (motion != null && retreatDistance > 0f)
                    motion.StartLunge(retreatStart, awayFromPlayer, retreatDistance, retreatSeconds, 1f);
                else
                    demon.transform.position = retreatStart + awayFromPlayer * retreatDistance;

                yield return WaitForSecondsUnlessCancelled(retreatSeconds, spec);
            }
            finally
            {
                demon.StopBodyAfterimage();
            }

            if (IsAbilityCancelled(spec))
                yield break;

            Vector2 warningStart = demon.transform.position;
            Vector2 direction = demon.GetDirectionToTargetOrFacing(warningStart);
            PlayBodyAnimation(demon, handRushAnimation, DemonKingController.DarkLordHandJumpAttackState);
            WallRushTrajectory warningTrajectory = ResolveRushTrajectory(demon, warningStart, direction);
            direction = warningTrajectory.Direction;
            LineArea warningLine = ResolveRushLineArea(warningStart, warningTrajectory);
            float preparationSeconds = Mathf.Max(2f, warningSeconds);
            warningView = ShowLineAreaWarning(demon, warningLine, preparationSeconds, false);

            float elapsed = 0f;
            while (elapsed < preparationSeconds)
            {
                if (IsAbilityCancelled(spec))
                    yield break;

                elapsed += Time.deltaTime;
                yield return null;
            }

            WallRushTrajectory nextTrajectory = warningTrajectory;
            float rushSpeed = demon.PlayerMoveSpeedReference * rushSpeedMultiplier;
            float disappearProgress = ResolveChargeDisappearStartProgress();
            for (int i = 0; i < wallBounceCount; i++)
            {
                if (IsAbilityCancelled(spec))
                    yield break;

                Vector2 start = demon.transform.position;
                warningView?.HideImmediate();
                warningView = null;
                WallRushTrajectory rushTrajectory = nextTrajectory;
                bool nextWarningPrepared = false;
                direction = rushTrajectory.Direction;
                demon.FacePatternDirection(direction);
                PlayBodyAnimation(demon, handRushAnimation, DemonKingController.DarkLordHandJumpAttackState);
                float rushSeconds = Mathf.Max(
                    minimumRushSeconds,
                    SecondsForSpeed(rushTrajectory.Distance, rushSpeed, 0.2f));
                Vector2 safeEndpoint = rushTrajectory.EndpointFrom(start);

                Vector3 chargeLoopOffset = demon.ResolveVfxSocketLocal(chargeLoopVfx.SocketId, chargeLoopVfx.FallbackLeftOffset);
                chargeLoop = DemonKingPatternVfx.SpawnCueFollowingLoop(
                    chargeLoopVfx,
                    demon.transform,
                    chargeLoopOffset,
                    hitWidth,
                    direction,
                    "DemonKing_WallRushChargeLoop");
                chargeLoop?.SetSpriteFlipX(chargeVfxFlipX || chargeLoopVfx.FlipX);
                bool chargeDisappearStarted = false;
                void TryStartChargeDisappear()
                {
                    if (chargeDisappearStarted)
                        return;

                    chargeDisappearStarted = true;
                    if (!DemonKingPatternVfx.TryPlayChargeDisappearFromLoop(
                            chargeLoop,
                            chargeLoopVfx,
                            hitWidth,
                            direction))
                    {
                        chargeLoop?.StopAndRelease();
                    }

                    chargeLoop = null;
                }

                PlayPatternSound(demon, rushStartSound, start, this);
                yield return RunLungeContactDamage(
                    demon,
                    motion,
                    start,
                    direction,
                    rushTrajectory.Distance,
                    rushSeconds,
                    hitWidth,
                    damage,
                    knockback,
                    spec,
                    showAttackPrimitive: false,
                    lungeEaseOutPower: 1f,
                    onTravelProgress: progress =>
                    {
                        if (!nextWarningPrepared && i + 1 < wallBounceCount && progress >= 0.8f)
                        {
                            nextWarningPrepared = true;
                            nextTrajectory = ResolveRushTrajectory(demon, safeEndpoint, demon.GetDirectionToTargetOrFacing(safeEndpoint));
                            warningView = ShowLineAreaWarning(demon, ResolveRushLineArea(safeEndpoint, nextTrajectory),
                                rushSeconds * 0.2f + Mathf.Max(0.1f, rushEndPoseHoldSeconds), false);
                        }
                        if (progress >= disappearProgress)
                            TryStartChargeDisappear();
                    });
                if (IsAbilityCancelled(spec))
                {
                    chargeLoop?.StopAndRelease();
                    yield break;
                }

                if (!nextWarningPrepared && i + 1 < wallBounceCount)
                {
                    nextTrajectory = ResolveRushTrajectory(demon, safeEndpoint, demon.GetDirectionToTargetOrFacing(safeEndpoint));
                    warningView = ShowLineAreaWarning(demon, ResolveRushLineArea(safeEndpoint, nextTrajectory),
                        Mathf.Max(0.1f, rushEndPoseHoldSeconds), false);
                }
                motion?.CancelMotion();
                demon.transform.position = safeEndpoint;
                Vector2 chargeDisappearCenter = demon.ResolveVfxSocketWorld(chargeLoopVfx.SocketId, chargeLoopVfx.FallbackLeftOffset);
                TryStartChargeDisappear();
                PlayPatternSound(demon, rushEndpointSound, chargeDisappearCenter, this);
                PlayPatternShake(demon, rushEndpointCameraShake, direction, "DemonKing.WallBounceRushEndpoint");
                PlayBodyAnimation(demon, endpointPauseAnimation, DemonKingController.DarkLordHandJumpAttackState);

                yield return WaitForSecondsUnlessCancelled(Mathf.Max(0.1f, rushEndPoseHoldSeconds), spec);

                direction = demon.GetDirectionToTargetOrFacing(demon.transform.position);
            }

            yield return RunFinalJump(demon, spec);
        }
        finally
        {
            warningView?.HideImmediate();
            chargeLoop?.StopAndRelease();
            demon.StopBodyAfterimage();
            demon.PopThresholdStaggerGuard();
            collisionProfile?.RestoreDefaultMode();
            motion?.CancelMotion();
            demon.PopFaceTargetLock();
        }

        demon.MarkHp50PatternUsed();
    }

    private float ResolveChargeDisappearStartProgress()
    {
        return chargeDisappearStartProgress <= 0.001f
            ? 0.9f
            : Mathf.Clamp01(chargeDisappearStartProgress);
    }

    private WallRushTrajectory ResolveRushTrajectory(DemonKingController demon, Vector2 origin, Vector2 preferredDirection)
    {
        Vector2 safePreferred = preferredDirection.sqrMagnitude > 0.0001f
            ? preferredDirection.normalized
            : demon.GetDirectionToTargetOrFacing(origin);
        if (safePreferred.sqrMagnitude <= 0.0001f)
            safePreferred = Vector2.right;

        WallRushTrajectory best = new(
            safePreferred,
            ResolveRushDistance(demon, origin, safePreferred));
        float targetMinimum = Mathf.Min(
            Mathf.Max(0.1f, minimumVisibleRushDistance),
            Mathf.Max(0.1f, fallbackRushDistance));
        if (best.Distance >= targetMinimum)
            return best;

        float step = Mathf.Max(1f, shortRushRetargetStepDegrees);
        float maxAngle = Mathf.Max(0f, shortRushRetargetMaxAngle);
        for (float angle = step; angle <= maxAngle + 0.001f; angle += step)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 candidateDirection = Rotate(safePreferred, angle * sign);
                WallRushTrajectory candidate = new(
                    candidateDirection,
                    ResolveRushDistance(demon, origin, candidateDirection));
                if (candidate.Distance > best.Distance)
                    best = candidate;
            }
        }

        return best;
    }

    private float ResolveRushDistance(DemonKingController demon, Vector2 origin, Vector2 direction)
    {
        return ResolveWallStoppedDistance(
            demon,
            origin,
            direction,
            fallbackRushDistance,
            wallRushBodyCastRadius,
            wallStopSkinWidth);
    }

    private static Vector2 Rotate(Vector2 direction, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos).normalized;
    }

    private LineArea ResolveRushLineArea(Vector2 origin, WallRushTrajectory trajectory)
    {
        Vector2 safeDirection = trajectory.Direction;
        float length = trajectory.Distance;
        Vector2 center = origin + safeDirection * (length * 0.5f);
        return new LineArea(center, new Vector2(Mathf.Max(0.1f, length), hitWidth), DemonKingCombatUtil.RotationDeg(safeDirection));
    }

    private IEnumerator RunFinalJump(
        DemonKingController demon,
        AbilitySpec spec)
    {
        Vector2 requested = demon.CurrentTarget != null ? (Vector2)demon.CurrentTarget.position : (Vector2)demon.ArenaCenterPosition;
        if (!demon.PrepareSafeJump(requested, out Vector2 start, out Vector2 target)) yield break;
        Vector2 delta = target - start;
        demon.FacePatternDirection(delta);
        Vector2 impactCenter = demon.ResolveVfxSocketWorldAtBasePosition(
            DemonKingVfxSocketId.FootLandingImpact,
            target,
            Vector2.zero);
        ShowCircleWarning(demon, impactCenter, finalImpactDiameter, finalJumpSeconds);

        demon.BeginBodyAfterimage();
        try
        {
            yield return RunParabolicPatternJump(
                demon,
                start,
                target,
                finalJumpSeconds,
                finalJumpArcHeight,
                finalJumpMotionProfile,
                finalLandingFrameSwitchRatio,
                spec,
                finalJumpTravelAnimation,
                DemonKingController.DarkLordHandJumpAttackState);
        }
        finally
        {
            demon.StopBodyAfterimage();
        }

        if (IsAbilityCancelled(spec))
            yield break;

        if (!demon.JumpLandedSafely) yield break;
        PlayBodyAnimation(demon, finalJumpLandingAnimation, DemonKingController.DarkLordHandJumpAttackState);
        impactCenter = demon.ResolveVfxSocketWorld(finalLandingImpactVfx.SocketId, finalLandingImpactVfx.FallbackLeftOffset);
        DemonKingAnimationClipVisual finalImpact = DemonKingPatternVfx.SpawnCueOneShot(
            finalLandingImpactVfx,
            impactCenter,
            finalImpactDiameter,
            Vector2.down,
            "DemonKing_WallRushFinalLandingImpact");
        TryPlayTimedCircleDamage(
            finalImpact,
            demon,
            impactCenter,
            finalImpactDiameter,
            finalImpactDamage,
            knockback,
            finalLandingSound,
            finalLandingCameraShake,
            this,
            "DemonKing.WallBounceRushFinalLanding",
            useTopDownEllipseFallback: true);
        if (DemonKingPatternVfx.SpawnCueOneShot(
                finalLandingExplosionVfx,
                impactCenter,
                finalImpactDiameter,
                Vector2.down,
                "DemonKing_FinalJumpCircleAttack") == null)
        {
            DemonKingPrimitiveVisual.SpawnCircle(
                impactCenter,
                finalImpactDiameter,
                0.12f,
                AttackSquareColor,
                "DemonKing_FinalJumpCircleAttack");
        }
        if (finalLandingPoseHoldSeconds > 0f)
            yield return WaitForSecondsUnlessCancelled(finalLandingPoseHoldSeconds, spec);
    }
}
