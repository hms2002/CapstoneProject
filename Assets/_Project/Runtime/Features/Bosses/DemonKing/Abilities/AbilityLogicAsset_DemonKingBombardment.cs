using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingBombardment : AbilityLogic_DemonKingBombardment
{
}

// 책임: 마왕 폭격 패턴의 차지, 차선 경고, 연속 폭발 피해 흐름을 실행한다.
public class AbilityLogic_DemonKingBombardment : AbilityLogic_DemonKingBase
{
    [SerializeField, Min(1)] private int strikeCount = 6;
    [SerializeField, Min(0f)] private float moveSeconds = 0.5f;
    [SerializeField, Min(0f)] private float warningSeconds = 0.6f;
    [SerializeField, Min(0.1f)] private float warningIntervalSeconds = 0.3f;
    [SerializeField, Min(0.1f)] private float sideOffset = 4.8f;
    [SerializeField, Min(0.1f)] private float laneWidth = 1.6f;
    [SerializeField, Min(0.1f)] private float fallbackMapHeight = 40f;
    [SerializeField, Min(0.1f)] private float explosionDiameter = 1.35f;
    [SerializeField, Min(0.1f)] private float explosionSpacing = 1.35f;
    [SerializeField, Min(0f)] private float damage = 1f;
    [SerializeField, Min(0f)] private float releaseImpactPoseHoldSeconds = 1f;
    [SerializeField] private DemonKingBodyAnimationRef chargeAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandChargeState);
    [SerializeField] private DemonKingBodyAnimationRef releaseAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandGroggyCounterState);
    [SerializeField] private DemonKingBodyAnimationRef postReleaseAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandIdleState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingVfxCueRef releaseImpactVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Impact, DemonKingVfxSocketId.HandCounterImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private DemonKingVfxCueRef laneExplosionVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.DarkLordExplosion2, DemonKingVfxSocketId.HandCounterImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private SoundRef chargeSound;
    [SerializeField] private SoundRef releaseSound;
    [SerializeField] private SoundRef explosionSound;
    [SerializeField] private CameraShakeHook bombardmentReleaseImpactCameraShake = CameraShakeHook.Create(0.12f, 1f, 0.28f, 0.04f);
    [SerializeField] private CameraShakeHook explosionCameraShake = CameraShakeHook.Create(0.08f, 1f, 0.18f, 0.08f);

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingBombardment);

        AbilityMotionController2D motion = demon.GetComponent<AbilityMotionController2D>();
        demon.PushFaceTargetLock();
        try
        {
            PlayBodyAnimation(
                demon,
                chargeAnimation,
                DemonKingController.DarkLordHandChargeState,
                oncePerPattern: true);
            PlayPatternSound(demon, chargeSound, demon.transform.position, this);
            Vector2 arenaCenter = demon.ArenaCenterPosition;
            Vector2 playerPosition = demon.CurrentTarget != null ? (Vector2)demon.CurrentTarget.position : arenaCenter + Vector2.left;
            float bossSide = playerPosition.x < arenaCenter.x ? 1f : -1f;
            Vector2 moveTarget = arenaCenter + Vector2.right * (bossSide * sideOffset);
            Vector2 moveStart = demon.transform.position;
            Vector2 moveDelta = moveTarget - moveStart;
            demon.FacePatternDirection(moveDelta);
            if (moveDelta.sqrMagnitude > 0.0001f && motion != null)
                motion.StartLunge(moveStart, moveDelta.normalized, moveDelta.magnitude, moveSeconds, 1.8f);
            else
                demon.transform.position = moveTarget;

            yield return WaitForSecondsUnlessCancelled(moveSeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            Vector2 bombardmentFacingDirection = arenaCenter - moveTarget;
            if (bombardmentFacingDirection.sqrMagnitude <= 0.0001f)
                bombardmentFacingDirection = Vector2.left * bossSide;
            demon.FacePatternDirection(bombardmentFacingDirection);

            float startX = arenaCenter.x - bossSide * sideOffset;
            float endX = moveTarget.x - bossSide * laneWidth;
            int count = Mathf.Max(1, strikeCount);
            yield return PlayBombardmentReleasePose(demon, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            for (int i = 0; i < count; i++)
            {
                if (IsAbilityCancelled(spec))
                    yield break;

                float t = count == 1 ? 0f : i / (float)(count - 1);
                Vector2 laneOrigin = new(Mathf.Lerp(startX, endX, t), arenaCenter.y);
                LineArea lane = ResolveFullLineArea(demon, laneOrigin, Vector2.up, laneWidth, fallbackMapHeight);
                DemonKingDelayedDamageArea.SpawnCircleCluster(
                    demon,
                    CreateLineAreaExplosionPoints(lane, explosionSpacing),
                    explosionDiameter,
                    warningSeconds,
                    damage,
                    explosionVfxKind: DemonKingDelayedExplosionVfxKind.DarkLordExplosion2,
                    impactSound: explosionSound,
                    impactCameraShake: explosionCameraShake,
                    explosionVfxCue: laneExplosionVfx);

                yield return WaitForSecondsUnlessCancelled(warningIntervalSeconds, spec);
            }

            yield return WaitForSecondsUnlessCancelled(warningSeconds, spec);
        }
        finally
        {
            demon.PopFaceTargetLock();
        }
    }

    private IEnumerator PlayBombardmentReleasePose(DemonKingController demon, AbilitySpec spec)
    {
        string releaseState = ResolveBodyStateName(releaseAnimation, DemonKingController.DarkLordHandGroggyCounterState);
        if (PlayBodyAnimation(
                demon,
                releaseAnimation,
                DemonKingController.DarkLordHandGroggyCounterState,
                oncePerPattern: true))
        {
            float releaseDelaySeconds = ResolveBodyAnimationLastFrameDelay(
                demon,
                releaseAnimation,
                DemonKingController.DarkLordHandGroggyCounterState);
            yield return WaitForSecondsUnlessCancelled(releaseDelaySeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;
        }

        HoldBodyAnimationLastFrame(demon, releaseAnimation, releaseState);
        Vector2 releaseCenter = demon.ResolveVfxSocketWorld(
            releaseImpactVfx.SocketId,
            releaseImpactVfx.FallbackLeftOffset);
        PlayPatternSound(demon, releaseSound, releaseCenter, this);
        DemonKingPatternVfx.SpawnCueOneShot(
            releaseImpactVfx,
            releaseCenter,
            explosionDiameter,
            Vector2.down,
            "DemonKing_BombardmentReleaseImpact");
        PlayPatternShake(demon, bombardmentReleaseImpactCameraShake, Vector2.down, "DemonKing.BombardmentReleaseImpact");

        yield return WaitForSecondsUnlessCancelled(releaseImpactPoseHoldSeconds, spec);
        if (!IsAbilityCancelled(spec))
            PlayBodyAnimation(demon, postReleaseAnimation, DemonKingController.DarkLordHandIdleState);
    }
}
