using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingFinalDesperation : AbilityLogic_DemonKingFinalDesperation
{
}

// 책임: 마왕 최후 발악 패턴의 중앙 이동, 폭탄 투하, 교차 레이저 시퀀스를 실행한다.
public class AbilityLogic_DemonKingFinalDesperation : AbilityLogic_DemonKingBase
{
    private const string FinalLaserVfxResourcePath = "DemonKing/DemonKingEgoLaserVfx";

    [SerializeField, Min(0.01f)] private float moveToCenterSeconds = 0.6f;
    [SerializeField, Min(0.1f)] private float openingKnockbackDiameter = 40f;
    [SerializeField, Min(0f)] private float openingKnockbackDamage = 0f;
    [SerializeField, Min(0f)] private float openingKnockback = 26f;
    [SerializeField, Min(0f)] private float bombIntervalSeconds = 0.2f;
    [SerializeField, Min(0f)] private float bombWarningSeconds = 0.4f;
    [SerializeField, Min(0.1f)] private float bombDiameter = 2.1f;
    [SerializeField, Min(0f)] private float bombDamage = 1f;
    [SerializeField, Min(0.1f)] private float bombOffsetRange = 5f;
    [SerializeField, Min(0f)] private float laserWarningSeconds = 1f;
    [SerializeField, Min(0f)] private float laserAttackSeconds = 1f;
    [SerializeField, Min(0.1f)] private float laserWidth = 0.75f;
    [SerializeField, Min(0f)] private float laserVfxRayOriginOffset = 0.35f;
    [SerializeField] private string finalLaserSortingLayerName = "Entity";
    [SerializeField] private int finalLaserSortingOrder = -1;
    [SerializeField, Min(0.1f)] private float fallbackLaserLength = 40f;
    [SerializeField, Min(0f)] private float laserDamage = 1f;
    [SerializeField, Min(0.02f)] private float laserDamageIntervalSeconds = 0.35f;
    [SerializeField, Min(0f)] private float finalFloatAmplitude = 0.12f;
    [SerializeField, Min(0f)] private float finalFloatFrequency = 1.1f;
    [SerializeField] private DemonKingBodyAnimationRef openingMoveAnimation;
    [SerializeField] private DemonKingBodyAnimationRef finalPoseAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLord10PercentState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingVfxCueRef bombExplosionVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.DarkLordExplosion2, DemonKingVfxSocketId.FootLandingImpact, Vector2.zero, Vector2.zero);
    [SerializeField] private GameObject laserVfxPrefabOverride;
    [SerializeField] private string laserVfxResourcePath = FinalLaserVfxResourcePath;
    [SerializeField] private SoundRef startSound;
    [SerializeField] private SoundRef bombExplosionSound;
    [SerializeField] private SoundRef laserWarningSound;
    [SerializeField] private SoundRef laserFireSound;
    [SerializeField] private CameraShakeHook openingCameraShake = CameraShakeHook.Create(0.18f, 1f, 0.35f, 0.04f);
    [SerializeField] private CameraShakeHook bombExplosionCameraShake = CameraShakeHook.Create(0.08f, 1f, 0.18f, 0.08f);

    private DemonKingEgoLaserVfx finalLaserVfxPrefab;
    private bool finalLaserVfxMissingLogged;

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        demon.FacePatternDirection(demon.GetDirectionToTargetOrFacing());
        demon.PushFaceTargetLock();
        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingFinalDesperation);

        demon.PushThresholdStaggerGuard();
        Vector2 finalCenter = demon.ArenaCenterPosition;
        float finalFloatElapsed = 0f;
        try
        {
            demon.MarkFinalDesperationStarted();
            demon.CompleteEgoSwordRecall();

            AbilityMotionController2D motion = demon.GetComponent<AbilityMotionController2D>();
            finalCenter = demon.ArenaCenterPosition;
            Vector2 start = demon.transform.position;
            Vector2 delta = finalCenter - start;
            demon.BeginBodyAfterimage();
            try
            {
                PlayBodyAnimation(
                    demon,
                    openingMoveAnimation,
                    null,
                    allowDuringFinalDesperation: true);
                if (delta.sqrMagnitude > 0.0001f && motion != null)
                    motion.StartLunge(start, delta.normalized, delta.magnitude, moveToCenterSeconds, 1.8f);
                else
                    demon.transform.position = finalCenter;

                yield return WaitForSecondsUnlessCancelled(moveToCenterSeconds, spec);
            }
            finally
            {
                demon.StopBodyAfterimage();
            }

            if (IsAbilityCancelled(spec) || demon.IsDead)
                yield break;

            motion?.CancelMotion();
            demon.transform.position = finalCenter;
            PlayBodyAnimation(
                demon,
                finalPoseAnimation,
                DemonKingController.DarkLord10PercentState,
                allowDuringFinalDesperation: true);
            demon.ShowEgoSwordFinalDesperationPlant(finalCenter);
            PlayPatternSound(demon, startSound, finalCenter, this);
            PlayPatternShake(demon, openingCameraShake, Vector2.down, "DemonKing.FinalDesperationStart");
            DemonKingCombatUtil.ApplyCircleDamage(
                demon,
                finalCenter,
                openingKnockbackDiameter * 0.5f,
                demon.DefaultDamageEffect,
                openingKnockbackDamage,
                knockbackImpulse: openingKnockback);
            demon.ReleaseFinalDesperationHealthClamp();

            float bombTimer = 0f;

            IEnumerator RunLaserStep(Vector2 firstDirection, Vector2 secondDirection)
            {
                Vector2 center = finalCenter;
                LineArea firstLine = ResolveFullLineArea(demon, center, firstDirection, laserWidth, fallbackLaserLength);
                LineArea secondLine = ResolveFullLineArea(demon, center, secondDirection, laserWidth, fallbackLaserLength);
                PlayPatternSound(demon, laserWarningSound, center, this);
                ShowLineAreaWarning(demon, firstLine, laserWarningSeconds, applyAdditionalWallClipping: false);
                ShowLineAreaWarning(demon, secondLine, laserWarningSeconds, applyAdditionalWallClipping: false);

                float warningElapsed = 0f;
                while (warningElapsed < laserWarningSeconds)
                {
                    if (IsAbilityCancelled(spec) || demon.IsDead)
                        yield break;

                    float deltaTime = Time.deltaTime;
                    bombTimer = TickFinalBombardment(demon, bombTimer, deltaTime, finalCenter);
                    finalFloatElapsed += deltaTime;
                    ApplyFinalFloating(demon, finalCenter, finalFloatElapsed);
                    warningElapsed += deltaTime;
                    yield return null;
                }

                DemonKingEgoLaserVfx[] firstLaserVfx = SpawnFinalLaserVfx(demon, center, firstDirection);
                DemonKingEgoLaserVfx[] secondLaserVfx = SpawnFinalLaserVfx(demon, center, secondDirection);
                PlayPatternSound(demon, laserFireSound, center, this);
                bool usingAnimatedVfx = HasAnyFinalLaserVfx(firstLaserVfx) || HasAnyFinalLaserVfx(secondLaserVfx);
                if (!usingAnimatedVfx)
                {
                    ShowLineAreaWarning(demon, firstLine, laserAttackSeconds, applyAdditionalWallClipping: false);
                    ShowLineAreaWarning(demon, secondLine, laserAttackSeconds, applyAdditionalWallClipping: false);
                    DemonKingPrimitiveVisual.SpawnSquare(
                        firstLine.Center,
                        firstLine.Size,
                        firstLine.RotationDeg,
                        laserAttackSeconds,
                        AttackSquareColor,
                        "DemonKing_FinalLaserSquareAttack");
                    DemonKingPrimitiveVisual.SpawnSquare(
                        secondLine.Center,
                        secondLine.Size,
                        secondLine.RotationDeg,
                        laserAttackSeconds,
                        AttackSquareColor,
                        "DemonKing_FinalLaserSquareAttack");
                }

                DemonKingCombatUtil.DamageCooldownRegistry laserDamageCooldowns = new();
                float attackElapsed = 0f;
                while (usingAnimatedVfx ? IsAnyFinalLaserVfxPlaying(firstLaserVfx, secondLaserVfx) : attackElapsed < laserAttackSeconds)
                {
                    if (IsAbilityCancelled(spec) || demon.IsDead)
                        yield break;

                    float deltaTime = Time.fixedDeltaTime;
                    bombTimer = TickFinalBombardment(demon, bombTimer, deltaTime, finalCenter);
                    finalFloatElapsed += deltaTime;
                    ApplyFinalFloating(demon, finalCenter, finalFloatElapsed);
                    if (!usingAnimatedVfx || IsAnyFinalLaserDamageActive(firstLaserVfx))
                        ApplyLineAreaDamage(
                            demon,
                            firstLine,
                            laserDamage,
                            damageCooldowns: laserDamageCooldowns,
                            damageIntervalSeconds: laserDamageIntervalSeconds);
                    if (!usingAnimatedVfx || IsAnyFinalLaserDamageActive(secondLaserVfx))
                        ApplyLineAreaDamage(
                            demon,
                            secondLine,
                            laserDamage,
                            damageCooldowns: laserDamageCooldowns,
                            damageIntervalSeconds: laserDamageIntervalSeconds);
                    attackElapsed += deltaTime;
                    yield return new WaitForFixedUpdate();
                }
            }

            while (!IsAbilityCancelled(spec) && !demon.IsDead)
            {
                yield return RunLaserStep(Vector2.right, Vector2.up);
                yield return RunLaserStep(new Vector2(1f, 1f).normalized, new Vector2(1f, -1f).normalized);
            }
        }
        finally
        {
            demon.StopBodyAfterimage();
            demon.PopFaceTargetLock();
            demon.ReleaseFinalDesperationHealthClamp();
            demon.PopThresholdStaggerGuard();
            if (demon != null && !demon.IsDead)
                demon.transform.position = new Vector3(finalCenter.x, finalCenter.y, demon.transform.position.z);
        }
    }

    private void ApplyFinalFloating(DemonKingController demon, Vector2 center, float elapsedSeconds)
    {
        if (demon == null)
            return;

        float amplitude = Mathf.Max(0f, finalFloatAmplitude);
        float frequency = Mathf.Max(0f, finalFloatFrequency);
        float yOffset = amplitude > 0f && frequency > 0f
            ? Mathf.Sin(elapsedSeconds * frequency * Mathf.PI * 2f) * amplitude
            : 0f;
        demon.transform.position = new Vector3(center.x, center.y + yOffset, demon.transform.position.z);
    }

    private float TickFinalBombardment(DemonKingController demon, float timer, float deltaTime, Vector2 fallbackCenter)
    {
        timer -= deltaTime;
        while (timer <= 0f)
        {
            Vector2 targetCenter = demon.CurrentTarget != null
                ? (Vector2)demon.CurrentTarget.position
                : fallbackCenter;

            Vector2 offset = UnityEngine.Random.insideUnitCircle * bombOffsetRange;

            DemonKingDelayedDamageArea.SpawnCircle(
                demon,
                targetCenter + offset,
                bombDiameter,
                bombWarningSeconds,
                bombDamage,
                ignoreOwnerGroggy: true,
                explosionVfxKind: DemonKingDelayedExplosionVfxKind.DarkLordExplosion2,
                impactSound: bombExplosionSound,
                impactCameraShake: bombExplosionCameraShake,
                explosionVfxCue: bombExplosionVfx);

            timer += Mathf.Max(0.01f, bombIntervalSeconds);
        }

        return timer;
    }

    private DemonKingEgoLaserVfx[] SpawnFinalLaserVfx(DemonKingController demon, Vector2 origin, Vector2 direction)
    {
        DemonKingEgoLaserVfx prefab = ResolveFinalLaserVfxPrefab();
        if (demon == null || prefab == null)
            return null;

        Vector2 safeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        float forwardLength = ResolveWallDistance(demon, origin, safeDirection, fallbackLaserLength * 0.5f);
        float backwardLength = ResolveWallDistance(demon, origin, -safeDirection, fallbackLaserLength * 0.5f);
        float forwardOffset = ResolveFinalLaserVfxRayOriginOffset(forwardLength);
        float backwardOffset = ResolveFinalLaserVfxRayOriginOffset(backwardLength);
        Vector2 backwardDirection = -safeDirection;

        return new[]
        {
            SpawnFinalLaserRay(prefab, origin + safeDirection * forwardOffset, safeDirection, forwardLength - forwardOffset),
            SpawnFinalLaserRay(prefab, origin + backwardDirection * backwardOffset, backwardDirection, backwardLength - backwardOffset)
        };
    }

    private float ResolveFinalLaserVfxRayOriginOffset(float rayLength)
    {
        return Mathf.Clamp(laserVfxRayOriginOffset, 0f, Mathf.Max(0f, rayLength - 0.01f));
    }

    private DemonKingEgoLaserVfx SpawnFinalLaserRay(
        DemonKingEgoLaserVfx prefab,
        Vector2 origin,
        Vector2 direction,
        float length)
    {
        if (prefab == null || length <= 0.01f)
            return null;

        DemonKingEgoLaserVfx instance = UnityEngine.Object.Instantiate(prefab);
        instance.name = "DemonKing_FinalLaserAnimatedAttack";
        instance.SetSortingOverride(finalLaserSortingLayerName, finalLaserSortingOrder);
        instance.Play(origin, direction, length, laserWidth, laserAttackSeconds);
        return instance;
    }

    private DemonKingEgoLaserVfx ResolveFinalLaserVfxPrefab()
    {
        if (finalLaserVfxPrefab != null)
            return finalLaserVfxPrefab;

        GameObject prefabObject = laserVfxPrefabOverride != null
            ? laserVfxPrefabOverride
            : !string.IsNullOrWhiteSpace(laserVfxResourcePath)
                ? Resources.Load<GameObject>(laserVfxResourcePath)
                : null;
        if (prefabObject != null)
            finalLaserVfxPrefab = prefabObject.GetComponent<DemonKingEgoLaserVfx>();

        if (finalLaserVfxPrefab == null && !finalLaserVfxMissingLogged)
        {
            finalLaserVfxMissingLogged = true;
            string path = string.IsNullOrWhiteSpace(laserVfxResourcePath)
                ? "(empty)"
                : laserVfxResourcePath;
            CapstoneDiagnostics.EditorOnlyLog.LogWarning(
                $"DemonKing FinalDesperation could not load animated laser VFX from override or Resources/{path}. Falling back to primitive laser visuals.",
                this);
        }

        return finalLaserVfxPrefab;
    }

    private static bool HasAnyFinalLaserVfx(DemonKingEgoLaserVfx[] views)
    {
        if (views == null)
            return false;

        for (int i = 0; i < views.Length; i++)
        {
            if (views[i] != null)
                return true;
        }

        return false;
    }

    private static bool IsAnyFinalLaserDamageActive(DemonKingEgoLaserVfx[] views)
    {
        if (views == null)
            return false;

        for (int i = 0; i < views.Length; i++)
        {
            DemonKingEgoLaserVfx view = views[i];
            if (view != null && view.DamageActive)
                return true;
        }

        return false;
    }

    private static bool IsAnyFinalLaserVfxPlaying(params DemonKingEgoLaserVfx[][] viewGroups)
    {
        if (viewGroups == null)
            return false;

        for (int groupIndex = 0; groupIndex < viewGroups.Length; groupIndex++)
        {
            DemonKingEgoLaserVfx[] views = viewGroups[groupIndex];
            if (views == null)
                continue;

            for (int i = 0; i < views.Length; i++)
            {
                DemonKingEgoLaserVfx view = views[i];
                if (view != null && view.IsPlaying)
                    return true;
            }
        }

        return false;
    }
}
