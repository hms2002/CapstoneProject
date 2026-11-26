using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 책임:
/// - 전용 V0 테스트 씬에 절차 던전 런타임 Grid, Tilemap, Builder, Generator를 설치한다.
/// - 서로 다른 크기의 검증용 방과 방 크기 기반 가변 연결 복도, 테마 라이브러리, 연결 문과 방 오브젝트 설정을 재현 가능하게 구성한다.
/// - 몬스터 방의 기존 encounter 영역과 연결 문 Kill Lock 구성을 설치하고 검증한다.
/// - DragonCorridor와 동일한 제물 석상, 비영구 잠금 문, 보상 상자 흐름을 Treasure 방에 조립하고 검증한다.
/// - 각 보스 테마에 50x50 이상 ㄴ/ㄱ 대형 방과 복수 종류/개체의 몬스터 샘플을 설치하고 검증한다.
/// - 원본 보스 복도의 바닥 변형과 벽 연결 형태별 타일 팔레트를 추출해 절차 방 데이터와 복도 설정에 베이크한다.
/// - V0 테스트 씬이 필수 스폰 인프라만 하나씩 가지고 authored 몬스터 스폰 포인트는 갖지 않는지 컴포넌트 기준으로 검증한다.
/// - ShadowCorridor의 전역 어둠/플레이어 시야 마스크 프리팹을 절차 그림자 씬에 동일하게 설치하고 검증한다.
/// - 세 일반 보스의 절차 Corridor와 최종보스 전용 고정 휴식 Corridor 경로, Build Settings와 로딩 매니페스트를 함께 설치한다.
/// - 테마별 생성 수치를 DungeonGenerationProfileSO에 보존하고 설치 재실행 시 기획자 조정값을 덮어쓰지 않는다.
/// - 테스트 씬의 GlobalUIRoot를 ProtoTypeHub의 프리팹 오버라이드와 동기화한다.
/// - 기존 절차 복도 씬에 고정 방 Tilemap 슬롯을 비파괴적으로 보강하고 렌더·물리 계약을 검증한다.
/// - 생성된 바닥과 스포너에 씬 소유 경로 탐색기를 기본 연결한다.
/// </summary>
public static partial class ProceduralDungeonSceneInstaller
{
    private const int SingleSocketSeedSweepCount = 128;
    private const int GraphPolicySeedSweepCount = 64;
    private const int ExplorationCorridorRoomCount = 15;
    private const int PrototypeMinimumCorridorLength = 2;
    private const float PrototypeCorridorLengthPerRoomCell = 0.05f;
    private const int PrototypeCorridorLengthVariation = 2;
    private const string HubScenePath = "Assets/_Project/Scenes/ProtoTypeHub.unity";
    private const string TargetScenePath = "Assets/_Project/Scenes/ProceduralDungeonV0Test.unity";
    private const string SourceRoomPath = "Assets/_Project/Data/Dungeon/Rooms/TestTypeStart.asset";
    private const string GeneratedRoomFolder = "Assets/_Project/Data/Dungeon/Rooms/PrototypeV0";
    private const string GeneratedProceduralPrefabFolder = "Assets/_Project/Prefabs/Map/Procedural";
    private const string MonsterSpawnSetFolder = "Assets/_Project/Data/Monsters/SpawnSets";
    private const string LibraryFolder = "Assets/_Project/Data/Dungeon/Libraries";
    private const string LibraryPath = LibraryFolder + "/PrototypeCorridorV0Library.asset";
    private const string ExplorationLayoutPolicyPath =
        LibraryFolder + "/ExplorationCorridorPrototypePolicy.asset";
    private const string RunRouteCatalogPath =
        "Assets/_Project/Data/SceneFlow/Routes/RunRouteCatalog.asset";
    private const string FinalDemonKingRouteSetPath =
        "Assets/_Project/Data/SceneFlow/Routes/DemonkingRouteSet.asset";
    private const string FinalDemonKingCorridorSceneName = "DemonkingCorridor";
    private const string FinalDemonKingCorridorScenePath =
        "Assets/_Project/Scenes/DemonkingCorridor.unity";
    private const string RetiredProceduralDemonKingCorridorScenePath =
        "Assets/_Project/Scenes/ProceduralDemonkingCorridor.unity";
    private const string RetiredDemonKingLobbyConnectionPath =
        "Assets/_Project/Data/SceneFlow/Connections/Lobby_demon_king_Corridor.asset";
    private const string RetiredDemonKingBossConnectionPath =
        "Assets/_Project/Data/SceneFlow/Connections/Corridor_demon_king_Boss.asset";
    private const string DoorPrefabPath = "Assets/_Project/Prefabs/Map/ShortCut/Door.prefab";
    private const string StatuePrefabPath = "Assets/_Project/Prefabs/Map/ShortCut/Statue.prefab";
    private const string SacrificeRewardAlcovePrefabPath =
        GeneratedProceduralPrefabFolder + "/SacrificeRewardAlcove.prefab";
    private const string MonsterPrefabPath = "Assets/_Project/Prefabs/Monsters/CommonCorridor/GoblinWarrior.prefab";
    private const string ChestPrefabPath = "Assets/_Project/Prefabs/Items/Chests/TreasureChest.prefab";
    private const string PortalPrefabPath = "Assets/_Project/Prefabs/Map/Portal/ScenePortal.prefab";
    private const string ShadowVisionMaskPrefabPath =
        "Assets/_Project/Prefabs/Map/Gimmicks/Witch/GlobalVisionMaskRoot.prefab";
    private const string GeneratedRootName = "[ProceduralDungeonV0]";
    private const string GlobalUiRootName = "GlobalUIRoot";
    private const string GlobalVisionMaskRootName = "GlobalVisionMaskRoot";

    /// <summary>
    /// 책임:
    /// - 한 보스 테마의 원본 씬, 절차 생성 대상 씬, 경로 에셋, 룸 데이터 경로, 몬스터 후보와 Seed 선호값을 묶는다.
    /// - 런타임 레이아웃 코드가 보스 테마를 알지 않고도 설치기가 동일한 파이프라인을 반복 적용하게 한다.
    /// </summary>
    private readonly struct BossThemeInstallSpec
    {
        public string ThemeId { get; }
        public string SourceScenePath { get; }
        public string TargetScenePath { get; }
        public string TargetSceneName { get; }
        public string RoomFolder { get; }
        public string LibraryPath { get; }
        public string GenerationProfilePath { get; }
        public string RouteSetPath { get; }
        public IReadOnlyList<string> MonsterPrefabPaths { get; }
        public int PreferredSeed { get; }

        public BossThemeInstallSpec(
            string themeId,
            string sourceScenePath,
            string targetSceneName,
            string routeSetPath,
            int preferredSeed,
            params string[] monsterPrefabPaths)
        {
            ThemeId = themeId;
            SourceScenePath = sourceScenePath;
            TargetSceneName = targetSceneName;
            TargetScenePath = $"Assets/_Project/Scenes/{targetSceneName}.unity";
            RoomFolder = $"Assets/_Project/Data/Dungeon/Rooms/BossThemes/{themeId}";
            LibraryPath = $"{LibraryFolder}/Procedural{themeId}Library.asset";
            GenerationProfilePath =
                $"{DungeonGenerationProfileAssetUtility.ProfileFolder}/Procedural{themeId}GenerationProfile.asset";
            RouteSetPath = routeSetPath;
            MonsterPrefabPaths = monsterPrefabPaths;
            PreferredSeed = preferredSeed;
        }
    }

    /// <summary>
    /// 책임:
    /// - 원본 보스 복도 Ground/Wall Tilemap에서 추출한 테마별 타일 후보를 보관한다.
    /// - 방 벽의 8방향/4방향 이웃 형태와 복도 벽 진행 방향에 맞는 안전한 TileBase 후보를 설치기에 제공한다.
    /// </summary>
    private sealed class BossThemeTilePalette
    {
        public TileBase PrimaryFloor { get; }
        public TileBase PrimaryWall { get; }
        public IReadOnlyList<TileBase> FloorVariants { get; }
        public IReadOnlyList<TileBase> GeneralWallVariants { get; }
        public IReadOnlyList<TileBase> HorizontalWallVariants { get; }
        public IReadOnlyList<TileBase> VerticalWallVariants { get; }
        public IReadOnlyDictionary<int, List<TileBase>> WallVariantsByNeighborMask { get; }
        public IReadOnlyDictionary<int, List<TileBase>> WallVariantsByCardinalMask { get; }

        public BossThemeTilePalette(
            TileBase primaryFloor,
            TileBase primaryWall,
            IReadOnlyList<TileBase> floorVariants,
            IReadOnlyList<TileBase> generalWallVariants,
            IReadOnlyList<TileBase> horizontalWallVariants,
            IReadOnlyList<TileBase> verticalWallVariants,
            IReadOnlyDictionary<int, List<TileBase>> wallVariantsByNeighborMask,
            IReadOnlyDictionary<int, List<TileBase>> wallVariantsByCardinalMask)
        {
            PrimaryFloor = primaryFloor;
            PrimaryWall = primaryWall;
            FloorVariants = floorVariants;
            GeneralWallVariants = generalWallVariants;
            HorizontalWallVariants = horizontalWallVariants;
            VerticalWallVariants = verticalWallVariants;
            WallVariantsByNeighborMask = wallVariantsByNeighborMask;
            WallVariantsByCardinalMask = wallVariantsByCardinalMask;
        }
    }

    private enum LargeCornerRoomShape
    {
        Nieun,
        Giyeok
    }

    [MenuItem("Tools/Dungeon/Install Boss Theme Procedural Corridor Scenes")]
    public static void InstallBossThemeProceduralCorridorScenes()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        GameObject chestPrefab = LoadRequiredObjectPrefab(ChestPrefabPath, RoomObjectKind.Chest);
        GameObject killLockChestPrefab = LoadConfiguredRoomObjectPrefab(
            GeneratedRoomFolder + "/Prototype_Combat.asset",
            "KillLockChest",
            RoomObjectKind.Chest,
            requireChestKillLock: true);
        GameObject portalPrefab = LoadRequiredObjectPrefab(PortalPrefabPath, RoomObjectKind.Portal);
        GameObject statuePrefab = LoadRequiredObjectPrefab(StatuePrefabPath, RoomObjectKind.Prop);
        GameObject doorPrefabObject = LoadRequiredObjectPrefab(DoorPrefabPath, RoomObjectKind.Prop);

        EnsureFolder(GeneratedProceduralPrefabFolder);
        EnsureFolder(LibraryFolder);
        DungeonLayoutPolicySO layoutPolicy = CreateOrUpdateExplorationLayoutPolicy();
        GameObject sacrificeRewardAlcovePrefab =
            CreateOrUpdateSacrificeRewardAlcovePrefab(
                statuePrefab,
                doorPrefabObject,
                chestPrefab);

        for (int i = 0; i < specs.Length; i++)
        {
            BossThemeInstallSpec spec = specs[i];
            EnsureFolder(spec.RoomFolder);
            BossThemeTilePalette tilePalette = LoadThemeTilePalette(spec);
            RoomThemeLibrarySO library = CreateOrUpdateBossThemeLibrary(
                spec,
                tilePalette,
                chestPrefab,
                killLockChestPrefab,
                portalPrefab,
                sacrificeRewardAlcovePrefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(
                spec.LibraryPath,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            library = AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
            if (library == null)
                throw new InvalidOperationException($"Failed to reload theme library: {spec.LibraryPath}");
            layoutPolicy =
                AssetDatabase.LoadAssetAtPath<DungeonLayoutPolicySO>(ExplorationLayoutPolicyPath);
            if (layoutPolicy == null)
                throw new InvalidOperationException("Exploration Corridor layout policy became unavailable.");

            DungeonGenerationProfileSO generationProfile =
                CreateOrLoadThemeGenerationProfile(
                    spec,
                    library,
                    layoutPolicy);
            InstallBossThemeScene(
                spec,
                library,
                generationProfile,
                tilePalette,
                doorPrefabObject.GetComponent<DoorObject>());
            UpdateRouteSetCorridorScene(spec);
            EnsureSceneInBuildSettings(spec.TargetScenePath);
        }

        RestoreFinalDemonKingRestCorridorRoute();
        EnsureSceneInBuildSettings(FinalDemonKingCorridorScenePath);
        DisableRetiredDemonKingProceduralRoute();
        DemonKingHubPortalInstaller.Install();
        AssetDatabase.SaveAssets();
        VerifyBossThemeRoutesAndHubDemonKingPortal(specs);
        VerifyFinalDemonKingRestCorridorRoute();
        ProceduralCorridorTravelInstaller.Install();
        RouteSetLoadManifestBuilderWindow.BuildAllRouteSetsBatch();
        Debug.Log(
            $"Installed and connected {specs.Length} normal boss procedural Corridors. " +
            $"The final DemonKing route remains on fixed rest scene '{FinalDemonKingCorridorSceneName}'.");
    }

    /// <summary>
    /// 책임 : 기존 세 일반 보스 절차 복도 씬의 현재 생성값을 테마 프로필로 마이그레이션하고 Generator 참조만 연결한다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Install Boss Theme Generation Profiles Only")]
    public static void InstallBossThemeGenerationProfilesOnly()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder(DungeonGenerationProfileAssetUtility.ProfileFolder);
        DungeonLayoutPolicySO fallbackPolicy =
            AssetDatabase.LoadAssetAtPath<DungeonLayoutPolicySO>(ExplorationLayoutPolicyPath);
        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        int linkedSceneCount = 0;

        for (int specIndex = 0; specIndex < specs.Length; specIndex++)
        {
            BossThemeInstallSpec spec = specs[specIndex];
            RoomThemeLibrarySO library =
                AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
            if (library == null)
                throw new InvalidOperationException($"Missing boss-theme room library: {spec.LibraryPath}");

            Scene scene = EditorSceneManager.OpenScene(spec.TargetScenePath, OpenSceneMode.Single);
            List<DungeonGenerator> generators = FindComponentsInScene<DungeonGenerator>(scene);
            if (generators.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one DungeonGenerator in {spec.TargetScenePath}, found {generators.Count}.");
            }

            DungeonGenerator generator = generators[0];
            DungeonGenerationProfileSO profile =
                DungeonGenerationProfileAssetUtility.FindForLibrary(library);
            if (profile == null)
            {
                profile = DungeonGenerationProfileAssetUtility.FindOrCreateForLibrary(
                    library,
                    generator.LayoutPolicy != null ? generator.LayoutPolicy : fallbackPolicy,
                    generator.Seed,
                    generator.RoomCount,
                    generator.IncludeBossRoom,
                    generator.MaxPlacementAttemptsPerRoom,
                    generator.MinimumCorridorLength,
                    generator.CorridorLengthPerRoomCell,
                    generator.CorridorLengthVariation);
            }

            generator.EditorAssignGenerationProfile(profile);
            EditorUtility.SetDirty(generator);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            linkedSceneCount++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log(
            $"Installed persistent generation profiles for {linkedSceneCount} normal boss Corridor scenes.");
    }

    /// <summary>
    /// 책임:
    /// - 세 일반 보스 테마 라이브러리에 기존 테마별 몬스터 후보를 스테이지 고정 프리팹 빠른 선택 목록으로 동기화한다.
    /// - 방·씬·생성 프로필은 변경하지 않고 Room Piece Editor의 추천 목록 데이터만 갱신한다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Sync Boss Theme Stage Monster Catalogs")]
    public static void SyncBossThemeStageMonsterCatalogs()
    {
        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        for (int specIndex = 0; specIndex < specs.Length; specIndex++)
        {
            BossThemeInstallSpec spec = specs[specIndex];
            RoomThemeLibrarySO library =
                AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
            if (library == null)
                throw new InvalidOperationException($"Missing boss-theme room library: {spec.LibraryPath}");

            ApplyStageMonsterCatalog(library, spec);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"Synced stage-monster quick-pick catalogs for {specs.Length} boss themes.");
    }

    /// <summary>
    /// 책임:
    /// - 이미 제작된 세 일반 보스 방의 Monster 위치를 Warrior/Mage/Tank 역할 지점으로 변환한다.
    /// - 타일, 소켓, Placement Id, 오브젝트 위치와 Kill Lock 연결은 변경하지 않는다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Migrate Procedural Rooms To Role-Based Monster Spawning")]
    public static void MigrateProceduralRoomsToRoleBasedMonsterSpawning()
    {
        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        StageMonsterSetSO[] roleStageSets = LoadRoleStageMonsterSets();
        int migratedRoomCount = 0;
        for (int specIndex = 0; specIndex < specs.Length; specIndex++)
        {
            BossThemeInstallSpec spec = specs[specIndex];
            RoomThemeLibrarySO library =
                AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
            if (library == null)
                throw new InvalidOperationException($"Missing theme library: {spec.LibraryPath}");

            IReadOnlyList<RoomTemplateSO> rooms = library.Rooms;
            for (int roomIndex = 0; rooms != null && roomIndex < rooms.Count; roomIndex++)
            {
                RoomTemplateSO room = rooms[roomIndex];
                if (room == null ||
                    room.LayoutData.roomType != RoomType.Combat ||
                    !HasMonsterPlacements(room.BuildData.objectPlacements))
                {
                    continue;
                }

                RoomBuildData build = room.BuildData;
                int monsterIndex = 0;
                for (int placementIndex = 0;
                     placementIndex < build.objectPlacements.Count;
                     placementIndex++)
                {
                    RoomObjectPlacementData placement = build.objectPlacements[placementIndex];
                    if (placement.kind != RoomObjectKind.Monster)
                        continue;

                    RoomMonsterSpawnRole role =
                        (RoomMonsterSpawnRole)(monsterIndex % roleStageSets.Length);
                    placement.prefab = null;
                    placement.monsterSpawnRole = role;
                    placement.monsterStageSet = roleStageSets[(int)role];
                    placement.localScale = Vector3.one;
                    build.objectPlacements[placementIndex] = placement;
                    monsterIndex++;
                }

                room.EditorSetData(room.LayoutData, build);
                EditorUtility.SetDirty(room);
                migratedRoomCount++;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log(
            $"Migrated {migratedRoomCount} procedural Combat rooms to explicit " +
            "Warrior/Mage/Tank spawn positions with stage-based prefab resolution.");
    }

    private static bool HasMonsterPlacements(
        IReadOnlyList<RoomObjectPlacementData> placements)
    {
        for (int i = 0; placements != null && i < placements.Count; i++)
        {
            if (placements[i].kind == RoomObjectKind.Monster)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 책임:
    /// - 현재 기획 피드백의 콘텐츠 등록 변경과 역할별 몬스터 지점 마이그레이션을 한 번에 적용한다.
    /// - 토관/NPC 원본 에셋은 보존하면서 실제 생성 씬과 데이터만 플레이 가능한 최신 계약으로 동기화한다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Apply Current Designer Feedback Migration")]
    public static void ApplyCurrentDesignerFeedbackMigration()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        MigrateProceduralRoomsToRoleBasedMonsterSpawning();
        SyncBossThemeStageMonsterCatalogs();
        ProceduralSlimeNpcRoomInstaller.SealInstalledContent();
        ProceduralCorridorTravelInstaller.RemoveDeprecatedCorridorPipeTravel();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("Applied current procedural Corridor designer feedback migration.");
    }

    /// <summary>
    /// 책임 : 기존 세 일반 보스 절차 복도와 V0 테스트 씬의 생성 Grid에 누락된 고정 Tilemap 슬롯만 추가한다.
    /// </summary>
    /// <summary>Installs only the authored pit layer in existing procedural scenes, preserving other layer settings.</summary>
    [MenuItem("Tools/Dungeon/Install Hole Tile Layers Only")]
    public static void InstallHoleTileLayersOnly()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            string[] paths = System.IO.Directory.GetFiles("Assets/_Project/Scenes", "Procedural*.unity");
            foreach (string rawPath in paths)
            {
                string path = rawPath.Replace('\\', '/');
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (DungeonRoomBuilder builder in FindComponentsInScene<DungeonRoomBuilder>(scene))
                {
                    if (builder.FloorTilemap == null)
                        throw new InvalidOperationException($"Missing floor tilemap: {path}");
                    Tilemap hole = FindOrCreateRuntimeTilemap(builder.FloorTilemap.transform.parent, RoomTileLayerKind.Hole);
                    builder.EditorAssignHoleTilemap(hole);
                    EditorUtility.SetDirty(builder);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
        finally
        {
            if (previousSetup.Length > 0 && System.Array.Exists(previousSetup, setup => setup.isLoaded && setup.isActive))
                EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
        }
    }

    [MenuItem("Tools/Dungeon/Install Fixed Room Tile Layers Only")]
    public static void InstallFixedRoomTileLayersOnly()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        List<string> scenePaths = new();
        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        for (int i = 0; i < specs.Length; i++)
            scenePaths.Add(specs[i].TargetScenePath);
        scenePaths.Add(TargetScenePath);

        for (int sceneIndex = 0; sceneIndex < scenePaths.Count; sceneIndex++)
        {
            string scenePath = scenePaths[sceneIndex];
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            List<DungeonRoomBuilder> builders = FindComponentsInScene<DungeonRoomBuilder>(scene);
            if (builders.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one DungeonRoomBuilder in {scenePath}, found {builders.Count}.");
            }

            InstallFixedRoomTileLayers(builders[0], scenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Installed fixed room Tilemap slots in {scenePaths.Count} procedural scenes.");
    }

    /// <summary>
    /// 책임:
    /// 기존 제물 보상 Alcove의 수동 자식 배치를 보존하면서 방별 편집용 복합 Pose 슬롯 계약만 설치한다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Update Sacrifice Reward Alcove Pose Slots")]
    public static void UpdateSacrificeRewardAlcovePoseSlots()
    {
        GameObject statuePrefab = LoadRequiredObjectPrefab(StatuePrefabPath, RoomObjectKind.Prop);
        GameObject doorPrefab = LoadRequiredObjectPrefab(DoorPrefabPath, RoomObjectKind.Prop);
        GameObject chestPrefab = LoadRequiredObjectPrefab(ChestPrefabPath, RoomObjectKind.Chest);
        EnsureFolder(GeneratedProceduralPrefabFolder);

        GameObject alcove = CreateOrUpdateSacrificeRewardAlcovePrefab(
            statuePrefab,
            doorPrefab,
            chestPrefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        VerifySacrificeRewardAlcove(alcove, SacrificeRewardAlcovePrefabPath);
        Debug.Log("Updated SacrificeRewardAlcove with three room-specific pose slots.");
    }

    /// <summary>
    /// 책임 : 세 일반 보스의 생성 프로필, 활성 씬 참조와 동일 설정의 대표 레이아웃 생성 성공 여부를 검증한다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Validate Boss Theme Generation Profiles")]
    public static void ValidateBossThemeGenerationProfiles()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        HashSet<string> enabledScenePaths = new(StringComparer.Ordinal);
        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        for (int sceneIndex = 0; sceneIndex < buildScenes.Length; sceneIndex++)
        {
            if (buildScenes[sceneIndex].enabled)
                enabledScenePaths.Add(buildScenes[sceneIndex].path);
        }

        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        for (int specIndex = 0; specIndex < specs.Length; specIndex++)
        {
            BossThemeInstallSpec spec = specs[specIndex];
            RoomThemeLibrarySO library =
                AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
            DungeonGenerationProfileSO profile =
                AssetDatabase.LoadAssetAtPath<DungeonGenerationProfileSO>(
                    spec.GenerationProfilePath);
            if (library == null || profile == null || profile.RoomLibrary != library)
            {
                throw new InvalidOperationException(
                    $"Theme generation profile contract is invalid: {spec.ThemeId}");
            }

            if (!enabledScenePaths.Contains(spec.TargetScenePath))
                throw new InvalidOperationException($"Procedural Corridor scene is not enabled: {spec.TargetScenePath}");

            Scene scene = EditorSceneManager.OpenScene(spec.TargetScenePath, OpenSceneMode.Single);
            List<DungeonGenerator> generators = FindComponentsInScene<DungeonGenerator>(scene);
            if (generators.Count != 1 || generators[0].GenerationProfile != profile)
            {
                throw new InvalidOperationException(
                    $"Procedural Corridor scene does not reference its theme generation profile: " +
                    $"{spec.TargetScenePath}");
            }

            DungeonGenerator generator = generators[0];
            if (generator.RoomLibrary != profile.RoomLibrary ||
                generator.LayoutPolicy != profile.LayoutPolicy ||
                generator.Seed != profile.Seed ||
                generator.RoomCount != profile.RoomCount ||
                generator.IncludeBossRoom != profile.IncludeBossRoom ||
                generator.MaxPlacementAttemptsPerRoom != profile.MaxPlacementAttemptsPerRoom ||
                generator.MinimumCorridorLength != profile.MinimumCorridorLength ||
                !Mathf.Approximately(
                    generator.CorridorLengthPerRoomCell,
                    profile.CorridorLengthPerRoomCell) ||
                generator.CorridorLengthVariation != profile.CorridorLengthVariation ||
                DungeonGenerationProfileAssetUtility.CountEnabledBuildSceneReferences(profile) < 1)
            {
                throw new InvalidOperationException(
                    $"DungeonGenerator does not resolve the saved theme profile values: {spec.ThemeId}");
            }

            DungeonLayoutResult result = profile.LayoutPolicy != null && profile.IncludeBossRoom
                ? new DungeonGraphLayoutAssembler().Assemble(
                    profile.RoomLibrary,
                    profile.LayoutPolicy,
                    profile.Seed,
                    profile.RoomCount,
                    profile.MaxPlacementAttemptsPerRoom,
                    profile.MinimumCorridorLength,
                    profile.CorridorLengthPerRoomCell,
                    profile.CorridorLengthVariation,
                    profile.GuaranteedRoomTemplates)
                : new DungeonLayoutAssembler().Assemble(
                    profile.RoomLibrary,
                    profile.Seed,
                    profile.RoomCount,
                    profile.IncludeBossRoom,
                    profile.MaxPlacementAttemptsPerRoom,
                    profile.MinimumCorridorLength,
                    profile.CorridorLengthPerRoomCell,
                    profile.CorridorLengthVariation);
            if (!result.IsComplete || result.Rooms.Count != profile.RoomCount)
            {
                throw new InvalidOperationException(
                    $"Saved generation profile cannot produce its requested layout. " +
                    $"Theme={spec.ThemeId}, Reason={result.FailureReason}");
            }

            Debug.Log(
                $"Generation profile verified. Theme={spec.ThemeId}, " +
                $"Scene={spec.TargetSceneName}, Rooms={profile.RoomCount}, " +
                $"Corridor={profile.MinimumCorridorLength}+size*{profile.CorridorLengthPerRoomCell}" +
                $"+random(0..{profile.CorridorLengthVariation})");
        }
    }

    [MenuItem("Tools/Dungeon/Validate Exploration Corridor Layout Policy")]
    public static void ValidateExplorationCorridorLayoutPolicy()
    {
        EnsureFolder(LibraryFolder);
        DungeonLayoutPolicySO policy = CreateOrUpdateExplorationLayoutPolicy();
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(
            ExplorationLayoutPolicyPath,
            ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        policy = AssetDatabase.LoadAssetAtPath<DungeonLayoutPolicySO>(ExplorationLayoutPolicyPath);
        if (policy == null)
            throw new InvalidOperationException("Failed to reload the exploration Corridor layout policy.");

        BossThemeInstallSpec[] specs = CreateBossThemeInstallSpecs();
        for (int specIndex = 0; specIndex < specs.Length; specIndex++)
        {
            BossThemeInstallSpec spec = specs[specIndex];
            RoomThemeLibrarySO library =
                AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
            if (library == null)
                throw new InvalidOperationException($"Missing boss-theme room library: {spec.LibraryPath}");

            DungeonGenerationProfileSO profile =
                DungeonGenerationProfileAssetUtility.FindForLibrary(library);
            int roomCount = profile != null ? profile.RoomCount : ExplorationCorridorRoomCount;
            int maxPlacementAttempts = profile != null
                ? profile.MaxPlacementAttemptsPerRoom
                : 512;
            DungeonLayoutPolicySO resolvedPolicy = profile != null && profile.LayoutPolicy != null
                ? profile.LayoutPolicy
                : policy;
            int representativeSeed = profile != null
                ? profile.Seed
                : ResolveThemeSeed(library, policy, spec.PreferredSeed);
            VerifyGraphFirstPolicyAcrossSeeds(
                library,
                resolvedPolicy,
                roomCount,
                maxPlacementAttempts,
                profile != null ? profile.MinimumCorridorLength : PrototypeMinimumCorridorLength,
                profile != null ? profile.CorridorLengthPerRoomCell : PrototypeCorridorLengthPerRoomCell,
                profile != null ? profile.CorridorLengthVariation : PrototypeCorridorLengthVariation);
            Debug.Log(
                $"Exploration layout policy verified. Theme={spec.ThemeId}, " +
                $"RepresentativeSeed={representativeSeed}");
        }
    }

    /// <summary>
    /// 책임 : HUB의 최종보스 포탈 목적지가 절차 복도가 아니라 고정 무전투 휴식 복도를 거치는지 수동 검증 진입점을 제공한다.
    /// </summary>
    [MenuItem("Tools/Dungeon/Validate Final DemonKing Rest Corridor Route")]
    public static void ValidateFinalDemonKingRestCorridorRoute()
    {
        VerifyFinalDemonKingRestCorridorRoute();
    }

    private static BossThemeInstallSpec[] CreateBossThemeInstallSpecs()
    {
        return new[]
        {
            new BossThemeInstallSpec(
                "Shadow",
                "Assets/_Project/Scenes/ShadowCorridor.unity",
                "ProceduralShadowCorridor",
                "Assets/_Project/Data/SceneFlow/Routes/ShadowCorridorBossRouteSet.asset",
                20260821,
                "Assets/_Project/Prefabs/Monsters/ShadowCorridor/ShadowMonster.prefab",
                "Assets/_Project/Prefabs/Monsters/ShadowCorridor/CorridorCandlestickMonster.prefab",
                "Assets/_Project/Prefabs/Monsters/ShadowCorridor/Dead'sSkeleton.prefab",
                "Assets/_Project/Prefabs/Monsters/ShadowCorridor/ShadowServant/ShadowServant.prefab",
                "Assets/_Project/Prefabs/Monsters/ShadowCorridor/StrangeCandlestick/StrangeCandlestick.prefab"),
            new BossThemeInstallSpec(
                "Dragon",
                "Assets/_Project/Scenes/DragonCorridor.unity",
                "ProceduralDragonCorridor",
                "Assets/_Project/Data/SceneFlow/Routes/Dragon_CorridorBossRouteSet.asset",
                20261831,
                "Assets/_Project/Prefabs/Monsters/BeerMonster.prefab",
                "Assets/_Project/Prefabs/Monsters/CommonCorridor/GoblinWarrior.prefab",
                "Assets/_Project/Prefabs/Monsters/CommonCorridor/LizardWarrior.prefab",
                "Assets/_Project/Prefabs/Monsters/CommonCorridor/LizardMage.prefab",
                "Assets/_Project/Prefabs/Monsters/CommonCorridor/GoblinGunner.prefab"),
            new BossThemeInstallSpec(
                "Slime",
                "Assets/_Project/Scenes/SlimeCorridor.unity",
                "ProceduralSlimeCorridor",
                "Assets/_Project/Data/SceneFlow/Routes/SlimeRouteSet.asset",
                20262841,
                "Assets/_Project/Prefabs/Monsters/SlimeCorridor/Pawn.prefab",
                "Assets/_Project/Prefabs/Monsters/SlimeCorridor/Knight.prefab",
                "Assets/_Project/Prefabs/Monsters/SlimeCorridor/Wizard.prefab",
                "Assets/_Project/Prefabs/Monsters/SlimeCorridor/Bishop.prefab",
                "Assets/_Project/Prefabs/Monsters/SlimeCorridor/Rook.prefab")
        };
    }

    /// <summary>
    /// 책임:
    /// - 기획서의 12~18 Area, 보스 거리 6~8, 분기 2~4, 순환 1~2와 필수 보상/전투 수를 공유 정책 에셋으로 설치한다.
    /// - 세 일반 보스 테마가 같은 탐색 구조를 사용하면서도 개별 씬이나 조립기 코드에 수치를 중복 저장하지 않게 한다.
    /// </summary>
    private static DungeonLayoutPolicySO CreateOrUpdateExplorationLayoutPolicy()
    {
        DungeonLayoutPolicySO policy =
            AssetDatabase.LoadAssetAtPath<DungeonLayoutPolicySO>(ExplorationLayoutPolicyPath);
        bool wasCreated = policy == null;
        if (policy == null)
        {
            policy = ScriptableObject.CreateInstance<DungeonLayoutPolicySO>();
            AssetDatabase.CreateAsset(policy, ExplorationLayoutPolicyPath);
        }

        if (wasCreated)
        {
            policy.EditorConfigure(
                recommendedMinimumRooms: 12,
                recommendedMaximumRooms: 18,
                minimumBossDistance: 4,
                maximumBossDistance: 5,
                minimumBranches: 2,
                maximumBranches: 4,
                minimumCycles: 1,
                maximumCycles: 2,
                topologyAttempts: 512,
                requiredTreasureRooms: 1,
                requiredEventRooms: 0,
                requiredShopRooms: 0,
                requiredMinimumCombatRooms: 4,
                shouldPreferSpecialRoomsAtDeadEnds: true);
            policy.name = "ExplorationCorridorPrototypePolicy";
            EditorUtility.SetDirty(policy);
        }

        if (policy.RequiredCombatRoomRules.Count == 0)
        {
            policy.EditorSetRequiredCombatRoomRules(CreateDefaultRequiredCombatRoomRules());
            EditorUtility.SetDirty(policy);
        }

        return policy;
    }

    private static IReadOnlyList<RequiredCombatRoomRule> CreateDefaultRequiredCombatRoomRules()
    {
        return new[]
        {
            // Room size is mandatory; optional chest selection owns its separate reward budget.
            new RequiredCombatRoomRule(
                RoomCombatSizeTag.Large,
                RoomKillLockRewardTag.Auto,
                1)
        };
    }

    private static void InstallBossThemeScene(
        BossThemeInstallSpec spec,
        RoomThemeLibrarySO library,
        DungeonGenerationProfileSO generationProfile,
        BossThemeTilePalette tilePalette,
        DoorObject doorPrefab)
    {
        if (doorPrefab == null)
            throw new InvalidOperationException($"Connected Door prefab is invalid: {DoorPrefabPath}");

        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(spec.TargetScenePath))
        {
            if (!AssetDatabase.CopyAsset(TargetScenePath, spec.TargetScenePath))
            {
                throw new InvalidOperationException(
                    $"Failed to create boss theme scene: {spec.TargetScenePath}");
            }

            AssetDatabase.ImportAsset(
                spec.TargetScenePath,
                ImportAssetOptions.ForceSynchronousImport);
        }

        Scene scene = EditorSceneManager.OpenScene(spec.TargetScenePath, OpenSceneMode.Single);
        library = AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(spec.LibraryPath);
        if (library == null)
            throw new InvalidOperationException($"Theme library is missing: {spec.LibraryPath}");
        string generationProfilePath = AssetDatabase.GetAssetPath(generationProfile);
        generationProfile =
            AssetDatabase.LoadAssetAtPath<DungeonGenerationProfileSO>(generationProfilePath);
        if (generationProfile == null || generationProfile.RoomLibrary != library)
            throw new InvalidOperationException("Theme generation profile is missing after scene load.");

        SyncHubUiIntoScene(scene);
        InstallThemeSceneGimmicks(spec, scene);

        GameObject existingGeneratedRoot = FindInScene(scene, GeneratedRootName);
        if (existingGeneratedRoot != null)
            UnityEngine.Object.DestroyImmediate(existingGeneratedRoot);

        GameObject authoredGrid = FindInScene(scene, "Grid");
        if (authoredGrid != null)
            authoredGrid.SetActive(false);

        Vector2Int startSize = new(12, 8);
        GameObject playerSpawner = FindInScene(scene, "PlayerSpawner");
        Vector3 generatedOrigin = playerSpawner != null
            ? playerSpawner.transform.position -
                new Vector3(startSize.x * 0.5f, startSize.y * 0.5f, 0f)
            : Vector3.zero;

        GameObject generatedRoot = new(GeneratedRootName);
        generatedRoot.transform.position = generatedOrigin;

        GameObject gridObject = new("GeneratedGrid");
        gridObject.transform.SetParent(generatedRoot.transform, false);
        gridObject.AddComponent<Grid>();

        Tilemap underFloor = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.UnderFloor);
        Tilemap floor = CreateRuntimeTilemap(gridObject.transform, RoomTileLayerKind.Floor);
        Tilemap floorDetail = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.FloorDetail);
        Tilemap groundDecoration = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.GroundDecoration);
        Tilemap wall = CreateRuntimeTilemap(gridObject.transform, RoomTileLayerKind.Wall);
        Tilemap wallDetail = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.WallDetail);
        Tilemap foreground = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.Foreground);
        Tilemap overlayFx = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.OverlayFX);

        GameObject doorRootObject = new("GeneratedDoors");
        doorRootObject.transform.SetParent(generatedRoot.transform, false);
        GameObject socketBlockerRootObject = new("GeneratedSocketBlockers");
        socketBlockerRootObject.transform.SetParent(generatedRoot.transform, false);
        GameObject objectRootObject = new("GeneratedRoomObjects");
        objectRootObject.transform.SetParent(generatedRoot.transform, false);
        GameObject encounterRootObject = new("GeneratedRoomEncounters");
        encounterRootObject.transform.SetParent(generatedRoot.transform, false);

        DungeonRoomBuilder builder = generatedRoot.AddComponent<DungeonRoomBuilder>();
        builder.EditorAssignTilemaps(
            underFloor,
            floor,
            floorDetail,
            groundDecoration,
            wall,
            wallDetail,
            foreground,
            overlayFx);
        builder.EditorAssignHoleTilemap(CreateRuntimeTilemap(gridObject.transform, RoomTileLayerKind.Hole));
        builder.EditorAssignCorridorTiles(
            tilePalette.PrimaryFloor,
            tilePalette.PrimaryWall);
        builder.EditorAssignCorridorTilePalette(
            tilePalette.FloorVariants,
            tilePalette.HorizontalWallVariants,
            tilePalette.VerticalWallVariants);
        builder.EditorAssignConnectedDoorSetup(
            doorPrefab,
            doorRootObject.transform,
            shouldOpenInitially: true);
        builder.EditorAssignSocketBlockerRoot(socketBlockerRootObject.transform);
        builder.EditorAssignObjectRoot(objectRootObject.transform);
        builder.EditorAssignEncounterRoot(encounterRootObject.transform);

        DungeonGenerator generator = generatedRoot.AddComponent<DungeonGenerator>();
        generator.EditorConfigure(
            library,
            builder,
            generationProfile.Seed,
            generationProfile.RoomCount,
            generationProfile.IncludeBossRoom,
            generationProfile.MaxPlacementAttemptsPerRoom,
            generationProfile.MinimumCorridorLength,
            generationProfile.CorridorLengthPerRoomCell,
            generationProfile.CorridorLengthVariation,
            true,
            generationProfile.LayoutPolicy,
            generationProfile);
        EditorUtility.SetDirty(builder);
        EditorUtility.SetDirty(generator);
        RoomEnemyNavigationOverlayValidator.EnsureProceduralSceneOverlay(scene);
        MonsterSceneNavigationInstaller.EnsureSceneNavigation(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        VerifyInstalledPipeline(generator, builder);
        builder.ClearGeneratedContent();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(
            $"Installed {spec.ThemeId} procedural Corridor scene. " +
            $"Scene={spec.TargetScenePath}, Profile={generationProfile.name}, " +
            $"Seed={generationProfile.Seed}",
            generatedRoot);
    }

    private static void VerifyPrototypeSceneShell(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            throw new InvalidOperationException("The procedural test Corridor scene must be loaded.");

        GameObject[] roots = scene.GetRootGameObjects();
        int monsterSpawnerCount = 0;
        int playerSpawnerCount = 0;
        int authoredMonsterSpawnPointCount = 0;
        for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
        {
            GameObject root = roots[rootIndex];
            authoredMonsterSpawnPointCount +=
                root.GetComponentsInChildren<MonsterSpawnContainer>(true).Length;
            monsterSpawnerCount += root.GetComponentsInChildren<MonsterSpawner>(true).Length;
            playerSpawnerCount += root.GetComponentsInChildren<PlayerSpawner>(true).Length;
        }

        if (monsterSpawnerCount != 1 ||
            playerSpawnerCount != 1 ||
            authoredMonsterSpawnPointCount != 0)
        {
            throw new InvalidOperationException(
                $"Procedural test Corridor shell is invalid. " +
                $"MonsterSpawner={monsterSpawnerCount}, PlayerSpawner={playerSpawnerCount}, " +
                $"AuthoredMonsterSpawnPoints={authoredMonsterSpawnPointCount}");
        }

        Debug.Log(
            $"Verified procedural test Corridor shell. Roots={roots.Length}, " +
            $"MonsterSpawner={monsterSpawnerCount}, PlayerSpawner={playerSpawnerCount}, " +
            $"AuthoredMonsterSpawnPoints={authoredMonsterSpawnPointCount}");
    }

    private static void InstallThemeSceneGimmicks(
        BossThemeInstallSpec spec,
        Scene scene)
    {
        GameObject existingVisionMaskRoot = FindInScene(scene, GlobalVisionMaskRootName);
        if (!string.Equals(spec.ThemeId, "Shadow", StringComparison.Ordinal))
        {
            if (existingVisionMaskRoot != null &&
                IsPrefabInstanceOf(existingVisionMaskRoot, ShadowVisionMaskPrefabPath))
            {
                UnityEngine.Object.DestroyImmediate(existingVisionMaskRoot);
            }

            return;
        }

        if (existingVisionMaskRoot != null)
            UnityEngine.Object.DestroyImmediate(existingVisionMaskRoot);

        GameObject visionMaskPrefab =
            AssetDatabase.LoadAssetAtPath<GameObject>(ShadowVisionMaskPrefabPath);
        if (visionMaskPrefab == null ||
            visionMaskPrefab.GetComponent<GlobalVisionMaskController>() == null ||
            visionMaskPrefab.GetComponent<SceneRestrictedVisionController>() == null)
        {
            throw new InvalidOperationException(
                $"Shadow darkness prefab is missing or invalid: {ShadowVisionMaskPrefabPath}");
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(visionMaskPrefab, scene) as GameObject;
        if (instance == null)
            throw new InvalidOperationException("Failed to instantiate the Shadow darkness prefab.");

        instance.name = GlobalVisionMaskRootName;
        instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        instance.transform.localScale = Vector3.one;
        EditorUtility.SetDirty(instance);
        VerifyShadowDarknessGimmick(scene, instance);
    }

    private static bool IsPrefabInstanceOf(GameObject instance, string prefabPath)
    {
        if (instance == null)
            return false;

        GameObject source =
            PrefabUtility.GetCorrespondingObjectFromOriginalSource(instance);
        return source != null &&
            string.Equals(
                AssetDatabase.GetAssetPath(source),
                prefabPath,
                StringComparison.Ordinal);
    }

    private static void VerifyShadowDarknessGimmick(Scene scene, GameObject expectedRoot)
    {
        int globalControllerCount = 0;
        int sceneControllerCount = 0;
        GlobalVisionMaskController globalController = null;
        SceneRestrictedVisionController sceneController = null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
        {
            GlobalVisionMaskController[] globalControllers =
                roots[rootIndex].GetComponentsInChildren<GlobalVisionMaskController>(true);
            SceneRestrictedVisionController[] sceneControllers =
                roots[rootIndex].GetComponentsInChildren<SceneRestrictedVisionController>(true);
            globalControllerCount += globalControllers.Length;
            sceneControllerCount += sceneControllers.Length;
            if (globalControllers.Length > 0)
                globalController = globalControllers[0];
            if (sceneControllers.Length > 0)
                sceneController = sceneControllers[0];
        }

        if (expectedRoot == null ||
            !IsPrefabInstanceOf(expectedRoot, ShadowVisionMaskPrefabPath) ||
            globalControllerCount != 1 ||
            sceneControllerCount != 1 ||
            globalController == null ||
            sceneController == null ||
            !globalController.enabled ||
            !sceneController.enabled ||
            sceneController.RestrictedVisionDefinition == null)
        {
            throw new InvalidOperationException(
                $"Procedural Shadow scene has an invalid darkness controller setup. " +
                $"GlobalControllers={globalControllerCount}, SceneControllers={sceneControllerCount}");
        }

        SerializedObject serializedGlobalController = new(globalController);
        SerializedProperty darkMaskRoot = serializedGlobalController.FindProperty("darkMaskRoot");
        SerializedProperty playerVisionMaskPrefab =
            serializedGlobalController.FindProperty("playerVisionMaskPrefab");
        SerializedProperty defaultOverlayAlpha =
            serializedGlobalController.FindProperty("defaultOverlayAlpha");
        SerializedProperty fogOverlayAlpha =
            serializedGlobalController.FindProperty("fogOverlayAlpha");
        if (darkMaskRoot == null ||
            darkMaskRoot.objectReferenceValue == null ||
            playerVisionMaskPrefab == null ||
            playerVisionMaskPrefab.objectReferenceValue == null ||
            defaultOverlayAlpha == null ||
            defaultOverlayAlpha.floatValue < 0.75f ||
            fogOverlayAlpha == null ||
            fogOverlayAlpha.floatValue < 0.99f)
        {
            throw new InvalidOperationException(
                "Procedural Shadow darkness prefab lost its overlay or player mask configuration.");
        }

        GameObject darkMaskObject = darkMaskRoot.objectReferenceValue as GameObject;
        SpriteRenderer overlayRenderer = darkMaskObject != null
            ? darkMaskObject.GetComponentInChildren<SpriteRenderer>(true)
            : null;
        if (overlayRenderer == null ||
            overlayRenderer.maskInteraction != SpriteMaskInteraction.VisibleOutsideMask)
        {
            throw new InvalidOperationException(
                "Procedural Shadow darkness overlay must render outside the player vision mask.");
        }

        Debug.Log(
            $"Shadow darkness gimmick verified. " +
            $"Status={sceneController.RestrictedVisionDefinition.StatusId}, " +
            $"BaseAlpha={defaultOverlayAlpha.floatValue:0.00}, " +
            $"FogAlpha={fogOverlayAlpha.floatValue:0.00}",
            expectedRoot);
    }

    private static void UpdateRouteSetCorridorScene(BossThemeInstallSpec spec)
    {
        CorridorBossRouteSetSO routeSet =
            AssetDatabase.LoadAssetAtPath<CorridorBossRouteSetSO>(spec.RouteSetPath);
        if (routeSet == null)
            throw new InvalidOperationException($"Route set is missing: {spec.RouteSetPath}");

        SerializedObject serializedRouteSet = new(routeSet);
        SerializedProperty corridorSceneName =
            serializedRouteSet.FindProperty("corridorSceneName");
        if (corridorSceneName == null)
            throw new InvalidOperationException("CorridorBossRouteSetSO serialization contract changed.");

        corridorSceneName.stringValue = spec.TargetSceneName;
        SerializedProperty corridorEntryPointId =
            serializedRouteSet.FindProperty("corridorEntryPointId");
        if (corridorEntryPointId == null)
            throw new InvalidOperationException("CorridorBossRouteSetSO serialization contract changed.");

        corridorEntryPointId.stringValue = $"Corridor.{routeSet.StableThemeId}.Lobby";
        serializedRouteSet.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(routeSet);
    }

    /// <summary>
    /// 책임 : 최종보스 RouteSet이 일반 보스용 절차 복도가 아니라 전투 없는 고정 휴식 복도를 유지하게 한다.
    /// </summary>
    private static void RestoreFinalDemonKingRestCorridorRoute()
    {
        CorridorBossRouteSetSO routeSet =
            AssetDatabase.LoadAssetAtPath<CorridorBossRouteSetSO>(FinalDemonKingRouteSetPath);
        if (routeSet == null)
            throw new InvalidOperationException($"Final DemonKing route set is missing: {FinalDemonKingRouteSetPath}");

        SerializedObject serializedRouteSet = new(routeSet);
        SerializedProperty corridorSceneName =
            serializedRouteSet.FindProperty("corridorSceneName");
        if (corridorSceneName == null)
            throw new InvalidOperationException("CorridorBossRouteSetSO serialization contract changed.");

        corridorSceneName.stringValue = FinalDemonKingCorridorSceneName;
        serializedRouteSet.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(routeSet);
    }

    /// <summary>
    /// 책임 : 런의 final RouteSet, Build Settings와 고정 휴식 씬의 무전투·보스행 포탈 계약을 함께 검증한다.
    /// </summary>
    private static void VerifyFinalDemonKingRestCorridorRoute()
    {
        RunRouteCatalogSO catalog =
            AssetDatabase.LoadAssetAtPath<RunRouteCatalogSO>(RunRouteCatalogPath);
        CorridorBossRouteSetSO routeSet =
            AssetDatabase.LoadAssetAtPath<CorridorBossRouteSetSO>(FinalDemonKingRouteSetPath);
        if (catalog == null ||
            routeSet == null ||
            catalog.FinalRouteSet != routeSet ||
            !string.Equals(
                routeSet.CorridorSceneName,
                FinalDemonKingCorridorSceneName,
                StringComparison.Ordinal) ||
            AssetDatabase.LoadAssetAtPath<SceneAsset>(FinalDemonKingCorridorScenePath) == null)
        {
            throw new InvalidOperationException(
                "The final DemonKing RouteSet is not bound to its fixed rest Corridor scene.");
        }

        bool buildSceneEnabled = false;
        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        for (int i = 0; i < buildScenes.Length; i++)
        {
            if (buildScenes[i].enabled &&
                string.Equals(
                    buildScenes[i].path,
                    FinalDemonKingCorridorScenePath,
                    StringComparison.Ordinal))
            {
                buildSceneEnabled = true;
                break;
            }
        }

        if (!buildSceneEnabled)
            throw new InvalidOperationException("The fixed DemonKing rest Corridor is disabled in Build Settings.");

        if (IsBuildSceneEnabled(RetiredProceduralDemonKingCorridorScenePath))
        {
            throw new InvalidOperationException(
                "The retired procedural DemonKing Corridor must remain disabled in Build Settings.");
        }

        VerifyRetiredConnectionDisabled(RetiredDemonKingLobbyConnectionPath);
        VerifyRetiredConnectionDisabled(RetiredDemonKingBossConnectionPath);

        Scene previousActiveScene = SceneManager.GetActiveScene();
        Scene restScene = EditorSceneManager.OpenScene(
            FinalDemonKingCorridorScenePath,
            OpenSceneMode.Additive);
        try
        {
            int authoredSpawnCount = 0;
            bool hasCorridorToBossPortal = false;
            GameObject[] roots = restScene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                GameObject root = roots[rootIndex];
                authoredSpawnCount +=
                    root.GetComponentsInChildren<MonsterSpawnContainer>(true).Length;

                MonsterSpawner[] spawners = root.GetComponentsInChildren<MonsterSpawner>(true);
                for (int spawnerIndex = 0; spawnerIndex < spawners.Length; spawnerIndex++)
                {
                    SerializedObject serializedSpawner = new(spawners[spawnerIndex]);
                    SerializedProperty spawnPoints = serializedSpawner.FindProperty("spawnPoints");
                    SerializedProperty spawnRooms = serializedSpawner.FindProperty("spawnRooms");
                    authoredSpawnCount += spawnPoints?.arraySize ?? 0;
                    authoredSpawnCount += spawnRooms?.arraySize ?? 0;
                }

                ScenePortal[] portals = root.GetComponentsInChildren<ScenePortal>(true);
                for (int portalIndex = 0; portalIndex < portals.Length; portalIndex++)
                {
                    if (portals[portalIndex].PortalTransitionType == TransitionType.CorridorToBoss)
                    {
                        hasCorridorToBossPortal = true;
                        break;
                    }
                }
            }

            if (authoredSpawnCount != 0 || !hasCorridorToBossPortal)
            {
                throw new InvalidOperationException(
                    $"Fixed DemonKing rest Corridor contract failed. " +
                    $"CombatSpawns={authoredSpawnCount}, HasBossPortal={hasCorridorToBossPortal}");
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(restScene, true);
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                SceneManager.SetActiveScene(previousActiveScene);
        }

        Debug.Log(
            $"Verified final DemonKing fixed rest Corridor route. " +
            $"Scene={FinalDemonKingCorridorSceneName}, CombatSpawns=0, HasBossPortal=True, " +
            "RetiredProceduralRouteDisabled=True.");
    }

    /// <summary>
    /// 책임:
    /// - 폐기된 절차 DemonKing 씬을 Build Settings에서 비활성화한다.
    /// - 남아 있는 레거시 Lobby·Boss 연결 에셋의 양방향 이동을 꺼 정식 고정 휴식 복도와 충돌하지 않게 한다.
    /// </summary>
    private static void DisableRetiredDemonKingProceduralRoute()
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        bool buildSettingsChanged = false;
        for (int index = 0; index < scenes.Length; index++)
        {
            if (!string.Equals(
                    scenes[index].path,
                    RetiredProceduralDemonKingCorridorScenePath,
                    StringComparison.Ordinal) ||
                !scenes[index].enabled)
            {
                continue;
            }

            scenes[index] = new EditorBuildSettingsScene(
                RetiredProceduralDemonKingCorridorScenePath,
                false);
            buildSettingsChanged = true;
        }

        if (buildSettingsChanged)
            EditorBuildSettings.scenes = scenes;

        DisableRetiredConnection(RetiredDemonKingLobbyConnectionPath);
        DisableRetiredConnection(RetiredDemonKingBossConnectionPath);
    }

    /// <summary>
    /// 책임 : 레거시 연결 에셋을 삭제하지 않고 양방향만 비활성화해 참조 자산을 안전하게 보관한다.
    /// </summary>
    private static void DisableRetiredConnection(string assetPath)
    {
        SceneConnectionSO retiredConnection =
            AssetDatabase.LoadAssetAtPath<SceneConnectionSO>(assetPath);
        if (retiredConnection == null)
            return;

        var serializedConnection = new SerializedObject(retiredConnection);
        serializedConnection.Update();
        serializedConnection.FindProperty("aToB")
            .FindPropertyRelative("enabled").boolValue = false;
        serializedConnection.FindProperty("bToA")
            .FindPropertyRelative("enabled").boolValue = false;
        serializedConnection.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(retiredConnection);
    }

    /// <summary>
    /// 책임 : 지정한 씬이 현재 Player Build 대상에 활성 상태로 남아 있는지 판정한다.
    /// </summary>
    private static bool IsBuildSceneEnabled(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int index = 0; index < scenes.Length; index++)
        {
            if (scenes[index].enabled &&
                string.Equals(scenes[index].path, scenePath, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 책임 : 보존 중인 레거시 연결 에셋이 다시 활성화되어 정식 DemonKing 동선을 우회하지 않는지 검증한다.
    /// </summary>
    private static void VerifyRetiredConnectionDisabled(string assetPath)
    {
        SceneConnectionSO retiredConnection =
            AssetDatabase.LoadAssetAtPath<SceneConnectionSO>(assetPath);
        if (retiredConnection != null &&
            (retiredConnection.AToB.Enabled || retiredConnection.BToA.Enabled))
        {
            throw new InvalidOperationException(
                $"Retired DemonKing connection must remain disabled: {assetPath}");
        }
    }

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (!string.Equals(scenes[i].path, scenePath, StringComparison.Ordinal))
                continue;

            if (!scenes[i].enabled)
            {
                scenes[i] = new EditorBuildSettingsScene(scenePath, true);
                EditorBuildSettings.scenes = scenes;
            }

            return;
        }

        Array.Resize(ref scenes, scenes.Length + 1);
        scenes[scenes.Length - 1] = new EditorBuildSettingsScene(scenePath, true);
        EditorBuildSettings.scenes = scenes;
    }

    private static void VerifyBossThemeRoutesAndHubDemonKingPortal(BossThemeInstallSpec[] specs)
    {
        RunRouteCatalogSO catalog =
            AssetDatabase.LoadAssetAtPath<RunRouteCatalogSO>(RunRouteCatalogPath);
        if (catalog == null)
            throw new InvalidOperationException($"Run route catalog is missing: {RunRouteCatalogPath}");

        HashSet<CorridorBossRouteSetSO> catalogRouteSets = new();
        IReadOnlyList<CorridorBossRouteSetSO> normalRouteSets = catalog.NormalRouteSets;
        if (normalRouteSets != null)
        {
            for (int i = 0; i < normalRouteSets.Count; i++)
            {
                if (normalRouteSets[i] != null)
                    catalogRouteSets.Add(normalRouteSets[i]);
            }
        }

        if (catalog.FinalRouteSet != null)
            catalogRouteSets.Add(catalog.FinalRouteSet);

        HashSet<string> enabledBuildScenes = new(StringComparer.Ordinal);
        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        for (int i = 0; i < buildScenes.Length; i++)
        {
            if (buildScenes[i].enabled)
                enabledBuildScenes.Add(buildScenes[i].path);
        }

        for (int i = 0; i < specs.Length; i++)
        {
            BossThemeInstallSpec spec = specs[i];
            CorridorBossRouteSetSO routeSet =
                AssetDatabase.LoadAssetAtPath<CorridorBossRouteSetSO>(spec.RouteSetPath);
            if (routeSet == null ||
                !catalogRouteSets.Contains(routeSet) ||
                !routeSet.IsValid ||
                !string.Equals(
                    routeSet.CorridorSceneName,
                    spec.TargetSceneName,
                    StringComparison.Ordinal) ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(spec.TargetScenePath) == null ||
                !enabledBuildScenes.Contains(spec.TargetScenePath))
            {
                throw new InvalidOperationException(
                    $"Theme route is not completely connected: {spec.ThemeId}");
            }
        }

        DemonKingHubPortalInstaller.Validate();

        Debug.Log(
            $"Verified {specs.Length} normal themed Corridor routes and " +
            "ProtoTypeHub ScenePortal -> fixed DemonkingCorridor.");
    }

    [MenuItem("Tools/Dungeon/Sync Hub UI To V0 Test Scene")]
    public static void SyncHubUiToPrototypeTestScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene targetScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
        SyncHubUiIntoScene(targetScene);
        EditorSceneManager.MarkSceneDirty(targetScene);
        EditorSceneManager.SaveScene(targetScene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Hub UI settings synchronized to: {TargetScenePath}");
    }

    [MenuItem("Tools/Dungeon/Install V0 Prototype Corridor Test Scene")]
    public static void InstallPrototypeCorridorTestScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        RoomTemplateSO sourceRoom = AssetDatabase.LoadAssetAtPath<RoomTemplateSO>(SourceRoomPath);
        if (sourceRoom == null)
            throw new InvalidOperationException($"Source room template is missing: {SourceRoomPath}");

        GameObject monsterPrefab = LoadRequiredObjectPrefab(
            MonsterPrefabPath,
            RoomObjectKind.Monster);
        GameObject chestPrefab = LoadRequiredObjectPrefab(
            ChestPrefabPath,
            RoomObjectKind.Chest);
        GameObject statuePrefab = LoadRequiredObjectPrefab(
            StatuePrefabPath,
            RoomObjectKind.Prop);
        GameObject doorPrefabObject = LoadRequiredObjectPrefab(
            DoorPrefabPath,
            RoomObjectKind.Prop);
        GameObject killLockChestPrefab = LoadConfiguredRoomObjectPrefab(
            GeneratedRoomFolder + "/Prototype_Combat.asset",
            "KillLockChest",
            RoomObjectKind.Chest,
            requireChestKillLock: true);
        GameObject portalPrefab = LoadRequiredObjectPrefab(
            PortalPrefabPath,
            RoomObjectKind.Portal);

        EnsureFolder(GeneratedRoomFolder);
        EnsureFolder(GeneratedProceduralPrefabFolder);
        EnsureFolder(LibraryFolder);

        GameObject sacrificeRewardAlcovePrefab =
            CreateOrUpdateSacrificeRewardAlcovePrefab(
                statuePrefab,
                doorPrefabObject,
                chestPrefab);

        Vector2Int startSize = new(12, 8);
        Vector2Int compactCombatSize = new(10, 8);
        Vector2Int wideCombatSize = new(18, 8);
        Vector2Int tallCombatSize = new(10, 14);
        Vector2Int sacrificeRewardSize = new(18, 12);
        Vector2Int bossSize = new(18, 12);
        RoomBuildData sourceBuild = sourceRoom.BuildData;
        TileBase fallbackFloor = FindFirstTile(sourceBuild.floorTiles);
        TileBase fallbackWall = FindFirstTile(sourceBuild.wallTiles);
        if (fallbackFloor == null)
            throw new InvalidOperationException("TestTypeStart requires at least one Floor tile.");
        if (fallbackWall == null)
            throw new InvalidOperationException("TestTypeStart requires at least one Wall tile.");

        RoomTemplateSO startRoom = CreateOrUpdateRoom(
            GeneratedRoomFolder + "/Prototype_Start.asset",
            "Prototype_Start",
            RoomType.Start,
            startSize,
            CreateFourWaySockets(startSize),
            fallbackFloor,
            fallbackWall,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "StartChest",
                    RoomObjectKind.Chest,
                    chestPrefab,
                    GetRoomCenterCell(startSize))
            },
            0);
        RoomTemplateSO compactCombatRoom = CreateOrUpdateRoom(
            GeneratedRoomFolder + "/Prototype_Combat.asset",
            "Prototype_Combat",
            RoomType.Combat,
            compactCombatSize,
            CreateFourWaySockets(compactCombatSize),
            fallbackFloor,
            fallbackWall,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "CombatGoblin",
                    RoomObjectKind.Monster,
                    monsterPrefab,
                    GetRoomCenterCell(compactCombatSize),
                    linkedChestLockPlacementId: "KillLockChest"),
                CreateObjectPlacement(
                    "KillLockChest",
                    RoomObjectKind.Chest,
                    killLockChestPrefab,
                    GetKillLockChestCell(compactCombatSize))
            },
            0);
        RoomTemplateSO wideCombatRoom = CreateOrUpdateRoom(
            GeneratedRoomFolder + "/Prototype_Combat_Wide.asset",
            "Prototype_Combat_Wide",
            RoomType.Combat,
            wideCombatSize,
            CreateFourWaySockets(wideCombatSize),
            fallbackFloor,
            fallbackWall,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "CombatGoblin",
                    RoomObjectKind.Monster,
                    monsterPrefab,
                    GetRoomCenterCell(wideCombatSize),
                    linkedChestLockPlacementId: "KillLockChest"),
                CreateObjectPlacement(
                    "KillLockChest",
                    RoomObjectKind.Chest,
                    killLockChestPrefab,
                    GetKillLockChestCell(wideCombatSize))
            },
            0);
        RoomTemplateSO tallCombatRoom = CreateOrUpdateRoom(
            GeneratedRoomFolder + "/Prototype_Combat_Tall.asset",
            "Prototype_Combat_Tall",
            RoomType.Combat,
            tallCombatSize,
            CreateFourWaySockets(tallCombatSize),
            fallbackFloor,
            fallbackWall,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "CombatGoblin",
                    RoomObjectKind.Monster,
                    monsterPrefab,
                    GetRoomCenterCell(tallCombatSize),
                    linkedChestLockPlacementId: "KillLockChest"),
                CreateObjectPlacement(
                    "KillLockChest",
                    RoomObjectKind.Chest,
                    killLockChestPrefab,
                    GetKillLockChestCell(tallCombatSize))
            },
            0);
        RoomTemplateSO sacrificeRewardRoom = CreateOrUpdateSacrificeRewardRoom(
            GeneratedRoomFolder + "/Prototype_Treasure_Sacrifice.asset",
            "Prototype_Treasure_Sacrifice",
            sacrificeRewardSize,
            fallbackFloor,
            fallbackWall,
            sacrificeRewardAlcovePrefab);
        RoomTemplateSO bossRoom = CreateOrUpdateRoom(
            GeneratedRoomFolder + "/Prototype_Boss.asset",
            "Prototype_Boss",
            RoomType.Boss,
            bossSize,
            CreateSingleSocket(bossSize, RoomSocketDirection.Left),
            fallbackFloor,
            fallbackWall,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "ExitPortal",
                    RoomObjectKind.Portal,
                    portalPrefab,
                    GetRoomCenterCell(bossSize))
            },
            1);

        RoomThemeLibrarySO library = CreateOrUpdateLibrary(
            LibraryPath,
            "PrototypeCorridorV0",
            startRoom,
            compactCombatRoom,
            wideCombatRoom,
            tallCombatRoom,
            sacrificeRewardRoom,
            bossRoom);
        library.EditorSetStageMonsterPrefabs(new[] { monsterPrefab });
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(
            LibraryPath,
            ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        library = AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(LibraryPath);
        if (library == null)
            throw new InvalidOperationException($"Failed to reload room library: {LibraryPath}");

        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScenePath))
        {
            throw new InvalidOperationException(
                $"Dedicated procedural test scene is missing: {TargetScenePath}");
        }

        Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
        library = AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(LibraryPath);
        if (library == null)
            throw new InvalidOperationException($"Failed to reload room library after opening scene: {LibraryPath}");

        VerifyPrototypeSceneShell(scene);
        SyncHubUiIntoScene(scene);

        DoorObject doorPrefab = doorPrefabObject != null
            ? doorPrefabObject.GetComponent<DoorObject>()
            : null;
        if (doorPrefab == null)
            throw new InvalidOperationException($"Connected Door prefab is missing or invalid: {DoorPrefabPath}");

        GameObject existingGeneratedRoot = FindInScene(scene, GeneratedRootName);
        if (existingGeneratedRoot != null)
            UnityEngine.Object.DestroyImmediate(existingGeneratedRoot);

        GameObject playerSpawner = FindInScene(scene, "PlayerSpawner");
        Vector3 generatedOrigin = playerSpawner != null
            ? playerSpawner.transform.position -
                new Vector3(startSize.x * 0.5f, startSize.y * 0.5f, 0f)
            : Vector3.zero;

        GameObject generatedRoot = new(GeneratedRootName);
        generatedRoot.transform.position = generatedOrigin;

        GameObject gridObject = new("GeneratedGrid");
        gridObject.transform.SetParent(generatedRoot.transform, false);
        gridObject.AddComponent<Grid>();

        Tilemap underFloor = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.UnderFloor);
        Tilemap floor = CreateRuntimeTilemap(gridObject.transform, RoomTileLayerKind.Floor);
        Tilemap floorDetail = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.FloorDetail);
        Tilemap groundDecoration = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.GroundDecoration);
        Tilemap wall = CreateRuntimeTilemap(gridObject.transform, RoomTileLayerKind.Wall);
        Tilemap wallDetail = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.WallDetail);
        Tilemap foreground = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.Foreground);
        Tilemap overlayFx = CreateRuntimeTilemap(
            gridObject.transform,
            RoomTileLayerKind.OverlayFX);

        GameObject doorRootObject = new("GeneratedDoors");
        doorRootObject.transform.SetParent(generatedRoot.transform, false);

        GameObject socketBlockerRootObject = new("GeneratedSocketBlockers");
        socketBlockerRootObject.transform.SetParent(generatedRoot.transform, false);

        GameObject objectRootObject = new("GeneratedRoomObjects");
        objectRootObject.transform.SetParent(generatedRoot.transform, false);

        GameObject encounterRootObject = new("GeneratedRoomEncounters");
        encounterRootObject.transform.SetParent(generatedRoot.transform, false);

        DungeonRoomBuilder builder = generatedRoot.AddComponent<DungeonRoomBuilder>();
        builder.EditorAssignTilemaps(
            underFloor,
            floor,
            floorDetail,
            groundDecoration,
            wall,
            wallDetail,
            foreground,
            overlayFx);
        builder.EditorAssignCorridorTiles(fallbackFloor, fallbackWall);
        builder.EditorAssignHoleTilemap(CreateRuntimeTilemap(gridObject.transform, RoomTileLayerKind.Hole));
        builder.EditorAssignConnectedDoorSetup(
            doorPrefab,
            doorRootObject.transform,
            shouldOpenInitially: true);
        builder.EditorAssignSocketBlockerRoot(socketBlockerRootObject.transform);
        builder.EditorAssignObjectRoot(objectRootObject.transform);
        builder.EditorAssignEncounterRoot(encounterRootObject.transform);

        DungeonGenerator generator = generatedRoot.AddComponent<DungeonGenerator>();
        generator.EditorConfigure(
            library,
            builder,
            20260811,
            6,
            true,
            512,
            PrototypeMinimumCorridorLength,
            PrototypeCorridorLengthPerRoomCell,
            PrototypeCorridorLengthVariation,
            true);
        EditorUtility.SetDirty(builder);
        EditorUtility.SetDirty(generator);

        if (generator.RoomLibrary == null || generator.RoomBuilder == null)
        {
            throw new InvalidOperationException(
                "Failed to assign DungeonGenerator dependencies. " +
                $"LibraryArgNull={library == null}, " +
                $"GeneratorLibraryNull={generator.RoomLibrary == null}, " +
                $"BuilderArgNull={builder == null}, " +
                $"GeneratorBuilderNull={generator.RoomBuilder == null}");
        }

        MonsterSceneNavigationInstaller.EnsureSceneNavigation(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        VerifyInstalledPipeline(generator, builder);
        builder.ClearGeneratedContent();
        VerifyPrototypeSceneShell(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Selection.activeObject = generatedRoot;
        Debug.Log(
            $"Procedural dungeon v0 scene installed and verified: {TargetScenePath}",
            generatedRoot);
    }

    private static Tilemap CreateRuntimeTilemap(
        Transform parent,
        RoomTileLayerKind layer)
    {
        string objectName = $"Generated{RoomTileLayerContract.GetLayerName(layer)}";
        GameObject tilemapObject = new(objectName);
        tilemapObject.transform.SetParent(parent, false);

        Tilemap tilemap = tilemapObject.AddComponent<Tilemap>();
        tilemapObject.AddComponent<TilemapRenderer>();
        ConfigureRuntimeTilemap(tilemap, layer);
        return tilemap;
    }

    private static void InstallFixedRoomTileLayers(
        DungeonRoomBuilder builder,
        string scenePath)
    {
        if (builder.FloorTilemap == null || builder.WallTilemap == null)
        {
            throw new InvalidOperationException(
                $"DungeonRoomBuilder Floor/Wall references are missing: {scenePath}");
        }

        Transform grid = builder.FloorTilemap.transform.parent;
        if (grid == null || builder.WallTilemap.transform.parent != grid)
        {
            throw new InvalidOperationException(
                $"DungeonRoomBuilder Floor/Wall must share one generated Grid: {scenePath}");
        }

        Tilemap underFloor = FindOrCreateRuntimeTilemap(grid, RoomTileLayerKind.UnderFloor);
        Tilemap floor = builder.FloorTilemap;
        Tilemap floorDetail = FindOrCreateRuntimeTilemap(grid, RoomTileLayerKind.FloorDetail);
        Tilemap groundDecoration = FindOrCreateRuntimeTilemap(
            grid,
            RoomTileLayerKind.GroundDecoration);
        Tilemap wall = builder.WallTilemap;
        Tilemap wallDetail = FindOrCreateRuntimeTilemap(grid, RoomTileLayerKind.WallDetail);
        Tilemap foreground = FindOrCreateRuntimeTilemap(grid, RoomTileLayerKind.Foreground);
        Tilemap overlayFx = FindOrCreateRuntimeTilemap(grid, RoomTileLayerKind.OverlayFX);
        Tilemap hole = FindOrCreateRuntimeTilemap(grid, RoomTileLayerKind.Hole);

        ConfigureRuntimeTilemap(floor, RoomTileLayerKind.Floor);
        ConfigureRuntimeTilemap(wall, RoomTileLayerKind.Wall);
        builder.EditorAssignTilemaps(
            underFloor,
            floor,
            floorDetail,
            groundDecoration,
            wall,
            wallDetail,
            foreground,
            overlayFx,
            hole);
        EditorUtility.SetDirty(builder);
        VerifyFixedRoomTileLayers(builder, scenePath);
    }

    private static Tilemap FindOrCreateRuntimeTilemap(
        Transform parent,
        RoomTileLayerKind layer)
    {
        string objectName = $"Generated{RoomTileLayerContract.GetLayerName(layer)}";
        Transform existing = parent.Find(objectName);
        Tilemap tilemap = existing != null ? existing.GetComponent<Tilemap>() : null;
        if (existing != null && tilemap == null)
        {
            throw new InvalidOperationException(
                $"'{objectName}' exists but is not a Tilemap under '{parent.name}'.");
        }

        if (tilemap == null)
            tilemap = CreateRuntimeTilemap(parent, layer);
        else
            ConfigureRuntimeTilemap(tilemap, layer);

        return tilemap;
    }

    private static void ConfigureRuntimeTilemap(Tilemap tilemap, RoomTileLayerKind layer)
    {
        GameObject tilemapObject = tilemap.gameObject;

        string physicsLayerName = RoomTileLayerContract.GetPhysicsLayerName(layer);
        int physicsLayer = LayerMask.NameToLayer(physicsLayerName);
        if (physicsLayer < 0)
            throw new InvalidOperationException("The project requires the " + physicsLayerName + " physics layer.");
        tilemapObject.layer = physicsLayer;

        TilemapRenderer renderer = tilemapObject.GetComponent<TilemapRenderer>();
        if (renderer == null)
            renderer = tilemapObject.AddComponent<TilemapRenderer>();
        renderer.sortingLayerName = RoomTileLayerContract.GetSortingLayerName(layer);
        renderer.sortingOrder = RoomTileLayerContract.GetSortingOrder(layer);

        if (RoomTileLayerContract.RequiresCollider(layer))
        {
            TilemapCollider2D tilemapCollider = tilemapObject.GetComponent<TilemapCollider2D>();
            if (tilemapCollider == null)
                tilemapCollider = tilemapObject.AddComponent<TilemapCollider2D>();

            Rigidbody2D rigidbody = tilemapObject.GetComponent<Rigidbody2D>();
            if (rigidbody == null)
                rigidbody = tilemapObject.AddComponent<Rigidbody2D>();
            rigidbody.bodyType = RigidbodyType2D.Static;
            if (tilemapObject.GetComponent<CompositeCollider2D>() == null)
                tilemapObject.AddComponent<CompositeCollider2D>();
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            if (layer == RoomTileLayerKind.Hole)
            {
                CompositeCollider2D composite = tilemapObject.GetComponent<CompositeCollider2D>();
                composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
                composite.isTrigger = true;
                HoleTrap trap = tilemapObject.GetComponent<HoleTrap>();
                if (trap == null)
                {
                    trap = tilemapObject.AddComponent<HoleTrap>();
                    SerializedObject settings = new(trap);
                    settings.FindProperty("damageEffect").objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath("e4a0c190c04336e4699962b2ee02f9a1"));
                    settings.FindProperty("fallingEffect").objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath("f3033dc69e9708347a58b0f11d0759c7"));
                    settings.FindProperty("ignoreTag").objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath("c4d6c74817ae3b945b20c041f24f86b0"));
                    settings.FindProperty("logDebug").boolValue = false;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
        else
        {
            Collider2D[] colliders = tilemapObject.GetComponents<Collider2D>();
            for (int colliderIndex = colliders.Length - 1; colliderIndex >= 0; colliderIndex--)
                UnityEngine.Object.DestroyImmediate(colliders[colliderIndex]);

            Rigidbody2D rigidbody = tilemapObject.GetComponent<Rigidbody2D>();
            if (rigidbody != null)
                UnityEngine.Object.DestroyImmediate(rigidbody);
        }

        EditorUtility.SetDirty(tilemapObject);
        EditorUtility.SetDirty(tilemap);
        EditorUtility.SetDirty(renderer);
    }

    private static void VerifyFixedRoomTileLayers(
        DungeonRoomBuilder builder,
        string scenePath)
    {
        if (!builder.HasCompleteTilemapSet)
            throw new InvalidOperationException($"Fixed Tilemap set is incomplete: {scenePath}");

        HashSet<Tilemap> uniqueTilemaps = new();
        for (int i = 0; i < RoomTileLayerContract.OrderedLayers.Count; i++)
        {
            RoomTileLayerKind layer = RoomTileLayerContract.OrderedLayers[i];
            Tilemap tilemap = builder.GetTilemap(layer);
            if (!uniqueTilemaps.Add(tilemap))
            {
                throw new InvalidOperationException(
                    $"Multiple fixed layer slots share one Tilemap in {scenePath}: {layer}");
            }

            int expectedPhysicsLayer = LayerMask.NameToLayer(RoomTileLayerContract.GetPhysicsLayerName(layer));
            TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
            bool hasCollider = tilemap.GetComponent<Collider2D>() != null;
            if (tilemap.gameObject.layer != expectedPhysicsLayer ||
                renderer == null ||
                renderer.sortingLayerName != RoomTileLayerContract.GetSortingLayerName(layer) ||
                renderer.sortingOrder != RoomTileLayerContract.GetSortingOrder(layer) ||
                hasCollider != RoomTileLayerContract.RequiresCollider(layer))
            {
                throw new InvalidOperationException(
                    $"Fixed Tilemap contract mismatch in {scenePath}: {layer}");
            }
        }
    }

    private static GameObject FindInScene(Scene scene, string objectName)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindByName(roots[i].transform, objectName);
            if (found != null)
                return found.gameObject;
        }

        return null;
    }

    private static Transform FindByName(Transform current, string objectName)
    {
        if (current.name == objectName)
            return current;

        for (int i = 0; i < current.childCount; i++)
        {
            Transform found = FindByName(current.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void EnsureFolder(string folder)
    {
        string normalized = folder.Replace('\\', '/').TrimEnd('/');
        if (AssetDatabase.IsValidFolder(normalized))
            return;

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);

            current = next;
        }
    }
}
