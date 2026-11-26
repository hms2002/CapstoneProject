---
status: partially-refactored
last_reviewed: 2026-11-11
---

# C# 전수 분류 후속 정리

현재 문제는 파일 수 자체보다 중단 시 상태 정리, 숨은 에셋/타입 의존성, 한 파일이 함께 소유하는 서로 다른 책임이다. [1,612개 분류 원장](../StructureMemory/CodebaseFileClassification/README.md)의 삭제 가능 32개와 확정된 내부 중복은 정리했다. 11월 11일 재분류 후 통합 51개와 보류 14개가 남았다. 이전 보류 중 201개는 사용·보존 목적이 확인되어 유지로 옮겼지만, 아래 버그·구조 개선 과제는 해결된 것이 아니므로 그대로 추적한다. [재분류 근거와 9개 잔여 판단](../StructureMemory/CodebaseFileClassification/reclassification-2026-11-11.md).

이 문서는 `Suggested Later` 목록이다. 소스에서 확인한 위험과 실제 플레이에서 재현한 실패를 구분한다. 아래 중단·예외 시나리오는 이번에 플레이로 재현하지 않았다. 기존 Contracts/Architecture가 우선하며 여기 적은 목표는 승인된 설계가 아니다.

## 먼저 확인할 실패·소유권 경계

| 우선순위 / 상태 | 현재 문제와 남아 있는 이유 | 목표 형태 | 위험 및 착수 조건 |
|---|---|---|---|
| P1 / proposed | `PlayerSceneRestoreBootstrapper.OnDisable`이 confirmation coroutine을 멈추지만 pending 플래그를 지우지 않는다. 확인 실패 뒤 준비 재시도도 분명하지 않다. bootstrap 흐름 변경을 이번 정리에서 제외했다. | 요청·확인·실패·중단이 같은 소유권으로 pending 상태를 닫도록 한다. | disable/re-enable, 복원 직후 다음 프레임 실패를 재현하고 저장·씬 복원 계약을 먼저 확인한다. 장비 확인이 GAS 전체 복원 성공을 뜻하는지도 별도 결정한다. |
| P1 / proposed | `MonsterReturnHome2D`의 밖에 있는 동안 경로 생성 실패는 매 프레임 재시도할 수 있고, 기존 경로가 있으면 갱신 경로로 내려가지 않는다. 현재 동적 AddComponent 경로가 사용 중이다. | 기존 재탐색 주기와 경로 갱신을 실제 귀환 루프에 일관되게 적용한다. | 이동 표적·막힌 경로·탐색 실패를 재현한다. 귀환 속도/AI 우선순위를 바꾸지 않는다. |
| P1 / proposed | `TackleAttack`의 legacy 진입은 거리·벽·쿨다운 검사를 하지만 FSM 요청은 context만 만든다. 실제 프리팹은 FSM 경로를 사용한다. | 동일한 공격 가능 조건을 기존 검사 함수에서 공유한다. | 현재 공격 체감이 달라질 수 있으므로 legacy/FSM의 의도된 차이를 확인한 다음 진행한다. |
| P1 / proposed | `TestSceneControlPanel`은 Awake에 테스트 저장 backend를 설치하고 OnDisable에 원래 backend를 복원하지만 OnEnable에서 재설치하지 않는다. 테스트 UI 재활성화 시 격리 경계가 달라질 수 있다. | 테스트 화면 활성 기간과 저장 backend lease 수명을 맞춘다. | 실제 테스트 씬 disable/re-enable 시나리오와 영구 저장 차단 계약을 먼저 확인한다. 이번에는 저장 정책을 바꾸지 않았다. |
| P1 / proposed | `PresentationPreloadService`가 진단 이력과 미완료 작업 추적에 같은 48개 제한 리스트를 사용한다. 두 asset provider는 첫 async manifest가 진행 중인데 다음 요청을 완료로 돌려줄 수 있다. | 진단 보관 제한과 실제 진행 작업 소유권을 분리하고 공유 요청의 완료 의미를 명시한다. | 48개 초과 동시 작업, 중복 manifest, provider 교체/파괴 시나리오를 확인한다. 취소·핸들 해제 정책부터 정한다. |
| P1 / proposed | `SceneTransitionCoordinator`의 무페이드 경로 준비 대기, `SceneConnectionTravelService`의 대상 파괴 후 반환, 여러 연출의 disable/예외 시 lease 정리가 서로 다르다. 기존 실패 처리 수정은 유지했다. | 전환 예약·플레이어 보호·입력·시간·카메라 해제의 책임과 성공 판정을 연결한다. | `SceneRuntimeSaveStructure`와 관련 cleanup 계약을 기준으로 실제 중단 경로를 좁혀 재현한다. 전환 정책을 단순 중복 제거와 섞지 않는다. |
| P2 / proposed | `CombatBuffDebuffApplier`의 source 파괴 감지는 있지만 null source를 제외하는 release guard 때문에 generic source 수명이 완결되지 않는다. `PlayerStatusRuntime`은 handle ID를 받으면서 owner 일치를 검증하지 않는다. 현재 caller 오사용은 확인하지 않았다. | handle 유효성·owner·source 파괴의 의미를 정한다. | 현재 producer의 정상 cleanup을 보존한다. API 계약과 해당 실패 호출부터 확인한다. |
| P2 / proposed | `GameOverPresentationController`, `PlayerHubSpawnPresentation2D`, `PlayerSpawner`, 대화/카메라 연출의 OnDisable과 정상 종료가 같은 자원을 모두 돌려주는지 불명확하다. | 중단 후 남는 입력/시간/카메라/그림자/선택 상태를 기존 owner에서 정리한다. | 외부 비활성화 또는 예외를 실제로 만들 수 있는 경로를 먼저 확인한다. 재현되지 않은 가능성을 확정 버그로 보고하지 않는다. |
| P2 / proposed | `PuddleShaderVisual`은 소유 Mesh를 생성하지만 파괴 경로가 없다. `PuddleBlobVisual`은 별도 Mesh 수명을 가진다. | 각 시각 컴포넌트가 자신이 만든 Mesh를 정확히 한 번 정리한다. | 같은 renderer를 공유하는 실제 프리팹에서 생성·교체·파괴 수명을 확인한다. 다른 컴포넌트의 Mesh를 파괴하지 않는다. |

## 큰 파일과 의존성

줄 수는 작업 시작 스냅샷 기준이며 주석도 포함한다. 이미 없앤 private 코드 때문에 현재 줄 수는 다를 수 있다.

| 대상 | 현재 문제 / 존재 이유 | 목표 형태 | 위험·착수 조건 / 상태 |
|---|---|---|---|
| `LevelDesignEditorWindow` 4,116줄, `RoomPieceEditorWindow` 3,922줄 | 실제 제작 도구이며 입력·배치·연결·저장·검증·preview가 한 창 안에 있다. | 기존 명령/저장/preview 경계를 따라 기능 책임을 드러낸다. 단순 파일 분할보다 Undo·선택·작성 중 데이터 소유권을 우선한다. | 제작 작업 복구와 저장 후 왕복을 확인할 수 있을 때 착수. `proposed` |
| `DungeonGraphLayoutAssembler` 3,126줄 | topology/role/socket/배치와 구체적 `ParcelDeliveryPointInteractable`의 배송방 판정이 결합한다. 후보 탐색 중 BFS 반복도 있다. | 이벤트 분류를 입력 계획에 전달하고 배치기는 배치에 집중한다. | seed/RNG 순서·방 quota·현재 배송방 제외 규칙 보존. 성능 개선은 측정 후. `proposed` |
| `EgoSwordActor` 2,260줄 | 투척·착지·회수·부패턴과 VFX/경고/오디오 수명을 함께 조율한다. 실제 상태와 cleanup이 있어 삭제 불가다. | 이동/상태와 표시 책임을 기존 playback 경계로 정돈한다. | 부패턴 취소 후 독립 VFX 수명과 recall 순서부터 명시한다. `proposed` |
| `DialogueView` 2,154줄, `GameOverPresentationController` 1,675줄 | 표시 처리와 입력/시간/스냅샷/게임 상태 보호가 섞인다. | UI는 상태를 표시하고, 세션 owner가 gameplay lease를 갖는 기존 방향을 완성한다. | 대화 취소는 [별도 백로그](DialogueDisableSessionCleanup.md)와 연결. 상태 수명 변경을 먼저 승인·검증한다. `proposed` |
| `FloweringBloomPresentationController` 1,811줄 | 한 파일의 여러 MonoBehaviour가 runtime overlay/eye flash/silhouette/outline/weapon mask를 만든다. 자동 등록 backend가 있어 GUID 0이어도 사용 중이다. | authored prefab과 명시적 binding/cleanup 경계로 옮긴다. | 씬/프리팹 작성 승인이 필요하다. 파일만 쪼개는 것으로 해결하지 않는다. `proposed` |
| `UpgradeLakePresentation` 1,426줄 | 직렬화 마이그레이션, preset/CRC, 숨은 hierarchy fallback, shader/GPU ripple 수명이 결합한다. | 현재 활성인 shader 경로와 소유 자원을 기준으로 이전 분기를 퇴역시킨다. | `UILakeRippleGraphic`과 authored schema를 함께 확인한다. `proposed` |
| `SettingsPanelFakeChainPresentation` 1,196줄, `UIChainDropPresentation` 965줄 | 비슷한 시뮬레이션이지만 좌표계·고정점·입력·소유권이 다르다. | 공통 수학만 공유할 수 있는지 먼저 대조한다. | 외형이 비슷하다는 이유로 상속 기반을 만들지 않는다. `proposed` |
| `SoundManager` 1,367줄, `AddressableAssetProvider` 1,141줄, `LoadingOverlayController` 1,111줄 | 실제 자동 서비스이며 자산/풀/비동기 완료/취소/표시를 갖고 있다. 로딩 overlay의 죽은 244줄은 제거했다. | 서비스별 완료·취소·release의 의미를 명확히 하고 실제 같은 경로만 공유한다. | Sound stop tween 취소, provider 파괴, 대기 queue 완료 시나리오를 확인한다. `partially-refactored` |

## 통합·상속·명시성

| 대상 | 현재 문제 / 왜 남아 있는가 | 목표 / 착수 조건 | 상태 |
|---|---|---|---|
| `IBossAbilityStateBridge`, `IWitchShieldReceiver`, `TemporaryShortcut` | 비어 있는 파생 인터페이스 또는 단일 소비자 계층이다. 타입 판정·상속·factory를 함께 바꿔야 한다. | 기존 `IAIAbilityBridge` 또는 실제 concrete 책임으로 합칠 수 있는지 확인하고 caller를 한 변경에서 정리한다. | proposed |
| `RunModifierRebuildService`와 전달 DTO | 단일 caller에서 aggregation 결과를 다시 복사하는 층이다. | `RunModifierService` 내부의 기존 집계 경계로 줄인다. 적용 순서와 run snapshot 의미가 같아야 한다. | proposed |
| `ChestLootGenerationService` | normal/override 무기·유물 루프가 중복되지만 consumable 채움과 RNG 순서가 다르다. | 동일 부분만 공유한다. 결과만 비슷하다는 이유로 RNG 호출을 재배열하지 않는다. | proposed |
| `BossTalkManager` / `BossEncounterDirector` | 연출 lock 흐름이 닮았지만 전자는 실제 씬 21개 및 승리/패배 기록 의미가 있다. | authored scene migration과 추가 동작 보존 계획을 먼저 만든다. | proposed |
| 짧은 몬스터 runner partial 파일 | 본문은 몬스터 파일에 있고 8줄짜리 runner 파일이 프리팹 GUID를 붙잡는다. | 필요하면 본문만 기존 runner 파일로 옮겨 파일명과 구현 위치를 맞춘다. GUID anchor는 없애지 않는다. | proposed |
| `DialogueSlideFadePresentation`, `TreasureMonster`, `ShadowMonster` | 빈 파생형이어도 실제 prefab identity 또는 concrete type marker다. | base 전환과 marker 정책, 에셋 연결을 함께 마이그레이션할 때만 통합한다. | proposed |
| `IBossSplitHealthPresentation`, `LightningSpearPlacementBeforeRefactor`, `BossDrop` | 현재 호출이 없어도 보존/비교/호환 복원의 명시적 문서 근거가 있다. | 해당 보존 목적을 퇴역시키는 별도 결정 전에는 유지한다. | proposed |

51개 통합 후보와 14개 보류의 개별 이유·참조·위험은 원장의 `classification`, `reclassification`, `risk`를 확인한다. 보류 해제는 파일의 존치 판단이며 동작·구조 위험 해소와 다르다. `keep`에도 추후 개선 가능성이 있으며 '결함 없음' 보증이 아니다.

## Editor 판단과 실제 씬의 불일치

- `BossBattleEndMigrationValidatorWindow`는 legacy handler를 요구하는 경로가 남지만 현재 Shadow/Dragon/Slime 씬은 `BossEncounterEndDirector`를 사용한다. Director 소유권·suppression을 인식해야 한다. 현재 suppression만으로 보상이 중복된다고 결론 내리지 않는다. 상태 `proposed`; 현재 보스 authoring validator를 수정하는 작업에서 착수한다.
- `ProceduralDungeonSceneInstaller`의 새 기본 정책 4~5개 방과 대표 theme layout이 요구하는 6~8개 방이 맞지 않아 seed 탐색으로 해결할 수 없는 조합이 있다. 기존 authored profile과 신규 생성 정책을 구분해야 한다. 상태 `proposed`; 새 프로필 생성 요구가 있을 때 규칙을 먼저 정한다.
- `GameplayTagEditor` ID 예약, `CombatBalanceEditorWindow` override 생성, `UpgradeTreeEditor` 삭제/GUI begin-end 문제는 해당 파일 원장에 남겼다. 이번에는 실행 도구의 정책을 바꾸지 않고 죽은 내부 코드만 정리했다.

## 관련 문서와 종료 조건

- [전체 분류 및 확인 한계](../StructureMemory/CodebaseFileClassification/README.md)
- [실제 변경 파일과 이유](../StructureMemory/CodebaseFileClassification/changes.md)
- [씬·저장 구조](../StructureMemory/ScriptSystems/SceneRuntimeSaveStructure.md)
- [보스·몬스터 구조](../StructureMemory/ScriptSystems/BossAndMobEncounterStructure.md)
- [대화 중단 cleanup](DialogueDisableSessionCleanup.md)
- [LightningSpear 설정 소유권](LightningSpearSettingsOwnership.md)
- [BossDrop 호환 이력](BossDropResponsibilitySplit.md)

각 후속 작업은 기존 Contracts/Architecture와 실제 에셋 연결을 확인한 후 명확한 실패 사례 또는 책임 경계 하나를 대상으로 한다. 자동 테스트 실행은 별도 사용자 요청이 있을 때만 한다. 이번 전체 분류 자체는 완료되었으며, 이 백로그의 존재가 즉시 추가 변경을 승인하지 않는다.
