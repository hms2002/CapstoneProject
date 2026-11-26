using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static partial class ProceduralDungeonSceneInstaller
{
    private static BossThemeTilePalette LoadThemeTilePalette(
        BossThemeInstallSpec spec)
    {
        Scene previousActiveScene = SceneManager.GetActiveScene();
        Scene sourceScene = EditorSceneManager.OpenScene(spec.SourceScenePath, OpenSceneMode.Additive);
        try
        {
            Tilemap floorTilemap = FindPopulatedTilemap(sourceScene, "Ground");
            Tilemap wallTilemap = FindPopulatedTilemap(sourceScene, "Wall");
            Dictionary<TileBase, int> floorCounts = CountTiles(floorTilemap, false);
            Dictionary<TileBase, int> wallCounts = CountTiles(wallTilemap, true);
            if (wallCounts.Count == 0)
                wallCounts = CountTiles(wallTilemap, false);

            List<TileBase> floorVariants = RankTileCounts(floorCounts, 8);
            List<TileBase> generalWallVariants = RankTileCounts(wallCounts, 8);
            TileBase floorTile = floorVariants.Count > 0 ? floorVariants[0] : null;
            TileBase wallTile = generalWallVariants.Count > 0 ? generalWallVariants[0] : null;
            if (floorTile == null || wallTile == null)
            {
                throw new InvalidOperationException(
                    $"Theme source scene must contain populated Ground and Wall Tilemaps: {spec.SourceScenePath}");
            }

            BuildWallTopologyPalettes(
                wallTilemap,
                out Dictionary<int, List<TileBase>> wallVariantsByNeighborMask,
                out Dictionary<int, List<TileBase>> wallVariantsByCardinalMask,
                out List<TileBase> horizontalWallVariants,
                out List<TileBase> verticalWallVariants);
            EnsurePaletteFallback(horizontalWallVariants, generalWallVariants, wallTile);
            EnsurePaletteFallback(verticalWallVariants, generalWallVariants, wallTile);

            Debug.Log(
                $"Resolved {spec.ThemeId} theme tile palette. " +
                $"Floor={AssetDatabase.GetAssetPath(floorTile)}, " +
                $"Wall={AssetDatabase.GetAssetPath(wallTile)}, " +
                $"FloorVariants={floorVariants.Count}, " +
                $"WallVariants={generalWallVariants.Count}, " +
                $"WallMasks={wallVariantsByNeighborMask.Count}");
            return new BossThemeTilePalette(
                floorTile,
                wallTile,
                floorVariants,
                generalWallVariants,
                horizontalWallVariants,
                verticalWallVariants,
                wallVariantsByNeighborMask,
                wallVariantsByCardinalMask);
        }
        finally
        {
            EditorSceneManager.CloseScene(sourceScene, true);
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                SceneManager.SetActiveScene(previousActiveScene);
        }
    }

    private static Tilemap FindPopulatedTilemap(Scene scene, string objectName)
    {
        Tilemap fallback = null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
        {
            Tilemap[] tilemaps = roots[rootIndex].GetComponentsInChildren<Tilemap>(true);
            for (int tilemapIndex = 0; tilemapIndex < tilemaps.Length; tilemapIndex++)
            {
                Tilemap candidate = tilemaps[tilemapIndex];
                if (!string.Equals(candidate.name, objectName, StringComparison.Ordinal))
                    continue;

                fallback ??= candidate;
                if (candidate.GetUsedTilesCount() > 0)
                    return candidate;
            }
        }

        return fallback;
    }

    private static Dictionary<TileBase, int> CountTiles(
        Tilemap tilemap,
        bool requireWallCollider)
    {
        Dictionary<TileBase, int> counts = new();
        if (tilemap == null)
            return counts;

        foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
        {
            TileBase tile = tilemap.GetTile(cell);
            if (tile == null || (requireWallCollider && !CanUseAsGeneratedWall(tile)))
                continue;

            counts.TryGetValue(tile, out int count);
            counts[tile] = count + 1;
        }

        return counts;
    }

    private static bool CanUseAsGeneratedWall(TileBase tile)
    {
        if (tile == null)
            return false;

        Tile concreteTile = tile as Tile;
        return concreteTile == null || concreteTile.colliderType != Tile.ColliderType.None;
    }

    private static List<TileBase> RankTileCounts(
        IReadOnlyDictionary<TileBase, int> counts,
        int maximumCount)
    {
        List<KeyValuePair<TileBase, int>> ranked = new(counts);
        ranked.Sort((left, right) =>
        {
            int countComparison = right.Value.CompareTo(left.Value);
            if (countComparison != 0)
                return countComparison;

            return string.CompareOrdinal(
                AssetDatabase.GetAssetPath(left.Key),
                AssetDatabase.GetAssetPath(right.Key));
        });

        int resultCount = Mathf.Min(maximumCount, ranked.Count);
        List<TileBase> result = new(resultCount);
        for (int i = 0; i < resultCount; i++)
            result.Add(ranked[i].Key);
        return result;
    }

    private static void BuildWallTopologyPalettes(
        Tilemap wallTilemap,
        out Dictionary<int, List<TileBase>> variantsByNeighborMask,
        out Dictionary<int, List<TileBase>> variantsByCardinalMask,
        out List<TileBase> horizontalVariants,
        out List<TileBase> verticalVariants)
    {
        Dictionary<int, Dictionary<TileBase, int>> neighborCounts = new();
        Dictionary<int, Dictionary<TileBase, int>> cardinalCounts = new();
        Dictionary<TileBase, int> horizontalCounts = new();
        Dictionary<TileBase, int> verticalCounts = new();
        if (wallTilemap != null)
        {
            foreach (Vector3Int cell in wallTilemap.cellBounds.allPositionsWithin)
            {
                TileBase tile = wallTilemap.GetTile(cell);
                if (!CanUseAsGeneratedWall(tile))
                    continue;

                int neighborMask = CalculateTilemapNeighborMask(wallTilemap, cell);
                int cardinalMask = neighborMask & 0x0F;
                IncrementNestedTileCount(neighborCounts, neighborMask, tile);
                IncrementNestedTileCount(cardinalCounts, cardinalMask, tile);
                if ((cardinalMask & 0x0A) == 0x0A)
                    IncrementTileCount(horizontalCounts, tile);
                if ((cardinalMask & 0x05) == 0x05)
                    IncrementTileCount(verticalCounts, tile);
            }
        }

        variantsByNeighborMask = RankNestedTileCounts(neighborCounts, 4);
        variantsByCardinalMask = RankNestedTileCounts(cardinalCounts, 4);
        horizontalVariants = RankTileCounts(horizontalCounts, 6);
        verticalVariants = RankTileCounts(verticalCounts, 6);
    }

    private static int CalculateTilemapNeighborMask(Tilemap tilemap, Vector3Int cell)
    {
        Vector3Int[] offsets =
        {
            Vector3Int.up,
            Vector3Int.right,
            Vector3Int.down,
            Vector3Int.left,
            Vector3Int.up + Vector3Int.right,
            Vector3Int.down + Vector3Int.right,
            Vector3Int.down + Vector3Int.left,
            Vector3Int.up + Vector3Int.left
        };

        int mask = 0;
        for (int i = 0; i < offsets.Length; i++)
        {
            if (tilemap.HasTile(cell + offsets[i]))
                mask |= 1 << i;
        }
        return mask;
    }

    private static void IncrementNestedTileCount(
        Dictionary<int, Dictionary<TileBase, int>> countsByMask,
        int mask,
        TileBase tile)
    {
        if (!countsByMask.TryGetValue(mask, out Dictionary<TileBase, int> tileCounts))
        {
            tileCounts = new Dictionary<TileBase, int>();
            countsByMask.Add(mask, tileCounts);
        }

        IncrementTileCount(tileCounts, tile);
    }

    private static void IncrementTileCount(
        Dictionary<TileBase, int> counts,
        TileBase tile)
    {
        counts.TryGetValue(tile, out int count);
        counts[tile] = count + 1;
    }

    private static Dictionary<int, List<TileBase>> RankNestedTileCounts(
        IReadOnlyDictionary<int, Dictionary<TileBase, int>> countsByMask,
        int maximumCountPerMask)
    {
        Dictionary<int, List<TileBase>> result = new();
        foreach (KeyValuePair<int, Dictionary<TileBase, int>> pair in countsByMask)
            result.Add(pair.Key, RankTileCounts(pair.Value, maximumCountPerMask));
        return result;
    }

    private static void EnsurePaletteFallback(
        List<TileBase> target,
        IReadOnlyList<TileBase> generalCandidates,
        TileBase primary)
    {
        if (target.Count > 0)
            return;

        for (int i = 0; i < generalCandidates.Count; i++)
        {
            TileBase tile = generalCandidates[i];
            if (tile != null && !target.Contains(tile))
                target.Add(tile);
        }

        if (target.Count == 0 && primary != null)
            target.Add(primary);
    }

    private static StageMonsterSetSO LoadRequiredStageMonsterSet(string fileName)
    {
        string assetPath = $"{MonsterSpawnSetFolder}/{fileName}";
        StageMonsterSetSO monsterSet =
            AssetDatabase.LoadAssetAtPath<StageMonsterSetSO>(assetPath);
        if (monsterSet == null)
            throw new InvalidOperationException($"Missing stage monster set: {assetPath}");

        return monsterSet;
    }

    /// <summary>
    /// 책임:
    /// - 설치기와 마이그레이션이 Warrior, Mage, Tank enum 순서와 동일한 공용 진행도 세트를 사용하게 한다.
    /// </summary>
    private static StageMonsterSetSO[] LoadRoleStageMonsterSets()
    {
        return new[]
        {
            LoadRequiredStageMonsterSet("CommonMeleeStageMonsterSet.asset"),
            LoadRequiredStageMonsterSet("CommonRangedStageMonsterSet.asset"),
            LoadRequiredStageMonsterSet("CommonTankStageMonsterSet.asset")
        };
    }

    /// <summary>
    /// 책임:
    /// - 설치 사양의 테마 몬스터 경로를 검증된 Enemy 프리팹 목록으로 해석해 해당 룸 라이브러리에 저장한다.
    /// </summary>
    private static void ApplyStageMonsterCatalog(
        RoomThemeLibrarySO library,
        BossThemeInstallSpec spec)
    {
        if (library == null)
            throw new ArgumentNullException(nameof(library));

        var stageMonsterPrefabs = new List<GameObject>();
        IReadOnlyList<string> prefabPaths = spec.MonsterPrefabPaths;
        if (prefabPaths != null)
        {
            for (int prefabIndex = 0; prefabIndex < prefabPaths.Count; prefabIndex++)
            {
                stageMonsterPrefabs.Add(
                    LoadRequiredObjectPrefab(
                        prefabPaths[prefabIndex],
                        RoomObjectKind.Monster));
            }
        }

        library.EditorSetStageMonsterPrefabs(stageMonsterPrefabs);
        EditorUtility.SetDirty(library);
    }

    private static RoomThemeLibrarySO CreateOrUpdateBossThemeLibrary(
        BossThemeInstallSpec spec,
        BossThemeTilePalette tilePalette,
        GameObject chestPrefab,
        GameObject killLockChestPrefab,
        GameObject portalPrefab,
        GameObject sacrificeRewardAlcovePrefab)
    {
        TileBase floorTile = tilePalette.PrimaryFloor;
        TileBase wallTile = tilePalette.PrimaryWall;
        StageMonsterSetSO[] roleStageSets = LoadRoleStageMonsterSets();

        Vector2Int startSize = new(12, 8);
        Vector2Int compactCombatSize = new(10, 8);
        Vector2Int wideCombatSize = new(18, 8);
        Vector2Int tallCombatSize = new(10, 14);
        Vector2Int largeNieunSize = new(56, 56);
        Vector2Int largeGiyeokSize = new(60, 52);
        Vector2Int rewardSize = new(18, 12);
        Vector2Int bossSize = new(18, 12);

        RoomTemplateSO startRoom = CreateOrUpdateRoom(
            $"{spec.RoomFolder}/{spec.ThemeId}_Start.asset",
            $"{spec.ThemeId}_Start",
            RoomType.Start,
            startSize,
            CreateFourWaySockets(startSize),
            floorTile,
            wallTile,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "StartChest",
                    RoomObjectKind.Chest,
                    chestPrefab,
                    GetRoomCenterCell(startSize))
            },
            0);
        RoomTemplateSO compactCombatRoom = CreateThemeCombatRoom(
            spec,
            "Combat_Compact",
            compactCombatSize,
            floorTile,
            wallTile,
            roleStageSets,
            killLockChestPrefab,
            new Vector2Int(3, 3),
            new Vector2Int(6, 4));
        RoomTemplateSO wideCombatRoom = CreateThemeCombatRoom(
            spec,
            "Combat_Wide",
            wideCombatSize,
            floorTile,
            wallTile,
            roleStageSets,
            killLockChestPrefab,
            new Vector2Int(4, 3),
            new Vector2Int(8, 5),
            new Vector2Int(12, 3),
            new Vector2Int(15, 5));
        RoomTemplateSO tallCombatRoom = CreateThemeCombatRoom(
            spec,
            "Combat_Tall",
            tallCombatSize,
            floorTile,
            wallTile,
            roleStageSets,
            killLockChestPrefab,
            new Vector2Int(3, 3),
            new Vector2Int(6, 5),
            new Vector2Int(3, 9),
            new Vector2Int(6, 11));
        RoomTemplateSO largeNieunRoom = CreateOrUpdateLargeCornerCombatRoom(
            spec,
            "Combat_Large_Nieun",
            largeNieunSize,
            LargeCornerRoomShape.Nieun,
            floorTile,
            wallTile,
            roleStageSets,
            killLockChestPrefab,
            new Vector2Int(8, 46),
            new Vector2Int(13, 36),
            new Vector2Int(7, 25),
            new Vector2Int(13, 13),
            new Vector2Int(24, 8),
            new Vector2Int(34, 13),
            new Vector2Int(44, 7),
            new Vector2Int(51, 13));
        RoomTemplateSO largeGiyeokRoom = CreateOrUpdateLargeCornerCombatRoom(
            spec,
            "Combat_Large_Giyeok",
            largeGiyeokSize,
            LargeCornerRoomShape.Giyeok,
            floorTile,
            wallTile,
            roleStageSets,
            killLockChestPrefab,
            new Vector2Int(8, 42),
            new Vector2Int(20, 47),
            new Vector2Int(32, 40),
            new Vector2Int(44, 46),
            new Vector2Int(50, 35),
            new Vector2Int(46, 25),
            new Vector2Int(53, 15),
            new Vector2Int(47, 7));
        RoomTemplateSO rewardRoom = CreateOrUpdateSacrificeRewardRoom(
            $"{spec.RoomFolder}/{spec.ThemeId}_Treasure_Sacrifice.asset",
            $"{spec.ThemeId}_Treasure_Sacrifice",
            rewardSize,
            floorTile,
            wallTile,
            sacrificeRewardAlcovePrefab);
        RoomTemplateSO bossRoom = CreateOrUpdateRoom(
            $"{spec.RoomFolder}/{spec.ThemeId}_Boss.asset",
            $"{spec.ThemeId}_Boss",
            RoomType.Boss,
            bossSize,
            CreateSingleSocket(bossSize, RoomSocketDirection.Left),
            floorTile,
            wallTile,
            new List<RoomObjectPlacementData>
            {
                CreateObjectPlacement(
                    "ExitPortal",
                    RoomObjectKind.Portal,
                    portalPrefab,
                    GetRoomCenterCell(bossSize))
            },
            1);

        RoomTemplateSO[] themedRooms =
        {
            startRoom,
            compactCombatRoom,
            wideCombatRoom,
            tallCombatRoom,
            largeNieunRoom,
            largeGiyeokRoom,
            rewardRoom,
            bossRoom
        };
        for (int roomIndex = 0; roomIndex < themedRooms.Length; roomIndex++)
        {
            ApplyThemeTilePalette(
                themedRooms[roomIndex],
                tilePalette,
                spec.PreferredSeed ^ unchecked(roomIndex * 486187739));
        }

        RoomThemeLibrarySO library = CreateOrUpdateLibrary(
            spec.LibraryPath,
            $"Procedural{spec.ThemeId}",
            startRoom,
            compactCombatRoom,
            wideCombatRoom,
            tallCombatRoom,
            largeNieunRoom,
            largeGiyeokRoom,
            rewardRoom,
            bossRoom);
        ApplyStageMonsterCatalog(library, spec);
        VerifyBossThemeLibrarySamples(library);
        VerifyBossThemeTilePalette(library, tilePalette);
        return library;
    }

    private static void ApplyThemeTilePalette(
        RoomTemplateSO template,
        BossThemeTilePalette palette,
        int seedSalt)
    {
        if (template == null)
            throw new ArgumentNullException(nameof(template));

        RoomBuildData buildData = template.BuildData;
        List<RoomTileData> floorTiles = buildData.floorTiles ?? new List<RoomTileData>();
        for (int i = 0; i < floorTiles.Count; i++)
        {
            RoomTileData tileData = floorTiles[i];
            tileData.tile = ResolvePaletteVariant(
                palette.FloorVariants,
                palette.PrimaryFloor,
                tileData.localCell,
                seedSalt);
            floorTiles[i] = tileData;
        }

        List<RoomTileData> wallTiles = buildData.wallTiles ?? new List<RoomTileData>();
        HashSet<Vector2Int> wallCells = new();
        for (int i = 0; i < wallTiles.Count; i++)
            wallCells.Add(wallTiles[i].localCell);

        for (int i = 0; i < wallTiles.Count; i++)
        {
            RoomTileData tileData = wallTiles[i];
            int neighborMask = CalculateRoomNeighborMask(wallCells, tileData.localCell);
            tileData.tile = ResolveWallPaletteVariant(
                palette,
                neighborMask,
                tileData.localCell,
                seedSalt ^ 0x5A17C9E3);
            wallTiles[i] = tileData;
        }

        buildData.floorTiles = floorTiles;
        buildData.wallTiles = wallTiles;
        template.EditorSetData(template.LayoutData, buildData);
        EditorUtility.SetDirty(template);
    }

    private static int CalculateRoomNeighborMask(
        HashSet<Vector2Int> occupiedCells,
        Vector2Int cell)
    {
        Vector2Int[] offsets =
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.up + Vector2Int.right,
            Vector2Int.down + Vector2Int.right,
            Vector2Int.down + Vector2Int.left,
            Vector2Int.up + Vector2Int.left
        };

        int mask = 0;
        for (int i = 0; i < offsets.Length; i++)
        {
            if (occupiedCells.Contains(cell + offsets[i]))
                mask |= 1 << i;
        }
        return mask;
    }

    private static TileBase ResolveWallPaletteVariant(
        BossThemeTilePalette palette,
        int neighborMask,
        Vector2Int cell,
        int seedSalt)
    {
        if (palette.WallVariantsByNeighborMask.TryGetValue(
                neighborMask,
                out List<TileBase> exactVariants) &&
            exactVariants.Count > 0)
        {
            return ResolvePaletteVariant(
                exactVariants,
                palette.PrimaryWall,
                cell,
                seedSalt);
        }

        int cardinalMask = neighborMask & 0x0F;
        if (palette.WallVariantsByCardinalMask.TryGetValue(
                cardinalMask,
                out List<TileBase> cardinalVariants) &&
            cardinalVariants.Count > 0)
        {
            return ResolvePaletteVariant(
                cardinalVariants,
                palette.PrimaryWall,
                cell,
                seedSalt);
        }

        bool isHorizontal = (cardinalMask & 0x0A) == 0x0A;
        bool isVertical = (cardinalMask & 0x05) == 0x05;
        IReadOnlyList<TileBase> directionalVariants = isHorizontal && !isVertical
            ? palette.HorizontalWallVariants
            : isVertical && !isHorizontal
                ? palette.VerticalWallVariants
                : palette.GeneralWallVariants;
        return ResolvePaletteVariant(
            directionalVariants,
            palette.PrimaryWall,
            cell,
            seedSalt);
    }

    private static TileBase ResolvePaletteVariant(
        IReadOnlyList<TileBase> variants,
        TileBase fallback,
        Vector2Int cell,
        int seedSalt)
    {
        if (variants == null || variants.Count == 0)
            return fallback;

        int index = ResolveStableVariantIndex(cell, seedSalt, variants.Count);
        TileBase selected = variants[index];
        return selected != null ? selected : fallback;
    }

    private static int ResolveStableVariantIndex(
        Vector2Int cell,
        int seedSalt,
        int variantCount)
    {
        unchecked
        {
            uint hash = (uint)(cell.x * 73856093);
            hash ^= (uint)(cell.y * 19349663);
            hash ^= (uint)(seedSalt * 83492791);
            hash ^= hash >> 16;
            return (int)(hash % (uint)variantCount);
        }
    }

    private static void VerifyBossThemeTilePalette(
        RoomThemeLibrarySO library,
        BossThemeTilePalette palette)
    {
        HashSet<TileBase> usedFloorTiles = new();
        HashSet<TileBase> usedWallTiles = new();
        for (int roomIndex = 0; roomIndex < library.Rooms.Count; roomIndex++)
        {
            RoomTemplateSO room = library.Rooms[roomIndex];
            if (room == null)
                continue;

            AddUsedTiles(room.BuildData.floorTiles, usedFloorTiles);
            AddUsedTiles(room.BuildData.wallTiles, usedWallTiles);
        }

        int requiredFloorCount = Mathf.Min(2, palette.FloorVariants.Count);
        int requiredWallCount = Mathf.Min(2, palette.GeneralWallVariants.Count);
        if (usedFloorTiles.Count < requiredFloorCount ||
            usedWallTiles.Count < requiredWallCount)
        {
            throw new InvalidOperationException(
                $"Theme room palette bake did not preserve tile variation. " +
                $"Floor={usedFloorTiles.Count}/{requiredFloorCount}, " +
                $"Wall={usedWallTiles.Count}/{requiredWallCount}");
        }

        Debug.Log(
            $"Verified theme room tile palette. " +
            $"UsedFloorTiles={usedFloorTiles.Count}, UsedWallTiles={usedWallTiles.Count}");
    }

    private static void AddUsedTiles(
        IReadOnlyList<RoomTileData> tileData,
        HashSet<TileBase> destination)
    {
        if (tileData == null)
            return;

        for (int i = 0; i < tileData.Count; i++)
        {
            if (tileData[i].tile != null)
                destination.Add(tileData[i].tile);
        }
    }

    private static RoomTemplateSO CreateThemeCombatRoom(
        BossThemeInstallSpec spec,
        string roomSuffix,
        Vector2Int roomSize,
        TileBase floorTile,
        TileBase wallTile,
        IReadOnlyList<StageMonsterSetSO> roleStageSets,
        GameObject killLockChestPrefab,
        params Vector2Int[] monsterCells)
    {
        string roomId = $"{spec.ThemeId}_{roomSuffix}";
        RoomTemplateSO room = CreateOrUpdateRoom(
            $"{spec.RoomFolder}/{roomId}.asset",
            roomId,
            RoomType.Combat,
            roomSize,
            CreateFourWaySockets(roomSize),
            floorTile,
            wallTile,
            CreateCombatPlacements(
                roomSuffix,
                roleStageSets,
                monsterCells,
                killLockChestPrefab,
                GetKillLockChestCell(roomSize)),
            0,
            new RoomCombatMetadata
            {
                sizeTag = RoomCombatSizeTag.Normal,
                killLockRewardTag = RoomKillLockRewardTag.Present
            });
        return room;
    }

    private static RoomTemplateSO CreateOrUpdateLargeCornerCombatRoom(
        BossThemeInstallSpec spec,
        string roomSuffix,
        Vector2Int roomSize,
        LargeCornerRoomShape shape,
        TileBase floorTile,
        TileBase wallTile,
        IReadOnlyList<StageMonsterSetSO> roleStageSets,
        GameObject killLockChestPrefab,
        params Vector2Int[] monsterCells)
    {
        if (roomSize.x < 50 || roomSize.y < 50)
        {
            throw new InvalidOperationException(
                $"Large corner room must reserve at least 50x50 cells. Size={roomSize}");
        }

        string roomId = $"{spec.ThemeId}_{roomSuffix}";
        string assetPath = $"{spec.RoomFolder}/{roomId}.asset";
        RoomTemplateSO template = AssetDatabase.LoadAssetAtPath<RoomTemplateSO>(assetPath);
        if (template == null)
        {
            template = ScriptableObject.CreateInstance<RoomTemplateSO>();
            AssetDatabase.CreateAsset(template, assetPath);
        }

        List<RoomSocketData> sockets = CreateLargeCornerRoomSockets(roomSize, shape);
        CreateLargeCornerRoomTiles(
            roomSize,
            shape,
            floorTile,
            wallTile,
            out List<RoomTileData> floorTiles,
            out List<RoomTileData> wallTiles);
        for (int socketIndex = 0; socketIndex < sockets.Count; socketIndex++)
        {
            RoomSocketData socket = sockets[socketIndex];
            int width = RoomSocketGeometry.ResolveWidth(socket);
            for (int cellIndex = 0; cellIndex < width; cellIndex++)
            {
                Vector2Int socketCell = RoomSocketGeometry.GetLocalCell(socket, cellIndex);
                EnsureTileAtCell(floorTiles, socketCell, floorTile);
                EnsureTileAtCell(wallTiles, socketCell, wallTile);
            }
        }

        Vector2Int chestCell = shape == LargeCornerRoomShape.Nieun
            ? new Vector2Int(13, 8)
            : new Vector2Int(roomSize.x - 9, roomSize.y - 9);
        RoomLayoutData layout = new()
        {
            roomId = roomId,
            roomType = RoomType.Combat,
            size = roomSize,
            localBounds = new RectInt(Vector2Int.zero, roomSize),
            sockets = sockets,
            difficultyTier = 1,
            selectionWeight = 0.5f,
            combatMetadata = new RoomCombatMetadata
            {
                sizeTag = RoomCombatSizeTag.Large,
                killLockRewardTag = RoomKillLockRewardTag.Present
            }
        };
        RoomBuildData build = new()
        {
            floorTiles = floorTiles,
            wallTiles = wallTiles,
            objectPlacements = CreateCombatPlacements(
                roomSuffix,
                roleStageSets,
                monsterCells,
                killLockChestPrefab,
                chestCell)
        };
        template.EditorSetData(layout, build);
        template.name = roomId;
        EditorUtility.SetDirty(template);
        return template;
    }

    private static List<RoomObjectPlacementData> CreateCombatPlacements(
        string roomSuffix,
        IReadOnlyList<StageMonsterSetSO> roleStageSets,
        IReadOnlyList<Vector2Int> monsterCells,
        GameObject killLockChestPrefab,
        Vector2Int chestCell)
    {
        if (roleStageSets == null || roleStageSets.Count != 3)
            throw new InvalidOperationException("Theme Combat rooms require Warrior, Mage and Tank stage sets.");
        if (monsterCells == null || monsterCells.Count < 2)
            throw new InvalidOperationException("Theme Combat rooms require at least two monsters.");

        List<RoomObjectPlacementData> placements = new(monsterCells.Count + 1);
        for (int i = 0; i < monsterCells.Count; i++)
        {
            RoomMonsterSpawnRole role = (RoomMonsterSpawnRole)(i % roleStageSets.Count);
            RoomObjectPlacementData placement = CreateObjectPlacement(
                $"{roomSuffix}Monster_{i + 1}",
                RoomObjectKind.Monster,
                null,
                monsterCells[i],
                linkedChestLockPlacementId: "KillLockChest");
            placement.monsterSpawnRole = role;
            placement.monsterStageSet = roleStageSets[(int)role];
            placements.Add(placement);
        }

        placements.Add(CreateObjectPlacement(
            "KillLockChest",
            RoomObjectKind.Chest,
            killLockChestPrefab,
            chestCell));
        return placements;
    }

    private static List<RoomSocketData> CreateLargeCornerRoomSockets(
        Vector2Int roomSize,
        LargeCornerRoomShape shape)
    {
        int width = RoomSocketGeometry.RequiredWidth;
        return shape switch
        {
            LargeCornerRoomShape.Nieun => new List<RoomSocketData>
            {
                new() { socketId = "Up", localCell = new Vector2Int(8, roomSize.y - 1), direction = RoomSocketDirection.Up, width = width },
                new() { socketId = "Right", localCell = new Vector2Int(roomSize.x - 1, 8), direction = RoomSocketDirection.Right, width = width },
                new() { socketId = "Down", localCell = new Vector2Int(34, 0), direction = RoomSocketDirection.Down, width = width },
                new() { socketId = "Left", localCell = new Vector2Int(0, 36), direction = RoomSocketDirection.Left, width = width }
            },
            LargeCornerRoomShape.Giyeok => new List<RoomSocketData>
            {
                new() { socketId = "Up", localCell = new Vector2Int(22, roomSize.y - 1), direction = RoomSocketDirection.Up, width = width },
                new() { socketId = "Right", localCell = new Vector2Int(roomSize.x - 1, 24), direction = RoomSocketDirection.Right, width = width },
                new() { socketId = "Down", localCell = new Vector2Int(roomSize.x - 10, 0), direction = RoomSocketDirection.Down, width = width },
                new() { socketId = "Left", localCell = new Vector2Int(0, roomSize.y - 10), direction = RoomSocketDirection.Left, width = width }
            },
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)
        };
    }

    private static void CreateLargeCornerRoomTiles(
        Vector2Int roomSize,
        LargeCornerRoomShape shape,
        TileBase floorTile,
        TileBase wallTile,
        out List<RoomTileData> floorTiles,
        out List<RoomTileData> wallTiles)
    {
        int legThickness = 18;
        HashSet<Vector2Int> footprint = new();
        for (int y = 0; y < roomSize.y; y++)
        {
            for (int x = 0; x < roomSize.x; x++)
            {
                bool included = shape switch
                {
                    LargeCornerRoomShape.Nieun => x < legThickness || y < legThickness,
                    LargeCornerRoomShape.Giyeok =>
                        x >= roomSize.x - legThickness || y >= roomSize.y - legThickness,
                    _ => false
                };
                if (included)
                    footprint.Add(new Vector2Int(x, y));
            }
        }

        floorTiles = new List<RoomTileData>();
        wallTiles = new List<RoomTileData>();
        Vector2Int[] neighbors =
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left
        };
        for (int y = 0; y < roomSize.y; y++)
        {
            for (int x = 0; x < roomSize.x; x++)
            {
                Vector2Int cell = new(x, y);
                if (!footprint.Contains(cell))
                    continue;

                bool isBoundary = false;
                for (int neighborIndex = 0; neighborIndex < neighbors.Length; neighborIndex++)
                {
                    if (footprint.Contains(cell + neighbors[neighborIndex]))
                        continue;

                    isBoundary = true;
                    break;
                }

                if (isBoundary)
                {
                    wallTiles.Add(new RoomTileData
                    {
                        localCell = cell,
                        tile = wallTile
                    });
                }
                else
                {
                    floorTiles.Add(new RoomTileData
                    {
                        localCell = cell,
                        tile = floorTile
                    });
                }
            }
        }
    }

    private static void VerifyBossThemeLibrarySamples(RoomThemeLibrarySO library)
    {
        if (library == null || library.Rooms == null || library.Rooms.Count != 8)
            throw new InvalidOperationException("Boss theme library must contain exactly eight room samples.");

        RoomTemplateSO largeNieunRoom = null;
        RoomTemplateSO largeGiyeokRoom = null;
        HashSet<RoomMonsterSpawnRole> monsterRoles = new();
        int totalMonsterCount = 0;
        for (int roomIndex = 0; roomIndex < library.Rooms.Count; roomIndex++)
        {
            RoomTemplateSO room = library.Rooms[roomIndex];
            if (room == null)
                continue;

            if (room.LayoutData.roomId.EndsWith("_Combat_Large_Nieun", StringComparison.Ordinal))
                largeNieunRoom = room;
            else if (room.LayoutData.roomId.EndsWith("_Combat_Large_Giyeok", StringComparison.Ordinal))
                largeGiyeokRoom = room;

            List<RoomObjectPlacementData> placements = room.BuildData.objectPlacements;
            if (placements == null)
                continue;

            for (int placementIndex = 0; placementIndex < placements.Count; placementIndex++)
            {
                RoomObjectPlacementData placement = placements[placementIndex];
                if (placement.kind != RoomObjectKind.Monster)
                    continue;

                totalMonsterCount++;
                if (placement.monsterStageSet == null)
                {
                    throw new InvalidOperationException(
                        $"Monster spawn '{placement.placementId}' is missing its role StageMonsterSetSO.");
                }

                monsterRoles.Add(placement.monsterSpawnRole);
            }
        }

        VerifyLargeCornerRoomSample(largeNieunRoom, "ㄴ");
        VerifyLargeCornerRoomSample(largeGiyeokRoom, "ㄱ");
        if (monsterRoles.Count != 3 || totalMonsterCount < 26)
        {
            throw new InvalidOperationException(
                $"Theme monster role population is invalid. " +
                $"Roles={monsterRoles.Count}/3, Count={totalMonsterCount}");
        }

        Debug.Log(
            $"Boss theme room samples verified. Theme={library.ThemeId}, " +
            $"Rooms={library.Rooms.Count}, MonsterRoles={monsterRoles.Count}, " +
            $"MonsterPlacements={totalMonsterCount}, LargeShapes=ㄴ/ㄱ");
    }

    private static void VerifyLargeCornerRoomSample(RoomTemplateSO room, string shapeLabel)
    {
        if (room == null ||
            room.LayoutData.localBounds.width < 50 ||
            room.LayoutData.localBounds.height < 50)
        {
            throw new InvalidOperationException(
                $"Missing 50x50-or-larger {shapeLabel}-shaped room sample.");
        }

        List<RoomTileData> floorTiles = room.BuildData.floorTiles;
        List<RoomTileData> wallTiles = room.BuildData.wallTiles;
        RectInt bounds = room.LayoutData.localBounds;
        Vector2Int cutoutCell = new(
            bounds.xMin + bounds.width / 2,
            bounds.yMin + bounds.height / 2);
        if (HasTileAtLocalCell(floorTiles, cutoutCell) ||
            HasTileAtLocalCell(wallTiles, cutoutCell))
        {
            throw new InvalidOperationException(
                $"Large {shapeLabel}-shaped room must keep its inner corner cutout empty.");
        }

        int monsterCount = 0;
        List<RoomObjectPlacementData> placements = room.BuildData.objectPlacements;
        for (int i = 0; placements != null && i < placements.Count; i++)
        {
            if (placements[i].kind == RoomObjectKind.Monster)
                monsterCount++;
        }

        if (monsterCount < 8)
        {
            throw new InvalidOperationException(
                $"Large {shapeLabel}-shaped room requires at least eight monsters.");
        }

        List<RoomSocketData> sockets = room.LayoutData.sockets;
        for (int socketIndex = 0; sockets != null && socketIndex < sockets.Count; socketIndex++)
        {
            RoomSocketData socket = sockets[socketIndex];
            int width = RoomSocketGeometry.ResolveWidth(socket);
            for (int cellIndex = 0; cellIndex < width; cellIndex++)
            {
                Vector2Int socketCell = RoomSocketGeometry.GetLocalCell(socket, cellIndex);
                if (!HasTileAtLocalCell(floorTiles, socketCell) ||
                    !HasTileAtLocalCell(wallTiles, socketCell))
                {
                    throw new InvalidOperationException(
                        $"Large {shapeLabel}-shaped room has an open-authored socket at {socketCell}.");
                }
            }
        }
    }

    /// <summary>
    /// 책임 : 기존 테마 생성 프로필은 그대로 보존하고, 최초 설치에서만 대표 Seed와 기본 생성 수치로 새 프로필을 만든다.
    /// </summary>
    private static DungeonGenerationProfileSO CreateOrLoadThemeGenerationProfile(
        BossThemeInstallSpec spec,
        RoomThemeLibrarySO library,
        DungeonLayoutPolicySO layoutPolicy)
    {
        DungeonGenerationProfileSO profile =
            AssetDatabase.LoadAssetAtPath<DungeonGenerationProfileSO>(
                spec.GenerationProfilePath);
        profile ??= DungeonGenerationProfileAssetUtility.FindForLibrary(library);
        if (profile != null)
        {
            if (profile.RoomLibrary != library)
            {
                throw new InvalidOperationException(
                    $"Generation profile belongs to a different room library: " +
                    $"{AssetDatabase.GetAssetPath(profile)}");
            }

            return profile;
        }

        int resolvedSeed = ResolveThemeSeed(library, layoutPolicy, spec.PreferredSeed);
        profile = DungeonGenerationProfileAssetUtility.FindOrCreateForLibrary(
            library,
            layoutPolicy,
            resolvedSeed,
            ExplorationCorridorRoomCount,
            includeBossRoom: true,
            maxPlacementAttemptsPerRoom: 512,
            minimumCorridorLength: PrototypeMinimumCorridorLength,
            corridorLengthPerRoomCell: PrototypeCorridorLengthPerRoomCell,
            corridorLengthVariation: PrototypeCorridorLengthVariation);
        return profile;
    }

    private static int ResolveThemeSeed(
        RoomThemeLibrarySO library,
        DungeonLayoutPolicySO layoutPolicy,
        int preferredSeed)
    {
        const int searchCount = 4096;
        for (int offset = 0; offset < searchCount; offset++)
        {
            int seed = preferredSeed + offset;
            DungeonLayoutResult result = new DungeonGraphLayoutAssembler().Assemble(
                library,
                layoutPolicy,
                seed,
                ExplorationCorridorRoomCount,
                maxPlacementAttemptsPerRoom: 512,
                minimumCorridorLength: PrototypeMinimumCorridorLength,
                corridorLengthPerRoomCell: PrototypeCorridorLengthPerRoomCell,
                corridorLengthVariation: PrototypeCorridorLengthVariation);
            if (!IsRepresentativeThemeLayout(result))
                continue;

            Debug.Log($"Resolved representative seed for {library.ThemeId}: {seed}");
            return seed;
        }

        throw new InvalidOperationException(
            $"Could not find a representative seed for theme '{library.ThemeId}' " +
            $"within {searchCount} attempts.");
    }

    private static bool IsRepresentativeThemeLayout(DungeonLayoutResult result)
    {
        if (result == null ||
            !result.IsComplete ||
            result.Rooms.Count != ExplorationCorridorRoomCount ||
            !result.UsesGraphFirstLayout ||
            result.BossGraphDistance < 6 ||
            result.BossGraphDistance > 8 ||
            result.MeaningfulBranchCount < 2 ||
            result.MeaningfulBranchCount > 4 ||
            result.CycleConnectionCount < 1 ||
            result.CycleConnectionCount > 2 ||
            result.Connections.Count != result.Rooms.Count - 1 + result.CycleConnectionCount)
        {
            return false;
        }

        bool hasTreasureRoom = false;
        bool hasLargeNieunRoom = false;
        bool hasLargeGiyeokRoom = false;
        HashSet<Vector2Int> combatSizes = new();
        for (int i = 0; i < result.Rooms.Count; i++)
        {
            DungeonRoomPlacement placement = result.Rooms[i];
            RoomType roomType = placement.Template.LayoutData.roomType;
            if (roomType == RoomType.Treasure)
                hasTreasureRoom = true;
            else if (roomType == RoomType.Combat)
            {
                combatSizes.Add(placement.WorldBounds.size);
                string roomId = placement.Template.LayoutData.roomId;
                if (roomId.EndsWith("_Combat_Large_Nieun", StringComparison.Ordinal))
                    hasLargeNieunRoom = true;
                else if (roomId.EndsWith("_Combat_Large_Giyeok", StringComparison.Ordinal))
                    hasLargeGiyeokRoom = true;
            }
        }

        HashSet<int> corridorLengths = new();
        for (int i = 0; i < result.Connections.Count; i++)
            corridorLengths.Add(result.Connections[i].CorridorLength);

        return hasTreasureRoom &&
            hasLargeNieunRoom &&
            hasLargeGiyeokRoom &&
            combatSizes.Count >= 2 &&
            corridorLengths.Count >= 2;
    }

    private static GameObject CreateOrUpdateSacrificeRewardAlcovePrefab(
        GameObject statuePrefab,
        GameObject doorPrefab,
        GameObject chestPrefab)
    {
        if (statuePrefab == null || doorPrefab == null || chestPrefab == null)
            throw new InvalidOperationException("Sacrifice reward alcove requires all source prefabs.");

        bool editsExistingPrefab =
            AssetDatabase.LoadAssetAtPath<GameObject>(SacrificeRewardAlcovePrefabPath) != null;
        GameObject root = editsExistingPrefab
            ? PrefabUtility.LoadPrefabContents(SacrificeRewardAlcovePrefabPath)
            : new GameObject("SacrificeRewardAlcove");
        try
        {
            root.name = "SacrificeRewardAlcove";
            GameObject statueObject = GetOrCreatePrefabChild(
                statuePrefab,
                root.transform,
                "OfferingStatue",
                Vector3.zero);
            GameObject doorObject = GetOrCreatePrefabChild(
                doorPrefab,
                root.transform,
                "RewardDoor",
                new Vector3(2.5f, 2f, 0f));
            GameObject chestObject = GetOrCreatePrefabChild(
                chestPrefab,
                root.transform,
                "TreasureChest",
                new Vector3(3f, 4f, 0f));

            RoomCompositePoseAuthoring composite =
                root.GetComponent<RoomCompositePoseAuthoring>();
            if (composite == null)
                composite = root.AddComponent<RoomCompositePoseAuthoring>();
            composite.EditorSetPoseSlots(new[]
            {
                new RoomCompositePoseSlotData(
                    "OfferingStatue",
                    "제물 동상",
                    statueObject.transform),
                new RoomCompositePoseSlotData(
                    "RewardDoor",
                    "보상 문",
                    doorObject.transform),
                new RoomCompositePoseSlotData(
                    "TreasureChest",
                    "보상 상자",
                    chestObject.transform)
            });
            EditorUtility.SetDirty(composite);

            StatueShortcut statue = statueObject.GetComponentInChildren<StatueShortcut>(true);
            DoorObject door = doorObject.GetComponentInChildren<DoorObject>(true);
            if (statue == null || door == null)
            {
                throw new InvalidOperationException(
                    "Sacrifice reward source prefabs are missing StatueShortcut or DoorObject.");
            }

            SerializedObject serializedStatue = new(statue);
            SerializedProperty targetDoor = serializedStatue.FindProperty("targetDoor");
            SerializedProperty lastSyncedTargetDoor =
                serializedStatue.FindProperty("lastSyncedTargetDoor");
            SerializedProperty costType = serializedStatue.FindProperty("costType");
            SerializedProperty costAmount = serializedStatue.FindProperty("costAmount");
            if (targetDoor == null ||
                lastSyncedTargetDoor == null ||
                costType == null ||
                costAmount == null)
            {
                throw new InvalidOperationException(
                    "StatueShortcut serialized contract changed; reward alcove could not be wired.");
            }

            targetDoor.objectReferenceValue = door;
            lastSyncedTargetDoor.objectReferenceValue = door;
            costType.enumValueIndex = (int)StatueShortcut.CostType.MagicStone;
            costAmount.intValue = 5;
            serializedStatue.ApplyModifiedPropertiesWithoutUndo();

            door.mapID = string.Empty;
            door.doorID = "Procedural_SacrificeRewardDoor";
            door.ApplyConfigurationFromShortcut(DoorObject.DoorType.Locked, false, statue);
            EditorUtility.SetDirty(statue);
            EditorUtility.SetDirty(door);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                SacrificeRewardAlcovePrefabPath);
            if (savedPrefab == null)
            {
                throw new InvalidOperationException(
                    $"Failed to save sacrifice reward alcove prefab: {SacrificeRewardAlcovePrefabPath}");
            }

            VerifySacrificeRewardAlcove(savedPrefab, SacrificeRewardAlcovePrefabPath);
            return savedPrefab;
        }
        finally
        {
            if (editsExistingPrefab)
                PrefabUtility.UnloadPrefabContents(root);
            else
                UnityEngine.Object.DestroyImmediate(root);
        }
    }

    /// <summary>
    /// 책임:
    /// 기존 복합 프리팹의 수동 배치 Transform은 보존하고 누락된 구성 오브젝트만 기본 위치로 생성한다.
    /// </summary>
    private static GameObject GetOrCreatePrefabChild(
        GameObject sourcePrefab,
        Transform parent,
        string objectName,
        Vector3 localPosition)
    {
        Transform existing = parent.Find(objectName);
        if (existing != null)
            return existing.gameObject;

        GameObject instance = PrefabUtility.InstantiatePrefab(sourcePrefab, parent) as GameObject;
        if (instance == null)
            throw new InvalidOperationException($"Failed to instantiate prefab: {sourcePrefab.name}");

        instance.name = objectName;
        instance.transform.localPosition = localPosition;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = sourcePrefab.transform.localScale;
        return instance;
    }

    private static RoomTemplateSO CreateOrUpdateSacrificeRewardRoom(
        string assetPath,
        string roomId,
        Vector2Int roomSize,
        TileBase fallbackFloor,
        TileBase fallbackWall,
        GameObject sacrificeRewardAlcovePrefab)
    {
        int partitionY = roomSize.y / 2 + 1;
        int openingStartX = (roomSize.x - RoomSocketGeometry.RequiredWidth) / 2;
        Vector2Int alcoveRootCell = new(openingStartX - 2, partitionY - 2);
        RoomObjectPlacementData alcovePlacement = CreateObjectPlacement(
            "SacrificeRewardAlcove",
            RoomObjectKind.Prop,
            sacrificeRewardAlcovePrefab,
            alcoveRootCell);
        PreserveExistingRoomObjectPose(assetPath, ref alcovePlacement);
        RoomTemplateSO template = CreateOrUpdateRoom(
            assetPath,
            roomId,
            RoomType.Treasure,
            roomSize,
            CreateOppositeSockets(
                roomSize,
                RoomSocketDirection.Left,
                RoomSocketDirection.Right),
            fallbackFloor,
            fallbackWall,
            new List<RoomObjectPlacementData>
            {
                alcovePlacement
            },
            0);

        RoomBuildData build = template.BuildData;
        for (int x = 1; x < roomSize.x - 1; x++)
        {
            bool isDoorOpening =
                x >= openingStartX &&
                x < openingStartX + RoomSocketGeometry.RequiredWidth;
            if (!isDoorOpening)
                EnsureTileAtCell(build.wallTiles, new Vector2Int(x, partitionY), fallbackWall);
        }

        template.EditorSetData(template.LayoutData, build);
        EditorUtility.SetDirty(template);
        return template;
    }

    /// <summary>
    /// 책임:
    /// 설치기 재실행 시 같은 Placement Id에 기획자가 저장한 루트 자세와 복합 자식 자세 재정의를 보존한다.
    /// </summary>
    private static void PreserveExistingRoomObjectPose(
        string roomAssetPath,
        ref RoomObjectPlacementData replacement)
    {
        RoomTemplateSO existingRoom = AssetDatabase.LoadAssetAtPath<RoomTemplateSO>(roomAssetPath);
        List<RoomObjectPlacementData> existingPlacements =
            existingRoom != null ? existingRoom.BuildData.objectPlacements : null;
        for (int i = 0; existingPlacements != null && i < existingPlacements.Count; i++)
        {
            RoomObjectPlacementData existing = existingPlacements[i];
            if (!string.Equals(
                    existing.placementId,
                    replacement.placementId,
                    StringComparison.Ordinal))
            {
                continue;
            }

            replacement.localCell = existing.localCell;
            replacement.localOffset = existing.localOffset;
            replacement.localRotationDegrees = existing.localRotationDegrees;
            replacement.localScale = existing.localScale;
            replacement.childPoseOverrides = existing.childPoseOverrides != null
                ? new List<RoomObjectChildPoseOverrideData>(existing.childPoseOverrides)
                : new List<RoomObjectChildPoseOverrideData>();
            return;
        }
    }

    private static RoomTemplateSO CreateOrUpdateRoom(
        string assetPath,
        string roomId,
        RoomType roomType,
        Vector2Int roomSize,
        List<RoomSocketData> sockets,
        TileBase fallbackFloor,
        TileBase fallbackWall,
        List<RoomObjectPlacementData> objectPlacements,
        int difficultyTier,
        RoomCombatMetadata combatMetadata = default)
    {
        RoomTemplateSO template = AssetDatabase.LoadAssetAtPath<RoomTemplateSO>(assetPath);
        if (template == null)
        {
            template = ScriptableObject.CreateInstance<RoomTemplateSO>();
            AssetDatabase.CreateAsset(template, assetPath);
        }

        if (roomSize.x < 4 || roomSize.y < 4)
        {
            throw new InvalidOperationException(
                $"Prototype room '{roomId}' must be at least 4x4. Size={roomSize}");
        }

        List<RoomTileData> floorTiles = CreateInteriorFloorTiles(roomSize, fallbackFloor);
        List<RoomTileData> wallTiles = CreateBoundaryWallTiles(roomSize, fallbackWall);
        for (int i = 0; i < sockets.Count; i++)
        {
            RoomSocketData socket = sockets[i];
            int width = RoomSocketGeometry.ResolveWidth(socket);
            for (int cellIndex = 0; cellIndex < width; cellIndex++)
            {
                Vector2Int socketCell = RoomSocketGeometry.GetLocalCell(socket, cellIndex);
                EnsureTileAtCell(floorTiles, socketCell, fallbackFloor);
                EnsureTileAtCell(wallTiles, socketCell, fallbackWall);
            }
        }

        RoomLayoutData layout = new()
        {
            roomId = roomId,
            roomType = roomType,
            size = roomSize,
            localBounds = new RectInt(Vector2Int.zero, roomSize),
            sockets = new List<RoomSocketData>(sockets),
            difficultyTier = difficultyTier,
            selectionWeight = 1f,
            combatMetadata = combatMetadata
        };
        RoomBuildData build = new()
        {
            floorTiles = floorTiles,
            wallTiles = wallTiles,
            objectPlacements = objectPlacements != null
                ? new List<RoomObjectPlacementData>(objectPlacements)
                : new List<RoomObjectPlacementData>()
        };

        template.EditorSetData(layout, build);
        template.name = roomId;
        EditorUtility.SetDirty(template);
        return template;
    }

    private static RoomThemeLibrarySO CreateOrUpdateLibrary(
        string assetPath,
        string themeId,
        params RoomTemplateSO[] templates)
    {
        RoomThemeLibrarySO library = AssetDatabase.LoadAssetAtPath<RoomThemeLibrarySO>(assetPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<RoomThemeLibrarySO>();
            AssetDatabase.CreateAsset(library, assetPath);
        }

        SerializedObject serializedLibrary = new(library);
        serializedLibrary.FindProperty("themeId").stringValue = themeId;
        SerializedProperty rooms = serializedLibrary.FindProperty("rooms");
        rooms.arraySize = templates.Length;
        for (int i = 0; i < templates.Length; i++)
            rooms.GetArrayElementAtIndex(i).objectReferenceValue = templates[i];

        serializedLibrary.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
        return library;
    }

    private static List<RoomSocketData> CreateFourWaySockets(Vector2Int size)
    {
        int width = RoomSocketGeometry.RequiredWidth;
        int middleX = Mathf.Clamp((size.x - width) / 2, 0, Mathf.Max(0, size.x - width));
        int middleY = Mathf.Clamp((size.y - width) / 2, 0, Mathf.Max(0, size.y - width));
        return new List<RoomSocketData>
        {
            new() { socketId = "Up", localCell = new Vector2Int(middleX, size.y - 1), direction = RoomSocketDirection.Up, width = width },
            new() { socketId = "Right", localCell = new Vector2Int(size.x - 1, middleY), direction = RoomSocketDirection.Right, width = width },
            new() { socketId = "Down", localCell = new Vector2Int(middleX, 0), direction = RoomSocketDirection.Down, width = width },
            new() { socketId = "Left", localCell = new Vector2Int(0, middleY), direction = RoomSocketDirection.Left, width = width }
        };
    }

    private static List<RoomSocketData> CreateSingleSocket(
        Vector2Int size,
        RoomSocketDirection direction)
    {
        List<RoomSocketData> sockets = CreateFourWaySockets(size);
        for (int i = 0; i < sockets.Count; i++)
        {
            if (sockets[i].direction == direction)
                return new List<RoomSocketData> { sockets[i] };
        }

        throw new InvalidOperationException($"Unsupported room socket direction: {direction}");
    }

    private static List<RoomSocketData> CreateOppositeSockets(
        Vector2Int size,
        RoomSocketDirection firstDirection,
        RoomSocketDirection secondDirection)
    {
        if (DirectionToVector(firstDirection) + DirectionToVector(secondDirection) != Vector2Int.zero)
        {
            throw new InvalidOperationException(
                $"Room socket directions must be opposite: {firstDirection}, {secondDirection}");
        }

        List<RoomSocketData> allSockets = CreateFourWaySockets(size);
        List<RoomSocketData> result = new(2);
        for (int i = 0; i < allSockets.Count; i++)
        {
            RoomSocketDirection direction = allSockets[i].direction;
            if (direction == firstDirection || direction == secondDirection)
                result.Add(allSockets[i]);
        }

        if (result.Count != 2)
            throw new InvalidOperationException("Failed to create opposite room sockets.");

        return result;
    }

    private static Vector2Int DirectionToVector(RoomSocketDirection direction)
    {
        return direction switch
        {
            RoomSocketDirection.Up => Vector2Int.up,
            RoomSocketDirection.Right => Vector2Int.right,
            RoomSocketDirection.Down => Vector2Int.down,
            RoomSocketDirection.Left => Vector2Int.left,
            _ => Vector2Int.zero
        };
    }

    private static RoomObjectPlacementData CreateObjectPlacement(
        string placementId,
        RoomObjectKind kind,
        GameObject prefab,
        Vector2Int localCell,
        string linkedChestLockPlacementId = null)
    {
        return new RoomObjectPlacementData
        {
            placementId = placementId,
            kind = kind,
            prefab = prefab,
            localCell = localCell,
            localOffset = Vector2.zero,
            localRotationDegrees = 0f,
            localScale = prefab != null ? prefab.transform.localScale : Vector3.one,
            linkedChestLockPlacementId = kind == RoomObjectKind.Monster
                ? linkedChestLockPlacementId ?? string.Empty
                : string.Empty
        };
    }

    private static GameObject LoadConfiguredRoomObjectPrefab(
        string roomAssetPath,
        string placementId,
        RoomObjectKind expectedKind,
        bool requireChestKillLock)
    {
        RoomTemplateSO room = AssetDatabase.LoadAssetAtPath<RoomTemplateSO>(roomAssetPath);
        List<RoomObjectPlacementData> placements = room != null
            ? room.BuildData.objectPlacements
            : null;
        if (placements != null)
        {
            for (int i = 0; i < placements.Count; i++)
            {
                RoomObjectPlacementData placement = placements[i];
                if (placement.placementId != placementId || placement.kind != expectedKind)
                    continue;

                GameObject configuredPrefab = placement.prefab;
                if (configuredPrefab == null ||
                    (requireChestKillLock &&
                     configuredPrefab.GetComponentInChildren<ChestMonsterKillLock>(true) == null))
                {
                    break;
                }

                return configuredPrefab;
            }
        }

        throw new InvalidOperationException(
            $"Room data '{roomAssetPath}' must configure placement '{placementId}' " +
            "with a prefab that owns its required gameplay behavior and presentation.");
    }

    private static GameObject LoadRequiredObjectPrefab(
        string assetPath,
        RoomObjectKind kind)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        bool compatible = prefab != null &&
            (kind switch
            {
                RoomObjectKind.Monster => prefab.GetComponentInChildren<Enemy>(true) != null,
                RoomObjectKind.Chest => prefab.GetComponentInChildren<TreasureChest>(true) != null,
                RoomObjectKind.Portal => prefab.GetComponentInChildren<ScenePortal>(true) != null,
                RoomObjectKind.Prop => true,
                _ => false
            });
        if (!compatible)
            throw new InvalidOperationException($"Room object prefab is missing or invalid: {assetPath}");

        return prefab;
    }

    private static Vector2Int GetRoomCenterCell(Vector2Int roomSize)
    {
        return new Vector2Int(
            Mathf.Clamp(roomSize.x / 2, 1, roomSize.x - 2),
            Mathf.Clamp(roomSize.y / 2, 1, roomSize.y - 2));
    }

    private static Vector2Int GetKillLockChestCell(Vector2Int roomSize)
    {
        Vector2Int center = GetRoomCenterCell(roomSize);
        return new Vector2Int(
            Mathf.Clamp(center.x + 2, 1, roomSize.x - 2),
            center.y);
    }

    private static List<RoomTileData> CreateInteriorFloorTiles(
        Vector2Int roomSize,
        TileBase floorTile)
    {
        List<RoomTileData> tiles = new();
        for (int y = 1; y < roomSize.y - 1; y++)
        {
            for (int x = 1; x < roomSize.x - 1; x++)
            {
                tiles.Add(new RoomTileData
                {
                    localCell = new Vector2Int(x, y),
                    tile = floorTile
                });
            }
        }

        return tiles;
    }

    private static List<RoomTileData> CreateBoundaryWallTiles(
        Vector2Int roomSize,
        TileBase wallTile)
    {
        List<RoomTileData> tiles = new();
        for (int y = 0; y < roomSize.y; y++)
        {
            for (int x = 0; x < roomSize.x; x++)
            {
                bool isBoundary =
                    x == 0 ||
                    y == 0 ||
                    x == roomSize.x - 1 ||
                    y == roomSize.y - 1;
                if (!isBoundary)
                    continue;

                tiles.Add(new RoomTileData
                {
                    localCell = new Vector2Int(x, y),
                    tile = wallTile
                });
            }
        }

        return tiles;
    }

    private static TileBase FindFirstTile(List<RoomTileData> tiles)
    {
        if (tiles == null)
            return null;

        for (int i = 0; i < tiles.Count; i++)
        {
            if (tiles[i].tile != null)
                return tiles[i].tile;
        }

        return null;
    }

    private static void EnsureTileAtCell(
        List<RoomTileData> tiles,
        Vector2Int localCell,
        TileBase fallbackTile)
    {
        if (fallbackTile == null)
            return;

        for (int i = 0; i < tiles.Count; i++)
        {
            if (tiles[i].localCell == localCell)
                return;
        }

        tiles.Add(new RoomTileData
        {
            localCell = localCell,
            tile = fallbackTile
        });
    }
}
