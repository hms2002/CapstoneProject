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

## 2026-12-23 게임 오버 귀환 버튼

- 영어 게임 오버 화면에서 ‘귀환’만 한국어로 표시됐다. [GameOverPresentationController](../../Assets/_Project/Runtime/UI/GameOver/GameOverPresentationController.cs)가 처음 읽어 둔 한국어 문구를 다시 쓰고 있었다. 일반 패배·시간 초과·승리에서는 기존 버튼의 `LocalizeStringEvent`가 문구를 표시하도록 했다. 튜토리얼의 ‘추락’처럼 요청에 별도 문구가 있을 때만 이 이벤트를 잠시 끄고 화면을 닫을 때 복원한다. 클릭 동작과 프리팹은 유지했다.
- [GlobalUIRoot](../../Assets/_Project/Prefabs/UI/GlobalUIRoot.prefab)의 버튼 연결과 5개 언어 테이블에서 기본 문구와 튜토리얼 문구를 대조했다. 언어 전환과 화면 복원 경로, 변경 내용과 공백을 검토했다. `UI.csproj`와 참조 프로젝트의 MSBuild가 오류 0건, 경고 316건으로 완료됐다. 수정한 파일의 컴파일 경고는 없었다.
- 자동 테스트와 Unity Play Mode는 실행하지 않았다. 튜토리얼 뒤 일반 패배 화면을 열거나 화면 표시 중 언어를 바꿨을 때의 실제 버튼 표시는 플레이 확인이 남았다. 이번 문서 영향은 이 기록과 [ErrorLog](../ErrorLog.md)다. DecisionLog와 Presentation HTML은 변경하지 않았다.

## 2026-12-23 무기 교체 안내와 메인 퀘스트

- [WeaponSwapHintPresenter](../../Assets/_Project/Runtime/UI/HUD/WeaponSwapHintPresenter.cs)는 키 설정 화면의 동작명과 키 표시 이름을 사용한다. 아이콘이 있으면 기존 이미지와 텍스트 칸 폭을 유지하고 없으면 키 이름을 대괄호로 표시한다. 긴 문구는 기존 글자 크기를 상한으로 자동 조절한다. 아이콘이 없을 때는 줄 전체를 사용하고 최소 글자 크기에서도 부족한 만큼 폭을 늘린다. 언어와 폰트 변경 시 표시를 갱신하고 번역 초기화 중 읽은 문구는 다시 조회한다.
- [QuestHudView](../../Assets/_Project/Runtime/UI/HUD/QuestHudView.cs)는 현재 목표를 설명 칸의 실제 문구와 비교한다. 두 HUD 모두 활성화 중 해당 문구의 고정 번역만 중지하고 비활성화할 때 원래 켜져 있던 연결을 복원한다. 입력 처리와 목표 판정, 폰트 번역, 씬과 프리팹은 유지했다.
- [GlobalUIRoot](../../Assets/_Project/Prefabs/UI/GlobalUIRoot.prefab)의 텍스트와 아이콘 참조, [키 이미지 목록](../../Assets/_Project/Resources/InputGlyphDatabase.asset)의 Tab과 숫자 키패드, [번역표](../../DataSheets/Localization/GameText.csv)의 5개 언어, 이벤트 해제 및 변경 범위를 확인했다. 첫 병렬 빌드는 응답이 없어 중단했다. 별도 출력 경로에서 `UI.csproj`와 참조 프로젝트를 단일 프로세스로 빌드해 오류 0건, 경고 347건이었다. 두 파일에서 나온 경고는 기존 `QuestHudView`의 사용 중단 API 4건이다.
- 자동 테스트와 Unity Play Mode는 실행하지 않았다. 실제 플레이에서 Tab과 Num 1을 오갈 때의 아이콘 위치와 긴 문구 가독성, 언어 변경과 HUD 재활성화 뒤의 대회랑 목표 표시 확인이 남았다. 문서 영향은 이 기록과 [ErrorLog](../ErrorLog.md)이며 DecisionLog와 Presentation HTML은 변경하지 않았다.

## 2026-12-23 무기 교체 안내와 탄약 간격

- 대회랑에서 기묘한 쇳덩이를 장착하면 무기 교체 안내와 탄약 수치가 약 18~19픽셀 겹쳤다. [OddIronAmmoWorldHUD](../../Assets/_Project/Runtime/UI/HUD/OddIronAmmoWorldHUD.cs)가 현재 장착 상태에 따라 탄약 문구 영역의 상단 위치를 제공한다. 두 표시가 모두 `LateUpdate`에서 갱신되므로 직전 프레임의 캔버스 활성 상태에 의존하지 않는다.
- [WeaponSwapHintPresenter](../../Assets/_Project/Runtime/UI/HUD/WeaponSwapHintPresenter.cs)는 플레이어가 바뀔 때 해당 HUD를 찾아 둔다. 탄약 상단을 안내와 같은 좌표계로 변환해 간격을 두고, 탄약이 없는 무기에는 기존 높이를 적용한다. 문구 길이에 맞춰 행과 텍스트 칸의 폭을 함께 늘렸다. 기존 아이콘 크기와 표시 조건, 상하 움직임, 입력 및 탄약 계산, 씬과 프리팹은 유지했다.
- `UI.csproj`와 참조 프로젝트의 MSBuild는 오류 0건, 경고 84건으로 끝났다. 수정한 두 파일에서 발생한 경고는 없었다. 원본과 복사본의 두 파일 및 퀘스트 스크립트 해시를 대조했다. 복사본에서만 캡처 도구를 임시로 확장해 Unity 6000.4.2f1 플레이 모드에서 대회랑 영문 화면 5장을 1920×1080으로 저장했다.
- 시작 지점과 오른쪽 위로 이동한 지점에서 총 3,510프레임을 측정했다. 안내와 탄약의 글자 영역 사이 최소 간격은 Tab 17.40픽셀, Num 1 14.87픽셀이었다. Tab 아이콘은 60×60을 유지했고 `Switch Weapon`은 20.70에서 26.00으로, 아이콘 없는 `[Num 1] Switch Weapon`은 18.25에서 26.05로 커졌다. 두 문구 모두 한 줄에 잘림 없이 표시됐다. 탄약이 없는 두 번째 무기를 장착하면 안내가 원래 높이로 복귀했다. 간부 0/3, 1/3, 2/3의 목표와 영어 → 한국어 → 영어 변경 및 퀘스트 HUD 재활성화 후의 `Head to the final portal.` 표시를 확인했다.
- 복사본 도구가 키 설정, 무기, 위치, 처치 수를 준비했다. 실제 키 입력과 전투, 다른 해상도는 확인하지 않았다. Unity 에디터의 검색 인덱스 초기화 중 `ArgumentOutOfRangeException`이 기록됐고 캡처는 종료 코드 0으로 완료됐다. 원본 저장 파일 및 백업 8개의 해시는 실행 전후 동일했다.
- **Suggested Later** 대회랑 시작 지점에서 포탈 아이콘이 탄약의 구분 기호 일부를 가리고 교체 안내가 서기관 얼굴 아래쪽에 걸친다. 이 위치의 화면도 비교용으로 보관했다. 문서 영향은 이 SessionLog에 한정되며 ErrorLog, DecisionLog와 Presentation HTML은 변경하지 않았다.
