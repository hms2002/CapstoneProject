using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingExplosionJump : AbilityLogic_DemonKingExplosionJump
{
}

// 책임: 마왕의 폭발 점프 이동, 착지 경고, 폭발 피해와 카메라 피드백을 실행한다.
public class AbilityLogic_DemonKingExplosionJump : AbilityLogic_DemonKingBase
{
    [SerializeField, Min(0.1f)] private float travelSeconds = 0.7f;
    [SerializeField, Min(0.1f)] private float impactDiameter = 3.2f;
    [SerializeField, Min(0f)] private float damage = 2f;
    [SerializeField, Min(0f)] private float knockback = 12f;
    [SerializeField, Min(0f)] private float radialWarningSeconds = 0.6f;
    [SerializeField, Min(0.1f)] private float radialLineWidth = 1.3f;
    [SerializeField, Min(0.1f)] private float radialFallbackLength = 40f;
    [SerializeField, Min(0.1f)] private float radialExplosionDiameter = 1.35f;
    [SerializeField, Min(0.1f)] private float radialExplosionSpacing = 1.35f;
    [SerializeField, Min(0f)] private float radialExplosionStepInterval = 0.04f;
    [SerializeField, Min(0f)] private float radialDamage = 1f;
    [SerializeField, Min(0f)] private float jumpArcHeight = 1.35f;
    [SerializeField, Range(0f, 1f)] private float landingFrameSwitchRatio = 0.78f;
    [SerializeField] private JumpMotionProfile jumpMotionProfile = JumpMotionProfile.Default;
    [SerializeField, Min(0f)] private float landingPoseHoldSeconds = 0.14f;
    [SerializeField] private DemonKingBodyAnimationRef jumpTravelAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandJumpAttackState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef jumpLandingAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandJumpAttackState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private DemonKingVfxCueRef landingImpactVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Impact, DemonKingVfxSocketId.FootLandingImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private DemonKingVfxCueRef radialExplosionVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Explosion, DemonKingVfxSocketId.FootLandingImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private SoundRef jumpStartSound;
    [SerializeField] private SoundRef landingImpactSound;
    [SerializeField] private SoundRef radialExplosionSound;
    [SerializeField] private CameraShakeHook landingImpactCameraShake = CameraShakeHook.Create(0.18f, 1f, 0.35f, 0.04f);
    [SerializeField] private CameraShakeHook radialExplosionCameraShake = CameraShakeHook.Create(0.08f, 1f, 0.18f, 0.08f);

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingExplosionJump);

        Vector2 requested = demon.CurrentTarget != null ? (Vector2)demon.CurrentTarget.position : (Vector2)demon.ArenaCenterPosition;
        if (!demon.PrepareSafeJump(requested, out Vector2 start, out Vector2 target)) yield break;
        Vector2 direction = target - start;
        demon.FacePatternDirection(direction);
        Vector2 impactCenter = demon.ResolveVfxSocketWorldAtBasePosition(
            DemonKingVfxSocketId.FootLandingImpact,
            target,
            Vector2.zero);

        demon.PushFaceTargetLock();
        try
        {
            ShowCircleWarning(demon, impactCenter, impactDiameter, travelSeconds);
            PlayPatternSound(demon, jumpStartSound, start, this);

            demon.BeginBodyAfterimage();
            try
            {
                yield return RunParabolicPatternJump(
                    demon,
                    start,
                    target,
                    travelSeconds,
                    jumpArcHeight,
                    jumpMotionProfile,
                    landingFrameSwitchRatio,
                    spec,
                    jumpTravelAnimation,
                    DemonKingController.DarkLordHandJumpAttackState);
            }
            finally
            {
                demon.StopBodyAfterimage();
            }

            if (IsAbilityCancelled(spec))
                yield break;

            if (!demon.JumpLandedSafely) yield break;
            PlayBodyAnimation(demon, jumpLandingAnimation, DemonKingController.DarkLordHandJumpAttackState);
            impactCenter = demon.ResolveVfxSocketWorld(landingImpactVfx.SocketId, landingImpactVfx.FallbackLeftOffset);
            DemonKingAnimationClipVisual landingImpact = DemonKingPatternVfx.SpawnCueOneShot(
                landingImpactVfx,
                impactCenter,
                impactDiameter,
                Vector2.down,
                "DemonKing_ExplosionJumpLandingImpact");
            TryPlayTimedCircleDamage(
                landingImpact,
                demon,
                impactCenter,
                impactDiameter,
                damage,
                knockback,
                landingImpactSound,
                landingImpactCameraShake,
                this,
                "DemonKing.ExplosionJumpLanding",
                useTopDownEllipseFallback: true);
            if (landingPoseHoldSeconds > 0f)
                yield return WaitForSecondsUnlessCancelled(landingPoseHoldSeconds, spec);

            Vector2[] radialDirections = CreateRadialDirections();
            LineArea[] radialLines = CreateRadialLines(demon, impactCenter, radialDirections);
            for (int i = 0; i < radialLines.Length; i++)
                ShowLineAreaWarning(demon, radialLines[i], radialWarningSeconds);

            yield return WaitForSecondsUnlessCancelled(radialWarningSeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            yield return SpawnRadialExplosionWave(demon, impactCenter, radialDirections, radialLines, spec);
        }
        finally
        {
            demon.PopFaceTargetLock();
        }
    }

    private static Vector2[] CreateRadialDirections()
    {
        Vector2[] directions = new Vector2[8];
        for (int i = 0; i < directions.Length; i++)
            directions[i] = (Vector2)(Quaternion.Euler(0f, 0f, i * 45f) * Vector2.right);

        return directions;
    }

    private LineArea[] CreateRadialLines(DemonKingController demon, Vector2 origin, IReadOnlyList<Vector2> directions)
    {
        LineArea[] lines = new LineArea[directions.Count];
        for (int i = 0; i < lines.Length; i++)
        {
            Vector2 direction = directions[i].sqrMagnitude > 0.0001f ? directions[i].normalized : Vector2.right;
            lines[i] = ResolveForwardLineArea(demon, origin, direction, radialLineWidth, radialFallbackLength);
        }

        return lines;
    }

    private IEnumerator SpawnRadialExplosionWave(
        DemonKingController demon,
        Vector2 origin,
        IReadOnlyList<Vector2> directions,
        IReadOnlyList<LineArea> lines,
        AbilitySpec spec)
    {
        float spacing = Mathf.Max(0.1f, radialExplosionSpacing);
        float maxLength = 0f;
        for (int i = 0; i < lines.Count; i++)
            maxLength = Mathf.Max(maxLength, lines[i].Length);

        HashSet<GameObject> fallbackDamagedTargets = new();
        SharedHitRegistry2D sharedHitRegistry = new();
        for (float distance = spacing; distance <= maxLength + 0.01f; distance += spacing)
        {
            if (IsAbilityCancelled(spec))
                yield break;

            bool stepPresentationPlayed = false;
            void PlayStepPresentationOnce(Vector2 presentationCenter)
            {
                if (stepPresentationPlayed)
                    return;

                stepPresentationPlayed = true;
                PlayPatternSound(demon, radialExplosionSound, presentationCenter, this);
                PlayPatternShake(demon, radialExplosionCameraShake, Vector2.down, "DemonKing.ExplosionJumpRadialExplosion");
            }

            for (int i = 0; i < directions.Count && i < lines.Count; i++)
            {
                if (distance > lines[i].Length + 0.01f)
                    continue;

                Vector2 direction = directions[i].sqrMagnitude > 0.0001f ? directions[i].normalized : Vector2.right;
                Vector2 center = origin + direction * distance;
                CombatHitPayload payload = DemonKingCombatUtil.MakePayload(
                    demon,
                    demon.DefaultDamageEffect,
                    radialDamage,
                    knockback);
                DemonKingAnimationClipVisual radialExplosion = DemonKingPatternVfx.SpawnCueOneShot(
                    radialExplosionVfx,
                    center,
                    radialExplosionDiameter,
                    direction,
                    "DemonKing_RadialExplosionVfx");
                bool timed = DemonKingPatternVfx.TryPlayCircleTimedHit(
                    radialExplosion,
                    demon,
                    radialExplosionDiameter,
                    payload,
                    sharedHitRegistry,
                    () => PlayStepPresentationOnce(center));

                if (!timed)
                {
                    PlayStepPresentationOnce(center);
                    DemonKingCombatUtil.ApplyCircleDamage(
                        demon,
                        center,
                        radialExplosionDiameter * 0.5f,
                        demon.DefaultDamageEffect,
                        radialDamage,
                        fallbackDamagedTargets,
                        knockback);

                    if (radialExplosion == null)
                    {
                        DemonKingPatternVfx.SpawnExplosionOrFallbackCircle(
                            center,
                            radialExplosionDiameter,
                            AttackSquareColor,
                            "DemonKing_RadialExplosionCircleAttack");
                    }
                }
            }

            if (radialExplosionStepInterval > 0f)
                yield return WaitForSecondsUnlessCancelled(radialExplosionStepInterval, spec);
        }
    }
}
