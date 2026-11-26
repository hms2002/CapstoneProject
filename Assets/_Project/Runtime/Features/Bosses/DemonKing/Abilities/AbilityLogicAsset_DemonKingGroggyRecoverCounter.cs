using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingGroggyRecoverCounter : AbilityLogic_DemonKingGroggyRecoverCounter
{
}

// 책임: groggy 회복 반격의 암전, 눈빛 경고, 분기별 충격 피해 흐름을 실행한다.
public class AbilityLogic_DemonKingGroggyRecoverCounter : AbilityLogic_DemonKingBase
{
    [SerializeField, Min(0f)] private float attackDelaySeconds = 0.4f;
    [SerializeField, Min(0.1f)] private float explosionDiameter = 5.4f;
    [SerializeField, Min(0f)] private float damage = 2f;
    [SerializeField, Min(0f)] private float knockback = 14f;
    [SerializeField, Range(0f, 1f)] private float dimTargetAlpha = 0.55f;
    [SerializeField, Range(0f, 1f)] private float dimFadeOutRatio = 0.45f;
    [SerializeField, Range(0f, 1f)] private float eyeFlashHoldRatio = 0.2f;
    [SerializeField] private Vector2 eyeFlashLocalOffset = new(0f, 0.75f);
    [SerializeField] private Vector2 eyeFlashSize = new(2.4f, 0.9f);
    [SerializeField] private GroggyCounterBranchVisual swordVisual = GroggyCounterBranchVisual.SwordDefault();
    [SerializeField] private GroggyCounterBranchVisual handVisual = GroggyCounterBranchVisual.HandDefault();
    [SerializeField, Min(0f)] private float counterEndPoseHoldSeconds = 0.12f;
    [SerializeField, Min(0f)] private float minimumImpactPoseHoldSeconds = 0.5f;
    [SerializeField] private SoundRef warningPingSound;
    [SerializeField] private SoundRef swordCounterImpactSound;
    [SerializeField] private SoundRef handCounterImpactSound;
    [HideInInspector]
    [SerializeField] private SoundRef counterImpactSound;
    [SerializeField] private CameraShakeHook counterImpactCameraShake = CameraShakeHook.Create(0.2f, 1f, 0.38f, 0.04f);

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingGroggyRecoverCounter);

        bool swordCounterBranch = IsSwordCounterBranch(demon);
        GroggyCounterBranchVisual branchVisual = ResolveBranchVisual(demon);
        string groggyFallbackState = ResolveGroggyFallbackState(demon);
        string counterFallbackState = demon.ResolveGroggyCounterAnimationState();
        demon.PushFaceTargetLock();
        DemonKingWorldDimmingOverlay dimming = DemonKingWorldDimmingOverlay.Begin(demon, 0f);
        IAttackTelegraphHandle counterWarning = null;
        try
        {
            DemonKingVfxCueRef impactCue = branchVisual.CounterImpactVfx;
            Vector2 warningCenter = demon.ResolveVfxSocketWorld(impactCue.SocketId, impactCue.FallbackLeftOffset);
            float counterAnimationSeconds = branchVisual.CounterAnimation.SampleMode == DemonKingBodyFrameSampleMode.PlayFromStart
                ? ResolveBodyAnimationLastFrameDelay(demon, branchVisual.CounterAnimation, counterFallbackState)
                : 0f;
            counterWarning = demon.GetTelegraphService()?.SpawnDetachedView(
                AttackTelegraphSpecUtility.WithThinWarningOutline(
                    AttackTelegraphSpec.CreateCircle(
                        warningCenter,
                        explosionDiameter,
                        attackDelaySeconds + counterAnimationSeconds,
                        demon.DefaultWarningStyle)),
                demon.transform);

            float fadeOutSeconds = attackDelaySeconds * dimFadeOutRatio;
            float eyeFlashHoldSeconds = attackDelaySeconds * eyeFlashHoldRatio;
            float fadeInSeconds = Mathf.Max(0f, attackDelaySeconds - fadeOutSeconds - eyeFlashHoldSeconds);

            PlayBodyAnimation(
                demon,
                branchVisual.GroggyPoseAnimation,
                groggyFallbackState,
                allowDuringGroggy: true);
            yield return FadeDimming(dimming, dimTargetAlpha, fadeOutSeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            PlayBodyAnimation(
                demon,
                branchVisual.GroggyPoseAnimation,
                groggyFallbackState,
                allowDuringGroggy: true);
            Vector2 fallbackEyeOffset = branchVisual.EyeFlashFallbackLeftOffset.sqrMagnitude > 0.0001f
                ? branchVisual.EyeFlashFallbackLeftOffset
                : eyeFlashLocalOffset;
            Vector3 eyeFlashOffset = demon.ResolveVfxSocketLocal(branchVisual.EyeFlashSocket, fallbackEyeOffset);
            Vector2 resolvedEyeFlashSize = branchVisual.EyeFlashSize.sqrMagnitude > 0.0001f
                ? branchVisual.EyeFlashSize
                : eyeFlashSize;
            DemonKingPatternVfx.SpawnEyeFlash(demon.transform, (Vector2)eyeFlashOffset, resolvedEyeFlashSize);
            PlayWarningPing(demon);

            yield return WaitForSecondsUnlessCancelled(eyeFlashHoldSeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            yield return FadeDimming(dimming, 0f, fadeInSeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            yield return PlayCounterImpact(demon, branchVisual, counterFallbackState, swordCounterBranch, spec, counterWarning);
        }
        finally
        {
            counterWarning?.Release();
            if (dimming != null)
                dimming.Release();
            demon.PopFaceTargetLock();
        }
    }

    private IEnumerator PlayCounterImpact(
        DemonKingController demon,
        GroggyCounterBranchVisual branchVisual,
        string counterFallbackState,
        bool swordCounterBranch,
        AbilitySpec spec,
        IAttackTelegraphHandle counterWarning)
    {
        bool playFromStart = branchVisual.CounterAnimation.SampleMode == DemonKingBodyFrameSampleMode.PlayFromStart;
        if (PlayBodyAnimation(
                demon,
                branchVisual.CounterAnimation,
                counterFallbackState,
                allowDuringGroggy: true,
                oncePerPattern: true)
            && playFromStart)
        {
            float releaseDelaySeconds = ResolveBodyAnimationLastFrameDelay(
                demon,
                branchVisual.CounterAnimation,
                counterFallbackState);
            yield return WaitForSecondsUnlessCancelled(releaseDelaySeconds, spec);
            if (IsAbilityCancelled(spec))
                yield break;
        }

        HoldBodyAnimationLastFrame(
            demon,
            branchVisual.CounterAnimation,
            counterFallbackState,
            allowDuringGroggy: true);
        DemonKingVfxCueRef impactCue = branchVisual.CounterImpactVfx;
        Vector2 center = demon.ResolveVfxSocketWorld(
            impactCue.SocketId,
            impactCue.FallbackLeftOffset);
        counterWarning?.HideImmediate();
        DemonKingAnimationClipVisual counterImpact = DemonKingPatternVfx.SpawnCueOneShot(
            impactCue,
            center,
            explosionDiameter,
            Vector2.down,
            "DemonKing_GroggyCounterImpact");
        TryPlayTimedCircleDamage(
            counterImpact,
            demon,
            center,
            explosionDiameter,
            damage,
            knockback,
            ResolveCounterImpactSound(swordCounterBranch),
            counterImpactCameraShake,
            this,
            "DemonKing.GroggyRecoverCounterImpact");

        float holdSeconds = Mathf.Max(counterEndPoseHoldSeconds, minimumImpactPoseHoldSeconds);
        if (holdSeconds > 0f)
            yield return WaitForSecondsUnlessCancelled(holdSeconds, spec);

        if (!IsAbilityCancelled(spec))
            demon.RestoreCombatPose();
    }

    private GroggyCounterBranchVisual ResolveBranchVisual(DemonKingController demon)
    {
        bool swordHeld = IsSwordCounterBranch(demon);
        GroggyCounterBranchVisual branch = swordHeld ? swordVisual : handVisual;
        if (!string.IsNullOrWhiteSpace(branch.CounterAnimation.StateName)
            || branch.CounterImpactVfx.FallbackKind != DemonKingBuiltInVfxKind.None)
        {
            return branch;
        }

        return swordHeld
            ? GroggyCounterBranchVisual.SwordDefault()
            : GroggyCounterBranchVisual.HandDefault();
    }

    private SoundRef ResolveCounterImpactSound(bool swordCounterBranch)
    {
        SoundRef branchSound = swordCounterBranch ? swordCounterImpactSound : handCounterImpactSound;
        return branchSound.IsSet ? branchSound : counterImpactSound;
    }

    private static bool IsSwordCounterBranch(DemonKingController demon)
    {
        return demon != null && demon.RuntimeData.SwordMode == DemonKingEgoSwordMode.Hold;
    }

    private static string ResolveGroggyFallbackState(DemonKingController demon)
    {
        return demon != null && demon.RuntimeData.SwordMode == DemonKingEgoSwordMode.Hold
            ? DemonKingController.DarkLordSwordGroggyState
            : DemonKingController.DarkLordHandGroggyState;
    }

    private static IEnumerator FadeDimming(
        DemonKingWorldDimmingOverlay dimming,
        float targetAlpha,
        float duration,
        AbilitySpec spec)
    {
        if (dimming == null)
        {
            yield return WaitForSecondsUnlessCancelled(duration, spec);
            yield break;
        }

        float startAlpha = dimming.Alpha;
        if (duration <= 0f)
        {
            dimming.SetAlpha(targetAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (IsAbilityCancelled(spec))
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            dimming.SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
            yield return null;
        }

        dimming.SetAlpha(targetAlpha);
    }

    private void PlayWarningPing(DemonKingController demon)
    {
        if (demon == null)
            return;

        SoundRef resolvedWarningPingSound = warningPingSound.IsSet
            ? warningPingSound
            : demon.GroggyRecoverCounterWarningPingSound;
        if (!resolvedWarningPingSound.IsSet)
            return;

        SoundPlaybackUtility.Play(
            resolvedWarningPingSound,
            instigator: demon.gameObject,
            causer: demon.gameObject,
            position: demon.transform.position,
            sourceObject: demon);
    }
}
