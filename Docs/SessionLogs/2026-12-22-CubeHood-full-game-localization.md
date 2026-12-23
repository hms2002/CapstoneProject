# 다섯 언어 번역과 표시 경로 수정

2026-12-22 · CubeHood · 구현 · [작업 범위](../ActiveTasks/full-game-localization.md)

## 번역과 표시

- [GameText.csv](../../DataSheets/Localization/GameText.csv)에서 기존 42개 키의 95개 언어별 문구를 수정하고 새 키 18개를 등록했다. [Unity 번역 폴더](../../Assets/_Project/Data/Localization/)의 `GameText Shared Data.asset`과 한국어·영어·일본어·간체·번체 테이블에 반영했다. 전체 CSV는 2,215행이다.
- `ItemDetailPanel`과 `ParcelDeliveryPointInteractable`의 영웅 등급 표시를 통일했다. [등급 결정](../DecisionLog.md)과 함께 홍련의 왕관 효과, 조건부 유물 7개의 구두점, 포션 오타, 해골 이름, 클로에의 등불과 해금 안내를 정리했다. 서기관, 스피리, 멜타의 대사와 마왕의 대명사, 간부와 알현실 명칭, 낙뢰 표식·회수 창 용어도 다듬었다. `RunConstructionNpcFeature`는 남은 기간이 하루일 때 단수 표현을 쓴다.
- `DungeonRoomBuilder.ReturnPortals`와 `DungeonReturnPortal`에서 지름길 안내를 일반 귀환과 분리했다. `TutorialBossEncounterSequence`, `GameOverPresentationPlayback`, `GameOverPresentationController`는 마왕과의 힘 차이를 설명하고 지정된 알현실·버튼·패배 문구를 현재 언어로 표시한다.
- `TitleIntroView`와 `EndingOutroView`는 기존 스킵 안내를 갱신한다. `ChestScreen`은 새로고침 및 획득 횟수를 갱신한다. `LocalizeTmpFontEvent`의 크기 보정은 상자 새로고침 횟수와 패배 화면의 문구·장소 칸에 적용했다.
- [AssetInventory.json](../../DataSheets/Localization/AssetInventory.json)과 `GameTextAssetKeys.g.cs`에 상태 효과 7개의 이름과 설명 14개를 연결했다. `GameText`, `StatusApplyRequest`, `ActiveStatusEntry`, `SteelTrainingLevelRewardEffectSO`, `UnextinguishedFireLevelRewardEffectSO`는 진행·완료 상태의 효과 수치를 유지하면서 번역 문구를 갱신한다.
- `ISpeechBubblePlayback`, `SpeechBubbleComponent`, `SpeechBubble`에 현재 줄을 다시 읽는 경로를 추가했다. `BossSpeechData`, `PlayerSpeechData`, `BossSpeechController`, `SlimeQueenBossBase`, `PlayerSpeechController`는 최초에 선택한 대사를 유지한다. `MerchantNPC`, `RunSpecialNpcInteractor`, `HubIntroAfterDarkLordSequence`, `HubWeaponDepartureGuide`, `BuffyHealthTimeInteractable`, `BuffyTrainingTarget`, `ParcelPickupInteractable`도 같은 경로를 사용한다. 언어 변경 시 타이핑 중인 줄은 새 언어로 한 번에 표시하고 원래 닫힘 시각과 완료 콜백은 유지한다.

## 확인

- 격리된 Unity 6000.4.2f1 작업 폴더에서 프로젝트 CSV 가져오기 코드로 테이블을 저장했다. 기존 공유 ID 2,198개를 유지하고 변경한 언어별 항목과 신규 키만 반영했다. 기존 CSV 외부의 미사용 키 1개는 보존했다. 기존 사용자 작업, 씬·프리팹, Ink 분기와 컴파일 데이터, 게임 수치, 세이브 형식은 유지했다.
- 공백과 개행을 정규화해 CSV와 각 언어 테이블의 11,075개 값을 대조했다. 빈 값이나 문구 차이가 없었다. 인자·서식 태그·용어 링크와 자산 필드 804개의 연결, Ink 대사·선택지 323개에 쓰인 고유 키 322개의 등록을 확인했다. 일본어와 중국어 양쪽 폰트 원본의 문자 목록에 번역에 사용한 비ASCII 글자가 포함돼 있었다.
- 변경한 33개 C# 파일이 Core, Gameplay, UI 프로젝트에 포함됐다. `UI.csproj` 및 참조 프로젝트 MSBuild가 성공했다. 최종 UI 재빌드에서 오류 0건, 경고 84건이었다. 소스와 참조, 변경 범위와 공백을 확인했다.
- 게임 프로젝트 전체의 Unity 임포트, 자동 테스트, Play Mode 및 Player 빌드는 실행하지 않았다. 실제 화면에서는 지름길과 귀환 구분, 상자·인트로·엔딩·튜토리얼 배치, 긴 문장의 줄바꿈, 타이핑 중 언어 전환과 말풍선 회수, 저주 진행·완료 도중 설명 갱신을 확인할 필요가 있다.

문서 영향은 이 기록, [LocalizationFlow](../StructureMemory/LocalizationFlow.md), [DecisionLog](../DecisionLog.md), [ErrorLog](../ErrorLog.md)다. Presentation HTML 갱신은 필요하지 않다.
