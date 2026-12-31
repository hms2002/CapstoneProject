using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

// 책임: 마왕의 연속 마법 발사 전략을 에셋으로 제공한다.
public sealed class AbilityLogicAsset_DemonKingHomingMagic : AbilityLogic_DemonKingHomingMagic
{
}

// 책임: 마왕의 유도 마법 생성, 조준, 발사, 명중 처리를 실행한다.
public class AbilityLogic_DemonKingHomingMagic : AbilityLogic_DemonKingBase
{
    private const string StockOrbVisualResourcePath = "DemonKing/Vfx/HomingMagicBaltStockVfx";
    private const string FiredProjectileVisualResourcePath = "DemonKing/Vfx/HomingMagicBaltProjectileVfx";

    private static readonly Vector2[] CardinalDirections =
    {
        Vector2.up,
        Vector2.down,
        Vector2.left,
        Vector2.right
    };

    [SerializeField, Min(1)] private int projectileCount = 5;
    [SerializeField, Min(0f)] private float aimWarningSeconds = 0.35f;
    [SerializeField, Min(0.01f)] private float aimWarningWidth = 0.18f;
    [SerializeField, Min(0.01f)] private float moveSeconds = 0.18f;
    [SerializeField, Min(0f)] private float shotIntervalSeconds = 0.4f;
    [SerializeField, Min(0.1f)] private float projectileSpeedMultiplier = 5f;
    [SerializeField, Min(0.05f)] private float projectileRadius = 0.35f;
    [SerializeField, Min(0f)] private float projectileDamage = 1f;
    [SerializeField, Min(0.1f)] private float lifetimeSeconds = 4f;
    [SerializeField, Min(0.1f)] private float orbSpawnRadius = 1.15f;
    [SerializeField, Min(0.1f)] private float wallProbeRadius = 0.45f;
    [SerializeField] private GameObject stockOrbVisualPrefab;
    [SerializeField] private GameObject firedProjectileVisualPrefab;
    [SerializeField] private Vector2 stockOrbBaseLocalOffset = new(0f, 1.6f);
    [SerializeField, Min(0f)] private float stockOrbSpacing = 0.45f;
    [SerializeField, Min(0f)] private float stockOrbArcHeight = 0.35f;
    [SerializeField] private DemonKingBodyAnimationRef castAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandBaltState, DemonKingBodyFrameSampleMode.HoldFirstFrame);
    [SerializeField] private DemonKingBodyAnimationRef fireAnimation =
        DemonKingBodyAnimationRef.State(DemonKingController.DarkLordHandBaltState, DemonKingBodyFrameSampleMode.HoldLastFrame);
    [SerializeField] private SoundRef castSound;
    [SerializeField] private SoundRef fireSound;

    private GameObject resolvedStockOrbVisualPrefab;
    private GameObject resolvedFiredProjectileVisualPrefab;
    private bool stockOrbVisualMissingLogged;
    private bool firedProjectileVisualMissingLogged;

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        if (demon == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingHomingMagic);

        AbilityMotionController2D motion = demon.GetComponent<AbilityMotionController2D>();
        Func<Vector2, bool> stepBlocked = delta => IsMagicStepBlocked(demon, delta);
        demon.PushFaceTargetLock();
        List<GameObject> stockOrbVisuals = null;
        IAttackTelegraphHandle aimWarning = null;
        try
        {
            int count = Mathf.Max(1, projectileCount);
            GameObject stockVisualPrefab = ResolveStockOrbVisualPrefab();
            GameObject firedVisualPrefab = ResolveFiredProjectileVisualPrefab();
            stockOrbVisuals = CreateStockOrbVisuals(demon, count, stockVisualPrefab);
            const float preparationSeconds = 1.5f;
            Vector2 firstSpawn = ResolveNextProjectileSpawnPosition(demon, stockOrbVisuals, 0, count, out int firstStockIndex);
            Vector2 firstDirection = ResolveProjectileDirection(demon, firstSpawn);
            Vector2 firstTarget = ResolveAimTargetPosition(demon, firstSpawn, firstDirection);
            int sideSign = ResolveTargetSideSign(demon);
            var stockScales = new Vector3[stockOrbVisuals.Count];
            var stockRenderers = new SpriteRenderer[stockOrbVisuals.Count][];
            var stockColors = new Color[stockOrbVisuals.Count][];
            for (int j = 0; j < stockOrbVisuals.Count; j++)
            {
                stockScales[j] = stockOrbVisuals[j].transform.localScale;
                stockRenderers[j] = stockOrbVisuals[j].GetComponentsInChildren<SpriteRenderer>(true);
                stockColors[j] = new Color[stockRenderers[j].Length];
                for (int k = 0; k < stockRenderers[j].Length; k++)
                    stockColors[j][k] = stockRenderers[j][k].color;
                stockOrbVisuals[j].SetActive(false);
            }
            PlayBodyAnimation(demon, castAnimation, DemonKingController.DarkLordHandBaltState);
            aimWarning = ShowLineWarning(demon, firstSpawn,
                ResolveProjectileWarningEnd(demon, firstSpawn, firstTarget, demon.PlayerMoveSpeedReference * projectileSpeedMultiplier * lifetimeSeconds),
                aimWarningWidth, preparationSeconds);
            float preparationElapsed = 0f;
            while (preparationElapsed < preparationSeconds)
            {
                if (IsAbilityCancelled(spec) || demon.IsDead)
                    yield break;
                if (preparationElapsed < preparationSeconds - 0.35f)
                    firstTarget = ResolveAimTargetPosition(demon, firstSpawn, ResolveProjectileDirection(demon, firstSpawn));
                firstDirection = (firstTarget - firstSpawn).normalized;
                UpdateLineWarning(aimWarning, demon, firstSpawn,
                    ResolveProjectileWarningEnd(demon, firstSpawn, firstTarget, demon.PlayerMoveSpeedReference * projectileSpeedMultiplier * lifetimeSeconds),
                    aimWarningWidth, preparationSeconds);
                for (int j = 0; j < stockOrbVisuals.Count; j++)
                {
                    int order = sideSign >= 0 ? stockOrbVisuals.Count - 1 - j : j;
                    float amount = Mathf.Clamp01((preparationElapsed - order * preparationSeconds / count) / (preparationSeconds / count));
                    stockOrbVisuals[j].SetActive(amount > 0f);
                    float smooth = Mathf.SmoothStep(0f, 1f, amount);
                    stockOrbVisuals[j].transform.localScale = stockScales[j] * Mathf.Lerp(0.2f, 1f, smooth);
                    for (int k = 0; k < stockRenderers[j].Length; k++)
                    {
                        Color color = stockColors[j][k];
                        color.a *= smooth;
                        stockRenderers[j][k].color = color;
                    }
                }
                preparationElapsed += Time.deltaTime;
                yield return null;
            }
            for (int j = 0; j < stockOrbVisuals.Count; j++)
            {
                stockOrbVisuals[j].SetActive(true);
                stockOrbVisuals[j].transform.localScale = stockScales[j];
                for (int k = 0; k < stockRenderers[j].Length; k++)
                    stockRenderers[j][k].color = stockColors[j][k];
            }
            aimWarning?.Release();
            aimWarning = null;

            for (int i = 0; i < count; i++)
            {
                if (IsAbilityCancelled(spec))
                    yield break;

                Vector2 bossPosition = demon.transform.position;
                Vector2 spawnPosition = ResolveNextProjectileSpawnPosition(
                    demon,
                    stockOrbVisuals,
                    i,
                    count,
                    out int selectedStockOrbIndex);
                if (i == 0)
                {
                    selectedStockOrbIndex = firstStockIndex;
                    spawnPosition = firstSpawn;
                }
                Vector2 fireDirection = i == 0 ? firstDirection : ResolveProjectileDirection(demon, spawnPosition);
                demon.FacePatternDirection(fireDirection);
                PlayPatternSound(demon, castSound, bossPosition, this);
                PlayBodyAnimation(demon, castAnimation, DemonKingController.DarkLordHandBaltState);

                float aimSeconds = i == 0 ? 0f : Mathf.Max(0f, aimWarningSeconds);
                aimWarning = aimSeconds > 0f
                    ? ShowLineWarning(
                        demon,
                        spawnPosition,
                        ResolveProjectileWarningEnd(demon, spawnPosition, ResolveAimTargetPosition(demon, spawnPosition, fireDirection), demon.PlayerMoveSpeedReference * projectileSpeedMultiplier * lifetimeSeconds),
                        aimWarningWidth,
                        aimSeconds)
                    : null;
                float aimElapsed = 0f;
                while (aimElapsed < aimSeconds)
                {
                    if (IsAbilityCancelled(spec))
                        break;

                    if (TryGetStockOrbPosition(stockOrbVisuals, selectedStockOrbIndex, out Vector2 stockPosition))
                        spawnPosition = stockPosition;

                    fireDirection = ResolveProjectileDirection(demon, spawnPosition);
                    // The orb can aim independently; keep the current casting pose facing.
                    UpdateLineWarning(
                        aimWarning,
                        demon,
                        spawnPosition,
                        ResolveProjectileWarningEnd(demon, spawnPosition, ResolveAimTargetPosition(demon, spawnPosition, fireDirection), demon.PlayerMoveSpeedReference * projectileSpeedMultiplier * lifetimeSeconds),
                        aimWarningWidth,
                        aimSeconds);

                    aimElapsed += Time.deltaTime;
                    yield return null;
                }

                aimWarning?.Release();
                if (IsAbilityCancelled(spec))
                    yield break;

                if (selectedStockOrbIndex >= 0)
                {
                    ConsumeStockOrbAtIndex(stockOrbVisuals, selectedStockOrbIndex);
                    ApplyStockOrbLayout(demon, stockOrbVisuals);
                }

                fireDirection = i == 0 ? firstDirection : ResolveProjectileDirection(demon, spawnPosition);
                DemonKingProjectile2D.Spawn(
                    demon,
                    spawnPosition,
                    fireDirection,
                    null,
                    demon.PlayerMoveSpeedReference * projectileSpeedMultiplier,
                    0f,
                    projectileRadius,
                    projectileDamage,
                    lifetimeSeconds,
                    firedVisualPrefab);
                PlayPatternSound(demon, fireSound, spawnPosition, this);
                PlayBodyAnimation(demon, fireAnimation, DemonKingController.DarkLordHandBaltState);

                bossPosition = demon.transform.position;
                Vector2 moveDirection = ResolveMagicMoveDirection(demon, bossPosition);
                float moveDistance = demon.PlayerDashDistanceReference;
                float moveWaitSeconds = Mathf.Max(0f, moveSeconds);
                if (moveDirection == Vector2.zero || motion == null || moveDistance <= 0f)
                {
                    yield return WaitForSecondsUnlessCancelled(Mathf.Max(moveWaitSeconds, shotIntervalSeconds), spec);
                    continue;
                }
                demon.BeginBodyAfterimage();
                try
                {
                    motion.StartLunge(bossPosition, moveDirection, moveDistance, moveSeconds, 1.8f, stepBlocked);

                    yield return WaitForSecondsUnlessCancelled(moveWaitSeconds, spec);
                }
                finally
                {
                    demon.StopBodyAfterimage();
                }

                if (IsAbilityCancelled(spec))
                    yield break;

                float remainingWaitSeconds = Mathf.Max(0f, shotIntervalSeconds - moveWaitSeconds);
                yield return WaitForSecondsUnlessCancelled(remainingWaitSeconds, spec);
            }
        }
        finally
        {
            aimWarning?.Release();
            motion?.CancelMotion();
            CleanupStockOrbVisuals(stockOrbVisuals);
            demon.PopFaceTargetLock();
        }
    }

    private List<GameObject> CreateStockOrbVisuals(
        DemonKingController demon,
        int count,
        GameObject visualPrefab)
    {
        List<GameObject> stockOrbVisuals = new();
        if (demon == null || visualPrefab == null)
            return stockOrbVisuals;

        int safeCount = Mathf.Max(0, count);
        for (int i = 0; i < safeCount; i++)
        {
            GameObject visual = UnityEngine.Object.Instantiate(visualPrefab, demon.transform);
            if (visual == null)
                continue;

            visual.name = "DemonKing_HomingMagicStockOrb";
            ConfigureStockOrbVisual(visual);
            stockOrbVisuals.Add(visual);
        }

        ApplyStockOrbLayout(demon, stockOrbVisuals);
        return stockOrbVisuals;
    }

    private static void ConfigureStockOrbVisual(GameObject visual)
    {
        if (visual == null)
            return;

        SpriteRenderer[] renderers = visual.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            DemonKingPrimitiveVisual.ApplyProjectileSorting(renderers[i]);

        Collider2D[] colliders = visual.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = false;
    }

    private Vector2 ResolveNextProjectileSpawnPosition(
        DemonKingController demon,
        List<GameObject> stockOrbVisuals,
        int shotIndex,
        int totalCount,
        out int stockOrbIndex)
    {
        if (TrySelectTargetSideStockOrb(demon, stockOrbVisuals, out stockOrbIndex, out Vector2 stockPosition))
            return stockPosition;

        stockOrbIndex = -1;
        Vector2 bossPosition = demon.transform.position;
        Vector2 spawnOffset = ResolveOrbOffset(shotIndex, totalCount, demon.GetDirectionToTargetOrFacing(bossPosition));
        return bossPosition + spawnOffset;
    }

    private bool TrySelectTargetSideStockOrb(
        DemonKingController demon,
        List<GameObject> stockOrbVisuals,
        out int selectedIndex,
        out Vector2 position)
    {
        selectedIndex = -1;
        position = Vector2.zero;
        if (demon == null || stockOrbVisuals == null || stockOrbVisuals.Count == 0)
            return false;

        int sideSign = ResolveTargetSideSign(demon);
        float selectedX = sideSign >= 0 ? float.NegativeInfinity : float.PositiveInfinity;
        for (int i = 0; i < stockOrbVisuals.Count; i++)
        {
            GameObject visual = stockOrbVisuals[i];
            if (visual == null)
                continue;

            float localX = visual.transform.localPosition.x;
            bool better = sideSign >= 0
                ? localX > selectedX
                : localX < selectedX;
            if (!better)
                continue;

            selectedX = localX;
            selectedIndex = i;
        }

        if (selectedIndex < 0)
            return false;

        GameObject selected = stockOrbVisuals[selectedIndex];
        if (selected == null)
            return false;

        position = selected.transform.position;
        return true;
    }

    private static bool TryGetStockOrbPosition(
        List<GameObject> stockOrbVisuals,
        int stockOrbIndex,
        out Vector2 position)
    {
        position = Vector2.zero;
        if (stockOrbVisuals == null || stockOrbIndex < 0 || stockOrbIndex >= stockOrbVisuals.Count)
            return false;

        GameObject visual = stockOrbVisuals[stockOrbIndex];
        if (visual == null)
            return false;

        position = visual.transform.position;
        return true;
    }

    private static void ConsumeStockOrbAtIndex(List<GameObject> stockOrbVisuals, int stockOrbIndex)
    {
        if (stockOrbVisuals == null || stockOrbIndex < 0 || stockOrbIndex >= stockOrbVisuals.Count)
            return;

        GameObject visual = stockOrbVisuals[stockOrbIndex];
        stockOrbVisuals.RemoveAt(stockOrbIndex);
        if (visual != null)
            UnityEngine.Object.Destroy(visual);
    }

    private static Vector2 ResolveProjectileDirection(DemonKingController demon, Vector2 spawnPosition)
    {
        if (demon != null && demon.CurrentTarget != null)
        {
            Vector2 delta = (Vector2)demon.CurrentTarget.position - spawnPosition;
            if (delta.sqrMagnitude > 0.0001f)
                return delta.normalized;
        }

        return demon != null ? demon.GetDirectionToTargetOrFacing(spawnPosition) : Vector2.right;
    }

    private static Vector2 ResolveAimTargetPosition(
        DemonKingController demon,
        Vector2 spawnPosition,
        Vector2 fallbackDirection)
    {
        if (demon != null && demon.CurrentTarget != null)
            return demon.CurrentTarget.position;

        Vector2 safeDirection = fallbackDirection.sqrMagnitude > 0.0001f
            ? fallbackDirection.normalized
            : Vector2.right;
        return spawnPosition + safeDirection * 8f;
    }

    private static int ResolveTargetSideSign(DemonKingController demon)
    {
        if (demon == null)
            return 1;

        float deltaX = 0f;
        if (demon.CurrentTarget != null)
            deltaX = demon.CurrentTarget.position.x - demon.transform.position.x;

        if (Mathf.Abs(deltaX) <= 0.01f)
            deltaX = demon.FacingDirection.x;

        return deltaX < 0f ? -1 : 1;
    }

    private void ApplyStockOrbLayout(DemonKingController demon, List<GameObject> stockOrbVisuals)
    {
        if (demon == null || stockOrbVisuals == null)
            return;

        PruneStockOrbVisuals(stockOrbVisuals);
        int count = stockOrbVisuals.Count;
        for (int i = 0; i < count; i++)
        {
            GameObject visual = stockOrbVisuals[i];
            if (visual == null)
                continue;

            Transform visualTransform = visual.transform;
            if (visualTransform.parent != demon.transform)
                visualTransform.SetParent(demon.transform, true);

            Vector2 localOffset = CalculateStockOrbLocalOffset(demon, i, count);
            visualTransform.localPosition = new Vector3(localOffset.x, localOffset.y, 0f);
            visualTransform.localRotation = Quaternion.identity;
        }
    }

    private Vector2 CalculateStockOrbLocalOffset(DemonKingController demon, int index, int count)
    {
        Vector2 baseLocalOffset = demon != null
            ? (Vector2)demon.ResolveVfxSocketLocal(DemonKingVfxSocketId.HomingStockCenter, stockOrbBaseLocalOffset)
            : stockOrbBaseLocalOffset;

        if (count <= 0)
            return baseLocalOffset;

        float centeredIndex = index - (count - 1) * 0.5f;
        float maxCenteredIndex = Mathf.Max(1f, (count - 1) * 0.5f);
        float centerRatio = 1f - Mathf.Clamp01(Mathf.Abs(centeredIndex) / maxCenteredIndex);
        float arcOffsetY = stockOrbArcHeight * centerRatio;
        return baseLocalOffset + new Vector2(centeredIndex * stockOrbSpacing, arcOffsetY);
    }

    private static void PruneStockOrbVisuals(List<GameObject> stockOrbVisuals)
    {
        if (stockOrbVisuals == null)
            return;

        for (int i = stockOrbVisuals.Count - 1; i >= 0; i--)
        {
            if (stockOrbVisuals[i] == null)
                stockOrbVisuals.RemoveAt(i);
        }
    }

    private static void CleanupStockOrbVisuals(List<GameObject> stockOrbVisuals)
    {
        if (stockOrbVisuals == null)
            return;

        for (int i = stockOrbVisuals.Count - 1; i >= 0; i--)
        {
            if (stockOrbVisuals[i] != null)
                UnityEngine.Object.Destroy(stockOrbVisuals[i]);
        }

        stockOrbVisuals.Clear();
    }

    private GameObject ResolveStockOrbVisualPrefab()
    {
        if (stockOrbVisualPrefab != null)
            return stockOrbVisualPrefab;

        if (resolvedStockOrbVisualPrefab == null)
            resolvedStockOrbVisualPrefab = Resources.Load<GameObject>(StockOrbVisualResourcePath);

        if (resolvedStockOrbVisualPrefab == null && !stockOrbVisualMissingLogged)
        {
            stockOrbVisualMissingLogged = true;
            CapstoneDiagnostics.EditorOnlyLog.LogWarning($"DemonKing HomingMagic stock VFX prefab not found at Resources/{StockOrbVisualResourcePath}. Stock display will be skipped.", this);
        }

        return resolvedStockOrbVisualPrefab;
    }

    private GameObject ResolveFiredProjectileVisualPrefab()
    {
        if (firedProjectileVisualPrefab != null)
            return firedProjectileVisualPrefab;

        if (resolvedFiredProjectileVisualPrefab == null)
            resolvedFiredProjectileVisualPrefab = Resources.Load<GameObject>(FiredProjectileVisualResourcePath);

        if (resolvedFiredProjectileVisualPrefab == null && !firedProjectileVisualMissingLogged)
        {
            firedProjectileVisualMissingLogged = true;
            CapstoneDiagnostics.EditorOnlyLog.LogWarning($"DemonKing HomingMagic projectile VFX prefab not found at Resources/{FiredProjectileVisualResourcePath}. Primitive projectile visual will be used.", this);
        }

        return resolvedFiredProjectileVisualPrefab;
    }

    private Vector2 ResolveOrbOffset(int index, int count, Vector2 forward)
    {
        float centerAngle = DemonKingCombatUtil.RotationDeg(forward);
        float angleStep = 360f / Mathf.Max(1, count);
        float angle = centerAngle + angleStep * index;
        return (Vector2)(Quaternion.Euler(0f, 0f, angle) * Vector2.right) * orbSpawnRadius;
    }

    private Vector2 ResolveMagicMoveDirection(DemonKingController demon, Vector2 origin)
    {
        int startIndex = UnityEngine.Random.Range(0, CardinalDirections.Length);
        float distance = demon.PlayerDashDistanceReference;
        for (int i = 0; i < CardinalDirections.Length; i++)
        {
            Vector2 direction = CardinalDirections[(startIndex + i) % CardinalDirections.Length];
            if (!WouldHitWall(demon, origin, direction, distance) &&
                !IsMagicStepBlocked(demon, direction * distance))
                return direction;
        }

        return Vector2.zero;
    }

    // The scene's solid box is offset above the boss pivot. Sweep that box, not the hurtbox.
    private bool IsMagicStepBlocked(DemonKingController demon, Vector2 delta)
    {
        if (demon == null || demon.CurrentTarget == null) return true;
        Collider2D probe = demon.WallRushCollisionProbe;
        Vector2 center = demon.transform.position;
        Vector2 size = Vector2.one * (2f * wallProbeRadius);
        if (probe != null && probe.isActiveAndEnabled && !probe.isTrigger)
        {
            Bounds bounds = probe.bounds;
            center = bounds.center;
            size = bounds.size;
        }

        ContactFilter2D filter = new() { useTriggers = false };
        filter.SetLayerMask(demon.WallMask.value | demon.TargetMask.value);
        float distance = delta.magnitude;
        if (distance < 0.00001f) return false;
        Vector2 direction = delta / distance;
        return Physics2D.BoxCast(center, size, 0f, direction, filter, magicHits, distance + 0.04f) > 0 ||
            Physics2D.OverlapBox(center + delta, size, 0f, filter, landingHits) > 0;
    }

    [NonSerialized] private readonly RaycastHit2D[] magicHits = new RaycastHit2D[1];
    [NonSerialized] private readonly Collider2D[] landingHits = new Collider2D[1];

    private bool WouldHitWall(DemonKingController demon, Vector2 origin, Vector2 direction, float distance)
    {
        ContactFilter2D filter = new();
        filter.SetLayerMask(demon.WallMask);
        filter.useLayerMask = true;
        filter.useTriggers = false;

        return Physics2D.CircleCast(origin, wallProbeRadius, direction, filter, magicHits, distance) > 0;
    }
}
