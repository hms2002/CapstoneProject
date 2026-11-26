using UnityEngine;

// 책임: 영구 게임 저장 데이터를 로드/저장하고 Core GameDataStore 백엔드를 등록한다.
public class GameDataManager : MonoBehaviour, IGameDataStoreBackend
{
    public static GameDataManager Instance { get; private set; }

    private static bool s_isQuitting;

    public GameData Data { get; private set; }
    public int ActiveSlotIndex { get; private set; }
    public event System.Action<GameData, int> OnDataLoaded;

    private GameDataRepository repository;
    private bool hasLoadedData;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoBootstrap()
    {
        if (s_isQuitting || Instance != null)
            return;

        var go = new GameObject(nameof(GameDataManager));
        go.AddComponent<GameDataManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        GameDataStore.RegisterBackend(this);
        DontDestroyOnLoad(gameObject);

        repository = new GameDataRepository(ActiveSlotIndex);
        LoadData();
    }

    private void OnDestroy()
    {
        GameDataStore.UnregisterBackend(this);

        if (Instance == this)
            Instance = null;
    }

    public void RequestImmediateSave(Object requester)
    {
        GameDataSaveCoordinator.RequestImmediateSave(requester);
    }

    public void RequestDeferredSave(Object requester)
    {
        GameDataSaveCoordinator.RequestDeferredSave(requester);
    }

    public void FlushSave(Object requester)
    {
        GameDataSaveCoordinator.FlushNow(requester);
    }

    public void LoadData()
    {
        LoadData(ActiveSlotIndex);
    }

    public void LoadData(int slotIndex)
    {
        LoadSlot(slotIndex);
    }

    public bool LoadSlot(int slotIndex)
    {
        int normalizedSlotIndex = Mathf.Max(0, slotIndex);
        var candidate = new GameDataRepository(normalizedSlotIndex);
        GameData loadedData;
        try
        {
            loadedData = candidate.LoadOrCreate();
        }
        catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException || e is System.NotSupportedException)
        {
            if (normalizedSlotIndex == ActiveSlotIndex)
                hasLoadedData = false;
            Debug.LogError($"[GameDataManager] Could not load slot {normalizedSlotIndex + 1}. Current profile and save files were preserved. {e.Message}");
            return false;
        }

        repository = candidate;
        ActiveSlotIndex = normalizedSlotIndex;
        Data = loadedData;
        NormalizeLoadedData();
        hasLoadedData = true;
        CapstoneDiagnostics.EditorOnlyLog.Log($"[GameDataManager] Game data loaded for slot {ActiveSlotIndex + 1}.");
        OnDataLoaded?.Invoke(Data, ActiveSlotIndex);
        return true;
    }

    public void ResetLoadedSlotIfActive(int slotIndex)
    {
        int normalizedSlotIndex = Mathf.Max(0, slotIndex);
        if (normalizedSlotIndex != ActiveSlotIndex)
            return;

        repository = new GameDataRepository(ActiveSlotIndex);
        Data = new GameData();
        NormalizeLoadedData();
        hasLoadedData = true;
        OnDataLoaded?.Invoke(Data, ActiveSlotIndex);
    }

    public GameData EnsureData()
    {
        if (Data == null)
            Data = new GameData();

        return Data;
    }

    public void SaveData()
    {
        // EnsureData can supply transient defaults after a failed boot load; those are not a profile.
        if (!hasLoadedData)
            return;

        EnsureData();

        if (Data.itemData == null)
            Data.itemData = new ItemSaveData();

        if (Data.bossDialogueData == null)
            Data.bossDialogueData = new BossDialogueSaveData();
        Data.bossDialogueData.bossRecords ??= new System.Collections.Generic.List<BossDialogueRecord>();
        foreach (BossDialogueRecord record in Data.bossDialogueData.bossRecords)
            record?.Normalize();

        Data.bossClearProgressData ??= new BossClearProgressSaveData();
        Data.bossClearProgressData.clearedBossThemeIds ??= new System.Collections.Generic.List<string>();

        if (Data.runSpecialNpcData == null)
            Data.runSpecialNpcData = new RunSpecialNpcSaveData();
        Data.runSpecialNpcData.constructionRecords ??= new System.Collections.Generic.List<RunSpecialNpcConstructionRecord>();

        if (Data.tutorialData == null)
            Data.tutorialData = new TutorialSaveData();
        Data.tutorialData.Normalize();

        Data.monsterEncyclopediaData ??= new MonsterEncyclopediaSaveData();
        Data.monsterEncyclopediaData.Normalize();
        Data.encyclopediaDiscoveryData ??= new EncyclopediaDiscoverySaveData();
        Data.encyclopediaDiscoveryData.Normalize();

        ItemManager itemManager = ItemManager.Instance;
        if (itemManager != null && itemManager.IsReady)
        {
            Data.itemData.unlockedWeaponIDs = itemManager.GetUnlockedWeaponIDs();
            Data.itemData.unlockedRelicIDs = itemManager.GetUnlockedRelicIDs();
        }

        if (UpgradeManager.Instance != null)
        {
            var allUpgrades = UpgradeManager.Instance.GetAllUpgrades();
            Data.knownTotalUpgradeCount = allUpgrades != null ? Mathf.Max(0, allUpgrades.Count) : 0;
        }

        repository ??= new GameDataRepository(ActiveSlotIndex);
        repository.Save(Data);
        CapstoneDiagnostics.EditorOnlyLog.Log(
            $"[GameDataManager] Save complete. Persistent: {repository.SavePath}, Inspectable: {repository.InspectableSavePath}");
    }

    private void NormalizeLoadedData()
    {
        EnsureData();

        Data.itemData ??= new ItemSaveData();
        Data.affectionData ??= new AffectionSaveData();
        Data.bossDialogueData ??= new BossDialogueSaveData();
        Data.bossDialogueData.bossRecords ??= new System.Collections.Generic.List<BossDialogueRecord>();
        foreach (BossDialogueRecord record in Data.bossDialogueData.bossRecords)
            record?.Normalize();
        Data.bossClearProgressData ??= new BossClearProgressSaveData();
        Data.bossClearProgressData.clearedBossThemeIds ??= new System.Collections.Generic.List<string>();
        Data.runSpecialNpcData ??= new RunSpecialNpcSaveData();
        Data.runSpecialNpcData.constructionRecords ??= new System.Collections.Generic.List<RunSpecialNpcConstructionRecord>();
        Data.tutorialData ??= new TutorialSaveData();
        Data.tutorialData.Normalize();
        Data.monsterEncyclopediaData ??= new MonsterEncyclopediaSaveData();
        Data.monsterEncyclopediaData.Normalize();
        Data.encyclopediaDiscoveryData ??= new EncyclopediaDiscoverySaveData();
        Data.encyclopediaDiscoveryData.Normalize();
    }

    private void OnApplicationQuit()
    {
        s_isQuitting = true;

        if (GamePlayDataManager.Instance != null
            && GamePlayDataManager.Instance.Data != null
            && GamePlayDataManager.Instance.Data.isRunActive)
        {
            CapstoneDiagnostics.EditorOnlyLog.Log("[GameDataManager] Skipping save on quit because a run is still active.");
            return;
        }

        SaveData();
    }
}
