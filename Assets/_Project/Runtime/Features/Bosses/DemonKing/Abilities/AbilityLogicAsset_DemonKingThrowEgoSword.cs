using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingThrowEgoSword : AbilityLogic_DemonKingThrowEgoSword
{
}

// 책임: 에고소드 투척, 착탄, 회수, 말풍선 타이밍을 포함한 원거리 패턴을 실행한다.
public class AbilityLogic_DemonKingThrowEgoSword : AbilityLogic_DemonKingBase
{
    private const float ThrowSpeechSafetyMarginSeconds = 0.1f;
    private const float ThrowPreReleaseSpeechInstantSeconds = 0.05f;
    private const float ThrowPreReleaseSpeechMinSeconds = 0.35f;
    private const float ThrowPreReleaseSpeechMaxSeconds = 1.1f;

    [SerializeField, Min(0f)] private float warningSeconds = 1.4f;
    [SerializeField, Min(0.01f)] private float aimWarningWidth = 0.22f;
    [SerializeField, Min(0f)] private float throwReleaseDelaySeconds = 1.5f;
    [SerializeField, Min(0.1f)] private float throwSpeedMultiplier = 5f;
    [SerializeField, Min(0)] private int wallBounceCount = 5;
    [SerializeField, Min(0f)] private float throwEndPoseHoldSeconds = 0.12f;
    [SerializeField, Min(0f)] private float throwReactionDelaySeconds = 0f;
    [SerializeField, Min(0.01f)] private float throwReleaseSpeechSeconds = 1.1f;
    [SerializeField] private bool rotateReleaseSpeechWithSword;
    [SerializeField] private DemonKingBodyAnimationRef aimAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordIdleState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef throwAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordThrowingState);
    [SerializeField] private DemonKingBodyAnimationRef throwEndPoseAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordThrowingState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private SoundRef throwReleaseSound;
    [SerializeField] private SoundRef throwLoopSound;

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        EgoSwordActor sword = demon.EgoSword;
        if (sword == null)
            yield break;

        demon.FacePatternDirection(demon.GetDirectionToTargetOrFacing(sword.ResolveThrowOriginPosition()));
        demon.PushFaceTargetLock();
        IAttackTelegraphHandle aimWarning = null;
        IAttackTelegraphHandle reflectedWarning = null;
        try
        {
            Vector2 animationOrigin = sword.ResolveThrowOriginPosition();
            Vector2 animationDirection = demon.GetDirectionToTargetOrFacing(animationOrigin);
            demon.FacePatternDirection(animationDirection);
            Vector2 lockedThrowTarget = ResolveCurrentTargetPosition(demon, animationOrigin, animationDirection);
            PlayBodyAnimation(
                demon,
                throwAnimation,
                DemonKingController.DarkLordSwordThrowingState,
                oncePerPattern: true);

            float releaseDelaySeconds = ResolveBodyAnimationLastFrameDelay(
                demon,
                throwAnimation,
                DemonKingController.DarkLordSwordThrowingState,
                Mathf.Max(0f, throwReleaseDelaySeconds > 0f ? throwReleaseDelaySeconds : warningSeconds));

            float preReleaseSpeechSeconds = ResolvePreReleaseSpeechDuration(releaseDelaySeconds);
            SpeakPattern(demon, BossSpeechSituationEnum.DemonKingThrowEgoSword, preReleaseSpeechSeconds);
            SpeakThrowReaction(demon, sword, spec, preReleaseSpeechSeconds);

            bool hasReflection = sword.ResolveThrowWarningPath(animationOrigin, lockedThrowTarget - animationOrigin,
                demon.WallMask, out Vector2 firstEnd, out Vector2 reflectedStart, out Vector2 reflectedEnd);
            aimWarning = ShowLineAreaWarning(demon, ThrowWarningLine(animationOrigin, firstEnd), releaseDelaySeconds, applyAdditionalWallClipping: false, manualRelease: true);
            if (hasReflection && wallBounceCount > 1)
                reflectedWarning = ShowLineAreaWarning(demon, ThrowWarningLine(reflectedStart, reflectedEnd), releaseDelaySeconds, applyAdditionalWallClipping: false, manualRelease: true);
            float elapsed = 0f;
            while (elapsed < releaseDelaySeconds)
            {
                if (IsAbilityCancelled(spec))
                    break;

                animationOrigin = sword.ResolveThrowOriginPosition();
                hasReflection = sword.ResolveThrowWarningPath(animationOrigin, lockedThrowTarget - animationOrigin,
                    demon.WallMask, out firstEnd, out reflectedStart, out reflectedEnd);
                UpdateLineAreaWarning(aimWarning, demon, ThrowWarningLine(animationOrigin, firstEnd), releaseDelaySeconds, false);
                if (hasReflection && wallBounceCount > 1)
                {
                    if (reflectedWarning == null)
                        reflectedWarning = ShowLineAreaWarning(demon, ThrowWarningLine(reflectedStart, reflectedEnd), releaseDelaySeconds, applyAdditionalWallClipping: false, manualRelease: true);
                    else
                        UpdateLineAreaWarning(reflectedWarning, demon, ThrowWarningLine(reflectedStart, reflectedEnd), releaseDelaySeconds, false);
                }
                else
                {
                    reflectedWarning?.Release();
                    reflectedWarning = null;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            aimWarning?.Release();
            reflectedWarning?.Release();

            if (IsAbilityCancelled(spec))
                yield break;

            Vector2 origin = sword.ResolveThrowOriginPosition();
            Vector2 direction = lockedThrowTarget - origin;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : animationDirection;

            PlayPatternSound(demon, throwReleaseSound, origin, this);
            sword.Throw(
                origin,
                direction,
                demon.PlayerMoveSpeedReference * throwSpeedMultiplier,
                wallBounceCount,
                demon.WallMask,
                throwLoopSound);
            if (rotateReleaseSpeechWithSword)
            {
                SpeakPatternAt(
                    demon,
                    BossSpeechSituationEnum.EgoSwordThrowEgoSwordRelease,
                    sword.ResolveSpeechAnchorPosition,
                    sword.ResolveSpeechAnchorRotation,
                    sword.SpeechOffsetDelta,
                    throwReleaseSpeechSeconds);
            }
            else
            {
                SpeakPatternAt(
                    demon,
                    BossSpeechSituationEnum.EgoSwordThrowEgoSwordRelease,
                    sword.ResolveSpeechAnchorPosition,
                    sword.SpeechOffsetDelta,
                    throwReleaseSpeechSeconds);
            }

            demon.SetSwordDropped();
            if (throwEndPoseHoldSeconds > 0f)
            {
                PlayBodyAnimation(demon, throwEndPoseAnimation, DemonKingController.DarkLordSwordThrowingState);
                yield return WaitForSecondsUnlessCancelled(throwEndPoseHoldSeconds, spec);
            }
        }
        finally
        {
            aimWarning?.Release();
            reflectedWarning?.Release();
            demon.PopFaceTargetLock();
        }
    }

    private LineArea ThrowWarningLine(Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        return new LineArea((start + end) * 0.5f,
            new Vector2(Mathf.Max(0.01f, delta.magnitude), aimWarningWidth), DemonKingCombatUtil.RotationDeg(delta));
    }

    private void SpeakThrowReaction(
        DemonKingController demon,
        EgoSwordActor sword,
        AbilitySpec spec,
        float preReleaseSpeechSeconds)
    {
        float delaySeconds = Mathf.Max(0f, throwReactionDelaySeconds);
        if (delaySeconds <= 0f)
        {
            SpeakPatternAt(
                demon,
                BossSpeechSituationEnum.EgoSwordThrowEgoSword,
                sword.ResolveThrowSpeechAnchorPosition,
                sword.SpeechOffsetDelta,
                preReleaseSpeechSeconds);
            return;
        }

        demon.StartCoroutine(RunDelayedThrowReactionSpeech(
            demon,
            sword,
            spec,
            preReleaseSpeechSeconds,
            delaySeconds));
    }

    private IEnumerator RunDelayedThrowReactionSpeech(
        DemonKingController demon,
        EgoSwordActor sword,
        AbilitySpec spec,
        float preReleaseSpeechSeconds,
        float delaySeconds)
    {
        float elapsed = 0f;
        while (elapsed < delaySeconds)
        {
            if (!CanContinueThrowReactionSpeech(demon, sword, spec))
                yield break;

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (!CanContinueThrowReactionSpeech(demon, sword, spec))
            yield break;

        float duration = preReleaseSpeechSeconds - delaySeconds;
        if (duration <= 0f)
            yield break;

        SpeakPatternAt(
            demon,
            BossSpeechSituationEnum.EgoSwordThrowEgoSword,
            sword.ResolveThrowSpeechAnchorPosition,
            sword.SpeechOffsetDelta,
            Mathf.Max(ThrowPreReleaseSpeechInstantSeconds, duration));
    }

    private static bool CanContinueThrowReactionSpeech(
        DemonKingController demon,
        EgoSwordActor sword,
        AbilitySpec spec)
    {
        return demon != null &&
               sword != null &&
               !demon.IsDead &&
               !demon.HasDeadTag() &&
               !IsAbilityCancelled(spec);
    }

    private static float ResolvePreReleaseSpeechDuration(float releaseDelaySeconds)
    {
        if (releaseDelaySeconds <= 0f)
            return ThrowPreReleaseSpeechInstantSeconds;

        float safeSpeechSeconds = releaseDelaySeconds - ThrowSpeechSafetyMarginSeconds;
        if (safeSpeechSeconds <= 0f)
            return Mathf.Max(0.01f, releaseDelaySeconds * 0.5f);

        return Mathf.Clamp(
            safeSpeechSeconds,
            Mathf.Min(ThrowPreReleaseSpeechMinSeconds, safeSpeechSeconds),
            ThrowPreReleaseSpeechMaxSeconds);
    }

    private static Vector2 ResolveCurrentTargetPosition(
        DemonKingController demon,
        Vector2 origin,
        Vector2 fallbackDirection)
    {
        if (demon != null && demon.CurrentTarget != null)
            return demon.CurrentTarget.position;

        Vector2 safeDirection = fallbackDirection.sqrMagnitude > 0.0001f
            ? fallbackDirection.normalized
            : Vector2.right;
        return origin + safeDirection * 8f;
    }
}
