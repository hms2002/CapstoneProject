# 로컬 플레이 통계 1차

Steam 없이 67개 지표의 집계와 점검이 가능하도록 런, 전투, 탐험, 상호작용, 진단 처리 지점에 연결했다. 저장 형식과 씬은 변경하지 않았다. 변경 파일별 책임은 [구조 메모](../StructureMemory/ScriptSystems/GameplayStatistics.md) 참고.

GameplayStatisticsWindow에서 검색, 필터, 초기화 및 TSV 복사를 지원한다. GameplayStatisticsPlayModeTests에서 중복, 전달 실패, 보스 단계, 피해량, 마왕 복도 상점과 수집 제외 조건을 검증했다. 새 스크립트 3개의 meta는 Unity가 생성했다.

Unity 6000.4.2f1 PlayMode 선택 테스트 157/157 통과(통계 5개 포함). Editor.csproj, ProceduralPlayModeTests.csproj 빌드 오류 0, 경고 각각 435, 315. 전체 67개 실제 플레이 및 창 조작, 외부 서비스 연동은 검증하지 않았다.
