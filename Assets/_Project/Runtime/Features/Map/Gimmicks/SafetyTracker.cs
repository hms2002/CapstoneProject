using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement; // 씬 전환 감지를 위해 필요
using UnityGAS;

/// <summary>
/// 책임:
/// - 플레이어가 구덩이에 빠졌을 때 돌아갈 마지막 안전 위치를 추적한다.
/// - 벽 끼임 복구용으로 실제 이동 지점을 기록하고 현재도 안전한 복귀 후보를 검증한다.
/// - 땅/구덩이 타일과 일시적인 위험 상태 태그를 함께 고려해 리스폰 후보를 갱신한다.
/// </summary>
public class SafetyTracker : MonoBehaviour, IWallReturnSource2D
{
    // Wall recovery remembers actual positions, not the pit respawn tile center.
    private readonly Vector2[] wallHistory = new Vector2[8];
    private int historyCount;
    private int historyNext;
    private Collider2D playerShape;
    private ContactFilter2D returnObstacles;
    private ContactFilter2D returnWalls;
    private readonly Collider2D[] obstacles = new Collider2D[1];
    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[1];
#if UNITY_EDITOR
    private readonly List<Tilemap> diagnosticWalls = new();
    private readonly Dictionary<string, int> rejected = new();
    private float nextWallSample, nextWallEvent;
    private string lastWallEvent;

    public void TraceWallReturn(string reason, float elapsed, float initialDepth, float residualDepth)
    {
        float now = Time.unscaledTime;
        bool important = elapsed > 0f && reason != "counting" || initialDepth > 0f && reason == "no-residual";
        if (important)
        {
            if (lastWallEvent == reason && now < nextWallEvent) return;
            lastWallEvent = reason;
            nextWallEvent = now + 0.5f;
        }
        else
        {
            if (now < nextWallSample) return;
            nextWallSample = now + 0.1f;
        }

        Vector2 center = playerShape != null ? playerShape.bounds.center : transform.position;
        Vector2 foot = transform.position + footOffset;
        Tilemap occupied = null;
        foreach (Tilemap map in diagnosticWalls)
            if (IsActiveTilemap(map) && (map.HasTile(map.WorldToCell(center)) || map.HasTile(map.WorldToCell(foot))))
            {
                occupied = map;
                break;
            }

        // Sample proximity independently: outline walls may have no overlap inside.
        bool nearWall = Physics2D.OverlapCircle(center, 0.35f, returnWalls, obstacles) > 0;
        if (!important && occupied == null && !nearWall && reason != "counting") return;
        if (!important) nextWallSample = now + 0.5f;
        Debug.Log($"[WallReturnDiagnostics] {name} scene={SceneManager.GetActiveScene().name} t={Time.fixedTime:F3} " +
            $"reason={reason} center={center} foot={foot} wallTile={occupied?.name ?? "none"} maps={diagnosticWalls.Count} " +
            $"nearWall={nearWall} initialDepth={initialDepth:F4} residualDepth={residualDepth:F4} " +
            $"timer={elapsed:F3}/0.300 history={historyCount} unsafe={IsStatusUnsafe()}", this);
    }
#endif

    private bool RejectReturn(string reason)
    {
#if UNITY_EDITOR
        rejected.TryGetValue(reason, out int count);
        rejected[reason] = count + 1;
#endif
        return false;
    }
    [Header("Auto Detection Settings")]
    [Tooltip("이 레이어가 설정된 모든 타일맵을 '땅'으로 인식합니다.")]
    [SerializeField] private LayerMask groundLayer;
    [Tooltip("이 레이어가 설정된 모든 타일맵을 '함정'으로 인식합니다.")]
    [SerializeField] private LayerMask holeLayer;

    [Header("Settings")]
    [SerializeField] private float checkInterval = 0.2f;
    [Tooltip("플레이어 발바닥 위치 보정값 (y: -0.5 ~ -0.8)")]
    [SerializeField] private Vector3 footOffset = new Vector3(0, -0.6f, 0);

    [Header("Unsafe Conditions")]
    [SerializeField] private GameplayTag[] unsafeTags;
    [Tooltip("켜져 있으면 unsafeTags가 직접 부여된 경우만 안전 위치 갱신을 막고, 하위 태그로 인한 부모 closure는 무시합니다.")]
    [SerializeField] private bool useExactUnsafeTags = true;

    // 자동으로 찾아낸 타일맵들을 저장할 리스트
    private List<Tilemap> groundMaps = new List<Tilemap>();
    private List<Tilemap> holeMaps = new List<Tilemap>();

    public Vector3 LastSafePosition { get; private set; }
    public Vector2 FootPosition => transform.position + footOffset;

    private AbilitySystem abilitySystem;

    private void Awake()
    {
        abilitySystem = GetComponent<AbilitySystem>();
        Rigidbody2D body = GetComponent<Rigidbody2D>();
        foreach (Collider2D shape in GetComponentsInChildren<Collider2D>(true))
        {
            if (shape.isTrigger || body == null || shape.attachedRigidbody != body) continue;
            playerShape = shape;
            break;
        }
        returnWalls.SetLayerMask(LayerMask.GetMask("Wall"));
        returnWalls.useTriggers = false;
        returnObstacles.SetLayerMask(returnWalls.layerMask.value | LayerMask.GetMask("TEMP_Enemy_LAYER"));
        returnObstacles.useTriggers = false;

        // 씬 로드 이벤트 등록 (플레이어가 DontDestroyOnLoad여도 대응 가능)
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        // 게임 시작 시 현재 씬의 타일맵들을 찾음
        RefreshTilemaps();

        // 초기 위치 설정 (가장 가까운 땅 타일의 중앙)
        InitializePosition();

        StartCoroutine(TrackSafePositionRoutine());
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // 씬이 변경될 때마다 타일맵 목록을 갱신
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshTilemaps();
        InitializePosition();
    }

    public void RefreshTilemaps()
    {
        ClearWallHistory();
        groundMaps.Clear();
        holeMaps.Clear();
#if UNITY_EDITOR
        diagnosticWalls.Clear();
#endif

        // 현재 씬에 있는 모든 타일맵 컴포넌트를 가져옴
        Tilemap[] allMaps = FindObjectsOfType<Tilemap>(true); // 비활성 객체 포함 여부 선택

        foreach (var map in allMaps)
        {
            if (!IsActiveTilemap(map))
                continue;

            // 레이어 마스크 비교 (비트 연산)
#if UNITY_EDITOR
            if (IsInLayerMask(map.gameObject.layer, returnWalls.layerMask)) diagnosticWalls.Add(map);
#endif
            if (IsInLayerMask(map.gameObject.layer, groundLayer))
            {
                groundMaps.Add(map);
            }
            else if (IsInLayerMask(map.gameObject.layer, holeLayer))
            {
                holeMaps.Add(map);
            }
        }

        // 디버깅 로그 (필요시 주석 해제)
        // CapstoneDiagnostics.EditorOnlyLog.Log($"[SafetyTracker] 감지됨 - GroundMaps: {groundMaps.Count}, HoleMaps: {holeMaps.Count}");
    }

    private void InitializePosition()
    {
        // 현재 위치에서 유효한 땅 타일 찾기 시도
        Vector3 currentPos = transform.position;
        if (!UpdateSafePositionIfValid(currentPos))
        {
            // 실패 시 그냥 현재 위치 사용 (어쩔 수 없음)
            LastSafePosition = currentPos;
        }
    }

    private IEnumerator TrackSafePositionRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(checkInterval);

        while (true)
        {
            yield return wait;

            if (IsStatusUnsafe()) continue;

            // 현재 위치 검사 및 저장
            Vector2 position = transform.position;
            if (UpdateSafePositionIfValid(transform.position) && CanFit(position) &&
                (historyCount == 0 || (position - wallHistory[(historyNext + wallHistory.Length - 1) % wallHistory.Length]).sqrMagnitude > 0.01f))
            {
                wallHistory[historyNext] = position;
                historyNext = (historyNext + 1) % wallHistory.Length;
                historyCount = Mathf.Min(historyCount + 1, wallHistory.Length);
            }
        }
    }

    public void ClearWallHistory()
    {
        historyCount = historyNext = 0;
    }

    private bool CanFit(Vector2 position)
    {
        if (playerShape == null || !playerShape.isActiveAndEnabled) return RejectReturn("body-disabled");
        Bounds bounds = playerShape.bounds;
        Vector2 center = position + ((Vector2)bounds.center - playerShape.attachedRigidbody.position);
        Vector2 size = (Vector2)bounds.size + Vector2.one * 0.06f;
        if (Physics2D.OverlapBox(center, size, 0f, returnObstacles, obstacles) != 0) return RejectReturn("wall-or-actor");
        foreach (Tilemap map in holeMaps)
        {
            if (!IsActiveTilemap(map)) continue;
            Vector2 half = size * 0.5f;
            Vector3Int min = map.WorldToCell(center - half);
            Vector3Int max = map.WorldToCell(center + half);
            for (int x = min.x; x <= max.x; x++)
                for (int y = min.y; y <= max.y; y++)
                    if (map.HasTile(new Vector3Int(x, y, min.z))) return RejectReturn("body-hole");
        }
        return true;
    }

    public bool TryGetWallReturn(Vector2 position, out Vector2 destination)
    {
#if UNITY_EDITOR
        rejected.Clear();
        bool found = FindWallReturn(position, out destination);
        Debug.Log($"[WallReturnDiagnostics] t={Time.fixedTime:F3} result={(found ? "return" : "failed")} " +
            $"from={position} to={(found ? destination.ToString() : "none")} rejected={string.Join(", ", rejected)}", this);
        return found;
#else
        return FindWallReturn(position, out destination);
#endif
    }

    private bool FindWallReturn(Vector2 position, out Vector2 destination)
    {
        destination = default;
        if (!isActiveAndEnabled) return RejectReturn("tracker-disabled");
        if (IsStatusUnsafe()) return RejectReturn("unsafe-tag");
        if (playerShape == null) return RejectReturn("missing-body");
        MonsterRoomArea2D[] rooms = MapQuery2D.FindRooms();

        for (int i = 0; i < historyCount; i++)
        {
            Vector2 candidate = wallHistory[(historyNext + wallHistory.Length - 1 - i) % wallHistory.Length];
            if (!CanReturn(position, candidate, rooms)) continue;
            destination = candidate;
            return true;
        }

        // A spawn or warp may not have produced a safe sample yet.
        for (int ring = 1; ring <= 4; ring++)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector2 candidate = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring * 0.25f);
                if (!CanReturn(position, candidate, rooms)) continue;
                destination = candidate;
                return true;
            }
        }
        return false;
    }

    private bool CanReturn(Vector2 from, Vector2 candidate, MonsterRoomArea2D[] rooms)
    {
        Vector2 delta = from - candidate;
        if (delta.sqrMagnitude > 4f) return RejectReturn("too-far");
        if (!CanFit(candidate)) return false;
        foreach (MonsterRoomArea2D room in rooms)
            if (room != null && room.Contains(from) != room.Contains(candidate)) return RejectReturn("room-boundary");

        Vector2 offset = (Vector2)playerShape.bounds.center - playerShape.attachedRigidbody.position;
        // Cast from the clear side: a cast starting in a wall cannot identify a crossing.
        if (Physics2D.Linecast(candidate + offset, from + offset, returnWalls, wallHits) != 0)
        {
            // Allow only the final embedded segment, on the depenetration side of this wall.
            RaycastHit2D hit = wallHits[0];
            ColliderDistance2D d = playerShape.Distance(hit.collider);
            if (!d.isValid || !d.isOverlapped || !hit.collider.OverlapPoint(from + offset) ||
                Vector2.Dot(hit.normal, -d.normal) < 0.5f || delta.magnitude - hit.distance > -d.distance + 0.03f)
                return RejectReturn("wall-crossing");
        }
        Vector2 foot = candidate + (Vector2)footOffset;
        foreach (Tilemap map in holeMaps)
            if (IsActiveTilemap(map) && map.HasTile(map.WorldToCell(foot))) return RejectReturn("foot-hole");
        foreach (Tilemap map in groundMaps)
            if (IsActiveTilemap(map) && map.HasTile(map.WorldToCell(foot))) return true;
        return RejectReturn("no-ground");
    }

    // 위치가 안전하면 LastSafePosition을 갱신하고 true 반환
    private bool UpdateSafePositionIfValid(Vector3 targetPos)
    {
        Vector3 footPos = targetPos + footOffset;

        // 1. [검사] 어떤 땅 타일맵이라도 해당 위치에 타일이 있는가?
        bool hasGround = false;
        Tilemap validGroundMap = null; // 나중에 좌표 가져올 때 쓸 맵

        foreach (var map in groundMaps)
        {
            Vector3Int cellPos = map.WorldToCell(footPos);
            if (map.HasTile(cellPos))
            {
                hasGround = true;
                validGroundMap = map;
                break; // 땅 하나만 찾으면 OK
            }
        }

        if (!hasGround) return false; // 땅이 없으면 저장 안 함

        // 2. [검사] 어떤 함정 타일맵이라도 해당 위치에 타일이 있는가?
        foreach (var map in holeMaps)
        {
            Vector3Int cellPos = map.WorldToCell(footPos);
            if (map.HasTile(cellPos))
            {
                return false; // 함정 위에 있으면 저장 안 함
            }
        }

        // 3. [성공] 안전지대 확정 -> 해당 타일의 정중앙 좌표 저장
        Vector3Int finalCell = validGroundMap.WorldToCell(footPos);
        LastSafePosition = validGroundMap.GetCellCenterWorld(finalCell);

        return true;
    }

    private bool IsStatusUnsafe()
    {
        if (abilitySystem == null || abilitySystem.TagSystem == null) return false;
        if (unsafeTags == null) return false;

        foreach (var tag in unsafeTags)
        {
            if (HasUnsafeTag(tag)) return true;
        }
        return false;
    }

    /// <summary>
    /// 책임:
    /// - 안전 위치 갱신 차단 태그를 exact 또는 closure 포함 방식 중 인스펙터 정책에 맞게 판정한다.
    /// - Dash.Blocked 같은 하위 제약 태그가 대시 시작 위치를 리스폰 위치로 고정시키는 문제를 막는다.
    /// </summary>
    private bool HasUnsafeTag(GameplayTag tag)
    {
        if (tag == null || abilitySystem == null || abilitySystem.TagSystem == null)
            return false;

        return useExactUnsafeTags
            ? abilitySystem.TagSystem.HasExplicitTag(tag)
            : abilitySystem.TagSystem.HasTag(tag);
    }

    public Vector3 GetRespawnPosition()
    {
        return LastSafePosition;
    }

    private bool IsInLayerMask(int layer, LayerMask mask)
    {
        return (mask == (mask | (1 << layer)));
    }

    private static bool IsActiveTilemap(Tilemap map)
    {
        return map != null && map.isActiveAndEnabled && map.gameObject.activeInHierarchy;
    }

    // [디버깅]
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(transform.position + footOffset, 0.1f);
    }
}
