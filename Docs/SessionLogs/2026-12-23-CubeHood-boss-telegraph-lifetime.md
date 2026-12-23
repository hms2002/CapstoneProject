# 마왕 강베기와 추적형 공격 예고 정리

2026-12-23 · CubeHood · A와 B 구현 및 복사본 검증

## 변경 범위

- [AttackTelegraphSpec.cs](../../Assets/_Project/Runtime/Core/Presentation/Telegraph/AttackTelegraphSpec.cs)의 `WithManualRelease()`로 갱신하는 공격이 수명을 직접 관리할 수 있다. 기본값은 기존 시간 만료 방식이다. 진행도, 피해 수치, 예고 시간은 유지했다.
- [AttackTelegraphService.cs](../../Assets/_Project/Runtime/Presentation/Telegraph/AttackTelegraphService.cs)와 [AttackTelegraphView.cs](../../Assets/_Project/Runtime/Presentation/Telegraph/AttackTelegraphView.cs)는 이미 파괴되거나 회수된 핸들의 호출을 무시한다. 시간 만료와 일괄 정리에서 `Release`를 호출하고, 회수와 외부 파괴 때 서비스 목록에서 뺀다.
- [DemonKingAbilityLogics.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/DemonKingAbilityLogics.cs)에서 추적 경고의 수명을 구분했다. [강베기](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingHeavySlash.cs)는 추적과 방향 고정 각 단계에서 표시와 임시 스타일을 회수하고 중단 시에도 `finally`로 정리한다. [검 던지기](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingThrowEgoSword.cs), [연속 찌르기](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingPierceCombo.cs), [유도 마법](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/AbilityLogicAsset_DemonKingHomingMagic.cs)에서도 단계 종료와 취소 시 회수한다.
- [EgoSwordActor.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Actors/EgoSwordActor.cs)는 회수 경로와 도착 경고를 기존 회수 초기화 시점에, 내려찍기 경고를 동작 종료 시점에 정리한다. [스피리 술통 투척](../../Assets/_Project/Runtime/Features/Bosses/DragonBoss/Abilities/AbilityLogic_DragonAlcoholThrow.cs)은 착탄 지점과 조준선을 함께 회수한다.
- [구조](../StructureMemory/ScriptSystems/BossAndMobEncounterStructure.md), [오류 기록](../ErrorLog.md), [수명 결정](../DecisionLog.md)을 갱신했다. 공용 능력 실행 예외 복구(C), 씬, 프리팹, 설정, 저장 형식은 변경하지 않았다.

## 검증

- MSBuild에서 Gameplay와 Presentation이 각각 오류 0건으로 완료됐다. 경고는 각 빌드에 참조 프로젝트를 포함해 176건, 263건이었다. 변경 파일에서는 기존 술통 투척의 미사용 필드 경고가 있었다.
- Unity 6000.4.2f1 별도 복사본에서 원본과 변경 소스 10개의 바이트 일치를 확인했다. 별도 슬롯에서 보스 방에 직접 진입했다. 패턴을 지정하고 플레이어를 보호한 상태에서 실제 그로기 게이지에 누적치를 넣었다. 체력 구간은 보스의 현재 체력을 조절했다.
- 수정 전에는 강베기 추적 경고를 먼저 파괴해 제보와 같은 `MissingReferenceException`을 재현했다. 수정 후 같은 조건에서 강베기가 정상 종료됐다. 자동 만료와 수동 회수 구분, 만료 후 핸들 사용, 중복 회수 및 일괄 정리도 통과했다.
- 강베기 추적 중·고정 약 41ms 전·고정 후, 검 투척 약 43ms 전, 연속 찌르기와 유도 마법 추적 중에 중단했다. 6건 모두 경고 제거와 실행 해제, 회복 반격 1회 완료를 확인했다. 정상 검 투척, 내려찍기, 체력 50% 돌진, 회수 경고 2개 정리, 10% 최종 패턴과 체력 제한 해제, 처치, 승리 버튼 귀환, 허브에서 저장된 1승 재조회까지 통과했다.
- 스피리의 술통 투척은 정상 완료와 그로기 중단 양쪽에서 원형 착탄 경고와 조준선의 제거를 확인했다. 수정 후 두 실행 모두 공격 관련 예외와 패턴 시작 실패가 0건이었다. 원본 저장 및 백업 8개의 SHA-256은 전후 동일했다.
- 원래 플레이에서 최초 파괴를 요청한 정확한 시점은 확정되지 않았다. 일반 플레이 전체와 Steam 배포본 실행은 검증하지 않았다. 별도 검증 코드는 복사본에서만 사용했다.

## Suggested Later

- 직접 진입 중 EventSystem 중복 경고와 에디터 SearchDatabase 예외가 기록됐다. 공격 검증 결과와 분리해 두었다.
- 다른 종류의 능력 예외가 발생한 뒤의 복구는 이번 검증 범위에 포함되지 않는다. 공용 실행기 수정 여부는 사용자 결정에 맡긴다.

## 2026-12-24 후속 조사 및 마왕 방 EventSystem 정리

- [마왕 방](../../Assets/_Project/Scenes/LeeJunmo_Boss_DemonKing.unity)의 최상위 EventSystem(419935125)을 비활성화했다. 기존 GlobalUIRoot/Services/EventSystem을 그대로 사용한다. 활성값 한 바이트를 메모리에서 되돌린 뒤 수정 전 SHA-256과 일치함을 확인했다. 게임 코드, 공통 프리팹, 연출, 진행 조건과 C는 변경하지 않았다.
- Unity 6000.4.2f1 복사본에서 주요 씬·프리팹·스크립트 등 13개가 원본과 동일함을 확인했다. 두 실행에서 별도 저장 경로를 사용했다. 마지막 복도의 포털 앞에 플레이어를 배치하고 F로 진입했다. 대화 선택지 1번과 호감도 보상 창, 2번 응답 모두 조우 연출을 마치고 전투로 이어졌다.
- 패배 경로에서는 전투 중 인벤토리 제한, 일시정지와 재개, 마왕의 공격으로 체력 6에서 0까지 소진을 확인했다. 승리 경로에서는 마왕의 체력을 조절해 최종 패턴과 처치를 유도했다. 10% 보호 해제 후 처치하고 엔딩을 스페이스로 진행했다.
- 두 결과 화면에서 인벤토리와 귀환을 가상 마우스로 각각 한 번 클릭했다. 각 이벤트는 한 번씩 처리됐다. 허브의 대화 종료 후 V로 인벤토리를 다시 열고 닫았으며 저장 파일의 마왕전 패배 1회와 승리 1회를 각각 확인했다. 복도 출발부터 허브 입력 복귀까지 패배 7,437회, 승리 7,045회 관찰한 결과 동일한 공통 EventSystem 하나가 활성 상태였다. 지속적인 중복 경고는 두 실행 모두 0건이었다. 원본 저장 및 백업 8개의 해시는 동일했다.
- 배치 모드에서 Esc가 전달되지 않아 일시정지 진입에는 기존 입력 처리 함수를 호출했다. 키보드·패드의 선택 이동과 마우스 버튼 입력은 가상 장치로 확인했다. 물리 Esc 키, 타이틀부터의 전체 플레이와 Steam 실행은 미확인이다.

### Suggested Later

- 씬 로드 시 일시적 등록 경고가 실행당 한 번 발생했다. 에디터의 SearchDatabase 예외와 함께 별도로 남겨 두었다.
- 처치 연출이 기존 씬에 설정된 Boss1BreakdownAnim을 요청했지만 DarkLordBoss 컨트롤러에 해당 상태가 없어 경고가 한 번 발생했다. 엔딩과 허브 귀환은 완료됐다. 연출 설정은 수정하지 않았다.
- 예비 실행에서 체력을 1로 조절한 뒤 첫 피격으로 사망하면 사인이 Unknown Enemy로 표시됐다. 정상 체력에서 여러 차례 피격된 최종 실행은 Demon Lord로 표시됐다. 전투 중 마왕 체력을 강제로 낮춘 예비 실행에서는 최종 패턴의 첫 시도가 실패하고 재시도 때 시작됐다. 두 조건은 일반 진행에서 추가 확인이 필요하다.
