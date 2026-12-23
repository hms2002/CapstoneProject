using UnityEngine;

// 책임: 동일한 플레이어와 복원 요청의 장비 및 체력 검증이 끝나야 저장 상태를 소비한다.
internal static class PlayerSceneRestoreConfirmationService
{
    public static bool TryConfirm(
        PlayerRuntimeState pendingState,
        GameObject player,
        Object logContext)
    {
        if (!IsCurrent(pendingState, player))
            return false;

        if (!PlayerSceneRestorePlanner.TryGatherPlayerComponents(player, logContext, out var ctx))
            return false;

        if (!PlayerSceneRestorePlanner.MatchesPendingEquipmentState(pendingState, ctx))
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning("[PlayerSceneRestoreBootstrapper] Restored equipment state does not match pending state.", logContext);
            return false;
        }

        if (!PlayerHealthRestoreUtility.TryRestoreHealthDeficit(player, pendingState, logContext) ||
            !IsCurrent(pendingState, player))
            return false;

        return ReferenceEquals(RunSessionStore.ConsumePendingPlayerState(), pendingState);
    }

    private static bool IsCurrent(PlayerRuntimeState state, GameObject player)
    {
        var current = PlayerRuntimeRegistry.ReadyPlayer;
        return state != null && player != null && current != null && current.gameObject == player &&
            ReferenceEquals(RunSessionStore.PeekPendingPlayerState(), state) &&
            PlayerSceneRestorePlanner.IsRestoreAllowedForCurrentScene() && RunLevelRewards.AreEffectsReady(current);
    }
}
