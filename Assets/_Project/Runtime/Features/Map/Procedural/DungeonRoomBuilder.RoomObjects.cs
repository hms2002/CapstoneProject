using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed partial class DungeonRoomBuilder
{
    private bool TryBuildRoomDiscoveryTriggers(DungeonLayoutResult layout)
    {
        DungeonMapRuntimeController mapRuntime = GetComponent<DungeonMapRuntimeController>();
        if (mapRuntime == null && returnTravel == null)
            return true;

        Transform discoveryRoot = ResolveGeneratedMapDiscoveryRoot();
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            int boundaryInset = roomPlacement.WorldBounds.width > RoomEntryBoundaryInsetCells * 2 &&
                                roomPlacement.WorldBounds.height > RoomEntryBoundaryInsetCells * 2
                ? RoomEntryBoundaryInsetCells
                : 0;

            GameObject triggerObject = new($"RoomDiscovery_{roomPlacement.PlacementId}");
            triggerObject.SetActive(false);
            triggerObject.transform.SetParent(discoveryRoot, false);
            PolygonCollider2D areaCollider = triggerObject.AddComponent<PolygonCollider2D>();
            areaCollider.isTrigger = true;
            areaCollider.points = CreateRoomAreaPoints(
                triggerObject.transform,
                roomPlacement.WorldBounds,
                boundaryInset);

            if (areaCollider.points.Length < 3)
            {
                Debug.LogError(
                    $"Room {roomPlacement.PlacementId} could not create a valid map discovery area.",
                    this);
                return false;
            }

            DungeonRoomDiscoveryTrigger2D discoveryTrigger =
                triggerObject.AddComponent<DungeonRoomDiscoveryTrigger2D>();
            discoveryTrigger.Configure(mapRuntime, roomPlacement.PlacementId);
            discoveryTrigger.PlayerEnteredRoom += NotifyReturnRoomEntered;
            if (roomPlacement.Template.LayoutData.roomType == RoomType.Shop)
                discoveryTrigger.PlayerEnteredRoom += RecordShopVisit;
            if (generatedRoomObjectsByPlacement.TryGetValue(roomPlacement.PlacementId, out var objects))
            {
                foreach (var instance in objects)
                {
                    if (instance == null) continue;
                    if (roomPlacement.Template.LayoutData.roomType == RoomType.Shop)
                    {
                        var merchant = instance.GetComponentInChildren<MerchantNPC>(true);
                        if (merchant != null) merchant.StatisticsRoomId = roomPlacement.PlacementId;
                    }
                    else if (roomPlacement.Template.LayoutData.roomType == RoomType.Event &&
                             instance.GetComponentInChildren<AlarmBellInteractable>(true) != null)
                    {
                        discoveryTrigger.PlayerEnteredRoom += RecordBellVisit;
                        break;
                    }
                }
            }
            if (roomPlacement.Template.LayoutData.roomType != RoomType.Shop &&
                generatedRoomObjectsByPlacement.TryGetValue(roomPlacement.PlacementId, out List<GameObject> npcRoomObjects))
            {
                NpcRoomIntroduction introduction = triggerObject.AddComponent<NpcRoomIntroduction>();
                introduction.Configure(npcRoomObjects);
                discoveryTrigger.ConfigureIntroduction(introduction);
            }
            triggerObject.SetActive(true);
        }

        return true;
    }

    private static void RecordShopVisit(int room) => GameplayStatistics.Room(GameplayStat.SHOP_VISITED, room);
    private static void RecordBellVisit(int room) => GameplayStatistics.Room(GameplayStat.ALARM_BELL_VISITED, room);

    private bool TryBuildRoomEncounters(DungeonLayoutResult layout)
    {
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            if (!RequiresRoomEncounter(roomPlacement.Template.BuildData.objectPlacements))
                continue;

            if (!TryCreateRoomEncounter(
                    roomPlacement,
                    out MonsterSpawnRoomGroup roomGroup,
                    out MonsterRoomArea2D roomArea))
            {
                return false;
            }

            generatedRoomEncounterGroups.Add(roomGroup);
            generatedRoomGroupsByPlacement.Add(roomPlacement.PlacementId, roomGroup);
            generatedRoomAreasByPlacement.Add(roomPlacement.PlacementId, roomArea);
        }

        if (generatedDoors.Count != layout.Connections.Count * 2)
        {
            Debug.LogError(
                "DungeonRoomBuilder cannot map generated endpoint doors to room encounters.",
                this);
            return false;
        }

        for (int connectionIndex = 0; connectionIndex < layout.Connections.Count; connectionIndex++)
        {
            DungeonSocketConnection connection = layout.Connections[connectionIndex];
            if (!TryAttachRoomDoorLock(
                    layout,
                    connection.FirstRoomPlacementId,
                    connection.FirstSocketIndex,
                    generatedDoors[connectionIndex * 2]))
            {
                return false;
            }

            if (!TryAttachRoomDoorLock(
                    layout,
                    connection.SecondRoomPlacementId,
                    connection.SecondSocketIndex,
                    generatedDoors[connectionIndex * 2 + 1]))
            {
                return false;
            }
        }

        return true;
    }

    private bool TryCreateRoomEncounter(
        DungeonRoomPlacement roomPlacement,
        out MonsterSpawnRoomGroup roomGroup,
        out MonsterRoomArea2D roomArea)
    {
        roomGroup = null;
        roomArea = null;

        if (roomPlacement.WorldBounds.width <= RoomEntryBoundaryInsetCells * 2 ||
            roomPlacement.WorldBounds.height <= RoomEntryBoundaryInsetCells * 2)
        {
            Debug.LogError(
                $"Monster room {roomPlacement.PlacementId} is too small for an interior entry trigger.",
                this);
            return false;
        }

        GameObject encounterObject = new($"RoomEncounter_{roomPlacement.PlacementId}");
        encounterObject.SetActive(false);
        encounterObject.transform.SetParent(ResolveGeneratedEncounterRoot(), false);

        PolygonCollider2D areaCollider = encounterObject.AddComponent<PolygonCollider2D>();
        areaCollider.isTrigger = true;
        areaCollider.points = CreateRoomAreaPoints(
            encounterObject.transform,
            roomPlacement.WorldBounds,
            boundaryInsetCells: 0);

        roomGroup = encounterObject.AddComponent<MonsterSpawnRoomGroup>();
        roomGroup.ConfigureWaves(roomPlacement.Template.BuildData.monsterWaves);
        int runGoldBudget = 0;
        if (roomPlacement.Template.LayoutData.roomType == RoomType.Combat)
        {
            RoomCombatSizeTag sizeTag =
                RoomTemplateCombatMetadataUtility.ResolveSizeTag(roomPlacement.Template);
            runGoldBudget = sizeTag == RoomCombatSizeTag.Large
                ? MonsterSpawnRoomGroup.LargeCombatRunGoldBudget
                : MonsterSpawnRoomGroup.NormalCombatRunGoldBudget;
        }
        roomGroup.ConfigureRunGoldBudget(runGoldBudget);
        roomArea = encounterObject.AddComponent<MonsterRoomArea2D>();
        roomArea.Configure(areaCollider);

        GameObject entryTriggerObject = new("InteriorEntryTrigger");
        entryTriggerObject.SetActive(false);
        entryTriggerObject.transform.SetParent(encounterObject.transform, false);
        PolygonCollider2D entryCollider = entryTriggerObject.AddComponent<PolygonCollider2D>();
        entryCollider.isTrigger = true;
        entryCollider.points = CreateRoomAreaPoints(
            entryTriggerObject.transform,
            roomPlacement.WorldBounds,
            RoomEntryBoundaryInsetCells);
        RoomEncounterEntryTrigger2D entryTrigger =
            entryTriggerObject.AddComponent<RoomEncounterEntryTrigger2D>();
        entryTrigger.Configure(roomGroup);
        entryTriggerObject.SetActive(true);
        encounterObject.SetActive(true);

        if (areaCollider.points.Length >= 3 && entryCollider.points.Length >= 3)
            return true;

        Debug.LogError(
            $"Room {roomPlacement.PlacementId} could not create a valid monster encounter area.",
            this);
        return false;
    }

    private Vector2[] CreateRoomAreaPoints(
        Transform targetTransform,
        RectInt worldBounds,
        int boundaryInsetCells)
    {
        Vector3Int bottomLeftCell = new(
            worldBounds.xMin + boundaryInsetCells,
            worldBounds.yMin + boundaryInsetCells,
            0);
        Vector3Int bottomRightCell = new(
            worldBounds.xMax - boundaryInsetCells,
            worldBounds.yMin + boundaryInsetCells,
            0);
        Vector3Int topRightCell = new(
            worldBounds.xMax - boundaryInsetCells,
            worldBounds.yMax - boundaryInsetCells,
            0);
        Vector3Int topLeftCell = new(
            worldBounds.xMin + boundaryInsetCells,
            worldBounds.yMax - boundaryInsetCells,
            0);

        return new[]
        {
            (Vector2)targetTransform.InverseTransformPoint(floorTilemap.CellToWorld(bottomLeftCell)),
            (Vector2)targetTransform.InverseTransformPoint(floorTilemap.CellToWorld(bottomRightCell)),
            (Vector2)targetTransform.InverseTransformPoint(floorTilemap.CellToWorld(topRightCell)),
            (Vector2)targetTransform.InverseTransformPoint(floorTilemap.CellToWorld(topLeftCell))
        };
    }

    private bool TryAttachRoomDoorLock(
        DungeonLayoutResult layout,
        int roomPlacementId,
        int socketIndex,
        DoorObject door)
    {
        if (!generatedRoomGroupsByPlacement.TryGetValue(
                roomPlacementId,
                out MonsterSpawnRoomGroup roomGroup))
        {
            return true;
        }

        if (door == null)
        {
            Debug.LogError(
                $"Monster room {roomPlacementId} references a missing generated endpoint door.",
                this);
            return false;
        }

        if (!TryGetPlacedSocket(
                layout,
                roomPlacementId,
                socketIndex,
                out _,
                out RoomSocketData socket))
        {
            Debug.LogError(
                $"Monster room {roomPlacementId} references an invalid door socket {socketIndex}.",
                this);
            return false;
        }

        GameObject lockObject = new($"DoorKillLock_{door.name}");
        lockObject.SetActive(false);
        lockObject.transform.SetParent(roomGroup.transform, false);
        RoomDoorMonsterKillLock doorLock = lockObject.AddComponent<RoomDoorMonsterKillLock>();
        doorLock.Configure(door, roomGroup, -DirectionToVector(socket.direction));
        lockObject.SetActive(true);
        generatedRoomDoorLocks.Add(doorLock);
        return true;
    }

    private static bool HasMonsterPlacement(IReadOnlyList<RoomObjectPlacementData> placements)
    {
        if (placements == null)
            return false;

        for (int i = 0; i < placements.Count; i++)
        {
            if (placements[i].kind == RoomObjectKind.Monster)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 책임:
    /// - 몬스터 배치 또는 경보 종 같은 encounter 요구 프롭이 있는 방을 봉쇄/RoomArea 구성 대상으로 판정한다.
    /// - 일반 프롭 방은 기존처럼 encounter 비용을 만들지 않게 한다.
    /// </summary>
    private static bool RequiresRoomEncounter(IReadOnlyList<RoomObjectPlacementData> placements)
    {
        if (HasMonsterPlacement(placements))
            return true;

        if (placements == null)
            return false;

        for (int placementIndex = 0; placementIndex < placements.Count; placementIndex++)
        {
            RoomObjectPlacementData placement = placements[placementIndex];
            if (placement.kind == RoomObjectKind.Monster || placement.prefab == null)
                continue;

            MonoBehaviour[] components =
                placement.prefab.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
            for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
            {
                if (components[componentIndex] is IProceduralRoomEncounterRequirement requirement &&
                    requirement.RequiresProceduralRoomEncounter)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryBuildRoomObjects(DungeonLayoutResult layout)
    {
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            List<RoomObjectPlacementData> objectPlacements =
                roomPlacement.Template.BuildData.objectPlacements;
            if (objectPlacements == null)
                continue;

            if (!TryValidateRoomObjectPlacements(
                    roomPlacement,
                    objectPlacements,
                    out Dictionary<string, int> placementIndices))
            {
                return false;
            }

            GameObject[] roomInstances = new GameObject[objectPlacements.Count];
            TryGetGeneratedRoomEncounter(
                roomPlacement.PlacementId,
                out MonsterSpawnRoomGroup roomGroup,
                out MonsterRoomArea2D roomArea);
            for (int objectIndex = 0; objectIndex < objectPlacements.Count; objectIndex++)
            {
                RoomObjectPlacementData objectPlacement = objectPlacements[objectIndex];
                if (objectPlacement.kind == RoomObjectKind.Monster)
                    continue;

                if (ChestPossible.TryGet(objectPlacement, out ChestPossible candidate))
                {
                    chestCandidates.Add(new ChestCandidate(roomPlacement, objectPlacement, candidate));
                    continue;
                }

                if (!TryBuildRoomObject(
                        roomPlacement,
                        objectPlacement,
                        null,
                        null,
                        null,
                        out roomInstances[objectIndex]))
                {
                    return false;
                }
            }

            for (int objectIndex = 0; objectIndex < objectPlacements.Count; objectIndex++)
            {
                RoomObjectPlacementData objectPlacement = objectPlacements[objectIndex];
                if (objectPlacement.kind != RoomObjectKind.Monster)
                    continue;

                if (!TryResolveLinkedChestLock(
                        roomPlacement,
                        objectPlacement,
                        objectPlacements,
                        placementIndices,
                        roomInstances,
                        out ChestMonsterKillLock linkedChestLock))
                {
                    return false;
                }

                if (!TryBuildRoomObject(
                        roomPlacement,
                        objectPlacement,
                        linkedChestLock,
                        roomArea,
                        roomGroup,
                        out roomInstances[objectIndex]))
                {
                    return false;
                }
            }

            for (int objectIndex = 0; objectIndex < roomInstances.Length; objectIndex++)
            {
                if (ChestPossible.TryGet(objectPlacements[objectIndex], out _))
                    continue;

                GameObject roomInstance = roomInstances[objectIndex];
                generatedRoomObjects.Add(roomInstance);
                generatedRoomObjectsByStateId[CreateRuntimeStateId(
                    roomPlacement.PlacementId,
                    objectPlacements[objectIndex].placementId)] = roomInstance;

                if (!generatedRoomObjectsByPlacement.TryGetValue(
                        roomPlacement.PlacementId,
                        out List<GameObject> roomObjectInstances))
                {
                    roomObjectInstances = new List<GameObject>();
                    generatedRoomObjectsByPlacement.Add(
                        roomPlacement.PlacementId,
                        roomObjectInstances);
                }

                roomObjectInstances.Add(roomInstance);
            }
        }

        return true;
    }

    private bool TryBindGeneratedRoomFeatures(DungeonLayoutResult layout)
    {
        var localAnchorsByPlacement =
            new Dictionary<int, Dictionary<string, Transform>>();
        var dungeonAnchors = new Dictionary<string, Transform>(System.StringComparer.Ordinal);

        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            var localAnchors = new Dictionary<string, Transform>(System.StringComparer.Ordinal);
            localAnchorsByPlacement.Add(roomPlacement.PlacementId, localAnchors);

            if (!generatedRoomObjectsByPlacement.TryGetValue(
                    roomPlacement.PlacementId,
                    out List<GameObject> roomObjects))
            {
                continue;
            }

            for (int objectIndex = 0; objectIndex < roomObjects.Count; objectIndex++)
            {
                GameObject roomObject = roomObjects[objectIndex];
                if (roomObject == null)
                    continue;

                ProceduralRoomAnchor[] anchors =
                    roomObject.GetComponentsInChildren<ProceduralRoomAnchor>(includeInactive: true);
                for (int anchorIndex = 0; anchorIndex < anchors.Length; anchorIndex++)
                {
                    if (!TryRegisterGeneratedRoomAnchor(
                            roomPlacement,
                            anchors[anchorIndex],
                            localAnchors,
                            dungeonAnchors))
                    {
                        return false;
                    }
                }
            }
        }

        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            if (!generatedRoomObjectsByPlacement.TryGetValue(
                    roomPlacement.PlacementId,
                    out List<GameObject> roomObjects))
            {
                continue;
            }

            TryGetGeneratedRoomEncounter(
                roomPlacement.PlacementId,
                out MonsterSpawnRoomGroup roomGroup,
                out MonsterRoomArea2D roomArea);

            RectInt bounds = roomPlacement.WorldBounds;
            Vector3 minimum = floorTilemap.CellToWorld(new Vector3Int(bounds.xMin, bounds.yMin, 0));
            Vector3 maximum = floorTilemap.CellToWorld(new Vector3Int(bounds.xMax, bounds.yMax, 0));
            var context = new ProceduralRoomRuntimeContext(
                roomPlacement.PlacementId,
                roomPlacement.Template,
                localAnchorsByPlacement[roomPlacement.PlacementId],
                dungeonAnchors,
                CollectConnectedSocketDirections(layout, roomPlacement),
                roomGroup,
                roomArea,
                (minimum + maximum) * 0.5f);
            for (int objectIndex = 0; objectIndex < roomObjects.Count; objectIndex++)
            {
                GameObject roomObject = roomObjects[objectIndex];
                if (roomObject == null)
                    continue;

                MonoBehaviour[] components =
                    roomObject.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
                for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
                {
                    MonoBehaviour component = components[componentIndex];
                    if (component is not IProceduralRoomRuntimeFeature feature)
                        continue;

                    if (feature.TryBindProceduralRoom(context, out string failureReason))
                        continue;

                    Debug.LogError(
                        $"Room '{roomPlacement.Template.name}' runtime feature " +
                        $"'{component.GetType().Name}' could not bind: {failureReason}",
                        component);
                    return false;
                }
            }
        }

        return true;
    }

    private static IReadOnlyList<RoomSocketDirection> CollectConnectedSocketDirections(
        DungeonLayoutResult layout,
        DungeonRoomPlacement roomPlacement)
    {
        var directions = new List<RoomSocketDirection>();
        IReadOnlyList<DungeonSocketConnection> connections = layout.Connections;
        IReadOnlyList<RoomSocketData> sockets = roomPlacement.Template.LayoutData.sockets;
        for (int connectionIndex = 0; connectionIndex < connections.Count; connectionIndex++)
        {
            DungeonSocketConnection connection = connections[connectionIndex];
            int socketIndex = connection.FirstRoomPlacementId == roomPlacement.PlacementId
                ? connection.FirstSocketIndex
                : connection.SecondRoomPlacementId == roomPlacement.PlacementId
                    ? connection.SecondSocketIndex
                    : -1;
            if (socketIndex < 0 || socketIndex >= sockets.Count)
                continue;

            RoomSocketDirection direction = sockets[socketIndex].direction;
            if (!directions.Contains(direction))
                directions.Add(direction);
        }

        return directions;
    }

    private static bool TryRegisterGeneratedRoomAnchor(
        DungeonRoomPlacement roomPlacement,
        ProceduralRoomAnchor anchor,
        Dictionary<string, Transform> localAnchors,
        Dictionary<string, Transform> dungeonAnchors)
    {
        if (anchor == null)
            return true;

        if (string.IsNullOrWhiteSpace(anchor.SlotId))
        {
            Debug.LogError(
                $"Room '{roomPlacement.Template.name}' contains an empty procedural anchor slot Id.",
                anchor);
            return false;
        }

        Dictionary<string, Transform> destination =
            anchor.Scope == ProceduralRoomAnchorScope.Dungeon
                ? dungeonAnchors
                : localAnchors;
        if (destination.TryAdd(anchor.SlotId, anchor.Target))
            return true;

        string scopeLabel = anchor.Scope == ProceduralRoomAnchorScope.Dungeon
            ? "generated dungeon"
            : $"room placement {roomPlacement.PlacementId}";
        Debug.LogError(
            $"Room '{roomPlacement.Template.name}' has duplicate procedural anchor slot " +
            $"'{anchor.SlotId}' in {scopeLabel} scope.",
            anchor);
        return false;
    }

    private static string CreateRuntimeStateId(int roomPlacementId, string objectPlacementId)
    {
        return $"{roomPlacementId}:{objectPlacementId}";
    }

    private bool TryValidateRoomObjectPlacements(
        DungeonRoomPlacement roomPlacement,
        IReadOnlyList<RoomObjectPlacementData> objectPlacements,
        out Dictionary<string, int> placementIndices)
    {
        placementIndices = new Dictionary<string, int>(System.StringComparer.Ordinal);
        string roomName = roomPlacement.Template.name;
        RectInt localBounds = ResolveLocalBounds(roomPlacement.Template.LayoutData);
        for (int objectIndex = 0; objectIndex < objectPlacements.Count; objectIndex++)
        {
            RoomObjectPlacementData objectPlacement = objectPlacements[objectIndex];
            if (string.IsNullOrWhiteSpace(objectPlacement.placementId) ||
                !placementIndices.TryAdd(objectPlacement.placementId, objectIndex))
            {
                Debug.LogError(
                    $"Room '{roomName}' object {objectIndex} requires a unique non-empty Placement Id.",
                    roomPlacement.Template);
                return false;
            }

            if (!IsPlacementSourceCompatible(objectPlacement))
            {
                Debug.LogError(
                    $"Room '{roomName}' object '{objectPlacement.placementId}' has no valid " +
                    $"{objectPlacement.kind} source. Monster placements require a common-role " +
                    $"StageMonsterSetSO or a stage-fixed Enemy prefab.",
                    roomPlacement.Template);
                return false;
            }

            if (!localBounds.Contains(objectPlacement.localCell))
            {
                Debug.LogError(
                    $"Room '{roomName}' object '{objectPlacement.placementId}' cell " +
                    $"{objectPlacement.localCell} is outside room bounds {localBounds}.",
                    roomPlacement.Template);
                return false;
            }

            Vector2Int worldCell = roomPlacement.Origin + objectPlacement.localCell;
            Vector3Int tileCell = new(worldCell.x, worldCell.y, 0);
            if (!floorTilemap.HasTile(tileCell))
            {
                Debug.LogError(
                    $"Room '{roomName}' object '{objectPlacement.placementId}' requires a Floor tile " +
                    $"at local cell {objectPlacement.localCell}.",
                    roomPlacement.Template);
                return false;
            }
        }

        return true;
    }

    private bool TryResolveLinkedChestLock(
        DungeonRoomPlacement roomPlacement,
        RoomObjectPlacementData monsterPlacement,
        IReadOnlyList<RoomObjectPlacementData> placements,
        IReadOnlyDictionary<string, int> placementIndices,
        IReadOnlyList<GameObject> instances,
        out ChestMonsterKillLock linkedChestLock)
    {
        linkedChestLock = null;
        string targetPlacementId = monsterPlacement.linkedChestLockPlacementId;
        if (string.IsNullOrWhiteSpace(targetPlacementId))
            return true;

        if (!placementIndices.TryGetValue(targetPlacementId, out int targetIndex) ||
            targetIndex < 0 ||
            targetIndex >= placements.Count ||
            targetIndex >= instances.Count)
        {
            Debug.LogError(
                $"Room '{roomPlacement.Template.name}' monster '{monsterPlacement.placementId}' references " +
                $"missing chest placement '{targetPlacementId}'.",
                roomPlacement.Template);
            return false;
        }

        RoomObjectPlacementData targetPlacement = placements[targetIndex];
        GameObject targetInstance = instances[targetIndex];
        if (targetPlacement.kind != RoomObjectKind.Chest || targetInstance == null)
        {
            Debug.LogError(
                $"Room '{roomPlacement.Template.name}' monster '{monsterPlacement.placementId}' target " +
                $"'{targetPlacementId}' is not a generated chest.",
                roomPlacement.Template);
            return false;
        }

        linkedChestLock = targetInstance.GetComponentInChildren<ChestMonsterKillLock>(true);
        if (linkedChestLock != null)
            return true;

        Debug.LogError(
            $"Room '{roomPlacement.Template.name}' monster '{monsterPlacement.placementId}' target chest " +
            $"'{targetPlacementId}' has no ChestMonsterKillLock.",
            roomPlacement.Template);
        return false;
    }

    private bool TryBuildRoomObject(
        DungeonRoomPlacement roomPlacement,
        RoomObjectPlacementData objectPlacement,
        ChestMonsterKillLock linkedChestLock,
        MonsterRoomArea2D roomArea,
        MonsterSpawnRoomGroup roomGroup,
        out GameObject instance)
    {
        instance = null;
        string roomName = roomPlacement.Template.name;
        Vector2Int worldCell = roomPlacement.Origin + objectPlacement.localCell;
        Vector3Int tileCell = new(worldCell.x, worldCell.y, 0);
        GridLayout grid = floorTilemap.layoutGrid;
        Vector3 gridOffset = new(
            objectPlacement.localOffset.x,
            objectPlacement.localOffset.y,
            0f);
        Vector3 worldOffset = grid != null
            ? grid.transform.TransformVector(gridOffset)
            : gridOffset;
        Vector3 worldPosition = floorTilemap.GetCellCenterWorld(tileCell) + worldOffset;
        Quaternion gridRotation = grid != null
            ? grid.transform.rotation
            : Quaternion.identity;
        Quaternion worldRotation = gridRotation *
            Quaternion.Euler(0f, 0f, objectPlacement.localRotationDegrees);

        Transform objectRoot = ResolveGeneratedObjectRoot();
        if (objectPlacement.kind == RoomObjectKind.Monster)
        {
            instance = new GameObject();
            instance.SetActive(false);
            instance.transform.SetParent(objectRoot, false);
            instance.transform.SetPositionAndRotation(worldPosition, worldRotation);
            MonsterSpawnContainer spawnContainer =
                instance.AddComponent<MonsterSpawnContainer>();
            spawnContainer.ConfigureWave(objectPlacement.monsterWaveId);
            GameObject spawnPoint = instance;
            spawnContainer.ConfigureRuntime(
                objectPlacement.monsterStageSet,
                objectPlacement.prefab,
                roomArea,
                roomGroup,
                linkedChestLock,
                spawnedMonster => HandleGeneratedMonsterSpawned(
                    roomPlacement.PlacementId,
                    objectPlacement.placementId,
                    spawnPoint,
                    spawnedMonster));
            instance.SetActive(true);
        }
        else
        {
            instance = Instantiate(
                objectPlacement.prefab,
                worldPosition,
                worldRotation,
                objectRoot);
        }

        if (instance == null)
        {
            Debug.LogError(
                $"Room '{roomName}' object '{objectPlacement.placementId}' could not be created.",
                this);
            return false;
        }

        instance.name = $"RoomObject_{roomPlacement.PlacementId}_{objectPlacement.placementId}";
        instance.transform.localScale = objectPlacement.kind == RoomObjectKind.Monster
            ? Vector3.one
            : objectPlacement.localScale == Vector3.zero
                ? objectPlacement.prefab.transform.localScale
                : objectPlacement.localScale;

        if (!TryApplyCompositePoseOverrides(
                roomName,
                objectPlacement,
                instance))
        {
            Destroy(instance);
            instance = null;
            return false;
        }

        return true;
    }

    /// <summary>
    /// 책임:
    /// 생성된 복합 프리팹에 현재 방 배치가 저장한 슬롯별 자세 재정의를 기능 연결 전에 적용한다.
    /// </summary>
    private bool TryApplyCompositePoseOverrides(
        string roomName,
        RoomObjectPlacementData objectPlacement,
        GameObject instance)
    {
        IReadOnlyList<RoomObjectChildPoseOverrideData> overrides =
            objectPlacement.childPoseOverrides;
        if (overrides == null || overrides.Count == 0)
            return true;

        RoomCompositePoseAuthoring composite =
            instance.GetComponentInChildren<RoomCompositePoseAuthoring>(true);
        if (composite == null)
        {
            Debug.LogError(
                $"Room '{roomName}' object '{objectPlacement.placementId}' has child pose overrides " +
                "but its prefab has no RoomCompositePoseAuthoring component.",
                this);
            return false;
        }

        if (composite.TryApplyPoseOverrides(overrides, out string failureReason))
            return true;

        Debug.LogError(
            $"Room '{roomName}' object '{objectPlacement.placementId}' could not apply child pose overrides: " +
            failureReason,
            this);
        return false;
    }

    /// <summary>
    /// 책임:
    /// - 지연 스폰 포인트가 만든 실제 몬스터를 기존 던전 오브젝트 상태 Id에 인계한다.
    /// - 복도 이탈 시 살아 있는 몬스터와 처치된 몬스터의 보존 판정이 기존 즉시 스폰 방식과 같게 유지되도록 한다.
    /// </summary>
    private void HandleGeneratedMonsterSpawned(
        int roomPlacementId,
        string placementId,
        GameObject spawnPoint,
        GameObject spawnedMonster)
    {
        string stateId = CreateRuntimeStateId(roomPlacementId, placementId);
        if (spawnedMonster == null)
        {
            generatedRoomObjectsByStateId[stateId] = null;
            if (spawnPoint != null)
            {
                spawnPoint.SetActive(false);
                Destroy(spawnPoint);
            }
            return;
        }

        generatedMonsterUnitsByStateId[stateId] = Mob.ResolveOrCreateLockTrackingUnit(spawnedMonster);
        spawnedMonster.name = $"RoomObject_{roomPlacementId}_{placementId}";
        spawnedMonster.transform.SetParent(ResolveGeneratedObjectRoot(), true);
        generatedRoomObjectsByStateId[stateId] = spawnedMonster;
        ReplaceTrackedGeneratedObject(generatedRoomObjects, spawnPoint, spawnedMonster);
        if (generatedRoomObjectsByPlacement.TryGetValue(
                roomPlacementId,
                out List<GameObject> roomObjects))
        {
            ReplaceTrackedGeneratedObject(roomObjects, spawnPoint, spawnedMonster);
        }

        if (spawnPoint != null)
            Destroy(spawnPoint);
    }

    /// <summary>
    /// 책임:
    /// - 생성 오브젝트 추적 목록에서 스폰 포인트를 실제 몬스터로 원자적으로 교체한다.
    /// </summary>
    private static void ReplaceTrackedGeneratedObject(
        List<GameObject> trackedObjects,
        GameObject previous,
        GameObject replacement)
    {
        if (trackedObjects == null || replacement == null)
            return;

        int index = trackedObjects.IndexOf(previous);
        if (index >= 0)
            trackedObjects[index] = replacement;
        else if (!trackedObjects.Contains(replacement))
            trackedObjects.Add(replacement);
    }

    private static bool IsPrefabCompatibleWithKind(GameObject prefab, RoomObjectKind kind)
    {
        if (prefab == null)
            return false;

        return kind switch
        {
            RoomObjectKind.Prop => true,
            RoomObjectKind.Monster => prefab.GetComponentInChildren<Enemy>(true) != null,
            RoomObjectKind.Chest => prefab.GetComponentInChildren<TreasureChest>(true) != null,
            RoomObjectKind.Portal => prefab.GetComponentInChildren<ScenePortal>(true) != null,
            _ => false
        };
    }

    /// <summary>
    /// 책임:
    /// - 공통 역할 Monster의 StageMonsterSetSO와 스테이지 고정 Monster의 Enemy 프리팹을 모두 검증한다.
    /// - 다른 오브젝트 종류는 기존 프리팹 컴포넌트 계약을 그대로 검증한다.
    /// </summary>
    private static bool IsPlacementSourceCompatible(RoomObjectPlacementData placement)
    {
        if (ChestPossible.TryGet(placement, out ChestPossible candidate))
            return candidate.ChestPrefab != null;

        if (placement.kind == RoomObjectKind.Monster)
        {
            return placement.monsterStageSet != null ||
                   IsPrefabCompatibleWithKind(placement.prefab, RoomObjectKind.Monster);
        }

        return IsPrefabCompatibleWithKind(placement.prefab, placement.kind);
    }
}
