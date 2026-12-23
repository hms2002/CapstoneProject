# 첫 패치 대화와 호감도 표시

2026-12-22 · CubeHood · 구현

## 변경

- [튜토리얼 마왕](../../Assets/_Project/Data/Dialogue/Ink/TutorialDarkLordScript1.ink)의 첫 선택지에 마왕이 정체를 밝히고 용사를 언급하는 답변을 추가했다. 두 번째 선택지의 답변은 유지하고 의문의 웃음에서 합류한다.
- [버피](../../Assets/_Project/Data/Dialogue/Ink/AnimatedVariants/BuffyEventDialogue.ink)에 보상 없는 `training_after`를 추가했다. `BuffyTrainingTarget`이 상자와 바위의 완파 여부를 판단하고 `DialogueTrigger`에서 수동 대화를 시작할 때 경로를 선택한다. 첫 조우 저장 키와 완파 직후의 자동 반응은 유지했다. [훈련방 구조](../StructureMemory/ProceduralDungeonRoomPipeline.md)
- 두 Ink에 대응하는 JSON과 `DataSheets/Localization/InkInventory.json`을 갱신했다. `GameText.csv`와 공유 키, 한국어·영어·일본어·중국어 간체·번체 테이블에 새 대사 3개를 추가했다. `BuffyTrainingAuthoring`의 전체 가져오기 대상은 29행이다.
- `DialoguePresentationSequencer`와 `DialogueView`가 대화 상대를 `AffectionUI`에 전달한다. `EncyclopediaCreatureTab`, `EncyclopediaCharacterEntryView`, `EncyclopediaCreatureDetailView`도 사샤의 상한에 맞춰 하트를 4칸으로 표시한다. 항목 변경 시 하트와 행 너비를 다시 계산한다. [도감 구조](../StructureMemory/EncyclopediaCreatureTabs.md)
- [멜타 NPC 데이터](../../Assets/_Project/Data/Dialogue/NPC/SlimeQueenBossNpc.asset)에서 5단계 텔레포트 안내 보상을 해제했다. 1·2단계 보상, 기존 호감도와 보스의 하트 수는 유지했다. [대화와 호감도 구조](../StructureMemory/ScriptSystems/DialogueNpcAffectionStructure.md)

## 확인

- 프로젝트 Ink 컴파일러로 두 JSON을 생성하고 분기와 태그를 대조했다. Unity 6000.4.2f1의 격리된 작업 폴더에서 번역 테이블을 저장하고 신규 키와 5개 언어의 새 항목만 반영했다.
- UI 최초 MSBuild에서 공용 출력 폴더 정리 중 Ink DLL이 삭제돼 실패했다. 별도 출력 폴더에서 `Editor.csproj` 및 Gameplay·UI 참조 빌드가 성공했다(오류 0, 경고 434). 기본 출력 폴더의 `UI.csproj` 재빌드도 성공했다(오류 0, 경고 84). 생성 프로젝트 파일은 유지했다.
- 씬과 프리팹의 참조, 도감 하트 계층과 보상 행 비활성화, 보상 지급 경로, 변경 파일과 공백을 확인했다. 프로젝트 전체의 Unity 임포트, 자동 테스트, Play Mode, Player 빌드는 실행하지 않았다. 실제 플레이에서 선택지별 대사, 훈련방 재입장, 사샤와 다른 캐릭터 사이의 하트 정렬 전환, 멜타 보상 목록을 확인할 여지가 남아 있다.
- 문서 영향은 SessionLog와 기존 StructureMemory 3건이다. ErrorLog·DecisionLog 및 Presentation HTML 갱신은 필요하지 않다.

## 2026-12-22 호감도 상한 후속

- `NpcAffectionDialogue`에서 보스 상한을 5로 정하고 일반 NPC는 유효한 마지막 보상 단계를 사용한다. `AffectionManager`는 상승량을 남은 칸으로 제한한다. 이미 5 이상인 보스는 대화 진행 콜백을 실행하고 상승 효과, 런 획득 기록, 저장값 변경을 건너뛴다. `DemoCheatService`의 멜타 증가 경로도 같은 상한을 적용했다.
- `DialogueView`와 `AffectionUI`는 버피 1칸, 사샤 4칸, 보스 5칸을 표시한다. 벨카·서기관·파셀의 호감도 UI는 열지 않는다. `EncyclopediaCharacterEntryView`와 `EncyclopediaCreatureDetailView`는 같은 기준으로 목록과 상세 UI를 전환하고 숨긴 영역을 설명에 사용한다.
- 등록된 9명의 데이터, 보스 재조우 조건, 저장 및 대화 진행 경로, 프리팹 하위 구조와 코드 참조를 확인했다. `UI.csproj`와 Gameplay 참조 MSBuild 성공(오류 0, 경고 318). 후속 작업에서 Ink, 저장 데이터, 씬과 프리팹은 수정하지 않았다. 자동 테스트, Unity 플레이 및 Player 빌드는 실행하지 않았다. 실제 화면 전환과 상한을 넘긴 기존 프로필에서의 대화는 플레이 확인이 남았다.
- 문서 영향은 SessionLog, 대화와 도감 StructureMemory, [DecisionLog](../DecisionLog.md)다. ErrorLog와 Presentation HTML 갱신은 필요하지 않다.

## 2026-12-23 보스 승패 기록과 다음 조우 인사

- 네 보스 씬이 사용하는 `BossEncounterDirector`와 구형 `BossTalkManager`가 실제 전투 시작 시 `BossDialogueRunner`의 기록 대상 NPC를 [BossEncounterEndDirector](../../Assets/_Project/Runtime/Features/Bosses/Common/FSM/Core/BossEncounterEndDirector.cs)에 전달한다. 보스전 전체 클리어와 전투 중 일반 패배만 한 번 기록한다. 종료와 비활성화 시 구독을 정리한다.
- `SlimeQueenBossNpc.asset`, `DragonBossNpc.asset`, `SpiriEncounterDialogueAuthoring.cs`에서 승패 인사를 직전 보스전 결과로 판정한다. 스피리의 승패 대사 이름은 보스 관점이다. 인사 가중치, 연속 중복 제외, Ink 본문, 씬, 저장 형식은 그대로다. 과거에 기록되지 않은 결과는 추정하지 않는다.
- MSBuild로 `Editor.csproj`와 참조 프로젝트를 별도 경로에 빌드했다. 오류 0건, 경고 430건이다. 변경한 다섯 스크립트에는 경고가 없었다. 테스트 복사본의 게임 파일 7개와 보스 씬 4개는 원본과 일치했고 기존 저장 및 백업 파일 8개의 SHA-256도 전후 동일했다.
- Unity 6000.4.2f1 Play Mode에서 별도 프로필로 보스 방에 직접 진입했다. 체력을 조절해 승패를 유도하고 패배 시 게임 오버 귀환을 실행했다. 일반 보스 승리 후에는 런 종료를 호출했고 마왕은 최종 패턴 이후 처치해 엔딩 슬라이드를 건너뛰고 승리 화면에서 귀환했다. 매번 슬롯을 다시 읽고 클로에·멜타·스피리·마왕의 직전 승패 인사 8가지에 대해 후보, Ink 경로, 한국어 표시 문장을 확인했다. 테스트 중에만 난수 시드를 지정했다.
- 분열과 분신 한쪽 처치만으로 멜타 승리가 기록되지 않았다. 분열 후 패배, 다른 보스 기록 보존, 처치 후 런 패배, 시간 초과 및 중단도 확인했다. 마왕 단독 실행은 승패 후 재조우까지 통과했다. 첫 검증 시도에서는 마왕의 체력 10% 최종 패턴에서 멈춰, 이후에는 패턴 개시 후 한 번 더 체력을 소진시켰다.
- Suggested Later — 화면을 촬영한 세 실행에서 마왕을 이기고 허브로 돌아갈 때 `DemonKingController.OnDestroy`에서 [EgoSwordActor.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Actors/EgoSwordActor.cs)의 `CleanupForBossBattleEnd`가 제거 중인 마왕에게 검을 다시 연결해 Unity가 테스트를 실패 처리했다. 마지막 실행에서 저장된 테스트 슬롯을 수정하지 않고 Unity를 재시작해 1승 1패와 직전 승리, 플레이어가 마왕을 이긴 뒤의 인사를 확인했다. 보스 방 직접 로드 중 EventSystem 중복 경고도 관찰했다. 두 항목 모두 이번 수정 범위에서 제외했다.
- 문서 영향은 SessionLog, [대화 StructureMemory](../StructureMemory/ScriptSystems/DialogueNpcAffectionStructure.md), [ErrorLog](../ErrorLog.md)다. DecisionLog와 Presentation HTML 갱신은 필요하지 않다.

## 2026-12-23 마왕 처치 후 허브 귀환 오류 후속 확인

- [EgoSwordActor.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Actors/EgoSwordActor.cs)의 `CleanupForBossBattleEnd`에서 제거 중인 마왕에게 검을 다시 붙이던 호출을 뺐다. 사망 연출에서 분리된 검은 기존 효과 정리와 비활성화를 거쳐 보스 씬과 함께 사라진다. 전투 중 회수 동작은 유지했다.
- Unity 6000.4.2f1 복사본의 별도 슬롯에서 보스 방에 직접 진입해 체력을 조절했다. 최종 패턴과 처치 연출을 거쳐 엔딩 슬라이드를 건너뛰고 영문 승리 화면의 `Return` 버튼 이벤트를 실행했다. 일반 귀환은 수정 전후 모두 성공했다. 귀환 직후 마왕을 검보다 먼저 제거한 조건에서는 동일한 `SetParent` 오류가 수정 전 1건, 수정 후 0건이었다.
- 수정 후 두 경우 모두 허브에 플레이어가 있고 보스와 검이 사라졌으며 런이 종료됐다. 저장 파일에서 마왕 1승과 `PlayerVictory`를 다시 읽었다. 원본 저장 및 백업 파일 8개의 SHA-256은 전후 동일했다. 직접 진입 시 EventSystem 중복 경고와 Unity 에디터 SearchDatabase 예외는 별도로 관찰했다.
- Gameplay MSBuild는 오류 0건, 경고 176건이었다. 복사본의 검증용 변경을 되돌리고 Windows 64비트 플레이어 빌드에 성공했다. 씬 13개와 5개 언어 테이블을 확인했다. 빌드 결과에서 `BurstDebugInformation_DoNotShip` 폴더를 제외한 288개 파일을 점검했다. Steam 업로드나 배포 후 실행은 하지 않았다.
- Suggested Later — 저장소의 `output`, `outputs`, `tmp`에서 추적 중인 7,307개 파일과 개인 슬롯 백업을 별도로 검토한다. `Assets/_Project/Unused`의 8개 항목은 빌드 보고서와 Addressables 카탈로그에서 확인됐다. 기존 파일 삭제나 Git 추적 변경은 하지 않았다. [오류 기록](../ErrorLog.md)
