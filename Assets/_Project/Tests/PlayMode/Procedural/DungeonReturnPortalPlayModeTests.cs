#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

/// <summary>Verifies return selection, room gating, portal-only recovery timing, shared Hub arrival and cleanup without scene travel.</summary>
public sealed class DungeonReturnPortalPlayModeTests
{
    private const string Folder = "Assets/_Project/Prefabs/Map/Procedural/ReturnPortals/";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<Object> owned = new();
    private float oldTimeScale;
    [SetUp] public void Setup() { oldTimeScale = Time.timeScale; Time.timeScale = 1f; }
    [TearDown] public void TearDown()
    {
        foreach (var root in owned.OfType<GameObject>().Where(o => o != null).ToArray())
            foreach (var travel in root.GetComponentsInChildren<DungeonReturnTravel>(true)) travel.Cancel();
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear(); Time.timeScale = oldTimeScale;
    }
    private T Own<T>(T value) where T : Object { owned.Add(value); return value; }

    [UnityTest]
    public IEnumerator PortalArrival_PreservesBloomAcrossCompletionAndCancel_ThenUnlocksOnExpiry()
    {
        var player = MakePlayer();
        var system = StartBloom(player, out var state, out var data, out var definition);
        var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
        float remaining = data.RemainingSeconds;
        object owner = new();
        Assert.That(arrival.TryPlayPortalArrival(owner, player.Transform.position + Vector3.up, null), Is.True);
        Assert.That(state.IsBloomActive, Is.True, "Arrival preparation must not reset the active buff.");
        float deadline = Time.realtimeSinceStartup + 4f;
        while (arrival.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(arrival.IsPlaying, Is.False);
        Assert.That(state.IsBloomActive, Is.True);
        Assert.That(data.RemainingSeconds, Is.LessThan(remaining), "The existing scaled timer keeps running.");
        Assert.That(state.BlocksWeaponSwap, Is.True);
        Assert.That(system.GetCooldownRemaining(definition), Is.Zero);

        Assert.That(arrival.TryPlayPortalArrival(owner, player.Transform.position + Vector3.up, null), Is.True);
        arrival.CancelPortalArrival(owner);
        Assert.That(state.IsBloomActive, Is.True, "Cancelling travel must not cancel Bloom.");
        data.TickBloom(100f);
        deadline = Time.realtimeSinceStartup + 2f;
        while (state.BlocksWeaponSwap && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(state.BlocksWeaponSwap, Is.False, "The preserved ability must still release its swap lock.");
        Assert.That(system.GetCooldownRemaining(definition), Is.GreaterThan(0f));
    }

    [Test]
    public void ScriptedArrival_StillCleansBloomAndSwapLock()
    {
        var player = MakePlayer();
        StartBloom(player, out var state, out _, out _);
        var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
        object owner = new();
        Assert.That(arrival.TryPlayScriptedArrival(owner, null, () => true), Is.True);
        Assert.That(state.IsBloomActive, Is.False);
        Assert.That(state.BlocksWeaponSwap, Is.False);
        arrival.CancelPortalArrival(owner);
    }

    private UnityGAS.AbilitySystem StartBloom(TestPlayerInteractor player,
        out FloweringRuntimeState state, out FloweringRuntimeData data, out UnityGAS.AbilityDefinition definition)
    {
        var root = player.Transform.gameObject;
        var system = root.AddComponent<UnityGAS.AbilitySystem>();
        var inventory = root.AddComponent<WeaponInventory2D>();
        data = new FloweringRuntimeData();
        ((WeaponRuntimeData[])Get(inventory, "runtimeSlots"))[0] = data;
        ((WeaponEquipRuntime)Get(inventory, "equipRuntime")).Initialize(0, null);
        state = FloweringRuntimeState.GetOrAdd(system);
        Set(state, "presentation", new SilentBloomPresentation());
        var bloom = Own(ScriptableObject.CreateInstance<FloweringBloomData>());
        Set(bloom, "durationSeconds", 20f);
        definition = Own(ScriptableObject.CreateInstance<UnityGAS.AbilityDefinition>());
        definition.logic = Own(ScriptableObject.CreateInstance<AbilityLogic_FloweringBloom>());
        definition.sourceObject = bloom;
        definition.startCooldownOnEnd = true;
        definition.cooldown = 240f;
        var spec = system.GiveAbility(definition);
        var routine = system.StartCoroutine(new UnityGAS.AbilityExecutionCoordinator().RunParallel(system, spec, null));
        typeof(UnityGAS.AbilitySystem).GetMethod("AttachParallelExecutionCoroutine", Private)
            .Invoke(system, new object[] { spec, routine });
        Assert.That(state.IsBloomActive, Is.True);
        return system;
    }

    private sealed class SilentBloomPresentation : IFloweringBloomPresentation
    {
        public void Initialize(GameObject owner, FloweringBloomData data) { }
        public IEnumerator PlayCutIn(UnityGAS.AbilitySystem system, UnityGAS.AbilitySpec spec, FloweringBloomData data) { yield break; }
        public IEnumerator PlayBloomEndTransition(UnityGAS.AbilitySpec spec, FloweringBloomData data) { yield break; }
        public void BeginActiveBloom(FloweringBloomData data) { }
        public void Release() { }
    }

    [TestCase(RoomSocketDirection.Up)]
    [TestCase(RoomSocketDirection.Right)]
    [TestCase(RoomSocketDirection.Down)]
    [TestCase(RoomSocketDirection.Left)]
    public void ReturnOutline_FollowsSelectedDirection_AndClearsOnHide(RoomSocketDirection direction)
    {
        var root = Own(Object.Instantiate(Load("DungeonReturnPortal")));
        var portal = root.GetComponent<DungeonReturnPortal>();
        var view = root.GetComponentInChildren<DungeonReturnPortalView>(true);
        view.SelectDirection(direction);
        view.Open(true);
        var renderer = root.GetComponentsInChildren<SpriteRenderer>(true)
            .Single(r => r.gameObject.activeInHierarchy);
        Assert.That(renderer.sharedMaterial.HasProperty("_OutlineEnabled"), Is.True);
        var properties = new MaterialPropertyBlock();
        properties.SetFloat("_OutlineThickness", 3f);
        renderer.SetPropertyBlock(properties);
        portal.OnHighlight();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.EqualTo(1f));
        Assert.That(properties.GetFloat("_OutlineThickness"), Is.EqualTo(3f));
        portal.OnUnHighlight();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
        portal.OnHighlight();
        view.ShrinkAndHide(0.2f);
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
        portal.OnHighlight();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero, "Closing portal must not highlight");
        view.Open(true);
        portal.OnHighlight();
        root.SetActive(false);
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
    }

    [Test]
    public void BossShortcutOutline_ClearsOnClose_AndOpeningCannotHighlight()
    {
        var root = Own(Object.Instantiate(Load("DungeonBossShortcut")));
        var view = root.GetComponent<DungeonReturnPortalView>();
        var portal = root.GetComponent<DungeonReturnPortal>();
        var renderer = root.GetComponentInChildren<SpriteRenderer>(true);
        Assert.That(renderer.sharedMaterial.HasProperty("_OutlineEnabled"), Is.True);
        view.SelectDirection(RoomSocketDirection.Up);
        view.Open();
        portal.OnHighlight();
        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
        view.Open(true);
        portal.OnHighlight();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.EqualTo(1f));
        view.Close();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
    }

    [Test]
    public void SceneTravelOutline_UsesBodyWithoutHighlightTarget_AndClearsOnDisable()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Map/Procedural/ProceduralSceneTravelPortal.prefab");
        var root = Own(Object.Instantiate(prefab));
        var portal = root.GetComponent<SceneTravelInteractable>();
        var renderer = root.GetComponent<SpriteRenderer>();
        Assert.That(renderer.sharedMaterial.HasProperty("_OutlineEnabled"), Is.True);
        Assert.That(Get(portal, "highlightTarget"), Is.Null);
        var properties = new MaterialPropertyBlock();
        portal.OnHighlight();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.EqualTo(1f));
        portal.OnPlayerLeave();
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
        portal.OnHighlight();
        portal.enabled = false;
        renderer.GetPropertyBlock(properties);
        Assert.That(properties.GetFloat("_OutlineEnabled"), Is.Zero);
    }

    [UnityTest]
    public IEnumerator BossShortcut_BuilderPersistsUnlock_TravelsToBoss_AndKeepsReturnsUsable()
    {
        var builder = MakeBuilder();
        builder.EditorConfigureBossShortcut(Load("DungeonBossShortcut").GetComponent<DungeonReturnPortal>(),
            Load("DungeonBossShortcutTravelRig").GetComponent<DungeonReturnTravel>());
        var layout = MakeLayout(RoomType.Boss);
        Assert.That(builder.TryBuild(layout), Is.True);
        var portal = (DungeonReturnPortal)Get(builder, "bossShortcut");
        Assert.That(portal, Is.Not.Null);
        Assert.That(portal.transform.position.x, Is.InRange(2f, 5f));
        typeof(DungeonRoomBuilder).GetMethod("NotifyReturnRoomEntered", Private).Invoke(builder, new object[] { 0 });
        Assert.That(portal.IsRevealed, Is.False);
        typeof(DungeonRoomBuilder).GetMethod("NotifyReturnRoomEntered", Private).Invoke(builder, new object[] { 1 });
        Assert.That(portal.IsRevealed, Is.True);
        var states = builder.CaptureGeneratedObjectStates();
        Assert.That(states.Count(s => s.stateId == "boss-shortcut" && s.isActive), Is.EqualTo(1));
        Assert.That(builder.TryBuild(layout), Is.True);
        builder.RestoreGeneratedObjectStates(states);
        portal = (DungeonReturnPortal)Get(builder, "bossShortcut");
        Assert.That(portal.IsRevealed, Is.True);
        yield return new WaitForSecondsRealtime(0.4f);
        var player = MakePlayer();
        var travel = (DungeonReturnTravel)Get(builder, "bossShortcutTravel");
        var arrival = (DungeonReturnPortalView)Get(travel, "arrivalPortal");
        Assert.That((string)Get(arrival, "idleState"), Is.EqualTo("BluePortal"));
        Assert.That(arrival.GetComponentsInChildren<Animator>(true).All(a => a.runtimeAnimatorController.name == "BluePortal"), Is.True);
        var returnArrival = (DungeonReturnPortalView)Get(builder.ReturnTravel, "arrivalPortal");
        Assert.That((string)Get(returnArrival, "idleState"), Is.EqualTo("OrangePortal"));
        var originalReturn = builder.GeneratedReturnPortals[0];
        originalReturn.RestoreRevealed(true);
        Physics2D.SyncTransforms();
        Assert.That(originalReturn.CanInteract(player), Is.True, "BluePortal trigger must not block the Start landing.");
        Assert.That(travel.LandingPoint.position.x, Is.GreaterThan(10f));
        Assert.That(travel.TryTravel(portal, player), Is.True);
        float deadline = Time.realtimeSinceStartup + 8f;
        bool sawBlueArrival = false;
        while (travel.IsTravelling && Time.realtimeSinceStartup < deadline)
        {
            var visibleAnimator = arrival.GetComponentInChildren<Animator>();
            if (visibleAnimator != null && visibleAnimator.GetCurrentAnimatorStateInfo(0).IsName("BluePortal")) sawBlueArrival = true;
            yield return null;
        }
        Assert.That(sawBlueArrival, Is.True, "Boss arrival must actually play BluePortal during travel.");
        Assert.That(travel.IsTravelling, Is.False);
        Assert.That(Vector2.Distance(player.Transform.position, travel.LandingPoint.position), Is.LessThan(0.01f));
        Assert.That(builder.TryBuild(layout, DungeonBuildOptions.VisualOnly), Is.True);
        Assert.That((DungeonReturnPortal)Get(builder, "bossShortcut") == null, Is.True);
    }

    [UnityTest]
    public IEnumerator BossShortcut_OnlyBossVisitUnlocksAndStateRestores()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "DungeonBossShortcut.prefab");
        Assert.That(prefab, Is.Not.Null);
        var root = Own(Object.Instantiate(prefab));
        var portal = root.GetComponent<DungeonReturnPortal>();
        portal.Configure(null, 42, null, true, RoomSocketDirection.Up, isBossShortcut: true);
        yield return null;
        Assert.That(portal.IsRevealed, Is.False);
        portal.NotifyRoomEntered(1);
        yield return null;
        Assert.That(portal.IsRevealed, Is.False);
        portal.NotifyRoomEntered(42);
        Assert.That(portal.IsRevealed, Is.True);
        portal.NotifyRoomEntered(42);
        yield return new WaitForSecondsRealtime(0.4f);
        var animator = root.GetComponentInChildren<Animator>();
        Assert.That(animator, Is.Not.Null);
        Assert.That(animator.runtimeAnimatorController.name, Is.EqualTo("BluePortal"));
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("BluePortal"), Is.True);
        Assert.That(portal.GetInteractDescription(), Is.EqualTo(GameText.Get("interaction.dungeonreturnportal.boss_shortcut", "보스 방으로 이동")));
        var restored = Own(Object.Instantiate(prefab)).GetComponent<DungeonReturnPortal>();
        restored.Configure(null, 42, null, true, RoomSocketDirection.Up, isBossShortcut: true);
        restored.RestoreRevealed(true);
        Assert.That(restored.IsRevealed, Is.True);
    }

    [UnityTest]
    public IEnumerator EncounterHide_ShrinksOnceAndCanReopen()
    {
        var root = Own(new GameObject("ShrinkPortalView"));
        var visual = new GameObject("Up").transform;
        visual.SetParent(root.transform, false);
        visual.localScale = new Vector3(2f, 3f, 1f);
        var view = root.AddComponent<DungeonReturnPortalView>();
        view.EditorConfigure(visual, null, null, null);
        view.SelectDirection(RoomSocketDirection.Up);
        view.Open(true);
        view.ShrinkAndHide(0.4f);
        Assert.That(visual.gameObject.activeSelf, Is.True);
        yield return null;
        yield return null;
        Assert.That(visual.localScale.x, Is.LessThan(2f));
        view.ShrinkAndHide(10f);
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.That(visual.gameObject.activeSelf, Is.False, "Repeated requests must not restart shrinking.");
        view.Open(true);
        Assert.That(visual.localScale, Is.EqualTo(new Vector3(2f, 3f, 1f)));
        view.ShrinkAndHide(1f);
        yield return null;
        view.Open(true);
        yield return null;
        Assert.That(visual.gameObject.activeSelf, Is.True);
        Assert.That(visual.localScale, Is.EqualTo(new Vector3(2f, 3f, 1f)));
    }

    [UnityTest]
    public IEnumerator DeathReturn_IsOneShotAndDoesNotCompleteTutorial()
    {
        var player = MakePlayer();
        var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
        int completed = 0;
        arrival.PresentationCompleted += _ => completed++;
        PlayerHubSpawnPresentation2D.RequestDeathReturn(player.Transform.gameObject.scene.name);
        try
        {
            arrival.TryPlayIfEligible();
            Assert.That(arrival.IsPlaying, Is.True, "Explicit death return bypasses the tutorial/Hub gate.");
            float timeout = Time.realtimeSinceStartup + 5f;
            while (arrival.IsPlaying && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(arrival.IsPlaying, Is.False);
            Assert.That(completed, Is.Zero);
            arrival.TryPlayIfEligible();
            Assert.That(arrival.IsPlaying, Is.False);
            Assert.That(typeof(PlayerHubSpawnPresentation2D).GetField("pendingDeathReturnScene",
                BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), Is.Null);
        }
        finally { PlayerHubSpawnPresentation2D.RequestDeathReturn(null); }
    }

    [TestCase(RoomSocketDirection.Up, 2.2f, 1.2f)]
    [TestCase(RoomSocketDirection.Down, 2.2f, 1.2f)]
    [TestCase(RoomSocketDirection.Left, 1.2f, 2.2f)]
    [TestCase(RoomSocketDirection.Right, 1.2f, 2.2f)]
    public void InteractionCapsule_AlignsToWallWithoutAccumulatingSize(RoomSocketDirection direction, float width, float height)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "DungeonReturnPortal.prefab");
        var root = Own(Object.Instantiate(prefab));
        var portal = root.GetComponent<DungeonReturnPortal>();
        var capsule = root.GetComponent<CapsuleCollider2D>();
        Assert.That(capsule, Is.Not.Null);
        portal.Configure(null, 1, null, true, RoomSocketDirection.Left);
        portal.Configure(null, 1, null, true, direction);
        portal.Configure(null, 1, null, true, direction);
        Assert.That(capsule.size, Is.EqualTo(new Vector2(width, height)));
        Assert.That(capsule.direction, Is.EqualTo(width > height ? CapsuleDirection2D.Horizontal : CapsuleDirection2D.Vertical));
        Assert.That(capsule.isTrigger, Is.True);
        Assert.That(capsule.enabled, Is.False);
        Assert.That(root.transform.localScale, Is.EqualTo(Vector3.one));
    }

    [Test]
    public void CenterPlacement_IsStableAndUsesNearestSafeReachableCell()
    {
        var bounds = new RectInt(0, 0, 7, 7);
        var cells = DungeonReturnPortalPlacement.Reachable(bounds, Vector2Int.zero, _ => true);
        Assert.That(DungeonReturnPortalPlacement.TryChooseCenter(cells, bounds.center, _ => true, out var center), Is.True);
        Assert.That(center, Is.EqualTo(new Vector2Int(3, 3)));
        bool Clear(Vector2Int cell) => cell != center;
        Assert.That(DungeonReturnPortalPlacement.TryChooseCenter(cells, bounds.center, Clear, out var alternative), Is.True);
        Assert.That(alternative, Is.EqualTo(new Vector2Int(2, 3)));
        cells.Reverse();
        DungeonReturnPortalPlacement.TryChooseCenter(cells, bounds.center, Clear, out var reversed);
        Assert.That(reversed, Is.EqualTo(alternative));
        Assert.That(DungeonReturnPortalPlacement.TryChooseCenter(cells, bounds.center, _ => false, out _), Is.False);
    }

    [Test]
    public void CenterPlacement_RejectsDisconnectedCenterIsland()
    {
        var bounds = new RectInt(0, 0, 9, 9);
        var cells = DungeonReturnPortalPlacement.Reachable(bounds, Vector2Int.zero, c => c.x != 3);
        Assert.That(DungeonReturnPortalPlacement.TryChooseCenter(cells, bounds.center, _ => true, out var chosen), Is.True);
        Assert.That(chosen, Is.EqualTo(new Vector2Int(2, 4)));
    }

    [TestCase(true, 13.5f)]
    [TestCase(false, 15.5f)]
    public void Builder_CenterIsDefaultAndLegacyWallPlacementIsOptional(bool center, float expectedX)
    {
        var builder = MakeBuilder();
        Assert.That((bool)Get(builder, "preferReturnPortalRoomCenter"), Is.True);
        Set(builder, "preferReturnPortalRoomCenter", center);
        Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        Assert.That(builder.GeneratedReturnPortals.Count, Is.EqualTo(1));
        Assert.That(builder.GeneratedReturnPortals[0].transform.position,
            Is.EqualTo(new Vector3(expectedX, 3.5f)));
    }

    [TestCase(false, 0f)]
    [TestCase(true, 0f)]
    [TestCase(true, 1f)]
    public void Builder_CenterAvoidsSolidPropsAndChestInteractionTriggers(bool chest, float offset)
    {
        var obstacle = Own(new GameObject("CenterObstacle"));
        obstacle.transform.position = new Vector3(13.5f + offset, 3.5f);
        var collider = obstacle.AddComponent<BoxCollider2D>();
        collider.size = Vector2.one;
        collider.isTrigger = chest;
        if (chest)
        {
            obstacle.AddComponent<TreasureChest>();
            obstacle.AddComponent<ChestInteractable>();
        }
        var builder = MakeBuilder();
        Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        Assert.That(builder.GeneratedReturnPortals.Count, Is.EqualTo(1));
        Assert.That(builder.GeneratedReturnPortals[0].transform.position, Is.Not.EqualTo(new Vector3(13.5f, 3.5f)),
            "Even a clear center must reject overlap with the wider interaction capsule.");
        Assert.That(Vector2.Distance(builder.GeneratedReturnPortals[0].transform.position,
            obstacle.transform.position), Is.GreaterThanOrEqualTo(1f));
    }

    [Test]
    public void Builder_PortalPlacementAvoidsHoleTilesEvenWithoutPhysicsCollider()
    {
        var builder = MakeBuilder();
        builder.EditorConfigureReturnPortals(null, null);
        var layout = MakeLayout();
        Assert.That(builder.TryBuild(layout), Is.True);
        var hole = new GameObject("Hole", typeof(Tilemap));
        hole.transform.SetParent(builder.transform, false);
        var tiles = hole.GetComponent<Tilemap>();
        builder.EditorAssignHoleTilemap(tiles);
        var tile = Own(ScriptableObject.CreateInstance<Tile>());
        tiles.SetTile(new Vector3Int(13, 3), tile);
        builder.EditorConfigureReturnPortals(Load("DungeonReturnPortal").GetComponent<DungeonReturnPortal>(),
            Load("DungeonReturnTravelRig").GetComponent<DungeonReturnTravel>());
        Assert.That((bool)typeof(DungeonRoomBuilder).GetMethod("TryBuildReturnPortals", Private)
            .Invoke(builder, new object[] { layout }), Is.True);
        Assert.That(builder.GeneratedReturnPortals.Count, Is.EqualTo(1));
        var position = builder.GeneratedReturnPortals[0].transform.position;
        Assert.That(tiles.HasTile(tiles.WorldToCell(position)), Is.False);
        Assert.That(Vector2.Distance(position, new Vector2(13.5f, 3.5f)), Is.GreaterThanOrEqualTo(1f));
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public void Builder_RespectsSafeGuideAndFallsBackFromUnreachableGuide(bool outside, bool overlapsEntrance)
    {
        var builder = MakeBuilder();
        builder.EditorConfigureReturnPortals(null, null);
        var layout = MakeLayout();
        Assert.That(builder.TryBuild(layout), Is.True);
        var guide = Own(new GameObject("PortalGuide"));
        guide.transform.position = outside ? new Vector3(100f, 100f) :
            overlapsEntrance ? new Vector3(12.5f, 2.5f) : new Vector3(14.5f, 2.5f);
        guide.AddComponent<ProceduralRoomAnchor>().EditorConfigure("ReturnPortal_Down", ProceduralRoomAnchorScope.LocalRoom);
        var objects = (Dictionary<int, List<GameObject>>)Get(builder, "generatedRoomObjectsByPlacement");
        if (!objects.TryGetValue(1, out var entries)) objects[1] = entries = new List<GameObject>();
        entries.Add(guide);
        builder.EditorConfigureReturnPortals(Load("DungeonReturnPortal").GetComponent<DungeonReturnPortal>(),
            Load("DungeonReturnTravelRig").GetComponent<DungeonReturnTravel>());
        Assert.That((bool)typeof(DungeonRoomBuilder).GetMethod("TryBuildReturnPortals", Private)
            .Invoke(builder, new object[] { layout }), Is.True);
        Assert.That(builder.GeneratedReturnPortals.Count, Is.EqualTo(1));
        var portal = builder.GeneratedReturnPortals[0];
        bool fallback = outside || overlapsEntrance;
        Assert.That(portal.transform.position, Is.EqualTo(fallback ? new Vector3(13.5f, 3.5f) : guide.transform.position));
        Assert.That(portal.name, Does.EndWith(fallback ? "Right" : "Down"));
    }

    [Test]
    public void Builder_NoSafeFloorSkipsPortalWithoutFailingDungeon()
    {
        var obstacle = Own(new GameObject("BlockedRoom", typeof(BoxCollider2D)));
        obstacle.transform.position = new Vector3(13.5f, 3.5f);
        obstacle.GetComponent<BoxCollider2D>().size = new Vector2(7f, 7f);
        var builder = MakeBuilder();
        Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        Assert.That(builder.GeneratedReturnPortals, Is.Empty);
    }

    [TestCase(RoomSocketDirection.Left, 5, 3)]
    [TestCase(RoomSocketDirection.Right, 1, 3)]
    [TestCase(RoomSocketDirection.Down, 3, 5)]
    [TestCase(RoomSocketDirection.Up, 3, 1)]
    public void OppositeWall_FollowsEntranceDirection(RoomSocketDirection direction, int x, int y)
    {
        RectInt bounds = new(1, 1, 5, 5);
        Vector2Int entrance = new Vector2Int(3, 3) + DungeonReturnPortalPlacement.Direction(direction) * 2;
        var cells = DungeonReturnPortalPlacement.Reachable(bounds, entrance, c => true);
        Assert.That(DungeonReturnPortalPlacement.TryChooseOppositeWall(cells, entrance, direction,
            c => !bounds.Contains(c), c => true, out Vector2Int chosen), Is.True);
        Assert.That(chosen, Is.EqualTo(new Vector2Int(x, y)));
    }

    [Test]
    public void Reachability_DoesNotSelectDisconnectedIsland_OrBlockedCandidate()
    {
        var bounds = new RectInt(0, 0, 9, 7);
        var cells = DungeonReturnPortalPlacement.Reachable(bounds, new Vector2Int(1, 3), c => c.x != 4);
        Assert.That(cells.All(c => c.x < 4), Is.True);
        Assert.That(DungeonReturnPortalPlacement.TryChooseOppositeWall(cells, new Vector2Int(1, 3),
            RoomSocketDirection.Left, c => c.x == 4, c => c.y != 3, out var chosen), Is.True);
        Assert.That(chosen.x, Is.EqualTo(3));
        Assert.That(chosen.y, Is.Not.EqualTo(3));
        Assert.That(DungeonReturnPortalPlacement.TryChooseOppositeWall(cells, Vector2Int.zero,
            RoomSocketDirection.Left, c => true, c => false, out _), Is.False);
    }

    [TestCase(RoomSocketDirection.Left, 5, 3)]
    [TestCase(RoomSocketDirection.Right, 1, 3)]
    [TestCase(RoomSocketDirection.Down, 3, 5)]
    [TestCase(RoomSocketDirection.Up, 3, 1)]
    public void OppositeWall_UsesCenterDespiteOffCenterEntrance(RoomSocketDirection direction, int x, int y)
    {
        var bounds = new RectInt(1, 1, 5, 5);
        Vector2Int outward = DungeonReturnPortalPlacement.Direction(direction);
        var tangent = new Vector2Int(-outward.y, outward.x);
        Vector2Int entrance = new Vector2Int(3, 3) + outward * 2 + tangent * 2;
        var cells = DungeonReturnPortalPlacement.Reachable(bounds, entrance, _ => true);
        Assert.That(DungeonReturnPortalPlacement.TryChooseOppositeWall(cells, entrance, direction,
            c => !bounds.Contains(c), _ => true, out var chosen), Is.True);
        Assert.That(chosen, Is.EqualTo(new Vector2Int(x, y)));
        cells.Reverse();
        DungeonReturnPortalPlacement.TryChooseOppositeWall(cells, entrance, direction,
            c => !bounds.Contains(c), _ => true, out var reversed);
        Assert.That(reversed, Is.EqualTo(chosen));
    }

    [Test]
    public void OppositeWall_UsesLongestContinuousSegmentNotBoundsCenter()
    {
        var cells = new List<Vector2Int>();
        for (int y = 0; y < 9; y++) if (y != 3 && y != 4) cells.Add(new Vector2Int(5, y));
        Assert.That(DungeonReturnPortalPlacement.TryChooseOppositeWall(cells, Vector2Int.zero,
            RoomSocketDirection.Left, _ => true, _ => true, out var chosen), Is.True);
        Assert.That(chosen, Is.EqualTo(new Vector2Int(5, 6)));
    }

    [Test]
    public void Builder_UsesActualConnections_PersistsReveal_AndSkipsVisualPreview()
    {
        DungeonLayoutResult layout = MakeLayout();
        var builder = MakeBuilder();
        Assert.That(builder.TryBuild(layout), Is.True);
        Assert.That(builder.GeneratedReturnPortals.Count, Is.EqualTo(1));
        var portal = builder.GeneratedReturnPortals[0];
        Assert.That(portal.RoomPlacementId, Is.EqualTo(1));
        Assert.That(portal.IsRevealed, Is.False);
        portal.NotifyRoomEntered(1);
        var states = builder.CaptureGeneratedObjectStates();
        Assert.That(states.Single(s => s.stateId == "return-portal:1").isActive, Is.True);
        Assert.That(builder.TryBuild(layout), Is.True);
        builder.RestoreGeneratedObjectStates(states);
        Assert.That(builder.GeneratedReturnPortals[0].IsRevealed, Is.True);
        Assert.That(builder.TryBuild(layout, DungeonBuildOptions.VisualOnly), Is.True);
        Assert.That(builder.GeneratedReturnPortals, Is.Empty);
        Assert.That(builder.ReturnTravel == null, Is.True);
    }

    [UnityTest]
    public IEnumerator CombatPortal_WaitsForFinalWavePendingHoldsAndSplitFamily()
    {
        var group = Own(new GameObject("Group")).AddComponent<MonsterSpawnRoomGroup>();
        var portal = Own(Object.Instantiate(Load("DungeonReturnPortal"))).GetComponent<DungeonReturnPortal>();
        portal.Configure(null, 1, group, false, RoomSocketDirection.Up);
        portal.NotifyRoomEntered(1);
        Set(group, "roomEntrySpawnStarted", true);
        Set(group, "roomWavesCompleted", true);
        group.PushEncounterHold();
        Set(group, "pendingRoomEntrySpawnCount", 1);
        var member = Own(new GameObject("SplitParent"));
        group.NotifyMonsterSpawned(member);
        var units = (IList)typeof(MonsterSpawnRoomGroup).GetField("runtimeSpawnedMonsterUnits", Private).GetValue(group);
        var child = Own(new GameObject("SplitSurvivor"));
        units[0].GetType().GetMethod("AddMember").Invoke(units[0], new object[] { child });
        Object.DestroyImmediate(member);
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.That(portal.IsRevealed, Is.False);
        group.PopEncounterHold(); Set(group, "pendingRoomEntrySpawnCount", 0);
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.That(portal.IsRevealed, Is.False);
        Object.DestroyImmediate(child);
        yield return new WaitForSecondsRealtime(0.6f);
        Assert.That(portal.IsRevealed, Is.True);
    }

    [UnityTest]
    public IEnumerator EventPortal_WaitsForBasicWaves_AndHidesDuringBellCombat()
    {
        var group = Own(new GameObject("EventGroup")).AddComponent<MonsterSpawnRoomGroup>();
        var portal = Own(Object.Instantiate(Load("DungeonReturnPortal"))).GetComponent<DungeonReturnPortal>();
        portal.Configure(null, 3, group, true, RoomSocketDirection.Down);
        portal.NotifyRoomEntered(2);
        Assert.That(portal.IsRevealed, Is.False);
        portal.NotifyRoomEntered(3);
        Assert.That(portal.IsRevealed, Is.False, "Entry before scheduling must not expose the portal.");
        Set(group, "roomEntrySpawnStarted", true);
        Set(group, "pendingRoomEntrySpawnCount", 1);
        yield return null;
        Assert.That(portal.IsRevealed, Is.False, "Delayed basic spawns still own the encounter.");
        portal.RestoreRevealed(true);
        Assert.That(portal.IsRevealed, Is.False, "A saved reveal cannot bypass pending combat.");
        Set(group, "pendingRoomEntrySpawnCount", 0);
        yield return null;
        Assert.That(portal.IsRevealed, Is.False, "Zero live monsters between waves is not completion.");
        Set(group, "roomWavesCompleted", true);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(portal.IsRevealed, Is.True);
        Assert.That(portal.EncounterBusy, Is.False);
        group.PushEncounterHold();
        Assert.That(portal.EncounterBusy, Is.True);
        yield return null;
        Assert.That(portal.IsRevealed, Is.False);
        Assert.That(portal.GetComponent<Collider2D>().enabled, Is.False);
        group.PopEncounterHold();
        Assert.That(portal.EncounterBusy, Is.False);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(portal.IsRevealed, Is.True);
    }

    [UnityTest]
    public IEnumerator Travel_RejectsDuplicate_AndCancellingRestoresPlayerPhysicsAndVisuals()
    {
        var builder = MakeBuilder(); Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        var player = MakePlayer();
        var portal = builder.GeneratedReturnPortals[0]; portal.RestoreRevealed(true);
        Assert.That(portal.CanInteract(player), Is.True, TravelDiagnostic(builder.ReturnTravel, player));
        Assert.That(builder.ReturnTravel.TryTravel(portal, player), Is.True, TravelDiagnostic(builder.ReturnTravel, player));
        Assert.That(builder.ReturnTravel.TryTravel(portal, player), Is.False);
        var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
        float until = Time.realtimeSinceStartup + 3f;
        while (!arrival.IsPlaying && Time.realtimeSinceStartup < until) yield return null;
        Assert.That(arrival.IsPlaying, Is.True);
        yield return null;
        builder.ReturnTravel.Cancel();
        Assert.That(builder.ReturnTravel.IsTravelling, Is.False);
        Assert.That(player.Transform.Find("Render").localPosition, Is.EqualTo(Vector3.zero));
        Assert.That(player.Transform.Find("Render").GetComponent<Renderer>().forceRenderingOff, Is.False);
        Assert.That(player.Transform.GetComponent<Collider2D>().enabled, Is.True);
        Assert.That(player.Transform.GetComponent<PlayerTargetabilityBlocker>().IsTargetable, Is.True);
        Assert.That(arrival.IsPlaying, Is.False);
        Assert.That(player.Transform.rotation, Is.EqualTo(Quaternion.identity));
        Assert.That(player.Transform.GetComponent<Rigidbody2D>().simulated, Is.True);
        Assert.That(player.Transform.Find("Shadow").localScale, Is.EqualTo(Vector3.one));
    }

    [UnityTest]
    public IEnumerator Travel_FinishesAtStartWithoutReload_AndCanBeUsedAgain()
    {
        var builder = MakeBuilder(); Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        var player = MakePlayer();
        var portal = builder.GeneratedReturnPortals[0]; portal.RestoreRevealed(true);
        var scene = player.Transform.gameObject.scene;
        Assert.That(builder.ReturnTravel.TryTravel(portal, player), Is.True);
        float until = Time.realtimeSinceStartup + 4f;
        while (builder.ReturnTravel.IsTravelling && Time.realtimeSinceStartup < until) yield return null;
        Assert.That(builder.ReturnTravel.IsTravelling, Is.False);
        Assert.That(player.Transform.gameObject.scene, Is.EqualTo(scene));
        Assert.That(Vector2.Distance(player.Transform.position, builder.ReturnTravel.LandingPoint.position), Is.LessThan(0.01f));
        Assert.That(player.Transform.Find("Render").localPosition, Is.EqualTo(Vector3.zero));
        Assert.That(portal.CanInteract(player), Is.True);
        Assert.That(builder.ReturnTravel.TryTravel(portal, player), Is.True);
        builder.ReturnTravel.Cancel();
    }

    [Test]
    public void UnsafeLanding_AndNonIdlePlayer_BlockTravelBeforeLocking()
    {
        var builder = MakeBuilder(); Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        var player = MakePlayer(); var portal = builder.GeneratedReturnPortals[0]; portal.RestoreRevealed(true);
        player.SetInteractState(InteractState.Talking);
        Assert.That(portal.CanInteract(player), Is.False);
        player.SetInteractState(InteractState.Idle);
        var obstacle = Own(new GameObject("LandingBlocker", typeof(BoxCollider2D)));
        obstacle.transform.position = builder.ReturnTravel.LandingPoint.position;
        Physics2D.SyncTransforms();
        Assert.That(portal.CanInteract(player), Is.False);
        Assert.That(builder.ReturnTravel.IsTravelling, Is.False);
    }

    [Test]
    public void AuthoredAssets_HaveDirectionalBindings_AndSharedPlayerArrival()
    {
        foreach (string name in new[] { "DungeonReturnPortal", "DungeonReturnTravelRig" })
        {
            GameObject prefab = Load(name);
            Assert.That(prefab.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.EqualTo(4));
            // Art is supplied by the user after installation; do not require empty slots.
            Assert.That(prefab.GetComponentsInChildren<Animator>(true).Length, Is.EqualTo(4));
            var view = prefab.GetComponentInChildren<DungeonReturnPortalView>(true);
            foreach (string direction in new[] { "up", "right", "down", "left" })
                Assert.That(Get(view, direction), Is.Not.Null);
            Assert.That(prefab.GetComponent<ScenePortal>(), Is.Null);
        }
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PF Player.prefab");
        Assert.That(player.GetComponent<PlayerPortalArrivalVisual2D>().IsConfigured, Is.True);
        Assert.That(player.GetComponent<PlayerHubSpawnPresentation2D>(), Is.Not.Null);
        var arrival = Load("DungeonReturnTravelRig").GetComponentInChildren<DungeonReturnPortalView>(true);
        foreach (string direction in new[] { "up", "right", "down", "left" })
        {
            var arrivalRoot = (Transform)Get(arrival, direction);
            Assert.That(arrivalRoot.GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
            Assert.That(arrivalRoot.GetComponent<Animator>().runtimeAnimatorController, Is.Not.Null);
        }
    }

    [UnityTest]
    public IEnumerator Travel_UsesHubSpinAndShadow_ClosesPortalAtLandingBeforeWake()
    {
        var builder = MakeBuilder(); Assert.That(builder.TryBuild(MakeLayout()), Is.True);
        var player = MakePlayer();
        var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
        Set(arrival, "fallDuration", 0.4f);
        Set(arrival, "landingLockSeconds", 0.5f);
        int hubCompleted = 0;
        arrival.PresentationCompleted += _ => hubCompleted++;
        var portal = builder.GeneratedReturnPortals[0]; portal.RestoreRevealed(true);
        Assert.That(builder.ReturnTravel.TryTravel(portal, player), Is.True);
        float until = Time.realtimeSinceStartup + 3f;
        while (!arrival.IsPlaying && Time.realtimeSinceStartup < until) yield return null;
        Assert.That(arrival.IsPlaying, Is.True);
        Assert.That(player.Transform.GetComponent<Rigidbody2D>().simulated, Is.False);
        Assert.That(player.Transform.position.y, Is.GreaterThan(builder.ReturnTravel.LandingPoint.position.y));
        Assert.That(Quaternion.Angle(player.Transform.rotation, Quaternion.identity), Is.GreaterThan(0f));
        var shadow = (Transform)Get(arrival, "shadowTransform");
        Assert.That(shadow.parent, Is.Null);
        Assert.That(Vector3.Distance(shadow.position, builder.ReturnTravel.LandingPoint.position), Is.LessThan(0.01f));
        Assert.That(shadow.localScale.x, Is.GreaterThan(1f));
        Assert.That(player.Transform.Find("Render").GetComponent<Animator>().enabled, Is.False);

        var view = (DungeonReturnPortalView)Get(builder.ReturnTravel, "arrivalPortal");
        while (!(bool)Get(view, "closing") && Time.realtimeSinceStartup < until) yield return null;
        Assert.That((bool)Get(view, "closing"), Is.True);
        Assert.That(arrival.IsPlaying, Is.True, "Portal closing must not wait for the later wake input/delay.");
        Assert.That(Quaternion.Angle(player.Transform.rotation, Quaternion.Euler(0f, 0f, 90f)), Is.LessThan(0.1f));
        while (builder.ReturnTravel.IsTravelling && Time.realtimeSinceStartup < until) yield return null;
        Assert.That(builder.ReturnTravel.IsTravelling, Is.False);
        Assert.That(shadow.parent, Is.SameAs(player.Transform));
        Assert.That(player.Transform.Find("Render").GetComponent<Animator>().enabled, Is.True);
        Assert.That(hubCompleted, Is.Zero, "Same-scene return must not complete the Hub tutorial.");
        Assert.That((bool)Get(arrival, "hasPlayedThisScene"), Is.False);
    }

    [UnityTest]
    public IEnumerator HubAutomaticArrival_KeepsSceneGateAndCompletionEvent_WhilePortalIsRepeatable()
    {
        var player = MakePlayer();
        var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
        Set(arrival, "hubSceneName", player.Transform.gameObject.scene.name);
        int hubCompleted = 0;
        arrival.PresentationCompleted += _ => hubCompleted++;
        arrival.TryPlayIfEligible();
        Assert.That(arrival.IsPlaying, Is.True);
        float until = Time.realtimeSinceStartup + 3f;
        while (arrival.IsPlaying && Time.realtimeSinceStartup < until) yield return null;
        Assert.That(arrival.IsPlaying, Is.False);
        Assert.That(hubCompleted, Is.EqualTo(1));
        arrival.TryPlayIfEligible();
        Assert.That(arrival.IsPlaying, Is.False);

        object owner = new();
        Assert.That(arrival.TryPlayPortalArrival(owner, player.Transform.position + Vector3.up * 3f, null), Is.True);
        Assert.That(arrival.TryPlayPortalArrival(new object(), player.Transform.position, null), Is.False);
        arrival.CancelPortalArrival(new object());
        Assert.That(arrival.IsPortalArrivalPlaying(owner), Is.True);
        arrival.CancelPortalArrival(owner);
        Assert.That(arrival.IsPlaying, Is.False);
        Assert.That(hubCompleted, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator PortalRecovery_HalvesBothWaits_WithoutChangingHubTimingOrFall()
    {
        float oldCaptureDelta = Time.captureDeltaTime;
        Time.captureDeltaTime = 0.02f;
        try
        {
            var player = MakePlayer();
            var arrival = player.Transform.GetComponent<PlayerHubSpawnPresentation2D>();
            Set(arrival, "fallDuration", 0.12f);
            Set(arrival, "landingLockSeconds", 0.4f);
            Set(arrival, "autoWakeDelaySeconds", 0.4f);
            float began = Time.time, landedAt = -1f;
            object owner = new();
            Assert.That(arrival.TryPlayPortalArrival(owner, player.Transform.position + Vector3.up * 3f, () => landedAt = Time.time), Is.True);
            float deadline = Time.realtimeSinceStartup + 4f;
            while (arrival.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(arrival.IsPlaying, Is.False);
            Assert.That(landedAt - began, Is.InRange(0.1f, 0.18f), "Fall duration is not halved.");
            Assert.That(Time.time - landedAt, Is.InRange(0.38f, 0.6f), "0.4s lock + 0.4s auto-wake should become approximately 0.4s total.");
            Assert.That((float)Get(arrival, "landingLockSeconds"), Is.EqualTo(0.4f));
            Assert.That((float)Get(arrival, "autoWakeDelaySeconds"), Is.EqualTo(0.4f));

            Set(arrival, "hubSceneName", player.Transform.gameObject.scene.name);
            int completed = 0;
            arrival.PresentationCompleted += _ => completed++;
            began = Time.time;
            arrival.TryPlayIfEligible();
            Assert.That(arrival.IsPlaying, Is.True);
            deadline = Time.realtimeSinceStartup + 4f;
            while (arrival.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(arrival.IsPlaying, Is.False);
            Assert.That(Time.time - began, Is.InRange(0.9f, 1.14f), "Hub retains full fall/lock/auto-wake duration.");
            Assert.That(completed, Is.EqualTo(1));
        }
        finally { Time.captureDeltaTime = oldCaptureDelta; }
    }

    [TestCase("Shadow")]
    [TestCase("Dragon")]
    [TestCase("Slime")]
    public void ProductionThemeGeometry_FindsPortalsForEachActualDeadEnd(string theme)
    {
        var p = AssetDatabase.LoadAssetAtPath<DungeonGenerationProfileSO>(
            $"Assets/_Project/Data/Dungeon/GenerationProfiles/Procedural{theme}GenerationProfile.asset");
        var layout = new DungeonGraphLayoutAssembler().Assemble(p.RoomLibrary, p.LayoutPolicy, p.Seed,
            p.RoomCount, p.MaxPlacementAttemptsPerRoom, p.MinimumCorridorLength, p.CorridorLengthPerRoomCell,
            p.CorridorLengthVariation, p.GuaranteedRoomTemplates);
        Assert.That(layout.IsComplete, Is.True, layout.FailureReason);
        var builder = MakeBuilder();
        builder.EditorConfigureBossShortcut(Load("DungeonBossShortcut").GetComponent<DungeonReturnPortal>());
        foreach (var room in layout.Rooms)
        {
            foreach (var tile in room.Template.BuildData.floorTiles) builder.FloorTilemap.SetTile((Vector3Int)(room.Origin + tile.localCell), tile.tile);
            foreach (var tile in room.Template.BuildData.wallTiles) builder.WallTilemap.SetTile((Vector3Int)(room.Origin + tile.localCell), tile.tile);
        }
        Assert.That((bool)typeof(DungeonRoomBuilder).GetMethod("TryBuildReturnPortals", Private).Invoke(builder, new object[] { layout }), Is.True);
        int expected = layout.Rooms.Count(r => r.Template.LayoutData.roomType != RoomType.Start &&
            DungeonReturnPortalPlacement.TryGetOnlyConnection(layout, r.PlacementId, out _));
        Assert.That(builder.GeneratedReturnPortals.Count, Is.EqualTo(expected));
        var shortcut = (DungeonReturnPortal)Get(builder, "bossShortcut");
        Assert.That(shortcut, Is.Not.Null, "Production Boss room needs a reachable landing.");
        Assert.That(shortcut.IsRevealed, Is.False);
        var start = layout.Rooms.First(r => r.Template.LayoutData.roomType == RoomType.Start);
        var boss = layout.Rooms.First(r => r.Template.LayoutData.roomType == RoomType.Boss);
        Assert.That(start.WorldBounds.Contains((Vector2Int)builder.FloorTilemap.WorldToCell(shortcut.transform.position)), Is.True);
        var travel = (DungeonReturnTravel)Get(builder, "bossShortcutTravel");
        Assert.That(boss.WorldBounds.Contains((Vector2Int)builder.FloorTilemap.WorldToCell(travel.LandingPoint.position)), Is.True);
        shortcut.NotifyRoomEntered(boss.PlacementId);
        Assert.That(shortcut.IsRevealed, Is.True);
    }

    private TestPlayerInteractor MakePlayer()
    {
        var root = Own(new GameObject("ReturnTestPlayer", typeof(Rigidbody2D)));
        root.transform.position = new Vector3(12f, 3f);
        root.GetComponent<Rigidbody2D>().gravityScale = 0f;
        root.AddComponent<CircleCollider2D>().radius = 0.2f;
        root.AddComponent<UnityGAS.MovementMotor2D>();
        var render = new GameObject("Render", typeof(SpriteRenderer), typeof(Animator)); render.transform.SetParent(root.transform, false);
        var shadow = new GameObject("Shadow", typeof(SpriteRenderer)); shadow.transform.SetParent(root.transform, false);
        root.AddComponent<PlayerPortalArrivalVisual2D>().EditorConfigure(new[] { render.transform }, shadow.transform);
        var arrival = root.AddComponent<PlayerHubSpawnPresentation2D>();
        Set(arrival, "fallDuration", 0.2f);
        Set(arrival, "landingLockSeconds", 0.1f);
        Set(arrival, "autoWakeWithoutInput", true);
        Set(arrival, "autoWakeDelaySeconds", 0.1f);
        Physics2D.SyncTransforms();
        return new TestPlayerInteractor(root.transform);
    }

    private static string TravelDiagnostic(DungeonReturnTravel travel, IPlayerInteractor player)
    {
        var validator = (Func<Vector3, float, Transform, bool>)typeof(DungeonReturnTravel).GetField("landingValidator", Private).GetValue(travel);
        float radius = (float)typeof(DungeonReturnTravel).GetMethod("ResolveClearance", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { player.Transform });
        return $"enabled={travel.isActiveAndEnabled}, busy={travel.IsTravelling}, state={player.CurrentState}, radius={radius}, " +
            $"landing={travel.LandingPoint.position}, safe={validator(travel.LandingPoint.position, radius, player.Transform)}, " +
            $"fade={SceneFadeTransitionPlayback.Instance?.IsTransitionActive}, can={travel.CanTravel(player)}";
    }

    private DungeonRoomBuilder MakeBuilder()
    {
        var root = Own(new GameObject("ReturnTestDungeon", typeof(Grid)));
        var builder = root.AddComponent<DungeonRoomBuilder>();
        var floor = new GameObject("Floor", typeof(Tilemap)); floor.transform.SetParent(root.transform, false);
        var wall = new GameObject("Wall", typeof(Tilemap)); wall.transform.SetParent(root.transform, false);
        builder.EditorAssignTilemaps(floor.GetComponent<Tilemap>(), wall.GetComponent<Tilemap>());
        var tile = Own(ScriptableObject.CreateInstance<Tile>()); tile.colliderType = Tile.ColliderType.Grid;
        builder.EditorAssignCorridorTiles(tile, tile);
        builder.EditorAssignConnectedDoorSetup(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/ShortCut/Door.prefab").GetComponent<DoorObject>(), null, true);
        builder.EditorConfigureReturnPortals(Load("DungeonReturnPortal").GetComponent<DungeonReturnPortal>(), Load("DungeonReturnTravelRig").GetComponent<DungeonReturnTravel>());
        return builder;
    }

    private DungeonLayoutResult MakeLayout(RoomType destinationType = RoomType.Event)
    {
        var layout = Construct<DungeonLayoutResult>(7, 2);
        var tile = Own(ScriptableObject.CreateInstance<Tile>()); tile.colliderType = Tile.ColliderType.Grid;
        for (int i = 0; i < 2; i++)
        {
            var template = Own(ScriptableObject.CreateInstance<RoomTemplateSO>());
            var floor = new List<RoomTileData>(); var wall = new List<RoomTileData>();
            for (int x = 0; x < 7; x++) for (int y = 0; y < 7; y++)
            {
                floor.Add(new RoomTileData { localCell = new Vector2Int(x, y), tile = tile });
                if (x == 0 || x == 6 || y == 0 || y == 6) wall.Add(new RoomTileData { localCell = new Vector2Int(x, y), tile = tile });
            }
            var sockets = new List<RoomSocketData> { new() { localCell = new Vector2Int(i == 0 ? 6 : 0, 2), direction = i == 0 ? RoomSocketDirection.Right : RoomSocketDirection.Left, width = 2 } };
            // A template can have unused sockets and still be a runtime dead end.
            if (i == 1) sockets.Add(new RoomSocketData { localCell = new Vector2Int(2, 6), direction = RoomSocketDirection.Up, width = 2 });
            template.EditorSetData(new RoomLayoutData { roomId = "test" + i, roomType = i == 0 ? RoomType.Start : destinationType,
                size = new Vector2Int(7, 7), localBounds = new RectInt(0, 0, 7, 7), sockets = sockets },
                new RoomBuildData { floorTiles = floor, wallTiles = wall, objectPlacements = new List<RoomObjectPlacementData>() });
            var room = Construct<DungeonRoomPlacement>(i, template, new Vector2Int(i * 10, 0), new RectInt(i * 10, 0, 7, 7), 0, false, false);
            typeof(DungeonLayoutResult).GetMethod("AddRoom", Private).Invoke(layout, new object[] { room });
        }
        var connection = Construct<DungeonSocketConnection>(0, 0, 1, 0, 3, new RectInt(7, 2, 3, 2));
        typeof(DungeonLayoutResult).GetMethod("AddConnection", Private).Invoke(layout, new object[] { connection });
        return layout;
    }
    private static T Construct<T>(params object[] args) => (T)Activator.CreateInstance(typeof(T), Private, null, args, null);
    private static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Private).SetValue(owner, value);
    private static object Get(object owner, string name) => owner.GetType().GetField(name, Private).GetValue(owner);
}
#endif
