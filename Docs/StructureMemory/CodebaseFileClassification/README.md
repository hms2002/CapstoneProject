# C# 1,612개 분류와 최소 정리

본문 검토: 2026-11-08 시작, 2026-11-10 재개·마감. 보류 재분류: 2026-11-11. 이 문서는 현재 구조를 찾기 위한 검토 기록이며 Contracts/Architecture를 대체하지 않는다.

**현재 분류는 삭제 가능 32개(기존 삭제 완료), 통합 후보 51개, 유지 1,515개, 보류 14개다.** 이전 보류 231개 중 201개는 사용·보존 목적이 확인되어 유지, 16개는 구체적인 기존 통합 대상이 있어 통합으로 옮겼다. 기존 위험·개선 과제는 그대로 남겼다. [재분류 전체 근거와 남은 질문](reclassification-2026-11-11.md). 파일 길이만으로 없애지 않았다. 실제 사용되는 짧은 상태/DTO/인터페이스/MonoScript 식별 파일은 그대로 남겼다.

| 분류 | 수 | 의미 |
|---|---:|---|
| 삭제 가능 | 32 | 본문·생성 경로·에셋 GUID·문자열 참조를 확인하고 C#와 meta 삭제 완료 |
| 통합 | 51 | 기존 대상에 책임/API/경로를 합칠 후보. 일부 블록만 공유하는 경우도 포함하며 아직 실행하지 않음 |
| 유지 | 1,515 | 실사용 또는 명확한 호환·보존 목적이 확인됨. 결함·개선 과제의 유무와 별개 |
| 보류 | 14 | 존치 판단의 질문이 남음. 9개 판단 단위별 질문·해제 조건 기록 |

11월 11일에는 원장과 문서만 재분류했다. 아래 코드 정리 수치는 11월 10일 작업 결과다. 분류와 수정 여부는 별개다. 유지·보류 파일에서도 동등성이 확인된 private 중복·미사용 코드만 정리했다. 전체 117개 기존 C# 내부 정리와 32개 삭제로 **순수 4,904줄 감소**, 현재 같은 범위는 **1,580개**다. 변경 파일과 이유는 [적용 목록](changes.md)에 있다.

## 범위와 확인 방법

- 당초 1,612개 집계 범위인 `Assets/_Project/Runtime` 및 `Assets/_Project/Editor`의 C# 본문 378,805줄을 전수 검토했다. 서브에이전트 영역 원장 6개를 합쳐 중복 0, 누락 0, 원본 SHA 불일치 0을 확인했다.
- 첫 본문 검토의 SHA는 시작 스냅샷이다. 수정된 파일은 전체 diff·호출자·대체 함수 본문을 다시 확인했고, 현재 SHA도 보관했다.
- Assets/Packages/ProjectSettings/Tools의 텍스트 에셋·소스 11,806개와 추가 meta/CSV/ShaderGraph/기타 텍스트 및 DataSheets를 색인했다. `.meta` 추가 검사 14,261개, ForceText 설정도 확인했다. 씬·프리팹의 script GUID, 관리 참조 타입명, Resources/Addressables, AddComponent/생성자, Unity callback, 등록 attribute, 상속, reflection/문자열 호출을 구분했다.
- 삭제 직전에는 Assets/Packages/ProjectSettings/Tools/DataSheets에서 ignore 규칙을 적용하지 않고 32개 GUID를 다시 검색했다. 자기 meta 외 참조가 없었고, 남은 dead caller 두 곳도 제거했다.
- 사용 중인 타입은 실제 관련 YAML component 블록을 확인했다. 참조가 많은 타입 중 일부는 표본 확인했으므로 모든 참조 씬의 전체 본문을 전수 독해했다는 뜻은 아니다. 구체적 범위·한계는 각 행의 `asset_review`에 남겼다.
- 외부 패키지·서드파티·Tests의 모든 C# 본문, 바이너리 DLL/이미지/오디오/아카이브 내부는 1,612개 분류 대상이 아니다. 텍스트 참조 검색에는 해당 경로를 포함했다. 외부 미반영 콘텐츠의 호환성은 이 checkout으로 증명할 수 없다.

## 영역별 원장

| 영역 | 전체 | 삭제 가능 | 통합 | 유지 | 보류 |
|---|---:|---:|---:|---:|---:|
| [Editor 도구](editor.md) | 161 | 7 | 2 | 148 | 4 |
| [전투·보스·몬스터·맵·플레이어](combat_map.md) | 409 | 8 | 5 | 393 | 3 |
| [Core·아이템·무기·능력](items_core.md) | 510 | 3 | 28 | 477 | 2 |
| [UI·연출·대화·튜토리얼](presentation_dialogue.md) | 271 | 10 | 8 | 248 | 5 |
| [도감·상자·타이틀·테스트 지원 UI](presentation_dialogue-items-support.md) | 77 | 0 | 6 | 71 | 0 |
| [로딩·저장·씬·오디오·전리품·성장](root-extra.md) | 184 | 4 | 2 | 178 | 0 |

각 Markdown 원장은 1파일 1행이다. [상세 근거 JSONL](classification.jsonl)은 모든 파일의 판단 이유, 본문 SHA, GUID, 전체 텍스트 참조 후보 경로, 실제 확인한 에셋 블록, 변경 상태와 남은 위험을 담는다. 텍스트 이름 일치는 후보 색인이며 의미상 의존성 개수로 해석하면 안 된다.

## 작은 파일을 남긴 이유

- 몬스터 runner의 짧은 partial 파일은 실제 프리팹 MonoScript GUID를 유지한다. 본문을 다른 파일에 둔 명시성 문제이지 파일이 불필요하다는 증거가 아니다.
- `BT_RandomSelector` 등은 GUID가 없어도 Behavior graph의 관리 참조 타입명으로 사용된다. SpawnPoint, SO schema, AnimationEvent 대상과 자동 등록 backend도 같은 이유로 유지했다.
- `IBossSplitHealthPresentation`, `LightningSpearPlacementBeforeRefactor`, `BossDrop`은 각각 문서화된 인터페이스 보존, 독립 비교 기준, 역사적 GUID 호환 복원의 근거가 있어 삭제하지 않았다.
- 상속만 하는 타입도 프리팹 정체성·Unity lifecycle·특정 타입 판정이 있으면 함부로 합치지 않았다. `IBossAbilityStateBridge`, `IWitchShieldReceiver`, `TemporaryShortcut` 등은 통합 후보로 남겼다.

## 먼저 다룰 후속 구조

크기·의존성·명시성·상속·실패 처리의 구체적 우선순위와 시작 조건은 [후속 정리 백로그](../../RefactorBacklog/CodebaseFileClassificationFollowups.md)를 따른다. 큰 파일을 기계적으로 쪼개거나 wrapper를 다시 추가하는 방향은 권하지 않는다.

## 검증

11월 11일 재분류는 기존 보류 231개 근거와 전체 1,612개 소스 상태의 동일성을 확인했다. 기존 위험·에셋 검토 한계를 보존했으며 전체 에셋 색인·본문 검토, 컴파일·테스트를 재실행하지 않았다.

11월 10일 코드 정리 당시 Unity 6000.4.2f1 import/스크립트 컴파일과 최종 MSBuild가 오류 0건으로 통과했다. 최종 MSBuild 경고는 401개다. 변경 117개 모두 현재 빌드 그래프에 포함되고 삭제 32개는 제외된다. 유지한 GUID와 tracked asset/settings도 변경되지 않았다.

명령·실패 후 재시도·확인 한계는 [세션 기록](../../SessionLogs/2026-11-10-nadoman354-codebase-file-classification.md), 전체 참조 색인 범위와 삭제 근거는 [참조 검사 기록](reference-scan.json)에 있다. 자동 테스트와 Play Mode는 사용자 지시 없이 실행하지 않았다. 컴파일 성공을 실제 플레이 동작 검증으로 간주하지 않는다.
