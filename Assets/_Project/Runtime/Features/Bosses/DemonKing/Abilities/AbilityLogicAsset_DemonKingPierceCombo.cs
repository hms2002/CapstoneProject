using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingPierceCombo : AbilityLogic_DemonKingPierceCombo
{
}

// 책임: 마왕의 연속 찌르기 이동/경고/피해 콤보 패턴을 실행한다.
public class AbilityLogic_DemonKingPierceCombo : AbilityLogic_DemonKingBase
{
    [SerializeField, Min(1)] private int pierceCount = 3;
    [SerializeField, Min(0f)] private float firstWarningSeconds = 1f;
    [SerializeField, Min(0f)] private float warningStepDecrease = 0.2f;
    [SerializeField, Min(0f)] private float lockOnSeconds = 0.25f;
    [SerializeField, Min(0.01f)] private float lungeSeconds = 0.16f;
    [SerializeField, Min(0.01f)] private float returnSeconds = 0.12f;
    [SerializeField, Min(0.1f)] private float hitWidth = 1.05f;
    [SerializeField, Min(0f)] private float damage = 1f;
    [SerializeField, Min(0f)] private float knockback = 5f;
    [SerializeField, Min(0f)] private float intervalSeconds = 0.12f;
    [SerializeField, Min(0f)] private float dashEndPoseHoldSeconds = 0.1f;
    [SerializeField] private DemonKingBodyAnimationRef readyAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordDashStabReadyState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef dashAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordDashStabState);
    [SerializeField] private DemonKingVfxCueRef stabVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Stab, DemonKingVfxSocketId.SwordStabOrigin, Vector2.zero, Vector2.zero, leaveFragment: false);
    [SerializeField] private SoundRef dashCommitSound;

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingPierceCombo);

        AbilityMotionController2D motion = demon.GetComponent<AbilityMotionController2D>();

        for (int i = 0; i < pierceCount; i++)
        {
            if (IsAbilityCancelled(spec))
                yield break;

            Vector2 start = demon.transform.position;
            demon.PushFaceTargetLock();
            IAttackTelegraphHandle trackingWarning = null;
            IAttackTelegraphHandle lockOnWarning = null;
            AttackTelegraphStyle lockOnStyle = null;

            try
            {
                Vector2 lockedTarget = demon.CurrentTarget != null ? (Vector2)demon.CurrentTarget.position : start + demon.FacingDirection;
                float currentWarningSeconds = Mathf.Max(0f, firstWarningSeconds - warningStepDecrease * i);
                float currentLockOnSeconds = Mathf.Max(0f, lockOnSeconds);
                demon.FacePatternDirection(lockedTarget - start);
                PlayBodyAnimation(demon, readyAnimation, DemonKingController.DarkLordSwordDashStabReadyState);
                trackingWarning = ShowLineWarning(demon, start, lockedTarget, hitWidth, currentWarningSeconds);

                float elapsed = 0f;
                while (elapsed < currentWarningSeconds)
                {
                    if (IsAbilityCancelled(spec))
                        yield break;

                    lockedTarget = demon.CurrentTarget != null ? (Vector2)demon.CurrentTarget.position : lockedTarget;
                    Vector2 trackingDirection = lockedTarget - start;
                    if (trackingDirection.sqrMagnitude > 0.0001f)
                        demon.FaceCurrentTarget();
                    UpdateLineWarning(trackingWarning, demon, start, lockedTarget, hitWidth, currentWarningSeconds);

                    elapsed += Time.deltaTime;
                    yield return null;
                }

                if (IsAbilityCancelled(spec))
                    yield break;

                trackingWarning?.HideImmediate();
                trackingWarning = null;

                if (currentLockOnSeconds > 0f)
                {
                    lockOnStyle = CreateRuntimeWarningStyle(demon.DefaultWarningStyle, blinkFromStart: true);
                    lockOnWarning = ShowLineWarning(demon, start, lockedTarget, hitWidth, currentLockOnSeconds, lockOnStyle);
                    yield return WaitForSecondsUnlessCancelled(currentLockOnSeconds, spec);
                    lockOnWarning?.HideImmediate();
                    lockOnWarning = null;
                    if (lockOnStyle != null)
                    {
                        UnityEngine.Object.Destroy(lockOnStyle);
                        lockOnStyle = null;
                    }
                }

                if (IsAbilityCancelled(spec))
                    yield break;

                Vector2 direction = lockedTarget - start;
                float distance = direction.magnitude;
                if (distance <= 0.05f)
                    continue;

                direction /= distance;
                demon.FacePatternDirection(direction);
                PlayBodyAnimation(demon, dashAnimation, DemonKingController.DarkLordSwordDashStabState);
                PlayPatternSound(demon, dashCommitSound, start, this);
                Vector3 stabLocalOffset = demon.ResolveVfxSocketLocal(stabVfx.SocketId, stabVfx.FallbackLeftOffset);
                if (stabVfx.PrefabOverride != null)
                {
                    DemonKingAnimationClipVisual.SpawnAttachedOneShot(
                        stabVfx.PrefabOverride,
                        demon.transform,
                        new Vector3(stabLocalOffset.x, stabLocalOffset.y, -0.05f),
                        stabVfx.TargetSize,
                        DemonKingCombatUtil.RotationDeg(direction) + stabVfx.RotationOffsetDeg,
                        "DemonKing_StabVfx",
                        1);
                }
                else
                {
                    DemonKingPatternVfx.SpawnAttachedStab(demon.transform, direction, stabLocalOffset);
                }

                yield return RunLungeContactDamage(
                    demon,
                    motion,
                    start,
                    direction,
                    distance,
                    lungeSeconds,
                    hitWidth,
                    damage,
                    knockback,
                    spec,
                    showAttackPrimitive: false);

                if (!IsAbilityCancelled(spec))
                {
                    PlayBodyAnimation(demon, readyAnimation, DemonKingController.DarkLordSwordDashStabReadyState);
                    if (i < pierceCount - 1)
                        yield return ReturnToStart(demon, motion, start, returnSeconds, spec);
                    else if (dashEndPoseHoldSeconds > 0f)
                        yield return WaitForSecondsUnlessCancelled(dashEndPoseHoldSeconds, spec);
                }
            }
            finally
            {
                trackingWarning?.HideImmediate();
                lockOnWarning?.HideImmediate();
                if (lockOnStyle != null)
                    UnityEngine.Object.Destroy(lockOnStyle);
                demon.PopFaceTargetLock();
            }

            if (i < pierceCount - 1)
                yield return WaitForSecondsUnlessCancelled(intervalSeconds, spec);
        }
    }

    private IEnumerator ReturnToStart(
        DemonKingController demon,
        AbilityMotionController2D motion,
        Vector2 start,
        float duration,
        AbilitySpec spec)
    {
        Vector2 current = demon.transform.position;
        Vector2 delta = start - current;
        if (delta.sqrMagnitude <= 0.0001f)
            yield break;

        if (motion != null)
            motion.StartLunge(current, delta.normalized, delta.magnitude, duration, 1.4f);
        else
            demon.transform.position = start;

        yield return WaitForSecondsUnlessCancelled(duration, spec);

        if (!IsAbilityCancelled(spec))
            demon.transform.position = start;
    }
}
