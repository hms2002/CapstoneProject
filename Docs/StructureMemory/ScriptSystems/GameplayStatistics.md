# 로컬 플레이 통계

Runtime/Core/Save/GameplayStatistics.cs의 GameplayStat 이름이 외부 도구에 전달할 키다. 숫자는 메모리 배열 인덱스이며 저장 ID로 쓰지 않는다. 세이브 슬롯별 기록이 아니라 실행 중 누적이며 TestScene에서는 집계하지 않는다. GamePlayDataManager 초기화 시 세션을 비운다.

- GamePlayDataManager, UIManager, TitleReturnService, TutorialBossEncounterSequence: 탐험과 튜토리얼 7개. 소요 시간은 종료한 탐험의 runElapsedSeconds 합계. 명시적인 타이틀 복귀와 게임 종료를 중단으로 처리한다.
- RunProgressCoordinator, GE_Damage_Spec: 보스 4종 각 7개. 시작부터 처치까지의 게임 시간은 성공한 시도만 합산한다. 플레이어 보호막과 체력의 실제 감소량을 합산하며 이 경로로 피해가 없으면 무피격이다.
- DungeonGenerator: 선택 복도 3종 각 6개. 탐험 내 최초 진입 순서 기준이며 마왕 복도는 순번을 소비하지 않는다. 보스 도달 기준은 전투 시작이다.
- DungeonRoomBuilder.RoomObjects, MerchantNPC, AlarmBellInteractable, TreasureChest, DungeonReturnPortal, DungeonReturnTravel: 상호작용 8개. 방문과 구매는 탐험 내 테마 및 방 번호별 최초 1회씩, 포탈은 실제 이동 기준이다.
- DungeonGenerator, PlayerSceneRestoreBootstrapper, AddressableAssetProvider: 진단 6개. 복원 재시도는 요청 하나로 세며 최초 실패와 이후 복구를 구분한다.

Tools/Statistics/Local Gameplay Stats에서 확인한다. 초기화는 누적값만 비우므로 온전한 탐험 지표가 필요하면 시작 전에 실행한다. 새 키를 추가하면 GameplayStatisticsWindow의 라벨 순서와 필터, 카탈로그 테스트를 함께 갱신한다.

## 외부 도구 연결

GamePlayDataManager 초기화 후 GameplayStatistics.Local.Destination에 IGameplayStatisticsSink 구현을 할당한다. Add는 누적값이 아닌 증가량을 동기적으로 받으므로 메인 스레드에서 대기하지 않고 큐에 넣은 뒤 반환해야 한다. 전달 예외는 DeliveryFailures에만 기록하며 재시도, 저장, 동의 처리, 네트워크 전송은 구현하지 않았다. 연결 해제는 null 할당이다.
