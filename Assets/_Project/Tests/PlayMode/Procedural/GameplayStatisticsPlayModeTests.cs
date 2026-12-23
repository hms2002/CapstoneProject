using System;
using NUnit.Framework;
using UnityEngine.SceneManagement;

// 책임: 로컬 통계 집계의 중복 방지, 종료 조건 및 외부 도구 장애 격리를 검증한다.
public sealed class GameplayStatisticsPlayModeTests
{
    private static LocalGameplayStatistics Stats => GameplayStatistics.Local;
    private static int Scene => SceneManager.GetActiveScene().handle;

    [SetUp, TearDown]
    public void Reset() => GameplayStatistics.ResetSession();

    [Test]
    public void CatalogIsCompleteAndExternalFailureDoesNotBlockCounting()
    {
        Assert.That(Enum.GetNames(typeof(GameplayStat)).Length, Is.EqualTo(67));
        Stats.Destination = new BrokenSink();
        GameplayStatistics.BeginRun();
        GameplayStatistics.BeginRun();
        GameplayStatistics.EndRun(RunEndReason.Abort, 2.5);
        GameplayStatistics.EndRun(RunEndReason.Defeat, 5);
        Assert.That(Stats[GameplayStat.RUN_STARTED], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.RUN_ABORTED], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.RUN_DEFEAT], Is.Zero);
        Assert.That(Stats[GameplayStat.RUN_DURATION_SEC], Is.EqualTo(2.5));
        Assert.That(Stats.DeliveryFailures, Is.EqualTo(3));
    }

    [Test]
    public void VisitsAreUniquePerRoomAndRun()
    {
        for (int i = 0; i < 2; i++)
        {
            GameplayStatistics.BeginRun();
            GameplayStatistics.EnterRoute("dragon", Scene);
            GameplayStatistics.EnterRoute("dragon", Scene);
            GameplayStatistics.EnterRoute("slime", Scene);
            GameplayStatistics.EnterRoute("shadow", Scene);
            for (int j = 0; j < 3; j++)
            {
                GameplayStatistics.Room(GameplayStat.SHOP_VISITED, 2);
                GameplayStatistics.Room(GameplayStat.SHOP_PURCHASED, 2);
                GameplayStatistics.Room(GameplayStat.ALARM_BELL_VISITED, 4);
            }
            GameplayStatistics.EndRun(RunEndReason.Defeat, 1);
        }
        foreach (var key in new[] { GameplayStat.ROUTE_DRAGON_FIRST, GameplayStat.ROUTE_DRAGON_ENTER,
            GameplayStat.ROUTE_SLIME_SECOND, GameplayStat.ROUTE_SHADOW_THIRD, GameplayStat.ROUTE_SHADOW_DEATH,
            GameplayStat.SHOP_VISITED, GameplayStat.SHOP_PURCHASED, GameplayStat.ALARM_BELL_VISITED })
            Assert.That(Stats[key], Is.EqualTo(2), key.ToString());
    }

    [Test]
    public void FinalCorridorCountsShopsWithoutConsumingAnOrderSlot()
    {
        GameplayStatistics.BeginRun();
        GameplayStatistics.EnterRoute("demon_king", Scene);
        GameplayStatistics.Room(GameplayStat.SHOP_VISITED, 1);
        GameplayStatistics.Room(GameplayStat.SHOP_PURCHASED, 1);
        GameplayStatistics.EnterRoute("dragon", Scene);
        GameplayStatistics.Room(GameplayStat.SHOP_VISITED, 1);
        GameplayStatistics.EnterRoute("demon_king", Scene);
        GameplayStatistics.EndRun(RunEndReason.Defeat, 5);
        Assert.That(Stats[GameplayStat.ROUTE_DRAGON_FIRST], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.ROUTE_DRAGON_DEATH], Is.Zero);
        Assert.That(Stats[GameplayStat.SHOP_VISITED], Is.EqualTo(2));
        Assert.That(Stats[GameplayStat.SHOP_PURCHASED], Is.EqualTo(1));
    }

    [Test]
    public void MultipleBossPhasesShareAnAttemptAndFractionalDamage()
    {
        GameplayStatistics.BeginRun();
        GameplayStatistics.EnterRoute("slime", Scene);
        GameplayStatistics.StartBoss("slime");
        GameplayStatistics.BossDamage(.5f);
        GameplayStatistics.StartBoss("slime");
        GameplayStatistics.ClearBoss("slime");
        GameplayStatistics.ClearBoss("slime");
        GameplayStatistics.StartBoss("shadow");
        GameplayStatistics.ClearBoss("shadow");
        GameplayStatistics.StartBoss("demon_king");
        GameplayStatistics.EndRun(RunEndReason.TimeOver, 900);
        Assert.That(Stats[GameplayStat.BOSS_SLIME_ATTEMPTS], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.BOSS_SLIME_CLEARS], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.BOSS_SLIME_DAMAGE_TAKEN], Is.EqualTo(.5));
        Assert.That(Stats[GameplayStat.BOSS_SLIME_FLAWLESS], Is.Zero);
        Assert.That(Stats[GameplayStat.BOSS_SHADOW_FLAWLESS], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.BOSS_DEMON_KING_TIMEOUTS], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.RUN_TIMEOUT], Is.EqualTo(1));
    }

    [Test]
    public void OutsideRunOnlyDiagnosticsAndTutorialAreCounted()
    {
        GameplayStatistics.Count(GameplayStat.TUTORIAL_COMPLETED);
        GameplayStatistics.Count(GameplayStat.TUTORIAL_COMPLETED);
        GameplayStatistics.Count(GameplayStat.SYS_RESTORE_FAILED);
        GameplayStatistics.Count(GameplayStat.CHEST_OPENED);
        GameplayStatistics.Enabled = false;
        GameplayStatistics.Count(GameplayStat.SYS_RESTORE_FAILED);
        Assert.That(Stats[GameplayStat.TUTORIAL_COMPLETED], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.SYS_RESTORE_FAILED], Is.EqualTo(1));
        Assert.That(Stats[GameplayStat.CHEST_OPENED], Is.Zero);
    }

    // 책임: 연동 도구가 예외를 던지는 환경을 재현한다.
    private sealed class BrokenSink : IGameplayStatisticsSink
    {
        public void Add(GameplayStat id, double delta) => throw new InvalidOperationException();
    }
}
