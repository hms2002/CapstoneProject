using System;
using System.Text;
using UnityEditor;
using UnityEngine;

// 책임: 현재 실행의 로컬 통계를 조회하고 표시된 항목을 TSV로 복사한다.
public sealed class GameplayStatisticsWindow : EditorWindow
{
    private static readonly GameplayStat[] Keys = (GameplayStat[])Enum.GetValues(typeof(GameplayStat));
    private static readonly string[] Groups = { "전체", "탐험", "보스", "복도", "오브젝트", "시스템" };
    private static readonly string[] Labels =
    {
        "탐험 시작",
        "최종 승리",
        "사망 종료",
        "시간 초과",
        "직접 포기",
        "종료한 탐험 누적 시간(초)",
        "튜토리얼 완료 여부",
        "슬라임 · 전투 시작",
        "슬라임 · 처치",
        "슬라임 · 사망",
        "슬라임 · 시간 초과",
        "슬라임 · 처치 누적 시간(초)",
        "슬라임 · 받은 피해량",
        "슬라임 · 무피격 처치",
        "드래곤 · 전투 시작",
        "드래곤 · 처치",
        "드래곤 · 사망",
        "드래곤 · 시간 초과",
        "드래곤 · 처치 누적 시간(초)",
        "드래곤 · 받은 피해량",
        "드래곤 · 무피격 처치",
        "그림자 · 전투 시작",
        "그림자 · 처치",
        "그림자 · 사망",
        "그림자 · 시간 초과",
        "그림자 · 처치 누적 시간(초)",
        "그림자 · 받은 피해량",
        "그림자 · 무피격 처치",
        "마왕 · 전투 시작",
        "마왕 · 처치",
        "마왕 · 사망",
        "마왕 · 시간 초과",
        "마왕 · 처치 누적 시간(초)",
        "마왕 · 받은 피해량",
        "마왕 · 무피격 처치",
        "슬라임 · 첫 진입",
        "슬라임 · 첫 번째 선택",
        "슬라임 · 두 번째 선택",
        "슬라임 · 세 번째 선택",
        "슬라임 · 복도 사망",
        "슬라임 · 보스전 도달",
        "드래곤 · 첫 진입",
        "드래곤 · 첫 번째 선택",
        "드래곤 · 두 번째 선택",
        "드래곤 · 세 번째 선택",
        "드래곤 · 복도 사망",
        "드래곤 · 보스전 도달",
        "그림자 · 첫 진입",
        "그림자 · 첫 번째 선택",
        "그림자 · 두 번째 선택",
        "그림자 · 세 번째 선택",
        "그림자 · 복도 사망",
        "그림자 · 보스전 도달",
        "경보 종 방 방문",
        "경보 종 활성화",
        "경보 종 클리어",
        "상점 방문",
        "구매한 상점 수",
        "귀환 포탈 이동",
        "보스 지름길 이동",
        "상자 첫 개봉",
        "맵 생성 요청",
        "맵 생성 실패",
        "플레이어 복원 요청",
        "복원 실패",
        "실패 후 복원 성공",
        "에셋 대체 로드",
    };
    private int group;
    private bool hideZero;
    private string search = "";
    private Vector2 scroll;
    private int revision = -1;

    [MenuItem("Tools/Statistics/Local Gameplay Stats")]
    public static void Open() => GetWindow<GameplayStatisticsWindow>("플레이 통계").minSize = new Vector2(560, 320);

    private void OnInspectorUpdate()
    {
        if (revision != GameplayStatistics.Local.Revision)
            Repaint();
    }

    private void OnGUI()
    {
        var stats = GameplayStatistics.Local;
        revision = stats.Revision;
        EditorGUILayout.LabelField("로컬 플레이 통계", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("현재 실행의 누적값입니다. 플레이 종료 시 초기화되며 Steam으로 전송하지 않습니다.", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(!Application.isPlaying ? "편집 모드" :
                GameplayStatistics.InRun ? "탐험 중  /  보스: " + (GameplayStatistics.ActiveBoss ?? "없음") : "탐험 외");
            if (stats.DeliveryFailures > 0) GUILayout.Label($"외부 전달 실패 {stats.DeliveryFailures}");
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("누적값 초기화", GUILayout.Width(106)) &&
                    EditorUtility.DisplayDialog("통계 초기화", "현재 진행 중인 탐험의 중복 방지 상태는 유지합니다.", "초기화", "취소"))
                    stats.Clear();
            }
        }
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            group = EditorGUILayout.Popup(group, Groups, EditorStyles.toolbarPopup, GUILayout.Width(98));
            search = GUILayout.TextField(search, EditorStyles.toolbarSearchField);
            hideZero = GUILayout.Toggle(hideZero, "0 숨김", EditorStyles.toolbarButton, GUILayout.Width(60));
            if (GUILayout.Button("목록 복사", EditorStyles.toolbarButton, GUILayout.Width(80)))
            {
                var text = new StringBuilder("ID\t항목\t누적값\n");
                foreach (var key in Keys)
                    if (Visible(key)) text.AppendLine(FormattableString.Invariant($"{key}\t{Labels[(int)key]}\t{stats[key]:0.###}"));
                EditorGUIUtility.systemCopyBuffer = text.ToString();
            }
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        int count = 0;
        foreach (var key in Keys)
        {
            if (!Visible(key)) continue;
            using (new EditorGUILayout.HorizontalScope(++count % 2 == 0 ? GUI.skin.box : GUIStyle.none))
            {
                GUILayout.Label(Labels[(int)key], GUILayout.Width(190));
                GUILayout.Label(key.ToString(), EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(stats[key].ToString("0.###"), stats[key] > 0 ? EditorStyles.boldLabel : EditorStyles.miniLabel, GUILayout.MinWidth(64));
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.LabelField($"{count} / {Keys.Length}개 표시  ·  목록 복사 후 스프레드시트에 붙여넣기", EditorStyles.miniLabel);
    }

    private bool Visible(GameplayStat id)
    {
        if (hideZero && GameplayStatistics.Local[id] == 0) return false;
        int category = id <= GameplayStat.TUTORIAL_COMPLETED ? 1 :
            id <= GameplayStat.BOSS_DEMON_KING_FLAWLESS ? 2 :
            id <= GameplayStat.ROUTE_SHADOW_BOSS_REACHED ? 3 :
            id < GameplayStat.SYS_MAP_GENERATION ? 4 : 5;
        return (group == 0 || group == category) &&
            (id.ToString().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
             Labels[(int)id].Contains(search));
    }
}
