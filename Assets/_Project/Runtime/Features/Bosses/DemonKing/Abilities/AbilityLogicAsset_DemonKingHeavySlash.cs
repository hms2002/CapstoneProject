using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingHeavySlash : AbilityLogic_DemonKingHeavySlash
{
}

// 책임: 마왕의 강베기 이동, 휘두르기 경고, 범위 피해, 후딜 처리를 실행한다.
public class AbilityLogic_DemonKingHeavySlash : AbilityLogic_DemonKingBase
{
    private const float SlashArrivalTolerance = 0.05f;
    private static readonly RaycastHit2D[] ApproachWallHits = new RaycastHit2D[16];
    [SerializeField, Min(0.1f)] private float moveSpeedMultiplier = 4f;
    [SerializeField, Min(0.01f)] private float fallbackMoveSeconds = 0.35f;
    [SerializeField, Min(0f)] private float stopBeforeTargetDistance = 1.1f;
#pragma warning disable CS0414 // Legacy serialized field retained for existing AL asset compatibility.
    [SerializeField, Min(0f)] private float warningSeconds = 0.75f;
#pragma warning restore CS0414
    [SerializeField, Min(0f)] private float trackingWarningSeconds = 2f;
    [SerializeField, Min(0f)] private float lockOnSeconds = 0.4f;
    [SerializeField, Min(0f)] private float slashCommitDashSeconds = 0.16f;
    [SerializeField, Min(1f)] private float slashCommitDashEaseOutPower = 2f;
    [SerializeField, Min(0.1f)] private float slashRadius = 3.9f;
    [SerializeField, Range(0f, 1f)] private float playerAnchorInWarningRadius = 0.5f;
    [SerializeField, Range(1f, 360f)] private float slashAngle = 110f;
    [SerializeField, Min(0f)] private float damage = 2f;
    [SerializeField, Min(0f)] private float knockback = 10f;
    [SerializeField, Min(0.1f)] private float fallbackLineLength = 40f;
    [SerializeField, Min(0.1f)] private float lineWidth = 0.7f;
    [SerializeField, Min(0.1f)] private float explosionSpacing = 1.35f;
    [SerializeField, Min(0.1f)] private float explosionDiameter = 1.35f;
    [SerializeField, Min(0f)] private float explosionWarningSeconds = 0.15f;
    [SerializeField, Min(0f)] private float explosionStepInterval = 0.04f;
    [SerializeField, Min(0f)] private float explosionDamage = 1f;
    [SerializeField, Min(0f)] private float slashEndPoseHoldSeconds = 0.8f;
    [SerializeField] private DemonKingBodyAnimationRef approachAnimation;
    [SerializeField] private DemonKingBodyAnimationRef slashWarningAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordSlashState, DemonKingBodyFrameSampleMode.HoldFrame, 1);
    [SerializeField] private DemonKingBodyAnimationRef slashCommitAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordSwordSlashState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private DemonKingVfxCueRef slashVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.Slash, DemonKingVfxSocketId.SwordSlashOrigin, Vector2.zero, Vector2.zero, leaveFragment: false);
    [SerializeField] private DemonKingVfxCueRef lineExplosionVfx =
        DemonKingVfxCueRef.BuiltIn(DemonKingBuiltInVfxKind.DarkLordExplosion2, DemonKingVfxSocketId.SwordSlashOrigin, Vector2.zero, Vector2.zero);
    [SerializeField] private SoundRef approachSound;
    [SerializeField] private SoundRef slashCommitSound;
    [SerializeField] private SoundRef lineExplosionSound;
    [SerializeField] private CameraShakeHook slashImpactCameraShake = CameraShakeHook.Create(0.12f, 1f, 0.28f, 0.04f);
    [SerializeField] private CameraShakeHook lineExplosionCameraShake = CameraShakeHook.Create(0.08f, 1f, 0.18f, 0.08f);

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingHeavySlash);

        AbilityMotionController2D motion = demon.GetComponent<AbilityMotionController2D>();
        IAttackTelegraphHandle warning = null;
        AttackTelegraphStyle warningStyle = null;
        demon.PushFaceTargetLock();
        try
        {
            Vector2 moveStart = demon.transform.position;
            Vector2 targetPosition = demon.CurrentTarget != null ? (Vector2)demon.CurrentTarget.position : moveStart;
            Vector2 moveTarget = ResolveSlashStopPosition(moveStart, targetPosition, out Vector2 moveDirection);
            moveTarget = ResolveWallSafeApproachTarget(demon, moveStart, moveTarget);
            Vector2 moveDelta = moveTarget - moveStart;

            if (moveDelta.magnitude > 0.05f)
            {
                float moveDuration = SecondsForSpeed(
                    moveDelta.magnitude,
                    demon.PlayerMoveSpeedReference * moveSpeedMultiplier,
                    fallbackMoveSeconds);

                demon.FacePatternDirection(moveDirection);
                PlayBodyAnimation(demon, approachAnimation, null);
                PlayPatternSound(demon, approachSound, moveStart, this);
                yield return RunSlashApproachMove(demon, motion, moveStart, moveDirection, moveDelta.magnitude, moveDuration, moveTarget, spec);
                if (IsAbilityCancelled(spec))
                    yield break;
            }

            PlayBodyAnimation(demon, slashWarningAnimation, DemonKingController.DarkLordSwordSlashState);

            float safeLockOnSeconds = Mathf.Max(0f, lockOnSeconds);
            float trackingSeconds = Mathf.Max(0f, trackingWarningSeconds);
            Vector2 lockedTargetPosition = ResolveSlashTargetPosition(demon, (Vector2)demon.transform.position);
            ResolveSlashWarningPrediction(
                demon,
                lockedTargetPosition,
                out Vector2 lockedCommitPosition,
                out Vector2 lockedOrigin,
                out Vector2 lockedDirection,
                out Vector2 lockedFacingDirection);

            if (trackingSeconds > 0f)
            {
                warningStyle = CreateRuntimeWarningStyle(demon.DefaultWarningStyle, blinkFromStart: false);
                warning = ShowSectorWarningView(demon, lockedOrigin, lockedDirection, slashRadius, slashAngle, trackingSeconds, warningStyle);
            }
            float trackingElapsed = 0f;
            while (trackingElapsed < trackingSeconds)
            {
                if (IsAbilityCancelled(spec))
                    break;

                lockedTargetPosition = ResolveSlashTargetPosition(demon, lockedTargetPosition);
                ResolveSlashWarningPrediction(
                    demon,
                    lockedTargetPosition,
                    out lockedCommitPosition,
                    out lockedOrigin,
                    out lockedDirection,
                    out lockedFacingDirection);
                UpdateSectorWarning(
                    warning,
                    demon,
                    lockedOrigin,
                    lockedDirection,
                    slashRadius,
                    slashAngle,
                    trackingSeconds,
                    warningStyle);

                trackingElapsed += Time.deltaTime;
                yield return null;
            }

            ReleaseSlashWarning(ref warning, ref warningStyle);

            if (IsAbilityCancelled(spec))
                yield break;

            if (safeLockOnSeconds > 0f)
            {
                warningStyle = CreateRuntimeWarningStyle(demon.DefaultWarningStyle, blinkFromStart: true);
                warning = ShowSectorWarningView(
                    demon,
                    lockedOrigin,
                    lockedDirection,
                    slashRadius,
                    slashAngle,
                    safeLockOnSeconds,
                    warningStyle);
                yield return WaitForSecondsUnlessCancelled(safeLockOnSeconds, spec);
                ReleaseSlashWarning(ref warning, ref warningStyle);

                if (IsAbilityCancelled(spec))
                    yield break;
            }

            Vector2 commitPosition = lockedCommitPosition;
            Vector2 commitDirection = lockedFacingDirection.sqrMagnitude > 0.0001f
                ? lockedFacingDirection.normalized
                : lockedDirection.sqrMagnitude > 0.0001f
                    ? lockedDirection.normalized
                    : Vector2.right;

            motion?.CancelMotion();
            demon.FacePatternDirection(commitDirection);
            yield return RunSlashCommitDash(demon, motion, commitPosition, spec);
            if (IsAbilityCancelled(spec))
                yield break;

            // Keep the locked warning authoritative if the path becomes blocked during the dash.
            if (Vector2.Distance(demon.transform.position, commitPosition) > SlashArrivalTolerance)
                yield break;

            Vector2[] lineDirections = CreateHeavySlashLineDirections(lockedDirection);
            LineArea[] lineAreas = new LineArea[lineDirections.Length];
            for (int i = 0; i < lineDirections.Length; i++)
                lineAreas[i] = ResolveForwardLineArea(demon, lockedOrigin, lineDirections[i], lineWidth, fallbackLineLength);

            DemonKingAnimationClipVisual slashVfx = SpawnSlashVfx(lockedOrigin, lockedDirection);
            void CommitSlashDamage()
            {
                if (IsAbilityCancelled(spec) || demon == null || demon.IsDead)
                    return;

                PlayBodyAnimation(demon, slashCommitAnimation, DemonKingController.DarkLordSwordSlashState);
                PlayPatternSound(demon, slashCommitSound, lockedOrigin, this);
                PlayPatternShake(demon, slashImpactCameraShake, lockedDirection, "DemonKing.HeavySlashImpact");
                DemonKingCombatUtil.ApplySectorDamage(
                    demon,
                    lockedOrigin,
                    lockedDirection,
                    slashRadius,
                    slashAngle,
                    demon.DefaultDamageEffect,
                    damage,
                    knockback);
            }

            if (!DemonKingPatternVfx.TryPlayTimedSignal(slashVfx, CommitSlashDamage))
                CommitSlashDamage();

            yield return SpawnLineExplosions(demon, lockedOrigin, lineDirections, lineAreas, spec);
            if (!IsAbilityCancelled(spec) && slashEndPoseHoldSeconds > 0f)
            {
                PlayBodyAnimation(demon, slashCommitAnimation, DemonKingController.DarkLordSwordSlashState);
                yield return WaitForSecondsUnlessCancelled(slashEndPoseHoldSeconds, spec);
            }
        }
        finally
        {
            ReleaseSlashWarning(ref warning, ref warningStyle);
            demon.PopFaceTargetLock();
        }
    }

    private static void ReleaseSlashWarning(ref IAttackTelegraphHandle warning, ref AttackTelegraphStyle style)
    {
        warning?.Release();
        warning = null;
        if (style != null)
            UnityEngine.Object.Destroy(style);
        style = null;
    }

    private IEnumerator RunSlashCommitDash(
        DemonKingController demon,
        AbilityMotionController2D motion,
        Vector2 targetPosition,
        AbilitySpec spec)
    {
        if (demon == null)
            yield break;

        Vector2 start = demon.transform.position;
        targetPosition = ResolveWallSafeApproachTarget(demon, start, targetPosition);
        Vector2 delta = targetPosition - start;
        float distance = delta.magnitude;
        if (distance <= 0.01f)
            yield break;

        float duration = Mathf.Max(0f, slashCommitDashSeconds);
        if (duration <= 0f)
        {
            MoveSlashWithWallCheck(demon, targetPosition);
            yield break;
        }

        Vector2 direction = delta / distance;
        demon.BeginBodyAfterimage();
        try
        {
            if (motion != null)
            {
                motion.StartLunge(
                    start,
                    direction,
                    distance,
                    duration,
                    Mathf.Max(1f, slashCommitDashEaseOutPower));
                int motionVersion = motion.MotionVersion;
                yield return WaitForSecondsUnlessCancelled(duration, spec);
                // Let the motor consume the last physics step instead of snapping to its endpoint.
                while (!IsAbilityCancelled(spec) && motion.HasActiveMotion && motion.MotionVersion == motionVersion)
                    yield return null;
            }
            else
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    if (IsAbilityCancelled(spec))
                        yield break;

                    float normalized = Mathf.Clamp01(elapsed / duration);
                    float t = 1f - Mathf.Pow(1f - normalized, Mathf.Max(1f, slashCommitDashEaseOutPower));
                    MoveSlashWithWallCheck(demon, Vector2.Lerp(start, targetPosition, t));
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                if (!IsAbilityCancelled(spec))
                    MoveSlashWithWallCheck(demon, targetPosition);
            }
        }
        finally
        {
            motion?.CancelMotion();
            demon.StopBodyAfterimage();
        }
    }

    private static void MoveSlashWithWallCheck(DemonKingController demon, Vector2 targetPosition)
    {
        Vector3 currentPosition = demon.transform.position;
        Vector2 safePosition = ResolveWallSafeApproachTarget(demon, currentPosition, targetPosition);
        demon.transform.position = new Vector3(safePosition.x, safePosition.y, currentPosition.z);
        if (demon.TryGetComponent(out Rigidbody2D body))
            body.position = safePosition;
        Physics2D.SyncTransforms();
    }

    private IEnumerator RunSlashApproachMove(
        DemonKingController demon,
        AbilityMotionController2D motion,
        Vector2 start,
        Vector2 direction,
        float distance,
        float duration,
        Vector2 targetPosition,
        AbilitySpec spec)
    {
        if (demon == null)
            yield break;

        demon.BeginBodyAfterimage();
        try
        {
            if (motion != null)
            {
                motion.StartLunge(start, direction, distance, duration, 1.8f);
                yield return WaitForSecondsUnlessCancelled(duration, spec);
            }
            else
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    if (IsAbilityCancelled(spec))
                        yield break;

                    float normalized = Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, duration));
                    float t = 1f - Mathf.Pow(1f - normalized, 1.8f);
                    MoveSlashWithWallCheck(demon, Vector2.Lerp(start, targetPosition, t));
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }
        }
        finally
        {
            motion?.CancelMotion();
            demon.StopBodyAfterimage();
        }
    }

    private static Vector2 ResolveWallSafeApproachTarget(DemonKingController demon, Vector2 start, Vector2 target)
    {
        Vector2 delta = target - start;
        float distance = delta.magnitude;
        if (distance <= 0.0001f) return start;

        ContactFilter2D filter = new();
        filter.SetLayerMask(demon.WallMask);
        filter.useTriggers = false;
        Collider2D probe = demon.WallRushCollisionProbe;
        Rigidbody2D body = demon.GetComponent<Rigidbody2D>();
        int count;
        if (probe != null && probe.enabled && probe.gameObject.activeInHierarchy)
            count = probe.Cast(delta / distance, filter, ApproachWallHits, distance);
        else if (body != null)
            count = body.Cast(delta / distance, filter, ApproachWallHits, distance);
        else
            return start; // No body geometry means no safe approach can be established.

        float allowedDistance = distance;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = ApproachWallHits[i];
            if (hit.collider == null || (body != null && hit.collider.attachedRigidbody == body)) continue;
            allowedDistance = Mathf.Min(allowedDistance, Mathf.Max(0f, hit.distance - 0.03f));
        }
        return start + delta / distance * allowedDistance;
    }

    private Vector2 ResolveSlashStopPosition(Vector2 currentPosition, Vector2 targetPosition, out Vector2 direction)
    {
        Vector2 delta = targetPosition - currentPosition;
        if (delta.sqrMagnitude <= 0.0001f)
        {
            direction = Vector2.right;
            return currentPosition;
        }

        direction = delta.normalized;
        float travelDistance = Mathf.Max(0f, delta.magnitude - Mathf.Max(0f, stopBeforeTargetDistance));
        return currentPosition + direction * travelDistance;
    }

    private Vector2 ResolveSlashTargetPosition(DemonKingController demon, Vector2 fallbackPosition)
    {
        return demon != null && demon.CurrentTarget != null
            ? (Vector2)demon.CurrentTarget.position
            : fallbackPosition;
    }

    private void ResolveSlashWarningPrediction(
        DemonKingController demon,
        Vector2 targetPosition,
        out Vector2 commitPosition,
        out Vector2 warningOrigin,
        out Vector2 warningDirection,
        out Vector2 facingDirection)
    {
        Vector2 currentPosition = demon != null ? (Vector2)demon.transform.position : targetPosition;
        facingDirection = targetPosition - currentPosition;
        if (facingDirection.sqrMagnitude <= 0.0001f)
            facingDirection = demon != null ? demon.FacingDirection : Vector2.right;

        facingDirection = facingDirection.sqrMagnitude > 0.0001f
            ? facingDirection.normalized
            : Vector2.right;

        float playerAnchorDistance = Mathf.Max(0f, slashRadius) * Mathf.Clamp01(playerAnchorInWarningRadius);
        warningOrigin = targetPosition - facingDirection * playerAnchorDistance;
        commitPosition = ResolveSlashCommitBasePosition(demon, warningOrigin, facingDirection);
        if (demon != null)
        {
            // Player anchoring proposes a destination; body clearance determines the actual warning and hit origin.
            commitPosition = ResolveWallSafeApproachTarget(demon, currentPosition, commitPosition);
            warningOrigin = demon.ResolveVfxSocketWorldAtBasePosition(
                DemonKingVfxSocketId.SwordSlashOrigin,
                commitPosition,
                Vector2.zero);
        }
        Vector2 playerOffset = targetPosition - warningOrigin;
        warningDirection = playerOffset.sqrMagnitude > 0.0001f
            ? playerOffset.normalized
            : facingDirection;
    }

    private Vector2 ResolveSlashCommitBasePosition(
        DemonKingController demon,
        Vector2 slashOrigin,
        Vector2 facingDirection)
    {
        if (demon == null)
            return slashOrigin;

        Vector2 safeFacing = facingDirection.sqrMagnitude > 0.0001f
            ? facingDirection.normalized
            : demon.FacingDirection;

        demon.FacePatternDirection(safeFacing);
        Vector2 currentBasePosition = demon.transform.position;
        Vector2 currentSocketPosition = demon.ResolveVfxSocketWorldAtBasePosition(
            DemonKingVfxSocketId.SwordSlashOrigin,
            currentBasePosition,
            Vector2.zero);
        Vector2 socketOffset = currentSocketPosition - currentBasePosition;
        return slashOrigin - socketOffset;
    }

    private static Vector2[] CreateHeavySlashLineDirections(Vector2 centerDirection)
    {
        Vector2 forward = centerDirection.sqrMagnitude > 0.0001f ? centerDirection.normalized : Vector2.right;
        return new[]
        {
            (Vector2)(Quaternion.Euler(0f, 0f, -30f) * (Vector3)forward),
            forward,
            (Vector2)(Quaternion.Euler(0f, 0f, 30f) * (Vector3)forward)
        };
    }

    private IEnumerator SpawnLineExplosions(
        DemonKingController demon,
        Vector2 origin,
        IReadOnlyList<Vector2> lineDirections,
        IReadOnlyList<LineArea> lineAreas,
        AbilitySpec spec)
    {
        float firstDistance = Mathf.Max(0.5f, explosionSpacing);
        float maxLength = 0f;
        for (int i = 0; i < lineAreas.Count; i++)
            maxLength = Mathf.Max(maxLength, lineAreas[i].Length);

        for (float distance = firstDistance; distance <= maxLength + 0.01f; distance += explosionSpacing)
        {
            if (IsAbilityCancelled(spec))
                yield break;

            List<Vector2> centers = new();
            for (int i = 0; i < lineDirections.Count; i++)
            {
                if (distance > lineAreas[i].Length + 0.01f)
                    continue;

                Vector2 direction = lineDirections[i].sqrMagnitude > 0.0001f ? lineDirections[i].normalized : Vector2.right;
                centers.Add(origin + direction * distance);
            }

            DemonKingDelayedDamageArea.SpawnCircleCluster(
                demon,
                centers,
                explosionDiameter,
                explosionWarningSeconds,
                explosionDamage,
                explosionVfxKind: DemonKingDelayedExplosionVfxKind.DarkLordExplosion2,
                impactSound: lineExplosionSound,
                impactCameraShake: lineExplosionCameraShake,
                explosionVfxCue: lineExplosionVfx);

            if (explosionStepInterval > 0f)
                yield return WaitForSecondsUnlessCancelled(explosionStepInterval, spec);
        }

        yield return WaitForSecondsUnlessCancelled(explosionWarningSeconds, spec);
    }

    private DemonKingAnimationClipVisual SpawnSlashVfx(Vector2 origin, Vector2 direction)
    {
        if (slashVfx.PrefabOverride == null && slashVfx.FallbackKind == DemonKingBuiltInVfxKind.Slash)
            return DemonKingPatternVfx.SpawnSlash(origin, direction, slashRadius);

        return DemonKingPatternVfx.SpawnCueOneShot(
            slashVfx,
            origin,
            slashRadius,
            direction,
            "DemonKing_HeavySlashVfx");
    }
}
