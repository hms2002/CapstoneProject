using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingRecallEgoSword : AbilityLogic_DemonKingRecallEgoSword
{
}

// 책임: 에고소드 회수 패턴의 대사, 회수 이동, 완료 자세 복구 흐름을 실행한다.
public class AbilityLogic_DemonKingRecallEgoSword : AbilityLogic_DemonKingBase
{
    [SerializeField, Min(0.1f)] private float recallSpeedMultiplier = 5f;
    [SerializeField, Min(0.1f)] private float timeoutSeconds = 2.5f;
    [SerializeField, Min(0f)] private float recoverEndPoseHoldSeconds = 0.16f;
    [SerializeField, Min(0f)] private float postRecallPatternDelaySeconds = 0.6f;
    [SerializeField, Min(0f)] private float recallSpeechStepIntervalSeconds = 0.45f;
    [SerializeField, Min(0.01f)] private float recallSpeechDurationSeconds = 0.85f;
    [SerializeField] private DemonKingBodyAnimationRef recoverAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandSwordRecoverState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef recoverCompleteAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandSwordRecoverState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private SoundRef recallStartSound;
    [SerializeField] private SoundRef recallCompleteSound;

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        EgoSwordActor sword = demon != null ? demon.EgoSword : null;
        if (demon == null || sword == null)
            yield break;

        demon.FacePatternDirection(demon.GetDirectionToTargetOrFacing());
        demon.PushFaceTargetLock();
        demon.StartCoroutine(RunRecallSpeechSequence(demon, sword, spec));

        PlayBodyAnimation(demon, recoverAnimation, DemonKingController.DarkLordHandSwordRecoverState);
        try
        {
            PlayPatternSound(demon, recallStartSound, sword.transform.position, this);
            float recallSpeed = demon.PlayerMoveSpeedReference * recallSpeedMultiplier;
            float effectiveTimeoutSeconds = Mathf.Max(timeoutSeconds, sword.EstimateRecallTimeoutSeconds(recallSpeed));
            sword.Recall(recallSpeed);

            float elapsed = 0f;
            while (!sword.IsHeld && elapsed < effectiveTimeoutSeconds)
            {
                if (IsAbilityCancelled(spec))
                    yield break;

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (IsAbilityCancelled(spec) || demon.IsDead || demon.RuntimeData.FinalDesperationStarted)
                yield break;
            if (!sword.IsHeld)
                sword.CompleteRecallAtOwner();

            PlayPatternSound(demon, recallCompleteSound, demon.transform.position, this);
            demon.ReleasePatternAnimationHold();
            PlayBodyAnimation(demon, recoverCompleteAnimation, DemonKingController.DarkLordHandSwordRecoverState);
            float finalFrameSeconds = demon.ResolvePatternAnimationFrameSeconds(
                ResolveBodyStateName(recoverCompleteAnimation, DemonKingController.DarkLordHandSwordRecoverState));
            yield return WaitForSecondsUnlessCancelled(
                Mathf.Max(finalFrameSeconds, recoverEndPoseHoldSeconds),
                spec);

            if (postRecallPatternDelaySeconds > 0f)
                yield return WaitForSecondsUnlessCancelled(postRecallPatternDelaySeconds, spec);
        }
        finally
        {
            // Cancellation must not leave the actor flying or its owned warnings alive.
            if (sword != null && sword.IsRecallActive)
                demon.CompleteEgoSwordRecall();
            demon.ReleasePatternAnimationHold();
            demon.PopFaceTargetLock();
        }
    }

    private IEnumerator RunRecallSpeechSequence(DemonKingController demon, EgoSwordActor sword, AbilitySpec spec)
    {
        if (!CanContinueRecallSpeechSequence(demon, spec))
            yield break;

        float speechDuration = Mathf.Max(0.01f, recallSpeechDurationSeconds);
        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingRecallEgoSword, speechDuration);

        yield return WaitForRecallSpeechStep(demon, spec);
        if (!CanContinueRecallSpeechSequence(demon, spec) || sword == null)
            yield break;

        SpeakPatternAt(
            demon,
            BossSpeechSituationEnum.EgoSwordRecallEgoSword,
            sword.ResolveRecallSpeechAnchorPosition,
            sword.SpeechOffsetDelta,
            speechDuration);

        yield return WaitForRecallSpeechStep(demon, spec);
        if (!CanContinueRecallSpeechSequence(demon, spec) || sword == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingRecallEgoSwordRetort, speechDuration);

        yield return WaitForRecallSpeechStep(demon, spec);
        if (!CanContinueRecallSpeechSequence(demon, spec) || sword == null)
            yield break;

        SpeakPatternAt(
            demon,
            BossSpeechSituationEnum.EgoSwordRecallEgoSwordRetort,
            sword.ResolveRecallSpeechAnchorPosition,
            sword.SpeechOffsetDelta,
            speechDuration);
    }

    private IEnumerator WaitForRecallSpeechStep(DemonKingController demon, AbilitySpec spec)
    {
        float intervalSeconds = Mathf.Max(0f, recallSpeechStepIntervalSeconds);
        float elapsed = 0f;
        while (elapsed < intervalSeconds)
        {
            if (!CanContinueRecallSpeechSequence(demon, spec))
                yield break;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private static bool CanContinueRecallSpeechSequence(DemonKingController demon, AbilitySpec spec)
    {
        return demon != null &&
               !demon.IsDead &&
               !demon.HasDeadTag() &&
               !IsAbilityCancelled(spec);
    }
}
