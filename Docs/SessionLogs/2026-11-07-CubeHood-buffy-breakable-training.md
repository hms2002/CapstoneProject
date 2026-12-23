# 버피의 타격 훈련

- 최초 작성 2026-11-07. 작성자 GitHub 로그인 `CubeHood`는 [기존 사용자 확인 기록](2026-11-05-CubeHood-relic-shot-audio.md)을 따랐다.
- Implementation. 상자와 바위 훈련, 단계별 무작위 보상, 완파 대화, 호감도 1 해금, 기존 버피 모드 원복이 범위다.

## 변경

- [BuffyTrainingTarget](../../Assets/_Project/Runtime/Features/Map/Events/BuffyTrainingTarget.cs)이 기본 공격 발동당 적중 한 번을 기록하고 3타마다 비속성 스탯 한 개를 올린다. 8종 및 수치 3개를 동확률로 독립 추첨하며 스탯 중복을 허용한다. 상자 9타와 바위 12타의 마지막 보상에는 8% 확률로 최대 체력 +1을 별도 적용한다.
- [CombatDamageAction](../../Assets/_Project/Runtime/Core/Combat/CombatDamageAction.cs)은 훈련물 접촉을 실제 적 피해와 적중 효과 전에 분기한다. [GamePlayData](../../Assets/_Project/Runtime/Core/Save/GamePlayData.cs)와 [런 수명](../../Assets/_Project/Runtime/Infrastructure/Save/RunSessionLifecycleService.cs)은 런 시작 시 모드와 저장된 호감도를 고정하고 방 재생성 때 타격과 대화 진행을 복구한다. 기존 플레이어 런타임 전환 상태가 스탯 기본값을 이어받는다.
- [공용 버피 모듈](../../Assets/_Project/Prefabs/Map/Procedural/Events/BuffyHealthTime/BuffyHealthTimeEventModule.prefab)은 원본 시트에서 슬라이스한 7개 스프라이트와 픽셀 파편 이미터를 참조한다. 방 문맥의 월드 중심에 훈련물을 배치한다. 기존 세 기구와 안내는 `EnableBreakableTraining = false`로 원복할 수 있다. 소스 설정 변경에는 스크립트 재컴파일과 새 런 시작이 필요하다.
- [버피 Ink](../../Assets/_Project/Data/Dialogue/Ink/AnimatedVariants/BuffyEventDialogue.ink)와 JSON에 새 안내·완파 진입점이 있다. 상자 완파 후 0.5초 유예, 카메라 이동·플레이어 잠금·타이머 정지, 대화와 카메라 복귀를 연결했다. 의욕 선택지만 호감도 +1을 요청한다. [레벨 1 보상](../../Assets/_Project/Data/Dialogue/Affection/BuffyTrainingReward.asset)은 다음 런부터 바위가 나오는 조건을 안내한다. 다섯 언어 22개 키를 추가했다.
- [기존 구조 메모리](../StructureMemory/ProceduralDungeonRoomPipeline.md)에 모드·타격·완료 상태의 소유권과 저작 위치를 기록했다.

## 검증

- Unity 6000.4.2f1 배치 스크립트 컴파일과 프리팹/스프라이트/번역 자산 저작이 종료 코드 0으로 끝났다. 격리 실행은 라이선스 IPC 연결 실패로 종료했고, 설치된 Editor 실행 경로에서 저작을 마쳤다.
- 생성된 Editor.csproj와 프로젝트 참조의 MSBuild 성공, 오류 0건과 경고 430건. 대상 Gameplay/Editor의 새 소스가 생성 프로젝트에 포함된 것을 확인했다.
- 실제 슬라임·그림자·드래곤 방 정의가 같은 프리팹을 가리키는지 확인했다. Unity가 작성한 레코드에서 기존 기구/안내 레코드와 기존 번역 행을 보존하고, 스프라이트 시트 원본 파일과 임포트 소스의 바이트 일치, 프리팹의 3/4 스프라이트 연결, CSV와 다섯 런타임 테이블의 새 값 110개 일치, Ink 컴파일 결과 일치를 확인했다.
- Unity 종료 로그에 기존 작업 트리에서 수정 중이던 NotoSansCJKtc-Regular SDF의 동적 글꼴 데이터 정리가 기록됐다. 해당 글꼴은 이번 버피 구현 변경 범위 밖이다.
- 자동 테스트, Play Mode, Player 빌드는 실행하지 않았다. 실제 무기 타격, 양쪽 선택지, 카메라 복귀 및 다음 런 바위 배치는 수동 플레이 검증 대상이다.
- Doc Impact Check는 SessionLog 및 기존 StructureMemory. ErrorLog·DecisionLog 변경과 Presentation HTML 갱신 후보는 없다.

## 2026-11-07 첫 조우 연출 후속

- [버피 Ink](../../Assets/_Project/Data/Dialogue/Ink/AnimatedVariants/BuffyEventDialogue.ink)에 `training_first_intro` 다섯 대사와 화면 전환용 큐 두 개를 추가했다. 기존 기구 안내 및 완파 선택지와 분리했다. 첫 조우 마지막 대사는 “자, 당장 몸부터 움직여. 실시!”다. 반복 상호작용은 `training_intro`의 짧은 안내를 사용한다.
- [훈련물 컨트롤러](../../Assets/_Project/Runtime/Features/Map/Events/BuffyTrainingTarget.cs)와 [대화 트리거](../../Assets/_Project/Runtime/Features/Dialogue/DialogueTrigger.cs)는 기존 `npc:4102:training_intro` 첫 조우 키를 재사용한다. 훈련물 확대 중 초상화와 상단 패널을 숨기고 하단 대화는 유지한다. 버피 쪽으로 돌아와 초상화를 복원한다. 입력, 타이머, 카메라 복구는 기존 완파 연출과 같은 정리 경로를 공유한다.
- [공용 프리팹](../../Assets/_Project/Prefabs/Map/Procedural/Events/BuffyHealthTime/BuffyHealthTimeEventModule.prefab)에 큐를 받는 컴포넌트 한 개를 추가했다. CSV와 다섯 언어 테이블에서 첫 조우 5개 키 및 반복 안내 1개 키를 연결했다. Unity 배치 저작은 종료 코드 0이며, Ink 컴파일 결과에서 기존 안내·완파 분기를 보존하고 새 카메라 큐 두 개를 확인했다. 프리팹 사전 스냅샷과 번역값 30개를 대조했다.
- 생성된 Editor.csproj와 프로젝트 참조의 MSBuild는 오류 0건, 경고 395건으로 끝났다. 기존 폰트 및 프로젝트 설정 파일은 저작 전후 바이트가 일치했다.
- Play Mode와 자동 테스트는 실행하지 않았다. 초상화 전환과 카메라 확대의 게임 화면 확인은 남아 있다. SessionLog와 기존 StructureMemory를 갱신했고 ErrorLog·DecisionLog 및 Presentation HTML에는 영향이 없다.

## 2026-11-08 타격감 후속

- [전투 적중 경로](../../Assets/_Project/Runtime/Core/Combat/CombatDamageAction.cs)가 훈련물에서 실제로 집계된 기본 공격에 기존 몬스터 적중음 라우터를 호출한다. 무기의 피해 효과를 전달해 기존 사운드 선택 규칙을 사용한다. 같은 발동의 중복 접촉과 스킬, 지속 피해는 훈련 적중음을 발생시키지 않는다.
- [공용 프리팹](../../Assets/_Project/Prefabs/Map/Procedural/Events/BuffyHealthTime/BuffyHealthTimeEventModule.prefab)과 [저작 코드](../../Assets/_Project/Editor/Tools/Dungeon/BuffyTrainingAuthoring.cs)에서 훈련물의 XY 크기를 2배로 설정했다. 각 단계의 스프라이트와 허트박스가 함께 확대되며 기준점은 유지된다.
- [훈련물 컨트롤러](../../Assets/_Project/Runtime/Features/Map/Events/BuffyTrainingTarget.cs)의 카메라 진동 요청 강도를 일반 타격 0.07, 단계 파손 0.12, 완파 0.27로 조정했다. 연출은 기존 화면 흔들림 설정을 따른다.
- Editor.csproj 및 참조 프로젝트 MSBuild 오류 0건, 경고 428건. 프리팹의 스프라이트 렌더러와 허트박스가 동일한 2배 Transform을 쓰는 점 및 공용 피해 효과의 적중음 경로를 소스로 대조했다. 자동 테스트, Unity Editor 실행 및 실제 청취·플레이 검증은 수행하지 않았다.
- Doc Impact Check는 SessionLog와 기존 StructureMemory다. ErrorLog·DecisionLog 변경 및 Presentation HTML 갱신 대상은 없다.

## 2026-12-22 거대 바위와 타격 연출

- [바위 시트](../../Assets/_Project/Art/Sprites/Events/Buffy/BuffyTrainingRock.png)와 [접지 그림자](../../Assets/_Project/Art/Sprites/Events/Buffy/BuffyTrainingContact.png)는 70×32 시안에 사용한 PNG 원본이다. 16 PPU, 80×64 셀 12장으로 바위 크기를 고정했다. 0·3·6·9타에 기존 스프라이트 ID 네 개를 유지했다.
- [공용 모듈](../../Assets/_Project/Prefabs/Map/Procedural/Events/BuffyHealthTime/BuffyHealthTimeEventModule.prefab)과 [저작 메뉴](../../Assets/_Project/Editor/Tools/Dungeon/BuffyTrainingAuthoring.cs)에 70×32 이동 충돌체, 그림자, 파편, [가림 재질](../../Assets/_Project/Art/Sprites/Events/Buffy/BuffyTrainingRock.mat)을 연결했다. [전용 셰이더](../../Assets/_Project/Art/Shaders/BuffyTrainingRock.shader)는 뒤에 선 용사 주변의 바위만 불투명도 35%까지 낮추고 피격 점멸을 합성한다.
- [훈련물](../../Assets/_Project/Runtime/Features/Map/Events/BuffyTrainingTarget.cs)은 바위에 매 타격 실금을 추가하고 3·6·9·12타에 보상한다. 상자는 이전 3단계와 9타 완파를 유지한다. 두 훈련물의 공격자 정지 시간은 일반 0.033초, 단계 전환 0.067초, 완파 0.100초다. 카메라 진동 강도는 0.07·0.12·0.27이고 지속 시간은 0.15·0.20·0.30초다.
- [바운스 이미터](../../Assets/_Project/Runtime/Presentation/VFX/Presentation/TopDownDebrisBounceEmitter2D.cs)에 조각을 추가하는 경로를 연결했다. 일반 6개, 전환 14개, 완파 29개가 최대 두 번 튀고 0.24초에 걸쳐 사라진다. 방 비활성화 시 남은 조각을 정리한다. 동작과 수명은 [방 구조 문서](../StructureMemory/ProceduralDungeonRoomPipeline.md)에 기록했다.
- 초기 병렬 MSBuild가 대기 상태에 머물러 해당 작업을 종료했다. 별도 출력 폴더의 단일 프로세스 `Editor.csproj` 및 참조 프로젝트 최종 빌드가 오류 0건, 경고 399건으로 완료됐다. 이번에 변경한 C# 파일의 경고는 없었다.
- Unity 6000.4.2f1에서 첫 저작과 Direct3D 11 재실행 모두 종료 코드 0을 확인했다. 재실행 전후 공용 프리팹과 두 PNG의 메타데이터 해시가 동일하다. 시안과 프로젝트 PNG의 바이트 일치, 세 방의 모듈 참조, 보상 아이콘, 12개 프레임 순서와 충돌 범위를 대조했다. Unity가 직렬화한 빈 필드의 줄 끝 공백은 유지했다.
- 자동 테스트, Play Mode, Player 빌드는 실행하지 않았다. 실제 무기별 판정, 뒤쪽 가림과 완파 직후 이동, 연속 타격의 체감은 플레이 확인 대상이다. 화면 흔들림은 게임의 카메라 드라이버를 사용하고 완파 파편의 이동 거리는 착지 예상값으로 제한한다.
- Doc Impact Check는 SessionLog와 기존 StructureMemory다. ErrorLog와 DecisionLog에 추가한 내용은 없으며 Presentation HTML 갱신 대상도 없다.
