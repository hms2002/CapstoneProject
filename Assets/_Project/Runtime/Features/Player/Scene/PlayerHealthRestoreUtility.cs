using UnityEngine;
using UnityGAS;

/// <summary>
/// 책임 : 런 내부 이동 시 체력 손실량을 보존하고 복원에 따른 수치 변경과 피격을 구분한다.
/// </summary>
internal static class PlayerHealthRestoreUtility
{
    public static bool TryPrepareHealthDeficitRestore(GameObject player)
    {
        if (!ShouldPreserveHealthDeficit(player))
            return true;

        GameData data = GameDataStore.Data;
        if (data == null)
            return false;

        if (data.upgradeData?.purchasedIDs == null || data.upgradeData.purchasedIDs.Count == 0)
            return true;

        using var scope = player.GetComponent<AttributeSet>()?.BeginBatch(AttributeChangeReason.SceneRestore);
        return UpgradeManager.Instance != null &&
            UpgradeManager.Instance.TryReapplyPlayerEffectsForRestore(player.GetComponent<PlayerInteractor2D>());
    }

    public static bool TryRestoreHealthDeficit(GameObject player, PlayerRuntimeState state, Object source)
    {
        if (!ShouldPreserveHealthDeficit(player))
            return true;

        AttributeSet attributeSet = player.GetComponent<AttributeSet>();
        if (attributeSet == null || state?.attributes == null)
            return false;

        using var scope = attributeSet.BeginBatch(AttributeChangeReason.SceneRestore);
        bool didApply = false;
        foreach (AttributeSet.MaxLink link in attributeSet.EnumerateMaxLinks())
        {
            if (link.value == null || link.max == null)
                continue;

            AttributeRuntimeSnapshot savedValue = FindSnapshot(state, link.value);
            AttributeRuntimeSnapshot savedMax = FindSnapshot(state, link.max);
            if (savedValue == null || savedMax == null)
                return false;

            // Use the departure snapshots, never the new player's already-clamped current HP.
            float missingHealth = Mathf.Max(0f, savedMax.currentValue - savedValue.currentValue);
            float restoredHealth = attributeSet.GetCurrentValue(link.max) - missingHealth;
            if (!attributeSet.TrySetCurrentValue(link.value, restoredHealth, source))
                return false;

            didApply = true;
        }

        return didApply;
    }

    private static bool ShouldPreserveHealthDeficit(GameObject player)
    {
        if (player == null || !RunSessionStore.IsRunActive)
            return false;

        string sceneName = player.scene.name;
        if (SceneDomainNamePolicy.IsHubSceneName(sceneName) || SceneDomainNamePolicy.IsTitleSceneName(sceneName))
            return false;

        SceneTransitionContext transition = RunSessionStore.PeekPendingTransition();
        return transition == null || string.IsNullOrEmpty(transition.toScene) ||
            string.Equals(transition.toScene, sceneName, System.StringComparison.OrdinalIgnoreCase);
    }

    private static AttributeRuntimeSnapshot FindSnapshot(PlayerRuntimeState state, AttributeDefinition definition)
    {
        foreach (AttributeRuntimeSnapshot entry in state.attributes)
        {
            if (entry != null && entry.attributeId == definition.name)
                return entry;
        }

        return null;
    }

    public static bool FillLinkedHealthToMax(GameObject player, Object source)
    {
        if (player == null)
            return false;

        AttributeSet attributeSet = player.GetComponent<AttributeSet>();
        if (attributeSet == null)
            return false;

        bool didApply = false;
        foreach (AttributeSet.MaxLink link in attributeSet.EnumerateMaxLinks())
        {
            if (link.value == null || link.max == null)
                continue;

            float maxValue = attributeSet.GetCurrentValue(link.max);
            if (attributeSet.TrySetCurrentValue(link.value, maxValue, source))
                didApply = true;
        }

        return didApply;
    }
}
