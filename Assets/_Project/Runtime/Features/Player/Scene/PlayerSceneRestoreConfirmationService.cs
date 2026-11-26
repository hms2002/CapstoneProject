using UnityEngine;

// 책임: 장비 복원을 확인하고 Grand Hall 복귀/보스방 진입의 체력 손실량을 확정한 뒤 pending 상태를 소비한다.
internal static class PlayerSceneRestoreConfirmationService
{
    public static bool TryConfirm(
        PlayerRuntimeState pendingState,
        GameObject player,
        Object logContext)
    {
        if (!RunSessionStore.IsAvailable || pendingState == null || player == null)
            return false;

        if (!PlayerSceneRestorePlanner.TryGatherPlayerComponents(player, logContext, out var ctx))
            return false;

        if (!PlayerSceneRestorePlanner.MatchesPendingEquipmentState(pendingState, ctx))
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning("[PlayerSceneRestoreBootstrapper] Restored equipment state does not match pending state.", logContext);
            return false;
        }

        // Equipment hooks and Start-time initialization have completed before this confirmation.
        if (!PlayerHealthRestoreUtility.TryPrepareHealthDeficitRestore(player) ||
            !PlayerHealthRestoreUtility.TryRestoreHealthDeficit(player, pendingState, logContext))
            return false;

        RunSessionStore.ConsumePendingPlayerState();
        return true;
    }
}
