# C# 1,612개 전수 분류와 최소 정리

최신 분류는 2026-11-11 후속 기록 기준 **삭제 가능 32 / 통합 51 / 유지 1,515 / 보류 14**다. 아래 11월 10일 수치는 최초 감사의 이력이며, [재분류 보고서](../StructureMemory/CodebaseFileClassification/reclassification-2026-11-11.md)에 기존 보류 231개의 변경 이유와 남은 9개 판단 단위를 기록했다.

- 작성자: `nadoman354`
- 첫 기록일: 2026-11-10
- 작업: `codebase-file-classification`
- 모드: 사용자가 허용한 Implementation 범위 안에서 조사와 최소 정리를 병행. Ponytail full 적용.
- 시작 스냅샷: 2026-11-08. 중단 후 2026-11-10에 남은 62개부터 재개했다. 이 세션 문서는 11월 10일 처음 만들었다.

## 범위와 성공 기준

사용자는 서브에이전트로 영역을 나눠 당초 집계한 1,612개 C#의 본문과 에셋 참조를 확인하고 삭제 가능/통합/유지/보류로 분류하도록 요청했다. 확실히 불필요한 부분만 기존 동작을 유지하면서 정리했다.

대상은 `Assets/_Project/Runtime` 및 `Assets/_Project/Editor`이다. 기존 미커밋 변경은 보존했다. 새 추상화, manager, 의존 패키지를 추가하지 않았고 authored 씬/프리팹/직렬화 이름/enum 값/asmdef/bootstrap 흐름을 변경하지 않았다. 증명된 미사용 스크립트 삭제에 한해 짝이 되는 `.meta`도 제거했다.

사전 위험은 GUID가 0이어도 동적 생성·Unity callback·상속·관리 참조·문자열 호출이 살아 있을 수 있다는 점, 짧은 partial 파일이 프리팹 MonoScript 식별자일 수 있다는 점, 이미 복원한 호환 파일과 벤치마크 기준이 있을 수 있다는 점이었다. 이 경우는 호출/생성/에셋/보존 문서를 함께 확인하거나 보류했다.

성공 기준은 1,612개 고유 분류, 전수 본문 SHA 기록, 삭제 후보의 최종 참조 대조, 변경 동등성 검토, 실제 컴파일 확인, 지속 가능한 파일별 결과물이다.

## 결과와 변경 파일

| 분류 | 파일 수 | 처리 |
|---|---:|---|
| 삭제 가능 | 32 | C#와 meta 삭제 완료 |
| 통합 | 35 | 후보 기록, 파일 통합 미실행 |
| 유지 | 1,314 | 사용 경로 보존 |
| 보류 | 231 | 호환/에셋/상태 수명/설계 판단 필요 |
| 합계 | 1,612 | 중복·누락 없음 |

- C# 32개 삭제 + 기존 C# 117개 내부 정리. 시작 스냅샷 대비 +429 / −5,333줄, 순수 **4,904줄 감소**. 현재 같은 범위는 **1,580개**다.
- [변경 파일 149개와 각 이유](../StructureMemory/CodebaseFileClassification/changes.md)에 C# 전체 목록을 남겼다. 유지·통합·보류 분류와 내부 코드 정리 여부는 별개다.
- [전체 요약과 영역별 Markdown 원장](../StructureMemory/CodebaseFileClassification/README.md), [상세 근거 JSONL](../StructureMemory/CodebaseFileClassification/classification.jsonl), [참조 검사·삭제 근거](../StructureMemory/CodebaseFileClassification/reference-scan.json)를 추가했다. 6개 영역 원장은 모든 1,612개를 한 파일당 한 행으로 기록한다.
- `Tools/Validation/TutorialBossSceneValidation.py`: 삭제된 private helper를 기준으로 삼던 기존 본문 추출 경계만 수정했다. 검증 도구를 새로 만들지 않았고 실행하지 않았다.
- [후속 백로그](../RefactorBacklog/CodebaseFileClassificationFollowups.md): 큰 파일, 순환/구체 타입 의존성, 얇은 전달 계층, 상속·MonoScript 정체성, 실패/중단 정리의 후속 후보와 착수 조건을 기록했다.
- `Docs/StructureMemory/ScriptSystems/EncyclopediaStructure.md`: 비어 있던 postprocessor가 import/slicing을 수행한다는 부정확한 설명을 고쳤다.
- `Docs/StructureMemory/ScriptSystems/BossAndMobEncounterStructure.md`: 삭제한 미사용 groggy pair 대신 실제 authored cue 경로를 기록했다.
- `Docs/RefactorBacklog/BossDropResponsibilitySplit.md`: 과거 삭제 이후 호환 스크립트가 복원됐다는 현재 상태를 명시했다. 역사적 기록은 유지했다.

대표 정리: 미사용 ring telegraph/진단 컴포넌트/주석뿐인 Editor 파일 제거, LoadingOverlay 244줄·WeaponSkillHUD 253줄·UpgradeTreeEditor 223줄의 도달하지 않는 내부 코드 제거, 동일 helper/조건/정리 흐름 재사용. `AbilityGameplayEventChannel`은 축소되는 waiter 목록을 순회하며 항목을 건너뛰는 경로 대신 기존 안전한 취소 함수를 재사용했다.

빈 public `WarningPopupUI.BindService`와 유일한 호출도 함께 제거했다. 유지한 직렬화 API를 없앤 것은 아니다. `BossDrop`, `IBossSplitHealthPresentation`, `LightningSpearPlacementBeforeRefactor`는 보존 근거가 있어 남겼다.

## 확인한 범위

- 본문 1,612개 / 시작 기준 378,805줄, 고유 경로 1,612개, 누락 0, 중복 0, 원본 SHA 불일치 0.
- 텍스트 소스/에셋 11,806개와 추가 meta 14,261개 및 기타 텍스트/DataSheets 색인. ForceText 설정 확인.
- 삭제 직전 Assets/Packages/ProjectSettings/Tools/DataSheets의 ignore 규칙을 무시한 GUID 재검색: 삭제 대상의 자기 meta 외 참조 0. `AffectionShortcut`의 Editor 색상 arm, `MonsterDrop`의 무발행 이벤트 구독만 함께 제거했다.
- 동적 생성/등록, 상속, 관리 참조, reflection/문자열 호출, Unity lifecycle, AnimationEvent/UnityEvent, Resources 및 caller를 대조했다. 삭제한 같은 이름의 3줄 afterimage stub와 실제 살아 있는 implementation을 구분했다.
- 독립 에이전트가 root 변경 39개, combat/map 29개, items/support 14개, presentation/support 변경 36개와 삭제 10개를 교차 확인했다. 지원 2개는 중복 검토에 포함된다. root가 추가한 LootManager 구독 제거와 최종 삭제 연결부는 별도로 확인했다. 확인된 새 회귀 없음.
- 유지한 변경 스크립트 117개의 meta는 시작 스냅샷과 동일했다. namespace/assembly/직렬화/수명 진입점과 변경 caller를 검사했다.

사용 중인 다중 참조 타입은 관련 YAML component 블록을 표본 확인한 경우가 있다. 모든 씬의 무관한 전체 본문까지 읽었다고 주장하지 않는다. 각 원장의 `asset_review`가 범위를 명시한다. 바이너리 DLL/미디어/아카이브 내부, checkout 밖 콘텐츠, 서드파티/Tests 전체 C# 본문은 이번 1,612개 분류 대상이 아니다.

## 컴파일과 정적 확인

Unity CLI 스킬을 적용했으며 로컬 CLI를 `1.0.0-beta.17`로 갱신했다. 프로젝트 Unity 버전은 변경하지 않았다.

1. Unity 6000.4.2f1 batch import/compile + `UnityEditor.SyncVS.SyncSolution`: **종료 0, C# 오류 0**. 로그 `Logs/ponytail-full-file-audit-unity-import.log`.
2. 첫 `Editor.csproj` MSBuild는 Ink-Libraries DLL 누락 CS0006 두 건으로 실패했다. 프로젝트 코드를 바꾸지 않고 `Ink-Libraries.csproj /t:Rebuild`를 실행해 성공했다.
3. `Editor.csproj /t:Build` 재실행: **종료 0, 오류 0, 경고 401개**. 로그 `Logs/ponytail-full-file-audit-build-final.log`. 경고를 모두 이번 변경 전부터 존재했다고 단정하지 않으며, obsolete Unity API/unused/serialization 관련 경고는 이번 범위에서 일괄 수정하지 않았다.
4. 현재 Editor 빌드 의존 그래프에서 변경한 117개를 모두 포함하고 삭제한 32개는 포함하지 않음을 확인했다. 옛 `Assembly-CSharp.csproj`에는 오래된 항목이 남지만 현재 분리된 asmdef/Editor 빌드 그래프에 포함되지 않는다. 생성 csproj는 수동 편집하지 않았다.
5. Unity import 전후 기록한 tracked asset/settings 23,609개 해시 비교에서 변경 0. import로 authored 데이터가 바뀌지 않았다.
6. 최종 소스/도구/문서 `git diff --check` 통과. 새 Markdown의 로컬 링크 1,735개가 유효했고, 1,612개 분류 집계·32개 source/meta 삭제·1,580개 현재 소스 SHA가 모두 일치했다.

자동 테스트, EditMode/PlayMode, 기존 검증 스크립트 실행, 자동 플레이 검증은 **실행하지 않았다**. 실제 수동 플레이 확인도 없다. 컴파일 성공을 게임 동작 검증으로 확대하지 않는다.

## 남은 위험과 Doc Impact Check

통합 후보 35개와 보류 231개는 후속 설계/에셋/정책/호환 결정을 요구한다. 우선순위는 복원 pending 정리, 테스트 저장 backend 재활성화 격리, async preload 소유권, 귀환 경로 재탐색, FSM 공격 조건, 중단 시 입력/시간/카메라 lease 정리다. 재현하지 않은 실패 시나리오는 가설로 표시했다. 이번 변경은 삭제·동등한 내부 정리 범위를 넘어 그 정책들을 고치지 않았다.

- **SessionLog:** 이 문서 추가.
- **StructureMemory:** 전수 원장과 적용 목록 추가, encyclopedia/groggy 경로의 좁은 현재 설명 갱신.
- **RefactorBacklog:** 후속 후보 및 BossDrop 복원 상태 갱신.
- **ErrorLog / DecisionLog:** 이번 작업에서 변경하지 않음. 기존 호환/보존 결정을 준수했다.
- **Architecture / Contracts / Guides:** 변경하지 않음. 필요하면 후속 설계에서 별도 승격한다.
- **Presentation HTML stale candidate:** `Docs/Presentation/refactor-board.html`의 BossDrop 카드가 `_shared/docs-data.js:1088`에서 삭제 완료만 설명한다. 현재 Markdown에 명시한 호환 스크립트 복원·보류 상태가 빠져 있다. `AGENTS.md`의 "Codex must not update Presentation HTML as a side effect of Markdown changes" 규칙에 따라 자동 수정하지 않았으며, `nadoman354`의 승인 또는 직접 갱신이 필요하다.

Presentation HTML update may be needed.

Affected page:
- `Docs/Presentation/refactor-board.html`

Reason:
- The BossDrop card describes deletion but omits the subsequently restored compatibility script retained by the current audit.

Action required:
- Ask `nadoman354` to approve or perform the Presentation HTML update.

Git commit 또는 PR은 만들지 않았다.

## 2026-11-11 — 보류 기준 재분류

사용자는 앞서 설명한 기준으로 보류를 다시 분류하도록 요청했다. 모드는 문서 범위 Implementation이며, 목표는 사용 필요성과 개선 과제를 분리해 실제 존치 판단이 불확실한 파일만 보류로 남기는 것이다. 코드·에셋·meta 수정이나 추가 삭제는 범위에 포함하지 않았다.

기존 전수 본문 검토와 참조 증거를 활용하고, 애매한 caller·대체 구현·유지 목적만 추가 확인했다. 보류 수를 줄이기 위해 기존 위험을 지우거나 삭제 가능으로 돌리지 않았다. 성공 기준은 기존 보류 231개 각각의 새 판단, 실제 보류의 질문/해제 조건, 구체적 통합 대상과 선행조건, 원장 1,612개 및 요약 집계의 일치다.

| 기존 보류의 재분류 | 수 | 의미 |
|---|---:|---|
| 유지로 이동 | 201 | 실사용 또는 명확한 호환·기준 보존 목적 확인. 결함·구조 개선은 그대로 추적 |
| 통합으로 이동 | 16 | 실제 기존 대체 대상과 중복 책임 확인. 부분 helper/경로 통합도 포함 |
| 보류 유지 | 14 | 유지·퇴역/이관 완료/실제 표시 진입의 판단이 남음. 9개 결정 단위로 묶음 |
| 합계 | 231 | 중복·누락 없이 검토 |

전체 현재 집계는 삭제 가능 32(이미 삭제), 통합 51, 유지 1,515, 보류 14다. 소스 파일 수와 기존 삭제 결과는 바뀌지 않았다. `BossDrop`, `IBossSplitHealthPresentation`, 명시적 LightningSpear 비교 기준은 유지 목적이 확인돼 유지로 바꿨다. 실제 로딩·전환·보상 서비스의 실패 처리 위험은 파일 필요성과 분리했다.

변경 파일과 이유:

- `Docs/StructureMemory/CodebaseFileClassification/classification.jsonl`: 기존 보류 231개의 분류·판단 이유 변경. 이전 판단을 `reclassification.previous_reason`에 보존하고 기존 evidence/asset_review/risk/action/SHA는 그대로 유지했다. 통합 대상·선행조건과 보류 질문·해제 조건을 추가했다.
- 같은 폴더의 `editor.md`, `combat_map.md`, `items_core.md`, `presentation_dialogue.md`, `presentation_dialogue-items-support.md`, `root-extra.md`: 파일별 표시를 새 분류에 맞춰 갱신했다.
- 같은 폴더의 `README.md`: 새 기준, 전체·영역별 집계, 과거 코드 정리 검증과 이번 문서 검증의 구분을 반영했다.
- 같은 폴더의 `reclassification-2026-11-11.md`: 기존 보류 231개 각각의 새 판단, 통합 16개의 대상/조건, 보류 14개의 9개 질문 묶음을 추가했다.
- 같은 폴더의 `reference-scan.json`: 최초 집계를 보존하면서 현재 분류와 재분류 범위/결과를 추가했다. 과거 에셋 색인과 빌드 기록을 새 실행 결과로 덮지 않았다.
- `Docs/RefactorBacklog/CodebaseFileClassificationFollowups.md`: 집계를 갱신하고 유지로 옮긴 파일의 결함·구조 과제가 미해결임을 명시했다.
- 이 SessionLog: 같은 작성자의 같은 작업 후속이므로 첫 생성일을 바꾸거나 새 일일 로그를 만들지 않고 여기에 추가했다.

원장 집계·필수 필드·기존 증거 보존·소스 SHA·Markdown 경로/링크·whitespace 정적 확인을 통과했다. 1,612개 고유 경로 및 영역별 표 일치, 기존 증거/위험 231개 보존, 다른 1,381개 행 무변경, 통합 16개 대상/선행조건과 보류 14개 질문/해제 조건을 확인했다. 1,612개 전체의 소스 SHA/삭제 상태는 이전 감사 기록 및 이번 작업 시작 상태와 동일했다. 로컬 Markdown 링크 2,006개 오류 0, `git diff --check` 통과다. 전체 에셋 색인·전체 본문 재독·Unity import·MSBuild·자동 테스트·플레이 검증은 재실행하지 않았다.

Doc Impact Check: **SessionLog + StructureMemory + RefactorBacklog**. ErrorLog·DecisionLog·Architecture·Contracts·Guides·Presentation HTML은 변경하지 않았다. 이번 분류 갱신으로 새 HTML stale 후보는 없다. 기존 `refactor-board.html`의 BossDrop 호환 복원 설명 누락은 여전히 별도 승인 대상이며, AGENTS.md에 따라 `nadoman354`의 승인 또는 직접 갱신이 필요하다.
