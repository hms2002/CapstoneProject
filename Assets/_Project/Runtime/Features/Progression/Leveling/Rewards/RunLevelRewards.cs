using System;
using System.Collections.Generic;
using UnityEngine;
using UnityGAS;

/// <summary>
/// 책임:
/// - 선택한 레벨업 보상 ID/상태는 GamePlayData에 남기고, 플레이어 오브젝트에 붙는 live 효과만 재구축한다.
/// - 씬 전환 시 기존 handle을 정리하고 새 플레이어 등록 시 Persistent 효과를 재적용한다.
/// </summary>
public static class RunLevelRewards
{
    private static readonly Dictionary<string, LevelRewardDefinitionSO> DefinitionsById =
        new Dictionary<string, LevelRewardDefinitionSO>(StringComparer.Ordinal);

    private static readonly List<ILevelRewardEffectHandle> ActiveHandles =
        new List<ILevelRewardEffectHandle>();

    static RunLevelRewards()
    {
        PlayerRuntimeRegistry.PlayerRegistered += HandlePlayerRegistered;
        PlayerRuntimeRegistry.PlayerUnregistered += HandlePlayerUnregistered;
        RunSessionStore.OnRunStarted += HandleRunStarted;
        RunSessionStore.OnRunEnded += HandleRunEnded;
    }

    public static event Action RewardsChanged;

    public static void RegisterCatalog(LevelRewardCatalogSO catalog)
    {
        if (catalog == null)
            return;

        IReadOnlyList<LevelRewardDefinitionSO> rewards = catalog.Rewards;
        for (int i = 0; i < rewards.Count; i++)
            RegisterDefinition(rewards[i]);

        RebuildActiveEffects();
    }

    public static void RegisterDefinition(LevelRewardDefinitionSO definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.RewardId))
            return;

        if (DefinitionsById.TryGetValue(definition.RewardId, out LevelRewardDefinitionSO existing) &&
            existing != null && existing != definition)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning(
                $"[RunLevelRewards] Duplicate rewardId '{definition.RewardId}' was ignored. " +
                $"existing={existing.name}, incoming={definition.name}",
                definition);
            return;
        }

        DefinitionsById[definition.RewardId] = definition;
    }

    public static bool TryGetDefinition(string rewardId, out LevelRewardDefinitionSO definition)
    {
        definition = null;
        return !string.IsNullOrWhiteSpace(rewardId) &&
               DefinitionsById.TryGetValue(rewardId, out definition) &&
               definition != null;
    }

    public static bool HasSelected(string rewardId)
    {
        LevelProgressionState progression = RunLevelProgression.State;
        if (progression?.selectedRewards == null || string.IsNullOrWhiteSpace(rewardId))
            return false;

        return progression.selectedRewards.Exists(x => x != null && x.rewardId == rewardId);
    }

    public static void CollectEligibleDefinitions(List<LevelRewardDefinitionSO> results)
    {
        if (results == null)
            throw new ArgumentNullException(nameof(results));

        results.Clear();
        PlayerInteractor2D player = PlayerRuntimeRegistry.CurrentPlayer;
        LevelProgressionState progression = RunLevelProgression.State;
        if (!RunSessionStore.IsRunActive || player == null || progression == null)
            return;

        var context = new LevelRewardEligibilityContext(player, progression);
        foreach (LevelRewardDefinitionSO definition in DefinitionsById.Values)
        {
            if (definition == null) continue;
            if (!definition.AllowMultipleSelections && HasSelected(definition.RewardId)) continue;
            if (definition.CanSelect(context, out _))
                results.Add(definition);
        }

        results.Sort((left, right) => string.CompareOrdinal(left.RewardId, right.RewardId));
    }

    public static bool TrySelect(LevelRewardDefinitionSO definition, out string failureReason)
    {
        failureReason = null;
        if (!RunSessionStore.IsRunActive)
        {
            failureReason = GameText.Get("code.runlevelrewards.20fa3f240e", "활성 런이 아닙니다.");
            return false;
        }

        LevelProgressionState progression = RunLevelProgression.State;
        if (progression == null || progression.pendingRewardCount <= 0)
        {
            failureReason = GameText.Get("code.runlevelrewards.19bc091705", "선택 가능한 레벨업 보상이 없습니다.");
            return false;
        }

        PlayerInteractor2D player = PlayerRuntimeRegistry.CurrentPlayer;
        if (player == null)
        {
            failureReason = GameText.Get("code.runlevelrewards.e39a6f6f55", "현재 플레이어가 등록되지 않았습니다.");
            return false;
        }

        if (definition == null)
        {
            failureReason = GameText.Get("code.runlevelrewards.de17d466d5", "보상 정의가 없습니다.");
            return false;
        }

        RegisterDefinition(definition);
        if (!definition.AllowMultipleSelections && HasSelected(definition.RewardId))
        {
            failureReason = GameText.Get("code.runlevelrewards.07dfa5f39f", "이미 선택한 보상입니다.");
            return false;
        }

        var eligibility = new LevelRewardEligibilityContext(player, progression);
        if (!definition.CanSelect(eligibility, out failureReason))
            return false;

        progression.selectedRewards ??= new List<LevelRewardSelectionState>();
        var selectionState = new LevelRewardSelectionState(definition.RewardId);
        progression.selectedRewards.Add(selectionState);

        ApplySelection(player, progression, definition, selectionState, isReapply: false);

        if (!RunLevelProgression.TryConsumePendingReward())
        {
            progression.selectedRewards.Remove(selectionState);
            RebuildActiveEffects();
            failureReason = GameText.Get("code.runlevelrewards.5b4c04b72b", "레벨업 보상 소비에 실패했습니다.");
            return false;
        }

        RewardsChanged?.Invoke();
        return true;
    }

    private static PlayerInteractor2D rebuiltPlayer;

    internal static bool AreEffectsReady(PlayerInteractor2D player)
    {
        if (!RunSessionStore.IsRunActive) return true;
        var selections = RunLevelProgression.State?.selectedRewards;
        return selections == null || selections.Count == 0 || (player != null && rebuiltPlayer == player);
    }

    public static void RebuildActiveEffects()
    {
        PlayerInteractor2D player = PlayerRuntimeRegistry.CurrentPlayer;
        var attributes = player != null ? player.GetComponent<AttributeSet>() : null;
        using var batch = attributes?.BeginBatch(AttributeChangeReason.ModifierRebuild);
        DisposeActiveHandles();

        if (!RunSessionStore.IsRunActive)
            return;

        LevelProgressionState progression = RunLevelProgression.State;
        if (player == null || progression?.selectedRewards == null)
            return;

        bool resolved = true;
        for (int i = 0; i < progression.selectedRewards.Count; i++)
        {
            LevelRewardSelectionState selection = progression.selectedRewards[i];
            if (selection == null) continue;
            if (!TryGetDefinition(selection.rewardId, out LevelRewardDefinitionSO definition))
            {
                resolved = false;
                continue;
            }

            ApplySelection(player, progression, definition, selection, isReapply: true);
        }
        if (resolved) rebuiltPlayer = player;
    }

    /// <summary>
    /// Removes one exact selection and rebuilds its live effects. Instant rewards require
    /// the caller to have safely reverted their resource changes before acknowledging removal.
    /// Removing a reward does not refund a level or a pending selection.
    /// </summary>
    public static bool TryRemoveSelection(
        LevelRewardSelectionState selection,
        out string failureReason,
        bool instantEffectsAlreadyReverted = false)
    {
        failureReason = null;
        LevelProgressionState progression = RunLevelProgression.State;
        if (!RunSessionStore.IsRunActive || selection == null ||
            progression?.selectedRewards == null || !progression.selectedRewards.Contains(selection))
        {
            failureReason = "현재 런에서 선택한 효과가 아닙니다.";
            return false;
        }

        if (!TryGetDefinition(selection.rewardId, out LevelRewardDefinitionSO definition))
        {
            failureReason = "선택한 효과의 정의를 찾을 수 없습니다.";
            return false;
        }

        for (int i = 0; i < definition.Effects.Count; i++)
        {
            if (definition.Effects[i] != null &&
                definition.Effects[i].Lifetime == LevelRewardEffectLifetime.InstantOnce &&
                !instantEffectsAlreadyReverted)
            {
                failureReason = "즉시 지급한 자원을 안전하게 되돌린 뒤에만 제거할 수 있습니다.";
                return false;
            }
        }

        progression.selectedRewards.Remove(selection);
        progression.activeRewardOffer?.Clear();
        RebuildActiveEffects();
        RewardsChanged?.Invoke();
        return true;
    }

    private static void ApplySelection(
        PlayerInteractor2D player,
        LevelProgressionState progression,
        LevelRewardDefinitionSO definition,
        LevelRewardSelectionState selectionState,
        bool isReapply)
    {
        IReadOnlyList<LevelRewardEffectSO> effects = definition.Effects;
        for (int i = 0; i < effects.Count; i++)
        {
            LevelRewardEffectSO effect = effects[i];
            if (effect == null || string.IsNullOrWhiteSpace(effect.EffectId))
                continue;

            LevelRewardEffectState effectState = selectionState.GetOrCreateEffectState(effect.EffectId);
            if (effect.Lifetime == LevelRewardEffectLifetime.InstantOnce && effectState.instantApplied)
                continue;

            var applyContext = new LevelRewardApplyContext(
                player,
                progression,
                selectionState,
                effectState,
                isReapply);

            ILevelRewardEffectHandle handle = effect.Apply(applyContext);
            if (handle != null)
                ActiveHandles.Add(handle);

            if (effect.Lifetime == LevelRewardEffectLifetime.InstantOnce)
                effectState.instantApplied = true;
        }
    }

    private static void HandlePlayerRegistered(PlayerInteractor2D player)
    {
        RebuildActiveEffects();
    }

    private static void HandlePlayerUnregistered(PlayerInteractor2D player)
    {
        using var scope = player != null ? player.GetComponent<AttributeSet>()?.BeginBatch(AttributeChangeReason.ModifierRebuild) : null;
        DisposeActiveHandles();
    }

    private static void HandleRunStarted()
    {
        DisposeActiveHandles();
        RewardsChanged?.Invoke();
    }

    private static void HandleRunEnded(RunEndReason reason)
    {
        DisposeActiveHandles();
        RewardsChanged?.Invoke();
    }

    private static void DisposeActiveHandles()
    {
        rebuiltPlayer = null;
        for (int i = ActiveHandles.Count - 1; i >= 0; i--)
        {
            try
            {
                ActiveHandles[i]?.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        ActiveHandles.Clear();
    }
}
