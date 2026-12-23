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
