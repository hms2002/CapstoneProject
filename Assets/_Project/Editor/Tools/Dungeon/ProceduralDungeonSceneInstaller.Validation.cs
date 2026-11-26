using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static partial class ProceduralDungeonSceneInstaller
{
    private static void VerifyInstalledPipeline(
        DungeonGenerator generator,
        DungeonRoomBuilder builder)
    {
        if (!builder.HasCompleteTilemapSet)
            throw new InvalidOperationException("DungeonRoomBuilder fixed Tilemap set is incomplete.");

        if (!generator.Generate())
        {
            string reason = generator.LastLayout != null
                ? generator.LastLayout.FailureReason
                : "No layout result.";
            throw new InvalidOperationException($"Installed generator verification failed: {reason}");
        }

        DungeonLayoutResult layout = generator.LastLayout;
        int expectedConnectionCount = layout.UsesGraphFirstLayout
            ? generator.RoomCount - 1 + layout.CycleConnectionCount
            : generator.RoomCount - 1;
        if (layout.Rooms.Count != generator.RoomCount ||
            layout.Connections.Count != expectedConnectionCount)
        {
            throw new InvalidOperationException(
                $"Unexpected layout size. Rooms={layout.Rooms.Count}/{generator.RoomCount}, " +
                $"Connections={layout.Connections.Count}/{expectedConnectionCount}");
        }

        VerifyRoomSizeDiversity(generator.RoomLibrary, layout);
        VerifySingleSocketBossPlacement(layout);
        if (generator.LayoutPolicy != null)
        {
            VerifyGraphFirstPolicyAcrossSeeds(
                generator.RoomLibrary,
                generator.LayoutPolicy,
                generator.RoomCount,
                generator.MaxPlacementAttemptsPerRoom,
                generator.MinimumCorridorLength,
                generator.CorridorLengthPerRoomCell,
                generator.CorridorLengthVariation);
        }
        else
        {
            VerifySingleSocketBossAcrossSeeds(
                generator.RoomLibrary,
                generator.MinimumCorridorLength,
                generator.CorridorLengthPerRoomCell,
                generator.CorridorLengthVariation);
        }
        VerifyAdaptiveStraightCorridors(layout, builder, generator);
        VerifySocketWallAndColliderState(layout, builder);
        VerifyGeneratedRoomObjects(layout, builder);
        VerifyGeneratedRoomEncounters(layout, builder);

        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            for (int j = i + 1; j < layout.Rooms.Count; j++)
            {
                if (layout.Rooms[i].WorldBounds.Overlaps(layout.Rooms[j].WorldBounds))
                    throw new InvalidOperationException($"Room overlap detected: {i} and {j}");
            }
        }

        if (builder.FloorTilemap.GetUsedTilesCount() == 0)
            throw new InvalidOperationException("Generated Floor Tilemap is empty.");

        int expectedDoorCount = layout.Connections.Count * 2;
        if (builder.GeneratedDoors.Count != expectedDoorCount)
        {
            throw new InvalidOperationException(
                $"Unexpected generated door count. Doors={builder.GeneratedDoors.Count}, " +
                $"Expected={expectedDoorCount}, Connections={layout.Connections.Count}");
        }

        for (int i = 0; i < builder.GeneratedDoors.Count; i++)
        {
            DoorObject door = builder.GeneratedDoors[i];
            if (door == null || door.doorType != DoorObject.DoorType.Normal || door.isPermanent)
                throw new InvalidOperationException($"Generated door {i} has invalid runtime configuration.");

            if (builder.OpenConnectedDoorsInitially && !door.IsOpen)
                throw new InvalidOperationException($"Generated door {i} should start open in the prototype scene.");

            int connectionIndex = i / 2;
            bool firstEndpoint = i % 2 == 0;
            DungeonSocketConnection connection = layout.Connections[connectionIndex];
            Vector3 expectedDoorPosition = GetConnectionEndpointCenter(
                layout,
                connection,
                builder.FloorTilemap,
                firstEndpoint);
            if ((door.transform.position - expectedDoorPosition).sqrMagnitude > 0.0001f)
            {
                throw new InvalidOperationException(
                    $"Generated door {i} is not centered on its connection socket endpoint. " +
                    $"Expected={expectedDoorPosition}, Actual={door.transform.position}");
            }
        }
    }

    private static void VerifyRoomSizeDiversity(
        RoomThemeLibrarySO library,
        DungeonLayoutResult layout)
    {
        HashSet<Vector2Int> librarySizes = new();
        IReadOnlyList<RoomTemplateSO> templates = library.Rooms;
        for (int i = 0; i < templates.Count; i++)
        {
            RoomTemplateSO template = templates[i];
            if (template != null)
                librarySizes.Add(template.LayoutData.localBounds.size);
        }

        if (librarySizes.Count < 5)
        {
            throw new InvalidOperationException(
                $"Prototype library requires five distinct room sizes. Actual={librarySizes.Count}");
        }

        HashSet<Vector2Int> generatedCombatSizes = new();
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            DungeonRoomPlacement placement = layout.Rooms[i];
            if (placement.Template.LayoutData.roomType == RoomType.Combat)
                generatedCombatSizes.Add(placement.WorldBounds.size);
        }

        if (generatedCombatSizes.Count < 2)
        {
            throw new InvalidOperationException(
                "The fixed prototype seed must visibly include at least two Combat room sizes.");
        }

        Debug.Log(
            $"Room size diversity verification passed. " +
            $"LibrarySizes={librarySizes.Count}, GeneratedCombatSizes={generatedCombatSizes.Count}");
    }

    private static void VerifyGeneratedRoomEncounters(
        DungeonLayoutResult layout,
        DungeonRoomBuilder builder)
    {
        HashSet<int> monsterRoomIds = new();
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            List<RoomObjectPlacementData> placements =
                roomPlacement.Template.BuildData.objectPlacements;
            if (!ContainsMonsterPlacement(placements))
                continue;

            monsterRoomIds.Add(roomPlacement.PlacementId);
            if (!builder.TryGetGeneratedRoomEncounter(
                    roomPlacement.PlacementId,
                    out MonsterSpawnRoomGroup roomGroup,
                    out MonsterRoomArea2D roomArea))
            {
                throw new InvalidOperationException(
                    $"Monster room {roomPlacement.PlacementId} is missing its generated encounter.");
            }

            PolygonCollider2D areaCollider = roomArea.GetComponent<PolygonCollider2D>();
            RoomEncounterEntryTrigger2D entryTrigger =
                roomGroup.GetComponentInChildren<RoomEncounterEntryTrigger2D>();
            PolygonCollider2D entryCollider = entryTrigger != null
                ? entryTrigger.GetComponent<PolygonCollider2D>()
                : null;
            if (areaCollider == null || !areaCollider.isTrigger ||
                areaCollider.points.Length != 4 ||
                roomArea.AreaCollider != areaCollider ||
                entryTrigger == null ||
                entryTrigger.TargetRoomGroup != roomGroup ||
                entryCollider == null ||
                !entryCollider.isTrigger ||
                entryCollider == areaCollider ||
                entryCollider.points.Length != 4)
            {
                throw new InvalidOperationException(
                    $"Monster room {roomPlacement.PlacementId} has an invalid encounter area or entry trigger.");
            }

            Vector3 expectedEntryMin = builder.FloorTilemap.CellToWorld(new Vector3Int(
                roomPlacement.WorldBounds.xMin + 1,
                roomPlacement.WorldBounds.yMin + 1,
                0));
            Vector3 expectedEntryMax = builder.FloorTilemap.CellToWorld(new Vector3Int(
                roomPlacement.WorldBounds.xMax - 1,
                roomPlacement.WorldBounds.yMax - 1,
                0));
            Vector3 actualEntryMin = entryCollider.transform.TransformPoint(entryCollider.points[0]);
            Vector3 actualEntryMax = entryCollider.transform.TransformPoint(entryCollider.points[2]);
            if ((actualEntryMin - expectedEntryMin).sqrMagnitude > 0.0001f ||
                (actualEntryMax - expectedEntryMax).sqrMagnitude > 0.0001f)
            {
                throw new InvalidOperationException(
                    $"Monster room {roomPlacement.PlacementId} entry trigger must be inset one cell " +
                    "from the full monster containment area.");
            }
        }

        if (builder.GeneratedRoomEncounterGroups.Count != monsterRoomIds.Count)
        {
            throw new InvalidOperationException(
                $"Unexpected room encounter count. Expected={monsterRoomIds.Count}, " +
                $"Actual={builder.GeneratedRoomEncounterGroups.Count}");
        }

        int expectedLockCount = 0;
        for (int connectionIndex = 0; connectionIndex < layout.Connections.Count; connectionIndex++)
        {
            DungeonSocketConnection connection = layout.Connections[connectionIndex];
            VerifyGeneratedEndpointDoorLock(
                builder,
                monsterRoomIds,
                connection.FirstRoomPlacementId,
                FindPlacement(layout, connection.FirstRoomPlacementId)
                    .Template.LayoutData.sockets[connection.FirstSocketIndex].direction,
                builder.GeneratedDoors[connectionIndex * 2],
                ref expectedLockCount);
            VerifyGeneratedEndpointDoorLock(
                builder,
                monsterRoomIds,
                connection.SecondRoomPlacementId,
                FindPlacement(layout, connection.SecondRoomPlacementId)
                    .Template.LayoutData.sockets[connection.SecondSocketIndex].direction,
                builder.GeneratedDoors[connectionIndex * 2 + 1],
                ref expectedLockCount);
        }

        if (builder.GeneratedRoomDoorLocks.Count != expectedLockCount)
        {
            throw new InvalidOperationException(
                $"Unexpected room door Kill Lock count. Expected={expectedLockCount}, " +
                $"Actual={builder.GeneratedRoomDoorLocks.Count}");
        }

        Debug.Log(
            $"Room encounter verification passed. " +
            $"MonsterRooms={monsterRoomIds.Count}, DoorKillLocks={expectedLockCount}");
    }

    private static void VerifyGeneratedEndpointDoorLock(
        DungeonRoomBuilder builder,
        HashSet<int> monsterRoomIds,
        int roomPlacementId,
        RoomSocketDirection socketDirection,
        DoorObject endpointDoor,
        ref int lockIndex)
    {
        if (!monsterRoomIds.Contains(roomPlacementId))
            return;

        if (lockIndex >= builder.GeneratedRoomDoorLocks.Count)
            throw new InvalidOperationException("Generated room door Kill Lock list is shorter than expected.");

        RoomDoorMonsterKillLock doorLock = builder.GeneratedRoomDoorLocks[lockIndex++];
        if (!builder.TryGetGeneratedRoomEncounter(
                roomPlacementId,
                out MonsterSpawnRoomGroup expectedGroup,
                out _))
        {
            throw new InvalidOperationException(
                $"Monster room {roomPlacementId} is missing while verifying its endpoint door.");
        }

        if (doorLock == null ||
            doorLock.TargetDoor != endpointDoor ||
            doorLock.TargetRoomGroup != expectedGroup ||
            doorLock.RoomInwardDirection != -DirectionToVector(socketDirection) ||
            doorLock.GetComponentInParent<MonsterSpawnRoomGroup>() != expectedGroup)
        {
            throw new InvalidOperationException(
                $"Monster room {roomPlacementId} endpoint door has an invalid Kill Lock binding.");
        }
    }

    private static bool ContainsMonsterPlacement(
        IReadOnlyList<RoomObjectPlacementData> placements)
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

    private static void VerifyAdaptiveStraightCorridors(
        DungeonLayoutResult layout,
        DungeonRoomBuilder builder,
        DungeonGenerator generator)
    {
        var generatedLengths = new HashSet<int>();
        HashSet<TileBase> generatedFloorTiles = new();
        HashSet<TileBase> generatedWallTiles = new();
        int maximumConfiguredWallVariantCount = 0;
        int shortestLength = int.MaxValue;
        int longestLength = 0;

        for (int connectionIndex = 0; connectionIndex < layout.Connections.Count; connectionIndex++)
        {
            DungeonSocketConnection connection = layout.Connections[connectionIndex];
            DungeonRoomPlacement firstPlacement =
                FindPlacement(layout, connection.FirstRoomPlacementId);
            DungeonRoomPlacement secondPlacement =
                FindPlacement(layout, connection.SecondRoomPlacementId);
            RoomSocketData firstSocket =
                firstPlacement.Template.LayoutData.sockets[connection.FirstSocketIndex];
            RoomSocketData secondSocket =
                secondPlacement.Template.LayoutData.sockets[connection.SecondSocketIndex];
            Vector2Int firstCell = firstPlacement.Origin + firstSocket.localCell;
            Vector2Int secondCell = secondPlacement.Origin + secondSocket.localCell;
            Vector2Int direction = DirectionToVector(firstSocket.direction);
            Vector2Int tangent = RoomSocketGeometry.GetTangent(firstSocket.direction);
            int width = RoomSocketGeometry.ResolveWidth(firstSocket);
            bool horizontal = firstSocket.direction == RoomSocketDirection.Left ||
                firstSocket.direction == RoomSocketDirection.Right;
            IReadOnlyList<TileBase> configuredWallVariants = horizontal
                ? builder.HorizontalCorridorWallVariants
                : builder.VerticalCorridorWallVariants;
            maximumConfiguredWallVariantCount = Mathf.Max(
                maximumConfiguredWallVariantCount,
                configuredWallVariants?.Count ?? 0);
            int firstDepth = horizontal
                ? firstPlacement.WorldBounds.width
                : firstPlacement.WorldBounds.height;
            int secondDepth = horizontal
                ? secondPlacement.WorldBounds.width
                : secondPlacement.WorldBounds.height;
            int preferredLength = generator.MinimumCorridorLength + Mathf.CeilToInt(
                (firstDepth + secondDepth) * generator.CorridorLengthPerRoomCell);
            int maximumPreferredLength = preferredLength + generator.CorridorLengthVariation;
            int actualLength = connection.CorridorLength;
            bool invalidLength = layout.UsesGraphFirstLayout
                ? actualLength < generator.MinimumCorridorLength
                : actualLength < generator.MinimumCorridorLength ||
                  actualLength > maximumPreferredLength;
            if (invalidLength)
            {
                throw new InvalidOperationException(
                    $"Adaptive corridor length is outside its allowed range at connection {connectionIndex}. " +
                    $"Expected={(layout.UsesGraphFirstLayout ? $">={generator.MinimumCorridorLength}" : $"{generator.MinimumCorridorLength}..{maximumPreferredLength}")}, " +
                    $"Preferred={preferredLength}..{maximumPreferredLength}, " +
                    $"Actual={actualLength}");
            }

            generatedLengths.Add(actualLength);
            shortestLength = Mathf.Min(shortestLength, actualLength);
            longestLength = Mathf.Max(longestLength, actualLength);

            Vector2Int expectedSecondCell =
                firstCell + direction * (actualLength + 1);
            if (secondCell != expectedSecondCell)
            {
                throw new InvalidOperationException(
                    $"Corridor {connectionIndex} socket distance is invalid. " +
                    $"Expected={expectedSecondCell}, Actual={secondCell}");
            }

            for (int step = 1; step <= actualLength; step++)
            {
                Vector2Int corridorStart = firstCell + direction * step;
                for (int cellIndex = 0; cellIndex < width; cellIndex++)
                {
                    Vector2Int floorCell = corridorStart + tangent * cellIndex;
                    if (!builder.FloorTilemap.HasTile(new Vector3Int(floorCell.x, floorCell.y, 0)))
                    {
                        throw new InvalidOperationException(
                            $"Corridor {connectionIndex} is missing Floor at {floorCell}.");
                    }

                    generatedFloorTiles.Add(builder.FloorTilemap.GetTile(
                        new Vector3Int(floorCell.x, floorCell.y, 0)));
                }

                Vector2Int firstWallCell = corridorStart - tangent;
                Vector2Int secondWallCell = corridorStart + tangent * width;
                if (!builder.WallTilemap.HasTile(
                        new Vector3Int(firstWallCell.x, firstWallCell.y, 0)) ||
                    !builder.WallTilemap.HasTile(
                        new Vector3Int(secondWallCell.x, secondWallCell.y, 0)))
                {
                    throw new InvalidOperationException(
                        $"Corridor {connectionIndex} is missing a side Wall at step {step}.");
                }

                generatedWallTiles.Add(builder.WallTilemap.GetTile(
                    new Vector3Int(firstWallCell.x, firstWallCell.y, 0)));
                generatedWallTiles.Add(builder.WallTilemap.GetTile(
                    new Vector3Int(secondWallCell.x, secondWallCell.y, 0)));
            }

            for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
            {
                if (connection.CorridorBounds.Overlaps(layout.Rooms[roomIndex].WorldBounds))
                {
                    throw new InvalidOperationException(
                        $"Corridor {connectionIndex} overlaps room {roomIndex}.");
                }
            }

            for (int previousIndex = 0; previousIndex < connectionIndex; previousIndex++)
            {
                if (connection.CorridorBounds.Overlaps(
                        layout.Connections[previousIndex].CorridorBounds))
                {
                    throw new InvalidOperationException(
                        $"Corridor overlap detected: {previousIndex} and {connectionIndex}");
                }
            }
        }

        if (layout.Connections.Count > 1 && generatedLengths.Count < 2)
        {
            throw new InvalidOperationException(
                "The fixed prototype seed did not produce varied corridor lengths.");
        }


        if (builder.CorridorFloorVariants.Count > 1 && generatedFloorTiles.Count < 2)
        {
            throw new InvalidOperationException(
                "The configured corridor Floor palette did not produce visible variation.");
        }

        if (maximumConfiguredWallVariantCount > 1 && generatedWallTiles.Count < 2)
        {
            throw new InvalidOperationException(
                "The configured corridor Wall palette did not produce visible variation.");
        }

        Debug.Log(
            $"Adaptive straight corridor verification passed. " +
            $"Count={layout.Connections.Count}, LengthRange={shortestLength}..{longestLength}, " +
            $"Width={RoomSocketGeometry.RequiredWidth}, " +
            $"FloorTiles={generatedFloorTiles.Count}, WallTiles={generatedWallTiles.Count}");
    }

    private static void VerifyGeneratedRoomObjects(
        DungeonLayoutResult layout,
        DungeonRoomBuilder builder)
    {
        int generatedIndex = 0;
        int monsterCount = 0;
        int chestCount = 0;
        int killLockChestCount = 0;
        int portalCount = 0;
        int sacrificeRewardAlcoveCount = 0;
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement roomPlacement = layout.Rooms[roomIndex];
            List<RoomObjectPlacementData> placements =
                roomPlacement.Template.BuildData.objectPlacements;
            if (placements == null)
                continue;

            Dictionary<string, GameObject> roomInstancesByPlacementId =
                new(StringComparer.Ordinal);
            for (int objectIndex = 0; objectIndex < placements.Count; objectIndex++)
            {
                if (generatedIndex >= builder.GeneratedRoomObjects.Count)
                    throw new InvalidOperationException("Generated room object list is shorter than room data.");

                RoomObjectPlacementData placement = placements[objectIndex];
                GameObject instance = builder.GeneratedRoomObjects[generatedIndex++];
                if (instance == null)
                    throw new InvalidOperationException("Generated room object contains a null entry.");

                if (!roomInstancesByPlacementId.TryAdd(placement.placementId, instance))
                {
                    throw new InvalidOperationException(
                        $"Duplicate room object placement id: {placement.placementId}");
                }

                string expectedName =
                    $"RoomObject_{roomPlacement.PlacementId}_{placement.placementId}";
                if (instance.name != expectedName)
                {
                    throw new InvalidOperationException(
                        $"Unexpected generated room object name. Expected={expectedName}, Actual={instance.name}");
                }

                Vector2Int worldCell = roomPlacement.Origin + placement.localCell;
                Vector3 expectedPosition = builder.FloorTilemap.GetCellCenterWorld(
                    new Vector3Int(worldCell.x, worldCell.y, 0));
                GridLayout grid = builder.FloorTilemap.layoutGrid;
                Vector3 localOffset = new(placement.localOffset.x, placement.localOffset.y, 0f);
                expectedPosition += grid != null
                    ? grid.transform.TransformVector(localOffset)
                    : localOffset;
                if ((instance.transform.position - expectedPosition).sqrMagnitude > 0.0001f)
                {
                    throw new InvalidOperationException(
                        $"Generated room object '{expectedName}' is not at its authored cell position. " +
                        $"Expected={expectedPosition}, Actual={instance.transform.position}");
                }

                switch (placement.kind)
                {
                    case RoomObjectKind.Prop:
                        if (instance.GetComponentInChildren<StatueShortcut>(true) != null)
                        {
                            VerifySacrificeRewardAlcove(instance, expectedName);
                            sacrificeRewardAlcoveCount++;
                        }
                        break;
                    case RoomObjectKind.Monster:
                        MonsterSpawnContainer spawnPoint =
                            instance.GetComponent<MonsterSpawnContainer>();
                        if (spawnPoint == null ||
                            !spawnPoint.TryResolveMonsterPrefab(0, out GameObject resolvedPrefab) ||
                            resolvedPrefab == null)
                        {
                            throw new InvalidOperationException(
                                $"{expectedName} is missing a resolvable deferred monster spawn source.");
                        }

                        if (placement.monsterStageSet != null &&
                            spawnPoint.StageMonsterSet != placement.monsterStageSet)
                        {
                            throw new InvalidOperationException(
                                $"{expectedName} lost its authored role StageMonsterSetSO.");
                        }
                        monsterCount++;
                        break;
                    case RoomObjectKind.Chest:
                        TreasureChest chest = instance.GetComponentInChildren<TreasureChest>(true);
                        if (chest == null)
                            throw new InvalidOperationException($"{expectedName} is missing TreasureChest.");
                        chestCount++;
                        break;
                    case RoomObjectKind.Portal:
                        if (instance.GetComponentInChildren<ScenePortal>(true) == null)
                            throw new InvalidOperationException($"{expectedName} is missing ScenePortal.");
                        portalCount++;
                        break;
                }
            }

            Dictionary<ChestMonsterKillLock, int> expectedLockCounts = new();
            for (int objectIndex = 0; objectIndex < placements.Count; objectIndex++)
            {
                RoomObjectPlacementData placement = placements[objectIndex];
                if (placement.kind != RoomObjectKind.Monster ||
                    string.IsNullOrWhiteSpace(placement.linkedChestLockPlacementId))
                {
                    continue;
                }

                if (!roomInstancesByPlacementId.TryGetValue(
                        placement.linkedChestLockPlacementId,
                        out GameObject chestInstance))
                {
                    throw new InvalidOperationException(
                        $"Monster '{placement.placementId}' references missing chest " +
                        $"'{placement.linkedChestLockPlacementId}'.");
                }

                ChestMonsterKillLock chestLock =
                    chestInstance.GetComponentInChildren<ChestMonsterKillLock>(true);
                if (chestLock == null)
                {
                    throw new InvalidOperationException(
                        $"Linked chest '{placement.linkedChestLockPlacementId}' is missing ChestMonsterKillLock.");
                }

                expectedLockCounts.TryGetValue(chestLock, out int expectedCount);
                expectedLockCounts[chestLock] = expectedCount + 1;
            }

            foreach (KeyValuePair<ChestMonsterKillLock, int> pair in expectedLockCounts)
            {
                ChestMonsterKillLock chestLock = pair.Key;
                int expectedCount = pair.Value;
                if (Application.isPlaying &&
                    (chestLock.IsUnlocked || chestLock.RemainingAliveCount != expectedCount))
                {
                    throw new InvalidOperationException(
                        $"Room {roomPlacement.PlacementId} Kill Lock registration is invalid. " +
                        $"LinkedMonsters={expectedCount}, Remaining={chestLock.RemainingAliveCount}, " +
                        $"Unlocked={chestLock.IsUnlocked}");
                }

                killLockChestCount++;
            }
        }

        if (generatedIndex != builder.GeneratedRoomObjects.Count)
        {
            throw new InvalidOperationException(
                $"Unexpected generated room object count. Data={generatedIndex}, " +
                $"Instances={builder.GeneratedRoomObjects.Count}");
        }

        if (monsterCount <= 0 ||
            chestCount <= 0 ||
            killLockChestCount <= 0 ||
            portalCount <= 0 ||
            sacrificeRewardAlcoveCount <= 0)
        {
            throw new InvalidOperationException(
                $"Prototype requires all object kinds. Monsters={monsterCount}, " +
                $"Chests={chestCount}, KillLockChests={killLockChestCount}, " +
                $"Portals={portalCount}, SacrificeRewardAlcoves={sacrificeRewardAlcoveCount}");
        }

        Debug.Log(
            $"Room object verification passed. Total={generatedIndex}, " +
            $"Monsters={monsterCount}, Chests={chestCount}, " +
            $"KillLockChests={killLockChestCount}, Portals={portalCount}, " +
            $"SacrificeRewardAlcoves={sacrificeRewardAlcoveCount}");
    }

    private static void VerifySacrificeRewardAlcove(GameObject root, string context)
    {
        StatueShortcut[] statues = root.GetComponentsInChildren<StatueShortcut>(true);
        DoorObject[] doors = root.GetComponentsInChildren<DoorObject>(true);
        TreasureChest[] chests = root.GetComponentsInChildren<TreasureChest>(true);
        if (statues.Length != 1 || doors.Length != 1 || chests.Length != 1)
        {
            throw new InvalidOperationException(
                $"Sacrifice reward alcove '{context}' must contain one statue, door, and chest. " +
                $"Statues={statues.Length}, Doors={doors.Length}, Chests={chests.Length}");
        }

        StatueShortcut statue = statues[0];
        DoorObject door = doors[0];
        if (statue.TargetDoor != door)
        {
            throw new InvalidOperationException(
                $"Sacrifice reward alcove '{context}' statue is not linked to its internal door.");
        }

        if (door.doorType != DoorObject.DoorType.Locked || door.isPermanent)
        {
            throw new InvalidOperationException(
                $"Sacrifice reward alcove '{context}' door must be Locked and non-permanent.");
        }

        RoomCompositePoseAuthoring composite =
            root.GetComponent<RoomCompositePoseAuthoring>();
        string slotFailureReason = string.Empty;
        if (composite == null || !composite.TryValidateSlots(out slotFailureReason))
        {
            throw new InvalidOperationException(
                $"Sacrifice reward alcove '{context}' has an invalid composite pose contract: " +
                (composite == null ? "component is missing." : slotFailureReason));
        }

        ValidateSacrificeRewardPoseSlot<StatueShortcut>(
            composite,
            "OfferingStatue",
            context);
        ValidateSacrificeRewardPoseSlot<DoorObject>(
            composite,
            "RewardDoor",
            context);
        ValidateSacrificeRewardPoseSlot<TreasureChest>(
            composite,
            "TreasureChest",
            context);

        SerializedObject serializedStatue = new(statue);
        SerializedProperty costType = serializedStatue.FindProperty("costType");
        SerializedProperty costAmount = serializedStatue.FindProperty("costAmount");
        if (costType == null ||
            costAmount == null ||
            costType.enumValueIndex != (int)StatueShortcut.CostType.MagicStone ||
            costAmount.intValue != 5)
        {
            throw new InvalidOperationException(
                $"Sacrifice reward alcove '{context}' must cost five Magic Stones.");
        }
    }

    /// <summary>
    /// 책임:
    /// 제물 보상 복합 슬롯이 기대한 기능 오브젝트의 루트 Transform을 가리키는지 검증한다.
    /// </summary>
    private static void ValidateSacrificeRewardPoseSlot<TComponent>(
        RoomCompositePoseAuthoring composite,
        string slotId,
        string context)
        where TComponent : Component
    {
        if (!composite.TryGetSlot(slotId, out RoomCompositePoseSlotData slot) ||
            slot.Target == null ||
            slot.Target.GetComponentInChildren<TComponent>(true) == null)
        {
            throw new InvalidOperationException(
                $"Sacrifice reward alcove '{context}' pose slot '{slotId}' is invalid.");
        }
    }

    private static void VerifySocketWallAndColliderState(
        DungeonLayoutResult layout,
        DungeonRoomBuilder builder)
    {
        Tilemap wallTilemap = builder.WallTilemap;
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer < 0 || wallTilemap.gameObject.layer != wallLayer)
            throw new InvalidOperationException("Generated Wall Tilemap is not on the Wall layer.");

        TilemapCollider2D tilemapCollider = wallTilemap.GetComponent<TilemapCollider2D>();
        CompositeCollider2D compositeCollider = wallTilemap.GetComponent<CompositeCollider2D>();
        Rigidbody2D rigidbody = wallTilemap.GetComponent<Rigidbody2D>();
        if (tilemapCollider == null ||
            compositeCollider == null ||
            rigidbody == null ||
            rigidbody.bodyType != RigidbodyType2D.Static ||
            tilemapCollider.compositeOperation != Collider2D.CompositeOperation.Merge)
        {
            throw new InvalidOperationException(
                "Generated Wall requires a merged TilemapCollider2D, CompositeCollider2D, and static Rigidbody2D.");
        }

        tilemapCollider.ProcessTilemapChanges();
        Physics2D.SyncTransforms();

        int connectedSocketCount = 0;
        int sealedSocketCount = 0;
        int authoredClosedSocketCount = 0;
        int connectedSocketCellCount = 0;
        int sealedSocketCellCount = 0;
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement placement = layout.Rooms[roomIndex];
            List<RoomSocketData> sockets = placement.Template.LayoutData.sockets;
            if (sockets == null)
                continue;

            for (int socketIndex = 0; socketIndex < sockets.Count; socketIndex++)
            {
                RoomSocketData socket = sockets[socketIndex];
                int width = RoomSocketGeometry.ResolveWidth(socket);
                if (width != RoomSocketGeometry.RequiredWidth)
                {
                    throw new InvalidOperationException(
                        $"Room sample socket has unsupported width: " +
                        $"room={placement.Template.name}, socket={socketIndex}, width={width}");
                }

                authoredClosedSocketCount++;
                bool connected = IsConnectedSocket(layout, placement.PlacementId, socketIndex);
                if (connected)
                    connectedSocketCount++;
                else
                    sealedSocketCount++;

                for (int cellIndex = 0; cellIndex < width; cellIndex++)
                {
                    Vector2Int localCell = RoomSocketGeometry.GetLocalCell(socket, cellIndex);
                    bool hasAuthoredFloor = HasTileAtLocalCell(
                        placement.Template.BuildData.floorTiles,
                        localCell);
                    bool hasAuthoredWall = HasTileAtLocalCell(
                        placement.Template.BuildData.wallTiles,
                        localCell);
                    if (!hasAuthoredFloor || !hasAuthoredWall)
                    {
                        throw new InvalidOperationException(
                            $"Room sample socket cell is not authored closed with Floor and Wall: " +
                            $"room={placement.Template.name}, socket={socketIndex}, cell={localCell}");
                    }

                    Vector2Int worldCell = placement.Origin + localCell;
                    Vector3Int tileCell = new(worldCell.x, worldCell.y, 0);
                    bool hasWallTile = wallTilemap.HasTile(tileCell);
                    Vector3 socketCellCenter = wallTilemap.GetCellCenterWorld(tileCell);
                    bool hasBlocker = HasGeneratedSocketBlockerAt(
                        builder,
                        socketCellCenter,
                        wallLayer);

                    if (connected)
                    {
                        connectedSocketCellCount++;
                        if (hasWallTile || hasBlocker)
                        {
                            throw new InvalidOperationException(
                                $"Connected 2-cell socket was not fully opened: " +
                                $"room={placement.PlacementId}, socket={socketIndex}, cell={worldCell}");
                        }

                        continue;
                    }

                    sealedSocketCellCount++;
                    if (!hasWallTile || !hasBlocker)
                    {
                        throw new InvalidOperationException(
                            $"Unused 2-cell socket is not fully sealed: " +
                            $"room={placement.PlacementId}, socket={socketIndex}, cell={worldCell}");
                    }
                }
            }
        }

        int expectedConnectedCellCount = connectedSocketCount * RoomSocketGeometry.RequiredWidth;
        int expectedSealedCellCount = sealedSocketCount * RoomSocketGeometry.RequiredWidth;
        if (connectedSocketCellCount != expectedConnectedCellCount ||
            sealedSocketCellCount != expectedSealedCellCount)
        {
            throw new InvalidOperationException(
                $"Unexpected 2-cell socket coverage. ConnectedCells={connectedSocketCellCount}/" +
                $"{expectedConnectedCellCount}, SealedCells={sealedSocketCellCount}/{expectedSealedCellCount}");
        }

        if (connectedSocketCount != layout.Connections.Count * 2 || sealedSocketCount <= 0)
        {
            throw new InvalidOperationException(
                $"Unexpected socket closure totals. ConnectedEndpoints={connectedSocketCount}, " +
                $"SealedEndpoints={sealedSocketCount}");
        }

        if (authoredClosedSocketCount != connectedSocketCount + sealedSocketCount)
        {
            throw new InvalidOperationException(
                $"Unexpected authored socket total. AuthoredClosed={authoredClosedSocketCount}, " +
                $"RuntimeTotal={connectedSocketCount + sealedSocketCount}");
        }

        if (builder.GeneratedSocketBlockers.Count != sealedSocketCount)
        {
            throw new InvalidOperationException(
                $"Unexpected generated socket blocker count. " +
                $"Blockers={builder.GeneratedSocketBlockers.Count}, SealedEndpoints={sealedSocketCount}");
        }

        Debug.Log(
            $"Socket wall verification passed. " +
            $"SocketWidth={RoomSocketGeometry.RequiredWidth}, " +
            $"AuthoredClosed={authoredClosedSocketCount}, " +
            $"ConnectedEndpoints={connectedSocketCount}, SealedEndpoints={sealedSocketCount}, " +
            $"ConnectedCells={connectedSocketCellCount}, SealedCells={sealedSocketCellCount}, " +
            $"Blockers={builder.GeneratedSocketBlockers.Count}");
    }

    private static Vector3 GetConnectionEndpointCenter(
        DungeonLayoutResult layout,
        DungeonSocketConnection connection,
        Tilemap floorTilemap,
        bool firstEndpoint)
    {
        DungeonRoomPlacement firstPlacement = FindPlacement(
            layout,
            connection.FirstRoomPlacementId);
        DungeonRoomPlacement secondPlacement = FindPlacement(
            layout,
            connection.SecondRoomPlacementId);
        RoomSocketData firstSocket = firstPlacement.Template.LayoutData.sockets[connection.FirstSocketIndex];
        RoomSocketData secondSocket = secondPlacement.Template.LayoutData.sockets[connection.SecondSocketIndex];
        return firstEndpoint
            ? GetSocketCenter(firstPlacement, firstSocket, floorTilemap)
            : GetSocketCenter(secondPlacement, secondSocket, floorTilemap);
    }

    private static DungeonRoomPlacement FindPlacement(
        DungeonLayoutResult layout,
        int placementId)
    {
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            if (layout.Rooms[i].PlacementId == placementId)
                return layout.Rooms[i];
        }

        throw new InvalidOperationException($"Missing room placement: {placementId}");
    }

    private static Vector3 GetSocketCenter(
        DungeonRoomPlacement placement,
        RoomSocketData socket,
        Tilemap tilemap)
    {
        int width = RoomSocketGeometry.ResolveWidth(socket);
        Vector2Int firstCell = placement.Origin + RoomSocketGeometry.GetLocalCell(socket, 0);
        Vector2Int lastCell = placement.Origin + RoomSocketGeometry.GetLocalCell(socket, width - 1);
        Vector3 firstCenter = tilemap.GetCellCenterWorld(new Vector3Int(firstCell.x, firstCell.y, 0));
        Vector3 lastCenter = tilemap.GetCellCenterWorld(new Vector3Int(lastCell.x, lastCell.y, 0));
        return Vector3.Lerp(firstCenter, lastCenter, 0.5f);
    }

    private static bool HasTileAtLocalCell(List<RoomTileData> tiles, Vector2Int localCell)
    {
        if (tiles == null)
            return false;

        for (int i = 0; i < tiles.Count; i++)
        {
            RoomTileData tile = tiles[i];
            if (tile.localCell == localCell && tile.tile != null)
                return true;
        }

        return false;
    }

    private static bool HasGeneratedSocketBlockerAt(
        DungeonRoomBuilder builder,
        Vector3 worldPosition,
        int requiredLayer)
    {
        for (int i = 0; i < builder.GeneratedSocketBlockers.Count; i++)
        {
            BoxCollider2D blocker = builder.GeneratedSocketBlockers[i];
            if (blocker == null ||
                !blocker.enabled ||
                blocker.isTrigger ||
                blocker.gameObject.layer != requiredLayer)
            {
                continue;
            }

            if (blocker.OverlapPoint(worldPosition))
                return true;
        }

        return false;
    }

    private static bool IsConnectedSocket(
        DungeonLayoutResult layout,
        int roomPlacementId,
        int socketIndex)
    {
        for (int i = 0; i < layout.Connections.Count; i++)
        {
            DungeonSocketConnection connection = layout.Connections[i];
            if ((connection.FirstRoomPlacementId == roomPlacementId &&
                 connection.FirstSocketIndex == socketIndex) ||
                (connection.SecondRoomPlacementId == roomPlacementId &&
                 connection.SecondSocketIndex == socketIndex))
            {
                return true;
            }
        }

        return false;
    }

    private static void VerifySingleSocketBossPlacement(DungeonLayoutResult layout)
    {
        DungeonRoomPlacement bossPlacement = layout.Rooms[layout.Rooms.Count - 1];
        RoomLayoutData bossLayout = bossPlacement.Template.LayoutData;
        if (bossLayout.roomType != RoomType.Boss ||
            bossLayout.sockets == null ||
            bossLayout.sockets.Count != 1)
        {
            throw new InvalidOperationException(
                "The final prototype Boss room must be a connected single-socket terminal room.");
        }

        bool bossSocketConsumed = false;
        for (int i = 0; i < layout.Connections.Count; i++)
        {
            DungeonSocketConnection connection = layout.Connections[i];
            if ((connection.FirstRoomPlacementId == bossPlacement.PlacementId &&
                 connection.FirstSocketIndex == 0) ||
                (connection.SecondRoomPlacementId == bossPlacement.PlacementId &&
                 connection.SecondSocketIndex == 0))
            {
                bossSocketConsumed = true;
                break;
            }
        }

        if (!bossSocketConsumed)
            throw new InvalidOperationException("The single Boss socket was not consumed by a connection.");
    }

    private static void VerifySingleSocketBossAcrossSeeds(
        RoomThemeLibrarySO library,
        int minimumCorridorLength = PrototypeMinimumCorridorLength,
        float corridorLengthPerRoomCell = PrototypeCorridorLengthPerRoomCell,
        int corridorLengthVariation = PrototypeCorridorLengthVariation)
    {
        DungeonLayoutAssembler assembler = new();
        for (int seed = 0; seed < SingleSocketSeedSweepCount; seed++)
        {
            DungeonLayoutResult result = assembler.Assemble(
                library,
                seed,
                6,
                includeBossRoom: true,
                maxPlacementAttemptsPerRoom: 512,
                minimumCorridorLength,
                corridorLengthPerRoomCell,
                corridorLengthVariation);

            if (!result.IsComplete || result.Rooms.Count != 6 || result.Connections.Count != 5)
            {
                throw new InvalidOperationException(
                    $"Single-socket Boss seed sweep failed at Seed={seed}: {result.FailureReason}");
            }

            VerifySingleSocketBossPlacement(result);
        }

        Debug.Log(
            $"Single-socket Boss layout verification passed for {SingleSocketSeedSweepCount} seeds.");
    }

    /// <summary>
    /// 책임:
    /// - 탐색 정책이 여러 Seed에서도 방 수, 보스 거리, 분기, 순환, 필수 방 역할과 단일 Boss 소켓 계약을 지키는지 검증한다.
    /// </summary>
    private static void VerifyGraphFirstPolicyAcrossSeeds(
        RoomThemeLibrarySO library,
        DungeonLayoutPolicySO policy,
        int roomCount,
        int maxPlacementAttemptsPerRoom,
        int minimumCorridorLength,
        float corridorLengthPerRoomCell,
        int corridorLengthVariation)
    {
        int shortestCorridorLength = int.MaxValue;
        int longestCorridorLength = 0;
        int relaxedLayoutCount = 0;
        string longestCorridorContext = string.Empty;
        for (int seed = 0; seed < GraphPolicySeedSweepCount; seed++)
        {
            DungeonLayoutResult result = new DungeonGraphLayoutAssembler().Assemble(
                library,
                policy,
                seed,
                roomCount,
                maxPlacementAttemptsPerRoom,
                minimumCorridorLength,
                corridorLengthPerRoomCell,
                corridorLengthVariation);
            int expectedConnections = roomCount - 1 + result.CycleConnectionCount;
            if (!result.IsComplete ||
                !result.UsesGraphFirstLayout ||
                result.Rooms.Count != roomCount ||
                result.Connections.Count != expectedConnections ||
                result.BossGraphDistance < policy.MinimumBossGraphDistance ||
                result.BossGraphDistance > policy.MaximumBossGraphDistance ||
                result.MeaningfulBranchCount < policy.MinimumMeaningfulBranches ||
                result.MeaningfulBranchCount > policy.MaximumMeaningfulBranches ||
                result.CycleConnectionCount < policy.MinimumCycleConnections ||
                result.CycleConnectionCount > policy.MaximumCycleConnections ||
                CountRoomType(result, RoomType.Treasure) != policy.TreasureRoomCount ||
                CountRoomType(result, RoomType.Event) != policy.EventRoomCount ||
                CountRoomType(result, RoomType.Shop) != policy.ShopRoomCount ||
                CountRoomType(result, RoomType.Combat) < policy.MinimumCombatRoomCount)
            {
                throw new InvalidOperationException(
                    $"Graph-first policy seed sweep failed at Seed={seed}: {result.FailureReason} " +
                    $"Rooms={result.Rooms.Count}, Connections={result.Connections.Count}, " +
                    $"BossDistance={result.BossGraphDistance}, Branches={result.MeaningfulBranchCount}, " +
                    $"Cycles={result.CycleConnectionCount}.");
            }

            VerifySingleSocketBossPlacement(result);
            if (result.UsedCorridorLengthRelaxation)
                relaxedLayoutCount++;
            for (int connectionIndex = 0;
                 connectionIndex < result.Connections.Count;
                 connectionIndex++)
            {
                int corridorLength = result.Connections[connectionIndex].CorridorLength;
                shortestCorridorLength = Mathf.Min(shortestCorridorLength, corridorLength);
                if (corridorLength > longestCorridorLength)
                {
                    longestCorridorLength = corridorLength;
                    DungeonSocketConnection connection = result.Connections[connectionIndex];
                    DungeonRoomPlacement first = FindPlacement(
                        result,
                        connection.FirstRoomPlacementId);
                    DungeonRoomPlacement second = FindPlacement(
                        result,
                        connection.SecondRoomPlacementId);
                    longestCorridorContext =
                        $"Seed={seed}, Connection={connectionIndex}, " +
                        $"First={first.Template.LayoutData.roomId}{first.WorldBounds}, " +
                        $"Second={second.Template.LayoutData.roomId}{second.WorldBounds}";
                }
            }
        }

        Debug.Log(
            $"Graph-first policy verification passed for {GraphPolicySeedSweepCount} seeds. " +
            $"Rooms={roomCount}, BossDistance={policy.MinimumBossGraphDistance}..{policy.MaximumBossGraphDistance}, " +
            $"Branches={policy.MinimumMeaningfulBranches}..{policy.MaximumMeaningfulBranches}, " +
            $"Cycles={policy.MinimumCycleConnections}..{policy.MaximumCycleConnections}, " +
            $"CorridorLength={shortestCorridorLength}..{longestCorridorLength}, " +
            $"RelaxedLayouts={relaxedLayoutCount}/{GraphPolicySeedSweepCount}, " +
            $"Longest=({longestCorridorContext}).");
    }

    private static int CountRoomType(DungeonLayoutResult layout, RoomType roomType)
    {
        int count = 0;
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            if (layout.Rooms[roomIndex].Template.LayoutData.roomType == roomType)
                count++;
        }

        return count;
    }
}
