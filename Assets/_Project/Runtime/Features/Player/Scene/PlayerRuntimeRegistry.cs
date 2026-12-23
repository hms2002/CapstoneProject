using System;
using UnityEngine;

public static class PlayerRuntimeRegistry
{
    public static PlayerInteractor2D CurrentPlayer { get; private set; }

    public static event Action<PlayerInteractor2D> PlayerRegistered;
    internal static event Action<PlayerInteractor2D> RegistrationCompleted;
    internal static PlayerInteractor2D ReadyPlayer { get; private set; }
    public static event Action<PlayerInteractor2D> PlayerUnregistered;

    public static void Register(PlayerInteractor2D player)
    {
        if (player == null)
            return;

        if (CurrentPlayer == player)
            return;

        if (CurrentPlayer != null)
        {
            var previous = CurrentPlayer;
            ReadyPlayer = null;
            CurrentPlayer = null;
            PlayerUnregistered?.Invoke(previous);
        }

        ValidatePlayerRuntimeComponents(player);

        CurrentPlayer = player;
        PlayerRegistered?.Invoke(player);
        if (player != null && CurrentPlayer == player)
        {
            ReadyPlayer = player;
            RegistrationCompleted?.Invoke(player);
        }
    }

    public static void Unregister(PlayerInteractor2D player)
    {
        if (player == null)
            return;

        if (CurrentPlayer != player)
            return;

        ReadyPlayer = null;
        CurrentPlayer = null;
        PlayerUnregistered?.Invoke(player);
    }

    public static Transform GetPlayerTransform()
    {
        if (CurrentPlayer != null)
            return CurrentPlayer.transform;

        return PlayerInteractor2D.Instance != null
            ? PlayerInteractor2D.Instance.transform
            : null;
    }

    public static T GetPlayerComponent<T>() where T : Component
    {
        var player = CurrentPlayer != null ? CurrentPlayer : PlayerInteractor2D.Instance;
        return player != null ? player.GetComponent<T>() : null;
    }

    private static void ValidatePlayerRuntimeComponents(PlayerInteractor2D player)
    {
        if (player == null)
            return;

        bool hasMissingComponent = false;

        hasMissingComponent |= WarnIfMissing<PlayerConsumableInventory>(player);
        hasMissingComponent |= WarnIfMissing<PlayerConsumableInput2D>(player);
        hasMissingComponent |= WarnIfMissing<PlayerAnimatorController2D>(player);

        if (hasMissingComponent)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning(
                "[PlayerRuntimeRegistry] Player runtime components are missing. " +
                "The registry no longer creates components; fix the player prefab/bootstrap authoring.",
                player);
        }
    }

    private static bool WarnIfMissing<T>(PlayerInteractor2D player) where T : Component
    {
        if (player.GetComponent<T>() != null)
            return false;

        CapstoneDiagnostics.EditorOnlyLog.LogWarning(
            $"[PlayerRuntimeRegistry] Missing required player runtime component: {typeof(T).Name}",
            player);
        return true;
    }
}
