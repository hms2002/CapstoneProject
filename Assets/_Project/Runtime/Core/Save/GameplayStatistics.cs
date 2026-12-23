using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 책임: 공급자와 무관한 통계 키를 정의한다. 이름이 외부 ID이며 숫자는 메모리 인덱스다.
public enum GameplayStat
{
    RUN_STARTED,
    RUN_VICTORY,
    RUN_DEFEAT,
    RUN_TIMEOUT,
    RUN_ABORTED,
    RUN_DURATION_SEC,
    TUTORIAL_COMPLETED,

    BOSS_SLIME_ATTEMPTS,
    BOSS_SLIME_CLEARS,
    BOSS_SLIME_DEATHS,
    BOSS_SLIME_TIMEOUTS,
    BOSS_SLIME_CLEAR_SEC,
    BOSS_SLIME_DAMAGE_TAKEN,
    BOSS_SLIME_FLAWLESS,

    BOSS_DRAGON_ATTEMPTS,
    BOSS_DRAGON_CLEARS,
    BOSS_DRAGON_DEATHS,
    BOSS_DRAGON_TIMEOUTS,
    BOSS_DRAGON_CLEAR_SEC,
    BOSS_DRAGON_DAMAGE_TAKEN,
    BOSS_DRAGON_FLAWLESS,

    BOSS_SHADOW_ATTEMPTS,
    BOSS_SHADOW_CLEARS,
    BOSS_SHADOW_DEATHS,
    BOSS_SHADOW_TIMEOUTS,
    BOSS_SHADOW_CLEAR_SEC,
    BOSS_SHADOW_DAMAGE_TAKEN,
    BOSS_SHADOW_FLAWLESS,

    BOSS_DEMON_KING_ATTEMPTS,
    BOSS_DEMON_KING_CLEARS,
    BOSS_DEMON_KING_DEATHS,
    BOSS_DEMON_KING_TIMEOUTS,
    BOSS_DEMON_KING_CLEAR_SEC,
    BOSS_DEMON_KING_DAMAGE_TAKEN,
    BOSS_DEMON_KING_FLAWLESS,

    ROUTE_SLIME_ENTER,
    ROUTE_SLIME_FIRST,
    ROUTE_SLIME_SECOND,
    ROUTE_SLIME_THIRD,
    ROUTE_SLIME_DEATH,
    ROUTE_SLIME_BOSS_REACHED,

    ROUTE_DRAGON_ENTER,
    ROUTE_DRAGON_FIRST,
    ROUTE_DRAGON_SECOND,
    ROUTE_DRAGON_THIRD,
    ROUTE_DRAGON_DEATH,
    ROUTE_DRAGON_BOSS_REACHED,

    ROUTE_SHADOW_ENTER,
    ROUTE_SHADOW_FIRST,
    ROUTE_SHADOW_SECOND,
    ROUTE_SHADOW_THIRD,
    ROUTE_SHADOW_DEATH,
    ROUTE_SHADOW_BOSS_REACHED,

    ALARM_BELL_VISITED,
    ALARM_BELL_ACTIVATED,
    ALARM_BELL_CLEARED,
    SHOP_VISITED,
    SHOP_PURCHASED,
    RETURN_PORTAL_USED,
    BOSS_SHORTCUT_USED,
    CHEST_OPENED,

    SYS_MAP_GENERATION,
    SYS_MAP_FAILED,
    SYS_RESTORE_REQUEST,
    SYS_RESTORE_FAILED,
    SYS_RESTORE_RECOVERED,
    SYS_ASSET_FALLBACK,
}

// 책임: 확정된 증가량을 받는다. 구현체에서 전송을 대기하지 않고 자체 큐에 적재한다.
public interface IGameplayStatisticsSink
{
    void Add(GameplayStat id, double delta);
}

// 책임: 프로세스 내 누적값을 보관하고 원하는 경우 별도 분석 도구에 전달한다.
public sealed class LocalGameplayStatistics : IGameplayStatisticsSink
{
    private readonly double[] totals = new double[Enum.GetValues(typeof(GameplayStat)).Length];
    private bool forwarding;
    public IGameplayStatisticsSink Destination { get; set; }
    public int DeliveryFailures { get; private set; }
    public int Revision { get; private set; }
    public double this[GameplayStat id] => totals[(int)id];

    public void Add(GameplayStat id, double delta)
    {
        if (forwarding || (uint)id >= totals.Length || !(delta > 0) || double.IsInfinity(delta)) return;
        totals[(int)id] += delta;
        Revision++;
        if (Destination == null) return;
        forwarding = true;
        try { Destination.Add(id, delta); }
        catch (Exception) { DeliveryFailures++; }
        finally { forwarding = false; }
    }

    public void Clear()
    {
        Array.Clear(totals, 0, totals.Length);
        DeliveryFailures = 0;
        Revision++;
    }
}

// 책임: 런, 보스전, 방 단위 중복을 제거하고 게임의 확정된 사건만 통계로 변환한다.
public static class GameplayStatistics
{
    public static LocalGameplayStatistics Local { get; } = new();
    public static bool Enabled { get; set; } = true;
    public static bool InRun { get; private set; }
    public static string ActiveBoss => boss;
    private static string boss;
    private static double startedAt;
    private static bool hit;
    private static int corridorScene;
    private static string corridor;
    private static readonly HashSet<string> routes = new();
    private static readonly HashSet<string> completed = new();
    private static readonly HashSet<(string route, int room, GameplayStat kind)> rooms = new();
    private static readonly Dictionary<string, BossCounters> bosses = new()
    {
        ["slime"] = new(GameplayStat.BOSS_SLIME_ATTEMPTS,
            GameplayStat.BOSS_SLIME_CLEARS,
            GameplayStat.BOSS_SLIME_DEATHS,
            GameplayStat.BOSS_SLIME_TIMEOUTS,
            GameplayStat.BOSS_SLIME_CLEAR_SEC,
            GameplayStat.BOSS_SLIME_DAMAGE_TAKEN,
            GameplayStat.BOSS_SLIME_FLAWLESS),
        ["dragon"] = new(GameplayStat.BOSS_DRAGON_ATTEMPTS,
            GameplayStat.BOSS_DRAGON_CLEARS,
            GameplayStat.BOSS_DRAGON_DEATHS,
            GameplayStat.BOSS_DRAGON_TIMEOUTS,
            GameplayStat.BOSS_DRAGON_CLEAR_SEC,
            GameplayStat.BOSS_DRAGON_DAMAGE_TAKEN,
            GameplayStat.BOSS_DRAGON_FLAWLESS),
        ["shadow"] = new(GameplayStat.BOSS_SHADOW_ATTEMPTS,
            GameplayStat.BOSS_SHADOW_CLEARS,
            GameplayStat.BOSS_SHADOW_DEATHS,
            GameplayStat.BOSS_SHADOW_TIMEOUTS,
            GameplayStat.BOSS_SHADOW_CLEAR_SEC,
            GameplayStat.BOSS_SHADOW_DAMAGE_TAKEN,
            GameplayStat.BOSS_SHADOW_FLAWLESS),
        ["demon_king"] = new(GameplayStat.BOSS_DEMON_KING_ATTEMPTS,
            GameplayStat.BOSS_DEMON_KING_CLEARS,
            GameplayStat.BOSS_DEMON_KING_DEATHS,
            GameplayStat.BOSS_DEMON_KING_TIMEOUTS,
            GameplayStat.BOSS_DEMON_KING_CLEAR_SEC,
            GameplayStat.BOSS_DEMON_KING_DAMAGE_TAKEN,
            GameplayStat.BOSS_DEMON_KING_FLAWLESS),
    };

    // 책임: 단계별 계산에서 enum 순서나 문자열 조합에 의존하지 않도록 키를 묶는다.
    private readonly struct BossCounters
    {
        public readonly GameplayStat Attempts, Clears, Deaths, Timeouts, Seconds, Damage, Flawless;
        public BossCounters(GameplayStat attempts, GameplayStat clears, GameplayStat deaths,
            GameplayStat timeouts, GameplayStat seconds, GameplayStat damage, GameplayStat flawless)
        {
            Attempts = attempts; Clears = clears; Deaths = deaths; Timeouts = timeouts;
            Seconds = seconds; Damage = damage; Flawless = flawless;
        }
    }

    private static bool Collect => Enabled && Application.isPlaying &&
        SceneManager.GetActiveScene().name != "TestScene";

    private static void ResetRun()
    {
        InRun = false;
        boss = corridor = null;
        routes.Clear();
        completed.Clear();
        rooms.Clear();
    }

    public static void ResetSession()
    {
        ResetRun();
        Local.Clear();
        Local.Destination = null;
        Enabled = true;
    }

    public static void BeginRun()
    {
        if (InRun || !Collect) return;
        ResetRun();
        InRun = true;
        Local.Add(GameplayStat.RUN_STARTED, 1);
    }

    public static void EndRun(RunEndReason reason, double seconds)
    {
        if (!InRun) return;
        if (Collect && reason != RunEndReason.None)
        {
            var result = reason switch
            {
                RunEndReason.Victory => GameplayStat.RUN_VICTORY,
                RunEndReason.Defeat => GameplayStat.RUN_DEFEAT,
                RunEndReason.TimeOver => GameplayStat.RUN_TIMEOUT,
                _ => GameplayStat.RUN_ABORTED
            };
            Local.Add(result, 1);
            Local.Add(GameplayStat.RUN_DURATION_SEC, seconds);
            if (boss != null)
            {
                if (reason == RunEndReason.Defeat) Local.Add(bosses[boss].Deaths, 1);
                if (reason == RunEndReason.TimeOver) Local.Add(bosses[boss].Timeouts, 1);
            }
            else if (reason == RunEndReason.Defeat && corridor != null && routeKeys.ContainsKey(corridor) &&
                     corridorScene == SceneManager.GetActiveScene().handle)
                Local.Add(RouteMetric(corridor, 4), 1);
        }
        ResetRun();
    }

    private static readonly Dictionary<string, GameplayStat[]> routeKeys = new()
    {
        ["slime"] = new[] { GameplayStat.ROUTE_SLIME_ENTER,
            GameplayStat.ROUTE_SLIME_FIRST,
            GameplayStat.ROUTE_SLIME_SECOND,
            GameplayStat.ROUTE_SLIME_THIRD,
            GameplayStat.ROUTE_SLIME_DEATH,
            GameplayStat.ROUTE_SLIME_BOSS_REACHED },
        ["dragon"] = new[] { GameplayStat.ROUTE_DRAGON_ENTER,
            GameplayStat.ROUTE_DRAGON_FIRST,
            GameplayStat.ROUTE_DRAGON_SECOND,
            GameplayStat.ROUTE_DRAGON_THIRD,
            GameplayStat.ROUTE_DRAGON_DEATH,
            GameplayStat.ROUTE_DRAGON_BOSS_REACHED },
        ["shadow"] = new[] { GameplayStat.ROUTE_SHADOW_ENTER,
            GameplayStat.ROUTE_SHADOW_FIRST,
            GameplayStat.ROUTE_SHADOW_SECOND,
            GameplayStat.ROUTE_SHADOW_THIRD,
            GameplayStat.ROUTE_SHADOW_DEATH,
            GameplayStat.ROUTE_SHADOW_BOSS_REACHED },
    };

    private static GameplayStat RouteMetric(string id, int index) => routeKeys[id][index];

    public static void EnterRoute(string id, int scene)
    {
        if (!InRun || !Collect || string.IsNullOrEmpty(id)) return;
        boss = null;
        corridor = id;
        corridorScene = scene;
        // Room events also exist in the final corridor, outside the three selectable routes.
        if (!routeKeys.ContainsKey(id) || !routes.Add(id)) return;
        Local.Add(RouteMetric(id, 0), 1);
        Local.Add(RouteMetric(id, routes.Count), 1);
    }

    public static void StartBoss(string id)
    {
        if (!InRun || !Collect || id == null || !bosses.TryGetValue(id, out var counters) ||
            boss == id || completed.Contains(id)) return;
        boss = id;
        corridor = null;
        hit = false;
        startedAt = Time.timeAsDouble;
        Local.Add(counters.Attempts, 1);
        if (routeKeys.ContainsKey(id)) Local.Add(RouteMetric(id, 5), 1);
    }

    public static void BossDamage(float amount)
    {
        if (boss == null || amount <= 0f || !Collect) return;
        hit = true;
        Local.Add(bosses[boss].Damage, amount);
    }

    public static void ClearBoss(string id)
    {
        if (boss == null || id != boss || !Collect || !completed.Add(id)) return;
        var counters = bosses[id];
        boss = null;
        Local.Add(counters.Clears, 1);
        Local.Add(counters.Seconds, Time.timeAsDouble - startedAt);
        if (!hit) Local.Add(counters.Flawless, 1);
    }

    public static void Room(GameplayStat kind, int roomId)
    {
        if (!InRun || !Collect || roomId < 0 || corridor == null ||
            corridorScene != SceneManager.GetActiveScene().handle ||
            !rooms.Add((corridor, roomId, kind))) return;
        Local.Add(kind, 1);
    }

    public static void Count(GameplayStat id)
    {
        if (!Collect) return;
        if (id == GameplayStat.TUTORIAL_COMPLETED && Local[id] > 0) return;
        if (id < GameplayStat.SYS_MAP_GENERATION && id != GameplayStat.TUTORIAL_COMPLETED && !InRun) return;
        Local.Add(id, 1);
    }
}
