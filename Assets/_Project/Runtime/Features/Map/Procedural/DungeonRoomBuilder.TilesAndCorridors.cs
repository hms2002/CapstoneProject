using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed partial class DungeonRoomBuilder
{
    private bool ValidateConfiguredTilemapsAreUnique()
    {
        Dictionary<Tilemap, RoomTileLayerKind> assignedLayers = new();
        for (int i = 0; i < RoomTileLayerContract.OrderedLayers.Count; i++)
        {
            RoomTileLayerKind layer = RoomTileLayerContract.OrderedLayers[i];
            Tilemap tilemap = GetTilemap(layer);
            if (tilemap == null)
                continue;

            if (assignedLayers.TryGetValue(tilemap, out RoomTileLayerKind existingLayer))
            {
                Debug.LogError(
                    $"DungeonRoomBuilder {existingLayer} and {layer} must use different Tilemaps.",
                    this);
                return false;
            }

            assignedLayers.Add(tilemap, layer);
        }

        if (voidFillTilemap != null &&
            assignedLayers.TryGetValue(voidFillTilemap, out RoomTileLayerKind fixedLayer))
        {
            Debug.LogError(
                $"DungeonRoomBuilder Void Fill must use a Tilemap separate from {fixedLayer}.",
                this);
            return false;
        }

        return true;
    }

    private bool ValidateRequiredTilemaps(DungeonLayoutResult layout)
    {
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement placement = layout.Rooms[roomIndex];
            RoomBuildData buildData = placement.Template.BuildData;
            for (int layerIndex = 0;
                 layerIndex < RoomTileLayerContract.OrderedLayers.Count;
                 layerIndex++)
            {
                RoomTileLayerKind layer = RoomTileLayerContract.OrderedLayers[layerIndex];
                List<RoomTileData> tiles = buildData.GetTiles(layer);
                if (tiles == null || tiles.Count == 0 || GetTilemap(layer) != null)
                    continue;

                Debug.LogError(
                    $"DungeonRoomBuilder requires the {RoomTileLayerContract.GetLayerName(layer)} " +
                    $"Tilemap because room '{placement.Template.name}' contains that layer.",
                    this);
                return false;
            }
        }

        return true;
    }

    // Hole cells retain authored visuals, but cannot count as safe/walkable floor.
    private void ApplyHoleTiles()
    {
        if (holeTilemap == null)
            return;

        // Apply the shared visual order to existing scenes as well as newly installed tilemaps.
        var renderer = holeTilemap.GetComponent<TilemapRenderer>();
        if (renderer != null)
        {
            renderer.sortingLayerName = RoomTileLayerContract.GetSortingLayerName(RoomTileLayerKind.Hole);
            renderer.sortingOrder = RoomTileLayerContract.GetSortingOrder(RoomTileLayerKind.Hole);
        }

        foreach (Vector3Int cell in holeTilemap.cellBounds.allPositionsWithin)
        {
            if (!holeTilemap.HasTile(cell))
                continue;
            floorTilemap.SetTile(cell, null);
            floorDetailTilemap?.SetTile(cell, null);
            holeTilemap.SetColliderType(cell, Tile.ColliderType.Grid);
        }

        var collider = holeTilemap.GetComponent<TilemapCollider2D>();
        if (collider != null && collider.hasTilemapChanges)
            collider.ProcessTilemapChanges();
    }

    private void PlaceRoomTileLayers(RoomBuildData buildData, Vector2Int roomOrigin)
    {
        for (int i = 0; i < RoomTileLayerContract.OrderedLayers.Count; i++)
        {
            RoomTileLayerKind layer = RoomTileLayerContract.OrderedLayers[i];
            PlaceTiles(GetTilemap(layer), buildData.GetTiles(layer), roomOrigin);
        }
    }

    private void CompressConfiguredTilemaps()
    {
        HashSet<Tilemap> compressed = new();
        for (int i = 0; i < RoomTileLayerContract.OrderedLayers.Count; i++)
        {
            Tilemap tilemap = GetTilemap(RoomTileLayerContract.OrderedLayers[i]);
            if (tilemap != null && compressed.Add(tilemap))
                tilemap.CompressBounds();
        }

        Tilemap resolvedVoidFill = ResolveExistingVoidFillTilemap();
        if (resolvedVoidFill != null && compressed.Add(resolvedVoidFill))
            resolvedVoidFill.CompressBounds();
    }

    private bool ValidateAllSocketWallsBeforeOpening(DungeonLayoutResult layout)
    {
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement placement = layout.Rooms[roomIndex];
            List<RoomSocketData> sockets = placement.Template.LayoutData.sockets;
            if (sockets == null)
                continue;

            for (int socketIndex = 0; socketIndex < sockets.Count; socketIndex++)
            {
                RoomSocketData socket = sockets[socketIndex];
                if (!RoomSocketGeometry.IsValid(
                        socket,
                        ResolveLocalBounds(placement.Template.LayoutData)))
                {
                    Debug.LogError(
                        $"Room '{placement.Template.name}' socket '{socket.socketId}' is not a valid " +
                        $"{RoomSocketGeometry.RequiredWidth}-cell boundary socket.",
                        placement.Template);
                    return false;
                }

                int width = RoomSocketGeometry.ResolveWidth(socket);
                for (int cellIndex = 0; cellIndex < width; cellIndex++)
                {
                    Vector2Int localCell = RoomSocketGeometry.GetLocalCell(socket, cellIndex);
                    Vector2Int worldCell = placement.Origin + localCell;
                    Vector3Int tileCell = new(worldCell.x, worldCell.y, 0);
                    if (floorTilemap.HasTile(tileCell) && wallTilemap.HasTile(tileCell))
                        continue;

                    Debug.LogError(
                        $"Room '{placement.Template.name}' socket '{socket.socketId}' cell {localCell} " +
                        "requires both Floor and closed Wall tiles.",
                        placement.Template);
                    return false;
                }
            }
        }

        return true;
    }

    private bool ValidateUnconnectedSocketsRemainSealed(DungeonLayoutResult layout)
    {
        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement placement = layout.Rooms[roomIndex];
            List<RoomSocketData> sockets = placement.Template.LayoutData.sockets;
            if (sockets == null)
                continue;

            for (int socketIndex = 0; socketIndex < sockets.Count; socketIndex++)
            {
                if (IsConnectedSocket(layout, placement.PlacementId, socketIndex))
                    continue;

                RoomSocketData socket = sockets[socketIndex];
                int width = RoomSocketGeometry.ResolveWidth(socket);
                for (int cellIndex = 0; cellIndex < width; cellIndex++)
                {
                    Vector2Int localCell = RoomSocketGeometry.GetLocalCell(socket, cellIndex);
                    Vector2Int worldCell = placement.Origin + localCell;
                    if (wallTilemap.HasTile(new Vector3Int(worldCell.x, worldCell.y, 0)))
                        continue;

                    Debug.LogError(
                        $"Room '{placement.Template.name}' unused socket '{socket.socketId}' " +
                        $"cell {localCell} was left open.",
                        placement.Template);
                    return false;
                }
            }
        }

        return true;
    }

    private void BuildClosedSocketBlockers(DungeonLayoutResult layout)
    {
        Transform blockerRoot = ResolveGeneratedSocketBlockerRoot();
        GridLayout grid = wallTilemap.layoutGrid;
        Vector3 gridCellSize = grid != null ? grid.cellSize : Vector3.one;
        Vector2 singleCellSize = new(
            Mathf.Max(0.01f, Mathf.Abs(gridCellSize.x)),
            Mathf.Max(0.01f, Mathf.Abs(gridCellSize.y)));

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
                Vector2Int firstWorldCell = placement.Origin +
                    RoomSocketGeometry.GetLocalCell(socket, 0);
                Vector2Int lastWorldCell = placement.Origin +
                    RoomSocketGeometry.GetLocalCell(socket, width - 1);
                Vector3 firstCenter = wallTilemap.GetCellCenterWorld(
                    new Vector3Int(firstWorldCell.x, firstWorldCell.y, 0));
                Vector3 lastCenter = wallTilemap.GetCellCenterWorld(
                    new Vector3Int(lastWorldCell.x, lastWorldCell.y, 0));

                Vector2 blockerSize = singleCellSize;
                Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
                if (tangent.x != 0)
                    blockerSize.x *= width;
                else
                    blockerSize.y *= width;

                GameObject blockerObject = new(
                    $"ClosedSocketBlocker_{placement.PlacementId}_{socketIndex}");
                blockerObject.layer = wallTilemap.gameObject.layer;
                blockerObject.transform.SetParent(blockerRoot, false);
                blockerObject.transform.SetPositionAndRotation(
                    Vector3.Lerp(firstCenter, lastCenter, 0.5f),
                    wallTilemap.transform.rotation);

                BoxCollider2D blocker = blockerObject.AddComponent<BoxCollider2D>();
                blocker.size = blockerSize;
                generatedSocketBlockers.Add(blocker);
                generatedSocketBlockersByEndpoint.Add(
                    GetSocketEndpointKey(placement.PlacementId, socketIndex),
                    blocker);
            }
        }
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

    public void ClearGeneratedTiles()
    {
        TileContentClearing?.Invoke();
        HashSet<Tilemap> cleared = new();
        for (int i = 0; i < RoomTileLayerContract.OrderedLayers.Count; i++)
        {
            Tilemap tilemap = GetTilemap(RoomTileLayerContract.OrderedLayers[i]);
            if (tilemap != null && cleared.Add(tilemap))
                tilemap.ClearAllTiles();
        }

        Tilemap resolvedVoidFill = ResolveExistingVoidFillTilemap();
        if (resolvedVoidFill != null && cleared.Add(resolvedVoidFill))
            resolvedVoidFill.ClearAllTiles();
    }

    private void BuildVoidFill(DungeonLayoutResult layout)
    {
        if (voidFillTile == null ||
            !TryCalculateVoidFillBounds(layout, VoidFillPaddingCells, out RectInt fillBounds))
        {
            return;
        }

        Tilemap target = ResolveVoidFillTilemap();
        if (target == null)
            return;

        target.ClearAllTiles();
        TileBase[] tiles = new TileBase[fillBounds.width * fillBounds.height];
        for (int i = 0; i < tiles.Length; i++)
            tiles[i] = voidFillTile;

        target.SetTilesBlock(
            new BoundsInt(
                fillBounds.xMin,
                fillBounds.yMin,
                0,
                fillBounds.width,
                fillBounds.height,
                1),
            tiles);
    }

    private static bool TryCalculateVoidFillBounds(
        DungeonLayoutResult layout,
        int paddingCells,
        out RectInt fillBounds)
    {
        fillBounds = default;
        bool hasBounds = false;
        int xMin = 0;
        int yMin = 0;
        int xMax = 0;
        int yMax = 0;

        if (layout != null)
        {
            for (int i = 0; i < layout.Rooms.Count; i++)
                IncludeRect(layout.Rooms[i].WorldBounds);

            for (int i = 0; i < layout.Connections.Count; i++)
                IncludeRect(layout.Connections[i].CorridorBounds);
        }

        if (!hasBounds)
            return false;

        int padding = Mathf.Max(0, paddingCells);
        fillBounds = new RectInt(
            xMin - padding,
            yMin - padding,
            Mathf.Max(1, xMax - xMin + padding * 2),
            Mathf.Max(1, yMax - yMin + padding * 2));
        return true;

        void IncludeRect(RectInt rect)
        {
            if (rect.width <= 0 || rect.height <= 0)
                return;

            if (!hasBounds)
            {
                xMin = rect.xMin;
                yMin = rect.yMin;
                xMax = rect.xMax;
                yMax = rect.yMax;
                hasBounds = true;
                return;
            }

            xMin = Mathf.Min(xMin, rect.xMin);
            yMin = Mathf.Min(yMin, rect.yMin);
            xMax = Mathf.Max(xMax, rect.xMax);
            yMax = Mathf.Max(yMax, rect.yMax);
        }
    }

    private Tilemap ResolveExistingVoidFillTilemap()
    {
        if (voidFillTilemap != null)
            return voidFillTilemap;

        Transform parent = ResolveVoidFillTilemapParent();
        Transform existing = parent != null ? parent.Find(VoidFillTilemapName) : null;
        if (existing == null)
            return null;

        voidFillTilemap = existing.GetComponent<Tilemap>();
        if (voidFillTilemap == null && createMissingVoidFillTilemap)
            voidFillTilemap = existing.gameObject.AddComponent<Tilemap>();
        return voidFillTilemap;
    }

    private Tilemap ResolveVoidFillTilemap()
    {
        Tilemap existing = ResolveExistingVoidFillTilemap();
        if (existing != null)
        {
            ConfigureVoidFillTilemap(existing);
            return existing;
        }

        if (!createMissingVoidFillTilemap)
            return null;

        Transform parent = ResolveVoidFillTilemapParent();
        if (parent == null)
            return null;

        GameObject tilemapObject = new(VoidFillTilemapName);
        tilemapObject.transform.SetParent(parent, false);
        tilemapObject.transform.SetAsFirstSibling();
        voidFillTilemap = tilemapObject.AddComponent<Tilemap>();
        tilemapObject.AddComponent<TilemapRenderer>();
        ConfigureVoidFillTilemap(voidFillTilemap);
        return voidFillTilemap;
    }

    private Transform ResolveVoidFillTilemapParent()
    {
        if (floorTilemap != null && floorTilemap.transform.parent != null)
            return floorTilemap.transform.parent;

        return transform;
    }

    private static void ConfigureVoidFillTilemap(Tilemap tilemap)
    {
        if (tilemap == null)
            return;

        GameObject tilemapObject = tilemap.gameObject;
        tilemapObject.layer = 0;

        TilemapRenderer renderer = tilemapObject.GetComponent<TilemapRenderer>();
        if (renderer == null)
            renderer = tilemapObject.AddComponent<TilemapRenderer>();
        renderer.sortingLayerName = RoomTileLayerContract.GetSortingLayerName(RoomTileLayerKind.UnderFloor);
        renderer.sortingOrder = VoidFillSortingOrder;

        Collider2D[] colliders = tilemapObject.GetComponents<Collider2D>();
        for (int i = colliders.Length - 1; i >= 0; i--)
            DestroyGeneratedComponent(colliders[i]);

        Rigidbody2D rigidbody = tilemapObject.GetComponent<Rigidbody2D>();
        if (rigidbody != null)
            DestroyGeneratedComponent(rigidbody);
    }

    private static void DestroyGeneratedComponent(Component component)
    {
        if (component == null)
            return;

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(component);
        else
            UnityEngine.Object.DestroyImmediate(component);
    }

    private static void PlaceTiles(
        Tilemap target,
        List<RoomTileData> tileData,
        Vector2Int roomOrigin)
    {
        if (target == null || tileData == null)
            return;

        for (int i = 0; i < tileData.Count; i++)
        {
            RoomTileData entry = tileData[i];
            if (entry.tile == null)
                continue;

            Vector2Int worldCell = roomOrigin + entry.localCell;
            target.SetTile(new Vector3Int(worldCell.x, worldCell.y, 0), entry.tile);
        }
    }

    /// <summary>
    /// 책임 : 연결/비연결 소켓 상태에 맞는 데이터 패치를 최종 타일맵 위에 얹어 문 주변 시각 흔적을 정리한다.
    /// </summary>
    private void ApplySocketCleanup(DungeonLayoutResult layout)
    {
        RoomSocketCleanupProfileSO profile = socketCleanupProfile;
        if (profile == null || layout == null)
            return;

        IReadOnlyList<RoomSocketCleanupRule> rules = profile.Rules;
        if (rules.Count == 0)
            return;

        for (int roomIndex = 0; roomIndex < layout.Rooms.Count; roomIndex++)
        {
            DungeonRoomPlacement placement = layout.Rooms[roomIndex];
            if (placement?.Template == null)
                continue;

            List<RoomSocketData> sockets = placement.Template.LayoutData.sockets;
            if (sockets == null)
                continue;

            for (int socketIndex = 0; socketIndex < sockets.Count; socketIndex++)
            {
                RoomSocketData socket = sockets[socketIndex];
                bool isConnected = IsConnectedSocket(layout, placement.PlacementId, socketIndex);
                for (int ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
                {
                    RoomSocketCleanupRule rule = rules[ruleIndex];
                    if (rule == null || !rule.Matches(socket.direction, isConnected))
                        continue;

                    ApplySocketCleanupRule(profile, rule, placement, socket);
                }
            }
        }
    }

    private void ApplySocketCleanupRule(
        RoomSocketCleanupProfileSO profile,
        RoomSocketCleanupRule rule,
        DungeonRoomPlacement placement,
        RoomSocketData socket)
    {
        Tilemap target = GetTilemap(rule.Layer);
        if (target == null)
        {
            LogSocketCleanupWarningOnce(
                $"{profile.name}:{rule.Layer}:missing-tilemap",
                $"Socket cleanup profile '{profile.name}' uses {rule.Layer}, but the builder has no matching Tilemap.",
                profile);
            return;
        }

        IReadOnlyList<RoomSocketCleanupTilePatch> patches = rule.Patches;
        Vector2Int socketWorldStart = placement.Origin + socket.localCell;
        for (int patchIndex = 0; patchIndex < patches.Count; patchIndex++)
        {
            RoomSocketCleanupTilePatch patch = patches[patchIndex];
            if (!TryResolveSocketCleanupTile(profile, rule, patch, out TileBase tile))
                continue;

            Vector2Int worldCell = ResolveSocketCleanupWorldCell(
                socketWorldStart,
                socket,
                patch.SocketSpaceOffset);
            Vector3Int tileCell = new(worldCell.x, worldCell.y, 0);
            target.SetTile(tileCell, tile);
            if (tile != null)
            {
                target.SetTileFlags(tileCell, TileFlags.None);
                target.SetTransformMatrix(tileCell, Matrix4x4.identity);
            }
        }
    }

    private bool TryResolveSocketCleanupTile(
        RoomSocketCleanupProfileSO profile,
        RoomSocketCleanupRule rule,
        RoomSocketCleanupTilePatch patch,
        out TileBase tile)
    {
        if (patch.ExplicitTile != null && patch.TileSource != RoomSocketCleanupTileSource.ExplicitTile)
        {
            LogSocketCleanupWarningOnce(
                $"{profile.name}:{rule.Layer}:{patch.TileSource}:explicit-tile-ignored",
                $"Socket cleanup profile '{profile.name}' has an explicit tile assigned, but Tile Source is {patch.TileSource}. Set Tile Source to ExplicitTile if the assigned tile should be used.",
                profile);
        }

        tile = patch.TileSource switch
        {
            RoomSocketCleanupTileSource.ExplicitTile => patch.ExplicitTile,
            RoomSocketCleanupTileSource.Clear => null,
            RoomSocketCleanupTileSource.CorridorFloorTile => corridorFloorTile,
            RoomSocketCleanupTileSource.CorridorWallTile => corridorWallTile,
            _ => null
        };

        if (patch.TileSource == RoomSocketCleanupTileSource.Clear || tile != null)
            return true;

        LogSocketCleanupWarningOnce(
            $"{profile.name}:{rule.Layer}:{patch.TileSource}:missing-tile",
            $"Socket cleanup profile '{profile.name}' skipped a {rule.Layer} patch because {patch.TileSource} is not assigned.",
            profile);
        return false;
    }

    private static Vector2Int ResolveSocketCleanupWorldCell(
        Vector2Int socketWorldStart,
        RoomSocketData socket,
        Vector2Int socketSpaceOffset)
    {
        Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
        Vector2Int forward = DirectionToVector(socket.direction);
        return socketWorldStart +
               tangent * socketSpaceOffset.x +
               forward * socketSpaceOffset.y;
    }

    private void LogSocketCleanupWarningOnce(
        string key,
        string message,
        UnityEngine.Object context)
    {
        if (!socketCleanupWarningKeys.Add(key))
            return;

        CapstoneDiagnostics.EditorOnlyLog.LogWarning(message, context);
    }

    private bool TryBuildConnection(
        DungeonLayoutResult layout,
        DungeonSocketConnection connection,
        int connectionIndex,
        DungeonBuildOptions options)
    {
        if (!TryGetPlacedSocket(
                layout,
                connection.FirstRoomPlacementId,
                connection.FirstSocketIndex,
                out Vector2Int firstCell,
                out RoomSocketData firstSocket) ||
            !TryGetPlacedSocket(
                layout,
                connection.SecondRoomPlacementId,
                connection.SecondSocketIndex,
                out Vector2Int secondCell,
                out RoomSocketData secondSocket))
        {
            Debug.LogError($"Dungeon connection {connectionIndex} references an invalid room socket.", this);
            return false;
        }

        int firstWidth = RoomSocketGeometry.ResolveWidth(firstSocket);
        int secondWidth = RoomSocketGeometry.ResolveWidth(secondSocket);
        int corridorLength = Mathf.Max(0, connection.CorridorLength);
        if (secondSocket.direction != Opposite(firstSocket.direction) ||
            firstWidth != RoomSocketGeometry.RequiredWidth ||
            secondWidth != firstWidth ||
            secondCell != firstCell +
                DirectionToVector(firstSocket.direction) * (corridorLength + 1))
        {
            Debug.LogError($"Dungeon connection {connectionIndex} contains misaligned sockets.", this);
            return false;
        }

        if (!TryOpenSocket(
                connection.FirstRoomPlacementId,
                connection.FirstSocketIndex,
                firstCell,
                firstSocket) ||
            !TryOpenSocket(
                connection.SecondRoomPlacementId,
                connection.SecondSocketIndex,
                secondCell,
                secondSocket))
        {
            Debug.LogError(
                $"Dungeon connection {connectionIndex} could not open its closed socket endpoints.",
                this);
            return false;
        }

        if (!TryBuildStraightCorridor(
                firstCell,
                firstSocket,
                corridorLength,
                layout.Seed,
                connectionIndex))
        {
            Debug.LogError(
                $"Dungeon connection {connectionIndex} could not build its straight corridor.",
                this);
            return false;
        }

        if (!TryBuildCorridorDecorations(
                firstCell,
                firstSocket,
                corridorLength,
                layout.Seed,
                connectionIndex,
                options.BuildDecorationObjects))
        {
            Debug.LogError(
                $"Dungeon connection {connectionIndex} could not build its decoration modules.",
                this);
            return false;
        }

        if (!options.BuildConnectedDoors)
            return true;

        Transform doorRoot = ResolveGeneratedDoorRoot();
        Vector3 firstCenter = GetSocketWorldCenter(firstCell, firstSocket);
        Vector3 secondCenter = GetSocketWorldCenter(secondCell, secondSocket);
        CreateConnectedSocketDoor(
            firstCenter,
            firstSocket.direction,
            doorRoot,
            connection.FirstRoomPlacementId,
            connection.FirstSocketIndex,
            layout.Seed,
            connectionIndex,
            "A");
        CreateConnectedSocketDoor(
            secondCenter,
            secondSocket.direction,
            doorRoot,
            connection.SecondRoomPlacementId,
            connection.SecondSocketIndex,
            layout.Seed,
            connectionIndex,
            "B");
        return true;
    }

    private void CreateConnectedSocketDoor(
        Vector3 socketCenter,
        RoomSocketDirection socketDirection,
        Transform doorRoot,
        int roomPlacementId,
        int socketIndex,
        int layoutSeed,
        int connectionIndex,
        string endpointSuffix)
    {
        Quaternion doorRotation = IsHorizontalConnection(socketDirection)
            ? Quaternion.Euler(0f, 0f, 90f)
            : Quaternion.identity;
        DoorObject door = Instantiate(
            connectedDoorPrefab,
            socketCenter,
            doorRotation,
            doorRoot);
        door.name = $"ConnectedDoor_Room{roomPlacementId}_Socket{socketIndex}";
        door.mapID = gameObject.scene.name;
        door.doorID = $"Procedural_{layoutSeed}_{connectionIndex:D3}_{endpointSuffix}";
        door.ApplyConfigurationFromShortcut(DoorObject.DoorType.Normal, false, this);
        if (openConnectedDoorsInitially)
            door.ForceOpen(immediate: true, save: false, playPresentation: false);

        generatedDoors.Add(door);
    }

    private bool TryBuildStraightCorridor(
        Vector2Int firstSocketCell,
        RoomSocketData socket,
        int corridorLength,
        int layoutSeed,
        int connectionIndex)
    {
        if (corridorLength <= 0)
            return true;

        if (corridorFloorTile == null || corridorWallTile == null)
            return false;

        Vector2Int direction = DirectionToVector(socket.direction);
        Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
        int width = RoomSocketGeometry.ResolveWidth(socket);
        IReadOnlyList<TileBase> wallVariants =
            socket.direction == RoomSocketDirection.Up ||
            socket.direction == RoomSocketDirection.Down
                ? verticalCorridorWallVariants
                : horizontalCorridorWallVariants;
        int floorSalt = layoutSeed ^ unchecked(connectionIndex * 486187739);
        int firstWallSalt = floorSalt ^ 0x2D2816FE;
        int secondWallSalt = floorSalt ^ 0x55C7F3A1;
        for (int step = 1; step <= corridorLength; step++)
        {
            Vector2Int corridorStart = firstSocketCell + direction * step;
            for (int cellIndex = 0; cellIndex < width; cellIndex++)
            {
                Vector2Int floorCell = corridorStart + tangent * cellIndex;
                floorTilemap.SetTile(
                    new Vector3Int(floorCell.x, floorCell.y, 0),
                    ResolveTileVariant(
                        corridorFloorVariants,
                        corridorFloorTile,
                        floorCell,
                        floorSalt));
            }

            Vector2Int firstWallCell = corridorStart - tangent;
            Vector2Int secondWallCell = corridorStart + tangent * width;
            wallTilemap.SetTile(
                new Vector3Int(firstWallCell.x, firstWallCell.y, 0),
                ResolveTileVariant(
                    wallVariants,
                    corridorWallTile,
                    firstWallCell,
                    firstWallSalt));
            wallTilemap.SetTile(
                new Vector3Int(secondWallCell.x, secondWallCell.y, 0),
                ResolveTileVariant(
                    wallVariants,
                    corridorWallTile,
                    secondWallCell,
                    secondWallSalt));
        }

        return true;
    }

    /// <summary>
    /// 책임 : 현재 연결 길이에 맞춰 선택된 장식 모듈의 모든 타일 레이어와 Pivot 기반 GroundProp을 복도 방향으로 변환해 구현한다.
    /// </summary>
    private bool TryBuildCorridorDecorations(
        Vector2Int firstSocketCell,
        RoomSocketData socket,
        int corridorLength,
        int layoutSeed,
        int connectionIndex,
        bool buildDecorationObjects)
    {
        if (corridorDecorationProfile == null || corridorLength <= 0)
            return true;

        CorridorDecorationAxis axis = IsHorizontalConnection(socket.direction)
            ? CorridorDecorationAxis.Horizontal
            : CorridorDecorationAxis.Vertical;
        List<CorridorDecorationPlacement> placements =
            CorridorDecorationComposer.Compose(
                corridorDecorationProfile,
                corridorLength,
                layoutSeed,
                connectionIndex,
                axis);
        for (int placementIndex = 0; placementIndex < placements.Count; placementIndex++)
        {
            CorridorDecorationPlacement placement = placements[placementIndex];
            if (placement.Module == null ||
                !TryBuildCorridorDecorationModule(
                    firstSocketCell,
                    socket,
                    corridorLength,
                    connectionIndex,
                    placementIndex,
                    placement,
                    buildDecorationObjects))
            {
                return false;
            }
        }

        return true;
    }

    private bool TryBuildCorridorDecorationModule(
        Vector2Int firstSocketCell,
        RoomSocketData socket,
        int corridorLength,
        int connectionIndex,
        int placementIndex,
        CorridorDecorationPlacement placement,
        bool buildDecorationObjects)
    {
        CorridorDecorationModuleSO module = placement.Module;
        if (placement.ForwardOffset < 0 ||
            placement.EndOffsetExclusive > corridorLength)
        {
            Debug.LogError(
                $"Corridor decoration '{module.ModuleId}' exceeds connection {connectionIndex} bounds.",
                module);
            return false;
        }

        RoomBuildData buildData = module.BuildData;
        for (int layerIndex = 0;
             layerIndex < RoomTileLayerContract.OrderedLayers.Count;
             layerIndex++)
        {
            RoomTileLayerKind layer = RoomTileLayerContract.OrderedLayers[layerIndex];
            List<RoomTileData> tiles = buildData.GetTiles(layer);
            if (tiles == null || tiles.Count == 0)
                continue;

            Tilemap target = GetTilemap(layer);
            if (target == null)
            {
                Debug.LogError(
                    $"Corridor decoration '{module.ModuleId}' uses {layer}, but the builder has no matching Tilemap.",
                    module);
                return false;
            }

            if (!TryPlaceCorridorDecorationTiles(
                    target,
                    tiles,
                    module,
                    firstSocketCell,
                    socket,
                    placement.ForwardOffset))
            {
                return false;
            }
        }

        return !buildDecorationObjects ||
               TryBuildCorridorDecorationObjects(
                   buildData.objectPlacements,
                   module,
                   firstSocketCell,
                   socket,
                   placement.ForwardOffset,
                   connectionIndex,
                   placementIndex);
    }

    private bool TryPlaceCorridorDecorationTiles(
        Tilemap target,
        IReadOnlyList<RoomTileData> tiles,
        CorridorDecorationModuleSO module,
        Vector2Int firstSocketCell,
        RoomSocketData socket,
        int forwardOffset)
    {
        Vector2Int direction = DirectionToVector(socket.direction);
        Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
        ResolveCorridorModuleBasis(
            module.Axis,
            direction,
            tangent,
            out Vector2Int basisX,
            out Vector2Int basisY);
        Matrix4x4 orientation = CreateCorridorOrientationMatrix(basisX, basisY);
        for (int tileIndex = 0; tileIndex < tiles.Count; tileIndex++)
        {
            RoomTileData tile = tiles[tileIndex];
            if (tile.tile == null)
                continue;

            if (!IsInsideCorridorModuleFootprint(tile.localCell, module))
            {
                Debug.LogError(
                    $"Corridor decoration '{module.ModuleId}' tile {tile.localCell} is outside " +
                    $"the canonical {GetCorridorModuleFootprintDescription(module)} footprint.",
                    module);
                return false;
            }

            Vector2Int worldCell = TransformCorridorModuleCell(
                firstSocketCell,
                direction,
                tangent,
                forwardOffset,
                tile.localCell,
                module.Axis);
            Vector3Int targetCell = new(worldCell.x, worldCell.y, 0);
            target.SetTile(targetCell, tile.tile);
            target.SetTileFlags(targetCell, TileFlags.None);
            target.SetTransformMatrix(targetCell, orientation);
        }

        return true;
    }

    private bool TryBuildCorridorDecorationObjects(
        IReadOnlyList<RoomObjectPlacementData> objectPlacements,
        CorridorDecorationModuleSO module,
        Vector2Int firstSocketCell,
        RoomSocketData socket,
        int forwardOffset,
        int connectionIndex,
        int modulePlacementIndex)
    {
        if (objectPlacements == null)
            return true;

        Vector2Int direction = DirectionToVector(socket.direction);
        Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
        ResolveCorridorModuleBasis(
            module.Axis,
            direction,
            tangent,
            out Vector2Int basisX,
            out Vector2Int basisY);
        int orientationSign = basisX.x * basisY.y - basisX.y * basisY.x;
        float basisXDegrees = Mathf.Atan2(basisX.y, basisX.x) * Mathf.Rad2Deg;
        GridLayout grid = floorTilemap.layoutGrid;
        Quaternion gridRotation = grid != null ? grid.transform.rotation : Quaternion.identity;
        Transform objectRoot = ResolveGeneratedObjectRoot();
        for (int objectIndex = 0; objectIndex < objectPlacements.Count; objectIndex++)
        {
            RoomObjectPlacementData objectPlacement = objectPlacements[objectIndex];
            if (objectPlacement.kind != RoomObjectKind.Prop || objectPlacement.prefab == null)
            {
                Debug.LogError(
                    $"Corridor decoration '{module.ModuleId}' object " +
                    $"'{objectPlacement.placementId}' must be a Prop with a prefab.",
                    module);
                return false;
            }

            if (!IsInsideCorridorModuleFootprint(
                    objectPlacement.localCell,
                    module))
            {
                Debug.LogError(
                    $"Corridor decoration '{module.ModuleId}' object " +
                    $"'{objectPlacement.placementId}' Pivot {objectPlacement.localCell} is outside " +
                    $"the canonical {GetCorridorModuleFootprintDescription(module)} footprint.",
                    module);
                return false;
            }

            Vector2Int worldCell = TransformCorridorModuleCell(
                firstSocketCell,
                direction,
                tangent,
                forwardOffset,
                objectPlacement.localCell,
                module.Axis);
            Vector3Int targetCell = new(worldCell.x, worldCell.y, 0);
            Vector2 orientedLocalOffset =
                (Vector2)basisX * objectPlacement.localOffset.x +
                (Vector2)basisY * objectPlacement.localOffset.y;
            Vector3 gridLocalOffset = new(
                orientedLocalOffset.x,
                orientedLocalOffset.y,
                0f);
            Vector3 worldOffset = grid != null
                ? grid.transform.TransformVector(gridLocalOffset)
                : gridLocalOffset;
            Vector3 worldPosition = floorTilemap.GetCellCenterWorld(targetCell) + worldOffset;
            float localRotation = orientationSign < 0
                ? -objectPlacement.localRotationDegrees
                : objectPlacement.localRotationDegrees;
            Quaternion worldRotation = gridRotation * Quaternion.Euler(
                0f,
                0f,
                basisXDegrees + localRotation);
            GameObject instance = Instantiate(
                objectPlacement.prefab,
                worldPosition,
                worldRotation,
                objectRoot);
            if (instance == null)
            {
                Debug.LogError(
                    $"Corridor decoration '{module.ModuleId}' object " +
                    $"'{objectPlacement.placementId}' could not be created.",
                    module);
                return false;
            }

            instance.name =
                $"CorridorObject_{connectionIndex}_{modulePlacementIndex}_{objectPlacement.placementId}";
            Vector3 sourceScale = objectPlacement.localScale == Vector3.zero
                ? objectPlacement.prefab.transform.localScale
                : objectPlacement.localScale;
            if (orientationSign < 0)
                sourceScale.y = -sourceScale.y;
            instance.transform.localScale = sourceScale;
            generatedRoomObjects.Add(instance);
            generatedRoomObjectsByStateId[
                CreateCorridorRuntimeStateId(
                    connectionIndex,
                    modulePlacementIndex,
                    objectPlacement.placementId)] = instance;
        }

        return true;
    }

    private static bool IsInsideCorridorModuleFootprint(
        Vector2Int localCell,
        CorridorDecorationModuleSO module)
    {
        if (module == null)
            return false;

        return module.Axis == CorridorDecorationAxis.Horizontal
            ? localCell.x >= 0 &&
              localCell.x < module.Length &&
              localCell.y >= -1 &&
              localCell.y <= RoomSocketGeometry.RequiredWidth
            : localCell.y >= 0 &&
              localCell.y < module.Length &&
              localCell.x >= -1 &&
              localCell.x <= RoomSocketGeometry.RequiredWidth;
    }

    private static string GetCorridorModuleFootprintDescription(
        CorridorDecorationModuleSO module)
    {
        return module.Axis == CorridorDecorationAxis.Horizontal
            ? $"x=0..{module.Length - 1}, y=-1..2"
            : $"x=-1..2, y=0..{module.Length - 1}";
    }

    private static Vector2Int TransformCorridorModuleCell(
        Vector2Int firstSocketCell,
        Vector2Int direction,
        Vector2Int tangent,
        int forwardOffset,
        Vector2Int localCell,
        CorridorDecorationAxis axis)
    {
        int forward = axis == CorridorDecorationAxis.Horizontal
            ? localCell.x
            : localCell.y;
        int lateral = axis == CorridorDecorationAxis.Horizontal
            ? localCell.y
            : localCell.x;
        return firstSocketCell +
               direction * (forwardOffset + forward + 1) +
               tangent * lateral;
    }

    private static void ResolveCorridorModuleBasis(
        CorridorDecorationAxis axis,
        Vector2Int direction,
        Vector2Int tangent,
        out Vector2Int basisX,
        out Vector2Int basisY)
    {
        if (axis == CorridorDecorationAxis.Horizontal)
        {
            basisX = direction;
            basisY = tangent;
            return;
        }

        basisX = tangent;
        basisY = direction;
    }

    private static Matrix4x4 CreateCorridorOrientationMatrix(
        Vector2Int basisX,
        Vector2Int basisY)
    {
        Matrix4x4 orientation = Matrix4x4.identity;
        orientation.m00 = basisX.x;
        orientation.m01 = basisY.x;
        orientation.m10 = basisX.y;
        orientation.m11 = basisY.y;
        return orientation;
    }

    /// <summary>
    /// 책임 : 같은 Seed로 재생성된 복도 GroundProp의 파괴·활성 상태를 연결/모듈/Pivot 배치 Id로 다시 찾게 한다.
    /// </summary>
    private static string CreateCorridorRuntimeStateId(
        int connectionIndex,
        int modulePlacementIndex,
        string objectPlacementId)
    {
        return $"corridor:{connectionIndex}:{modulePlacementIndex}:{objectPlacementId}";
    }

    private static TileBase ResolveTileVariant(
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

    private bool TryOpenSocket(
        int roomPlacementId,
        int socketIndex,
        Vector2Int worldStartCell,
        RoomSocketData socket)
    {
        long endpointKey = GetSocketEndpointKey(roomPlacementId, socketIndex);
        if (!generatedSocketBlockersByEndpoint.TryGetValue(endpointKey, out BoxCollider2D blocker) ||
            blocker == null)
        {
            return false;
        }

        int width = RoomSocketGeometry.ResolveWidth(socket);
        Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
        for (int cellIndex = 0; cellIndex < width; cellIndex++)
        {
            Vector2Int worldCell = worldStartCell + tangent * cellIndex;
            if (!wallTilemap.HasTile(new Vector3Int(worldCell.x, worldCell.y, 0)))
                return false;
        }

        for (int cellIndex = 0; cellIndex < width; cellIndex++)
        {
            Vector2Int worldCell = worldStartCell + tangent * cellIndex;
            wallTilemap.SetTile(new Vector3Int(worldCell.x, worldCell.y, 0), null);
        }

        blocker.enabled = false;
        generatedSocketBlockers.Remove(blocker);
        generatedSocketBlockersByEndpoint.Remove(endpointKey);

        if (Application.isPlaying)
            Destroy(blocker.gameObject);
        else
            DestroyImmediate(blocker.gameObject);

        return true;
    }

    private Vector3 GetSocketWorldCenter(Vector2Int worldStartCell, RoomSocketData socket)
    {
        int width = RoomSocketGeometry.ResolveWidth(socket);
        Vector2Int tangent = RoomSocketGeometry.GetTangent(socket.direction);
        Vector2Int worldEndCell = worldStartCell + tangent * (width - 1);
        Vector3 firstCenter = floorTilemap.GetCellCenterWorld(
            new Vector3Int(worldStartCell.x, worldStartCell.y, 0));
        Vector3 lastCenter = floorTilemap.GetCellCenterWorld(
            new Vector3Int(worldEndCell.x, worldEndCell.y, 0));
        return Vector3.Lerp(firstCenter, lastCenter, 0.5f);
    }

    private static long GetSocketEndpointKey(int roomPlacementId, int socketIndex)
    {
        return ((long)roomPlacementId << 32) | (uint)socketIndex;
    }

    private Transform ResolveGeneratedDoorRoot()
    {
        if (generatedDoorRoot != null)
            return generatedDoorRoot;

        GameObject root = new("GeneratedDoors");
        root.transform.SetParent(transform, false);
        generatedDoorRoot = root.transform;
        return generatedDoorRoot;
    }

    private Transform ResolveGeneratedSocketBlockerRoot()
    {
        if (generatedSocketBlockerRoot != null)
            return generatedSocketBlockerRoot;

        GameObject root = new("GeneratedSocketBlockers");
        root.transform.SetParent(transform, false);
        generatedSocketBlockerRoot = root.transform;
        return generatedSocketBlockerRoot;
    }

    private Transform ResolveGeneratedObjectRoot()
    {
        if (generatedObjectRoot != null)
            return generatedObjectRoot;

        GameObject root = new("GeneratedRoomObjects");
        root.transform.SetParent(transform, false);
        generatedObjectRoot = root.transform;
        return generatedObjectRoot;
    }

    private Transform ResolveGeneratedTravelEndpointRoot()
    {
        if (generatedTravelEndpointRoot != null)
            return generatedTravelEndpointRoot;

        GameObject root = new("GeneratedTravelEndpoints");
        root.transform.SetParent(transform, false);
        generatedTravelEndpointRoot = root.transform;
        return generatedTravelEndpointRoot;
    }

    private Transform ResolveGeneratedEncounterRoot()
    {
        if (generatedEncounterRoot != null)
            return generatedEncounterRoot;

        GameObject root = new("GeneratedRoomEncounters");
        root.transform.SetParent(transform, false);
        generatedEncounterRoot = root.transform;
        return generatedEncounterRoot;
    }

    private Transform ResolveGeneratedMapDiscoveryRoot()
    {
        if (generatedMapDiscoveryRoot != null)
            return generatedMapDiscoveryRoot;

        GameObject root = new("GeneratedMapDiscovery");
        root.transform.SetParent(transform, false);
        generatedMapDiscoveryRoot = root.transform;
        return generatedMapDiscoveryRoot;
    }

    private static bool TryGetPlacedSocket(
        DungeonLayoutResult layout,
        int roomPlacementId,
        int socketIndex,
        out Vector2Int worldCell,
        out RoomSocketData socket)
    {
        worldCell = default;
        socket = default;

        DungeonRoomPlacement placement = layout.GetRoom(roomPlacementId);
        if (placement == null)
            return false;

        List<RoomSocketData> sockets = placement.Template.LayoutData.sockets;
        if (sockets == null || socketIndex < 0 || socketIndex >= sockets.Count)
            return false;

        socket = sockets[socketIndex];
        worldCell = placement.Origin + socket.localCell;
        return true;
    }

    private static bool HasSpacedConnection(DungeonLayoutResult layout)
    {
        for (int i = 0; i < layout.Connections.Count; i++)
        {
            if (layout.Connections[i].CorridorLength > 0)
                return true;
        }

        return false;
    }

    private static RectInt ResolveLocalBounds(RoomLayoutData layout)
    {
        if (layout.localBounds.width > 0 && layout.localBounds.height > 0)
            return layout.localBounds;

        return new RectInt(Vector2Int.zero, layout.size);
    }

    private static bool IsHorizontalConnection(RoomSocketDirection direction)
    {
        return direction == RoomSocketDirection.Left || direction == RoomSocketDirection.Right;
    }

    private static RoomSocketDirection Opposite(RoomSocketDirection direction)
    {
        return direction switch
        {
            RoomSocketDirection.Up => RoomSocketDirection.Down,
            RoomSocketDirection.Right => RoomSocketDirection.Left,
            RoomSocketDirection.Down => RoomSocketDirection.Up,
            RoomSocketDirection.Left => RoomSocketDirection.Right,
            _ => direction
        };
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
}
