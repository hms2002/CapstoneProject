using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 책임:
/// - 같은 DungeonRoomBuilder가 런타임 전체 구현과 안전한 시각 미리보기를 구분해 실행하도록 생성 범위를 지정한다.
/// - 타일/복도 연결 규칙은 공유하되 문과 게임플레이 오브젝트의 생성 여부를 명시적으로 전달한다.
/// </summary>
public readonly struct DungeonBuildOptions
{
    public bool BuildConnectedDoors { get; }
    public bool BuildGameplayObjects { get; }
    public bool BuildDecorationObjects { get; }

    public static DungeonBuildOptions Full => new(true, true, true);
    public static DungeonBuildOptions VisualOnly => new(false, false, true);

    public DungeonBuildOptions(
        bool buildConnectedDoors,
        bool buildGameplayObjects,
        bool buildDecorationObjects)
    {
        BuildConnectedDoors = buildConnectedDoors;
        BuildGameplayObjects = buildGameplayObjects;
        BuildDecorationObjects = buildDecorationObjects;
    }
}

/// <summary>
/// 책임 : 재사용 RoomTemplate의 room Id·slot Id를 현재 씬의 SceneConnectionSO 한쪽 endpoint에 결합한다.
/// </summary>
[System.Serializable]
public struct ProceduralRoomTravelBinding
{
    [SerializeField] private string roomId;
    [SerializeField] private string slotId;
    [SerializeField] private SceneConnectionSO connection;
    [SerializeField] private SceneConnectionEndpointSide connectionSide;

    public string RoomId => roomId;
    public string SlotId => slotId;
    public SceneConnectionSO Connection => connection;
    public SceneConnectionEndpointSide ConnectionSide => connectionSide;
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(roomId) &&
        !string.IsNullOrWhiteSpace(slotId) &&
        connection != null;
}

/// <summary>
/// 책임:
/// - DungeonLayoutResult의 배치 좌표에 각 방의 고정 시각 Tilemap 슬롯과 연결 복도의 Floor/Wall, 런타임 오브젝트를 구현한다.
/// - 몬스터 배치는 기존 MonsterSpawner를 경유하고 상자·포털·프롭은 프리팹 인스턴스로 생성한다.
/// - 몬스터 배치가 지정한 상자 Placement Id를 기존 MonsterSpawnRequest의 Kill Lock 연결로 해석한다.
/// - 몬스터 방에는 기존 MonsterSpawnRoomGroup/RoomDoorMonsterKillLock 기반 encounter를 구성한다.
/// - 모든 2칸 소켓을 Wall 타일과 전용 물리 Collider로 닫은 뒤 연결이 확정된 소켓만 개방한다.
/// - 개방한 두 소켓 사이에 연결별 가변 길이의 2칸 폭 직선 복도를 만들고 양쪽 소켓 경계에 비영구 문을 하나씩 생성한다.
/// - 테마 씬에서 추출한 바닥/벽 변형 타일을 레이아웃 Seed와 셀 좌표로 결정해 같은 맵을 항상 같은 모습으로 구현한다.
/// - 테마 복도 장식 프로필의 레이어별 모듈과 Pivot 기반 GroundProp을 연결 길이와 방향에 맞춰 조합한다.
/// - 방 템플릿의 이동 슬롯을 씬별 연결 binding과 결합해 상호작용·trigger·도착 전용 endpoint로 구현한다.
/// - 생성된 방/복도 bounds에 padding을 더한 영역만 별도 Void Fill Tilemap으로 가려 카메라 바깥 빈 공간 노출을 줄인다.
/// - 모든 방 오브젝트 생성 후 로컬/던전 앵커를 수집하고 NPC 같은 런타임 방 기능의 외부 참조를 연결한다.
/// - 전투 여부와 무관하게 모든 생성 방에 미니맵 발견용 내부 진입 트리거를 구성한다.
/// - 전투 잠금 정책이 붙기 전 프로토타입에서는 생성 문을 열린 상태로 시작할 수 있게 한다.
/// - 연결된 문 소켓 주변의 남는 벽/문 흔적을 생성 프로필의 데이터 패치로 보정한다.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class DungeonRoomBuilder : MonoBehaviour
{
    private const int RoomEntryBoundaryInsetCells = 1;
    private const int DefaultVoidFillPaddingCells = 8;
    private const int VoidFillSortingOrder = 30;
    private const string VoidFillTilemapName = "GeneratedVoidFill";

    [SerializeField] private Tilemap underFloorTilemap;
    [SerializeField] private Tilemap floorTilemap;
    [SerializeField] private Tilemap floorDetailTilemap;
    [SerializeField] private Tilemap groundDecorationTilemap;
    [SerializeField] private Tilemap wallTilemap;
    [SerializeField] private Tilemap wallDetailTilemap;
    [SerializeField] private Tilemap foregroundTilemap;
    [SerializeField] private Tilemap overlayFxTilemap;
    [SerializeField] private Tilemap holeTilemap;

    [Header("Void Fill")]
    [SerializeField] private Tilemap voidFillTilemap;
    [SerializeField] private TileBase voidFillTile;
    [SerializeField, Min(0)] private int voidFillPaddingCells = DefaultVoidFillPaddingCells;
    [SerializeField] private bool createMissingVoidFillTilemap = true;

    [Header("Corridors")]
    [SerializeField] private TileBase corridorFloorTile;
    [SerializeField] private TileBase corridorWallTile;
    [SerializeField] private List<TileBase> corridorFloorVariants = new();
    [SerializeField] private List<TileBase> horizontalCorridorWallVariants = new();
    [SerializeField] private List<TileBase> verticalCorridorWallVariants = new();
    [SerializeField] private CorridorDecorationProfileSO corridorDecorationProfile;

    [Header("Socket Cleanup")]
    [SerializeField] private RoomSocketCleanupProfileSO socketCleanupProfile;

    [Header("Connected Doors")]
    [SerializeField] private DoorObject connectedDoorPrefab;
    [SerializeField] private Transform generatedDoorRoot;
    [SerializeField] private Transform generatedSocketBlockerRoot;
    [SerializeField] private bool openConnectedDoorsInitially = true;

    [Header("Room Objects")]
    [SerializeField] private Transform generatedObjectRoot;

    [Header("Travel Endpoints")]
    [SerializeField] private Transform generatedTravelEndpointRoot;
    [SerializeField] private List<ProceduralRoomTravelBinding> travelEndpointBindings = new();

    [Header("Room Encounters")]
    [SerializeField] private Transform generatedEncounterRoot;

    [Header("Map Discovery")]
    [SerializeField] private Transform generatedMapDiscoveryRoot;

    private readonly List<DoorObject> generatedDoors = new();
    private readonly List<BoxCollider2D> generatedSocketBlockers = new();
    private readonly Dictionary<long, BoxCollider2D> generatedSocketBlockersByEndpoint = new();
    private readonly List<GameObject> generatedRoomObjects = new();
    private readonly Dictionary<string, GameObject> generatedRoomObjectsByStateId =
        new(System.StringComparer.Ordinal);
    private readonly Dictionary<int, List<GameObject>> generatedRoomObjectsByPlacement = new();
    private readonly Dictionary<string, MonsterLockTrackingUnit> generatedMonsterUnitsByStateId = new();
    private readonly List<SceneTravelEndpoint> generatedTravelEndpoints = new();
    private readonly List<MonsterSpawnRoomGroup> generatedRoomEncounterGroups = new();
    private readonly List<RoomDoorMonsterKillLock> generatedRoomDoorLocks = new();
    private readonly Dictionary<int, MonsterSpawnRoomGroup> generatedRoomGroupsByPlacement = new();
    private readonly Dictionary<int, MonsterRoomArea2D> generatedRoomAreasByPlacement = new();
    private readonly HashSet<string> socketCleanupWarningKeys =
        new(System.StringComparer.Ordinal);

    public Tilemap UnderFloorTilemap => underFloorTilemap;
    public Tilemap FloorTilemap => floorTilemap;
    public Tilemap FloorDetailTilemap => floorDetailTilemap;
    public Tilemap GroundDecorationTilemap => groundDecorationTilemap;
    public Tilemap WallTilemap => wallTilemap;
    public Tilemap WallDetailTilemap => wallDetailTilemap;
    public Tilemap ForegroundTilemap => foregroundTilemap;
    /// <summary>Allows tile presentation caches to release old cells before replacement and rebuild after placement.</summary>
    public event System.Action TileContentClearing;
    public event System.Action TileContentBuilt;
    public Tilemap OverlayFxTilemap => overlayFxTilemap;
    public Tilemap HoleTilemap => holeTilemap;

    public void EditorAssignHoleTilemap(Tilemap hole) => holeTilemap = hole;
    public Tilemap VoidFillTilemap => voidFillTilemap;
    public TileBase VoidFillTile => voidFillTile;
    public int VoidFillPaddingCells => Mathf.Max(0, voidFillPaddingCells);
    public bool HasCompleteTilemapSet
    {
        get
        {
            HashSet<Tilemap> uniqueTilemaps = new();
            for (int i = 0; i < RoomTileLayerContract.OrderedLayers.Count; i++)
            {
                Tilemap tilemap = GetTilemap(RoomTileLayerContract.OrderedLayers[i]);
                if (tilemap == null || !uniqueTilemaps.Add(tilemap))
                    return false;
            }

            return true;
        }
    }
    public TileBase CorridorFloorTile => corridorFloorTile;
    public TileBase CorridorWallTile => corridorWallTile;
    public IReadOnlyList<TileBase> CorridorFloorVariants => corridorFloorVariants;
    public IReadOnlyList<TileBase> HorizontalCorridorWallVariants => horizontalCorridorWallVariants;
    public IReadOnlyList<TileBase> VerticalCorridorWallVariants => verticalCorridorWallVariants;
    public CorridorDecorationProfileSO CorridorDecorationProfile => corridorDecorationProfile;
    public RoomSocketCleanupProfileSO SocketCleanupProfile => socketCleanupProfile;
    public DoorObject ConnectedDoorPrefab => connectedDoorPrefab;
    public Transform GeneratedDoorRoot => generatedDoorRoot;
    public Transform GeneratedSocketBlockerRoot => generatedSocketBlockerRoot;
    public Transform GeneratedObjectRoot => generatedObjectRoot;
    public Transform GeneratedTravelEndpointRoot => generatedTravelEndpointRoot;
    public Transform GeneratedEncounterRoot => generatedEncounterRoot;
    public Transform GeneratedMapDiscoveryRoot => generatedMapDiscoveryRoot;
    public bool OpenConnectedDoorsInitially => openConnectedDoorsInitially;
    public IReadOnlyList<DoorObject> GeneratedDoors => generatedDoors;
    public IReadOnlyList<BoxCollider2D> GeneratedSocketBlockers => generatedSocketBlockers;
    public IReadOnlyList<GameObject> GeneratedRoomObjects => generatedRoomObjects;
    public IReadOnlyList<SceneTravelEndpoint> GeneratedTravelEndpoints => generatedTravelEndpoints;
    public IReadOnlyList<MonsterSpawnRoomGroup> GeneratedRoomEncounterGroups => generatedRoomEncounterGroups;
    public IReadOnlyList<RoomDoorMonsterKillLock> GeneratedRoomDoorLocks => generatedRoomDoorLocks;

    public Tilemap GetTilemap(RoomTileLayerKind layer)
    {
        return layer switch
        {
            RoomTileLayerKind.UnderFloor => underFloorTilemap,
            RoomTileLayerKind.Floor => floorTilemap,
            RoomTileLayerKind.FloorDetail => floorDetailTilemap,
            RoomTileLayerKind.GroundDecoration => groundDecorationTilemap,
            RoomTileLayerKind.Wall => wallTilemap,
            RoomTileLayerKind.WallDetail => wallDetailTilemap,
            RoomTileLayerKind.Foreground => foregroundTilemap,
            RoomTileLayerKind.OverlayFX => overlayFxTilemap,
            RoomTileLayerKind.Hole => holeTilemap,
            _ => null
        };
    }

    /// <summary>
    /// 책임 : 런타임 생성기와 에디터 미리보기가 현재 테마의 연결 소켓 흔적 제거 프로필을 빌드 직전에 지정한다.
    /// </summary>
    public void ConfigureSocketCleanup(RoomSocketCleanupProfileSO profile)
    {
        socketCleanupProfile = profile;
    }

    /// <summary>
    /// 책임 : 런타임 생성기와 에디터 미리보기가 현재 테마의 복도 장식 프로필을 빌드 직전에 지정한다.
    /// </summary>
    public void ConfigureCorridorDecoration(CorridorDecorationProfileSO profile)
    {
        corridorDecorationProfile = profile;
    }

#if UNITY_EDITOR
    public void EditorAssignTilemaps(Tilemap floor, Tilemap wall)
    {
        EditorAssignTilemaps(null, floor, null, null, wall, null, null, null);
    }

    public void EditorAssignTilemaps(
        Tilemap underFloor,
        Tilemap floor,
        Tilemap floorDetail,
        Tilemap groundDecoration,
        Tilemap wall,
        Tilemap wallDetail,
        Tilemap foreground,
        Tilemap overlayFx,
        Tilemap hole = null)
    {
        underFloorTilemap = underFloor;
        floorTilemap = floor;
        floorDetailTilemap = floorDetail;
        groundDecorationTilemap = groundDecoration;
        wallTilemap = wall;
        wallDetailTilemap = wallDetail;
        foregroundTilemap = foreground;
        overlayFxTilemap = overlayFx;
        holeTilemap = hole;
    }

    public void EditorAssignVoidFill(Tilemap tilemap, TileBase tile, int paddingCells)
    {
        voidFillTilemap = tilemap;
        voidFillTile = tile;
        voidFillPaddingCells = Mathf.Max(0, paddingCells);
    }

    public void EditorAssignCorridorTiles(TileBase floorTile, TileBase wallTile)
    {
        corridorFloorTile = floorTile;
        corridorWallTile = wallTile;
    }

    public void EditorAssignCorridorTilePalette(
        IReadOnlyList<TileBase> floorVariants,
        IReadOnlyList<TileBase> horizontalWallVariants,
        IReadOnlyList<TileBase> verticalWallVariants)
    {
        CopyUniqueTiles(floorVariants, corridorFloorVariants);
        CopyUniqueTiles(horizontalWallVariants, horizontalCorridorWallVariants);
        CopyUniqueTiles(verticalWallVariants, verticalCorridorWallVariants);
    }

    private static void CopyUniqueTiles(
        IReadOnlyList<TileBase> source,
        List<TileBase> destination)
    {
        destination.Clear();
        if (source == null)
            return;

        for (int i = 0; i < source.Count; i++)
        {
            TileBase tile = source[i];
            if (tile != null && !destination.Contains(tile))
                destination.Add(tile);
        }
    }

    public void EditorAssignConnectedDoorSetup(
        DoorObject doorPrefab,
        Transform doorRoot,
        bool shouldOpenInitially)
    {
        connectedDoorPrefab = doorPrefab;
        generatedDoorRoot = doorRoot;
        openConnectedDoorsInitially = shouldOpenInitially;
    }

    public void EditorAssignSocketBlockerRoot(Transform blockerRoot)
    {
        generatedSocketBlockerRoot = blockerRoot;
    }

    public void EditorAssignObjectRoot(Transform objectRoot)
    {
        generatedObjectRoot = objectRoot;
    }

    public void EditorAssignTravelEndpointRoot(Transform endpointRoot)
    {
        generatedTravelEndpointRoot = endpointRoot;
    }

    public void EditorAssignEncounterRoot(Transform encounterRoot)
    {
        generatedEncounterRoot = encounterRoot;
    }

    public void EditorAssignMapDiscoveryRoot(Transform discoveryRoot)
    {
        generatedMapDiscoveryRoot = discoveryRoot;
    }
#endif

    public bool TryGetGeneratedRoomEncounter(
        int roomPlacementId,
        out MonsterSpawnRoomGroup roomGroup,
        out MonsterRoomArea2D roomArea)
    {
        bool hasGroup = generatedRoomGroupsByPlacement.TryGetValue(roomPlacementId, out roomGroup);
        bool hasArea = generatedRoomAreasByPlacement.TryGetValue(roomPlacementId, out roomArea);
        return hasGroup && hasArea && roomGroup != null && roomArea != null;
    }

    /// <summary>
    /// 책임 : 현재 생성 오브젝트를 안정적인 방 배치/오브젝트 배치 Id 기준의 런 보존 DTO로 캡처한다.
    /// </summary>
    public List<DungeonObjectRuntimeStateData> CaptureGeneratedObjectStates()
    {
        var states = new List<DungeonObjectRuntimeStateData>(generatedRoomObjectsByStateId.Count);
        foreach (KeyValuePair<string, GameObject> pair in generatedRoomObjectsByStateId)
        {
            GameObject instance = pair.Value;
            bool hasUnit = generatedMonsterUnitsByStateId.TryGetValue(pair.Key, out MonsterLockTrackingUnit unit);
            bool alive = hasUnit ? unit != null && unit.HasAliveMember() : instance != null;
            TreasureChest chest = instance != null
                ? instance.GetComponentInChildren<TreasureChest>(includeInactive: true)
                : null;
            states.Add(new DungeonObjectRuntimeStateData
            {
                stateId = pair.Key,
                isPresent = alive,
                isActive = hasUnit ? alive : instance != null && instance.activeSelf,
                isChestOpened = chest != null && chest.IsOpened,
                chestAcquiredCount = chest != null ? chest.AcquiredCount : 0,
                chestOutstandingAcquisitions = chest != null
                    ? chest.CaptureOutstandingAcquisitions() : new List<ScriptableObject>(),
                chestLoot = chest != null && chest.IsOpened
                    ? chest.CaptureDungeonLootState()
                    : new List<DungeonChestLootRuntimeStateData>()
            });
        }

        foreach (var pair in generatedRoomGroupsByPlacement)
        {
            if (pair.Value == null)
                continue;
            states.Add(new DungeonObjectRuntimeStateData
            {
                stateId = $"room-wave:{pair.Key}",
                roomWaves = pair.Value.CaptureWaveState()
            });
        }
        CaptureReturnPortalStates(states);
        return states;
    }

    /// <summary>
    /// 책임 : 보존된 생존·활성·상자 개봉 상태를 같은 seed로 다시 생성된 오브젝트에 적용한다.
    /// </summary>
    public void RestoreGeneratedObjectStates(IReadOnlyList<DungeonObjectRuntimeStateData> states)
    {
        if (states == null)
            return;

        for (int i = 0; i < states.Count; i++)
        {
            DungeonObjectRuntimeStateData state = states[i];
            if (RestoreReturnPortalState(state)) continue;
            if (state?.roomWaves != null)
            {
                const string prefix = "room-wave:";
                if (state.stateId != null && state.stateId.StartsWith(prefix, System.StringComparison.Ordinal) &&
                    int.TryParse(state.stateId.Substring(prefix.Length), out int roomId) &&
                    generatedRoomGroupsByPlacement.TryGetValue(roomId, out MonsterSpawnRoomGroup group))
                    group.RestoreWaveState(state.roomWaves);
                continue;
            }
            if (state == null || string.IsNullOrWhiteSpace(state.stateId) ||
                !generatedRoomObjectsByStateId.TryGetValue(state.stateId, out GameObject instance) ||
                instance == null)
            {
                continue;
            }

            if (!state.isPresent)
            {
                // Destroy is deferred in Play Mode; do not collect this dead spawn anchor meanwhile.
                instance.SetActive(false);
                generatedRoomObjectsByStateId[state.stateId] = null;
                if (Application.isPlaying)
                    Destroy(instance);
                else
                    DestroyImmediate(instance);
                continue;
            }

            TreasureChest chest = instance.GetComponentInChildren<TreasureChest>(includeInactive: true);
            if (state.isChestOpened && chest != null)
                chest.RestoreOpenedStateForDungeon(state.chestLoot, state.chestAcquiredCount, state.chestOutstandingAcquisitions);

            instance.SetActive(state.isActive);
        }
    }

    public bool TryBuild(DungeonLayoutResult layout)
    {
        return TryBuild(layout, DungeonBuildOptions.Full);
    }

    public bool TryBuild(DungeonLayoutResult layout, DungeonBuildOptions options)
    {
        return TryBuild(layout, options, null);
    }

    public bool TryBuild(DungeonLayoutResult layout, DungeonBuildOptions options,
        IReadOnlyList<DungeonObjectRuntimeStateData> savedStates)
    {
        if (layout == null)
        {
            Debug.LogError("DungeonRoomBuilder requires a layout result.", this);
            return false;
        }

        if (floorTilemap == null || wallTilemap == null)
        {
            Debug.LogError("DungeonRoomBuilder requires Floor and Wall Tilemap references.", this);
            return false;
        }

        int wallPhysicsLayer = LayerMask.NameToLayer(RoomTileLayerContract.GetPhysicsLayerName(RoomTileLayerKind.Wall));
        if (wallPhysicsLayer < 0)
        {
            Debug.LogError("DungeonRoomBuilder requires the Wall physics layer.", this);
            return false;
        }
        wallTilemap.gameObject.layer = wallPhysicsLayer;

        if (floorTilemap == wallTilemap)
        {
            Debug.LogError("DungeonRoomBuilder Floor and Wall must be different Tilemaps.", this);
            return false;
        }

        if (!ValidateConfiguredTilemapsAreUnique())
            return false;

        if (!ValidateRequiredTilemaps(layout))
            return false;

        if (options.BuildGameplayObjects && !options.BuildConnectedDoors)
        {
            Debug.LogError(
                "DungeonRoomBuilder gameplay objects require connected doors for room encounter locks.",
                this);
            return false;
        }

        if (options.BuildConnectedDoors &&
            layout.Connections.Count > 0 &&
            connectedDoorPrefab == null)
        {
            Debug.LogError("DungeonRoomBuilder requires a connected Door prefab.", this);
            return false;
        }

        if (HasSpacedConnection(layout) &&
            (corridorFloorTile == null || corridorWallTile == null))
        {
            Debug.LogError(
                "DungeonRoomBuilder requires Floor and Wall tiles for spaced corridors.",
                this);
            return false;
        }

        ClearGeneratedContent();
        BuildVoidFill(layout);

        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            DungeonRoomPlacement placement = layout.Rooms[i];
            RoomBuildData buildData = placement.Template.BuildData;
            PlaceRoomTileLayers(buildData, placement.Origin);
        }

        if (!ValidateAllSocketWallsBeforeOpening(layout))
        {
            ClearGeneratedContent();
            return false;
        }

        BuildClosedSocketBlockers(layout);

        for (int i = 0; i < layout.Connections.Count; i++)
        {
            DungeonSocketConnection connection = layout.Connections[i];
            if (!TryBuildConnection(
                    layout,
                    connection,
                    i,
                    options))
            {
                ClearGeneratedContent();
                return false;
            }
        }

        ApplySocketCleanup(layout);
        ApplyHoleTiles();

        if (!ValidateUnconnectedSocketsRemainSealed(layout))
        {
            ClearGeneratedContent();
            return false;
        }

        if (options.BuildGameplayObjects &&
            (!TryBuildRoomEncounters(layout) ||
             !TryBuildRoomObjects(layout) ||
             !TryBuildPossibleChests(layout, savedStates) ||
             !TryBuildTravelEndpoints(layout) ||
             !TryBindGeneratedRoomFeatures(layout) ||
             !TryBuildReturnPortals(layout) ||
             !TryBuildRoomDiscoveryTriggers(layout)))
        {
            ClearGeneratedContent();
            return false;
        }

        CompressConfiguredTilemaps();
        TileContentBuilt?.Invoke();
        return true;
    }

    public void ClearGeneratedContent()
    {
        ClearReturnPortals();
        socketCleanupWarningKeys.Clear();
        ClearGeneratedTiles();
        ClearGeneratedRoomEncounters();
        ClearGeneratedDoors();
        ClearGeneratedSocketBlockers();
        ClearGeneratedRoomObjects();
        ClearGeneratedTravelEndpoints();
        ClearGeneratedMapDiscoveryTriggers();
    }

    public void ClearGeneratedDoors()
    {
        generatedDoors.Clear();

        if (generatedDoorRoot == null)
            return;

        for (int i = generatedDoorRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = generatedDoorRoot.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }
    }

    public void ClearGeneratedSocketBlockers()
    {
        generatedSocketBlockers.Clear();
        generatedSocketBlockersByEndpoint.Clear();

        if (generatedSocketBlockerRoot == null)
            return;

        for (int i = generatedSocketBlockerRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = generatedSocketBlockerRoot.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }
    }

    public void ClearGeneratedRoomObjects()
    {
        generatedRoomObjects.Clear();
        chestCandidates.Clear();
        generatedRoomObjectsByStateId.Clear();
        generatedMonsterUnitsByStateId.Clear();
        generatedRoomObjectsByPlacement.Clear();

        if (generatedObjectRoot == null)
            return;

        for (int i = generatedObjectRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = generatedObjectRoot.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }
    }

    public void ClearGeneratedTravelEndpoints()
    {
        generatedTravelEndpoints.Clear();

        if (generatedTravelEndpointRoot == null)
            return;

        for (int i = generatedTravelEndpointRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = generatedTravelEndpointRoot.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }
    }

    public void ClearGeneratedRoomEncounters()
    {
        generatedRoomEncounterGroups.Clear();
        generatedRoomDoorLocks.Clear();
        generatedRoomGroupsByPlacement.Clear();
        generatedRoomAreasByPlacement.Clear();

        if (generatedEncounterRoot == null)
            return;

        for (int i = generatedEncounterRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = generatedEncounterRoot.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                child.SetActive(false);
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }

    public void ClearGeneratedMapDiscoveryTriggers()
    {
        if (generatedMapDiscoveryRoot == null)
            return;

        for (int i = generatedMapDiscoveryRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = generatedMapDiscoveryRoot.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                child.SetActive(false);
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }

}
