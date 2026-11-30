# 상인·서기관·허브 첫 진입 대사 번역 연결

2026-11-28 · nadoman354 · 구현

- `MerchantNPC`는 구매 성공 대사 두 줄을 기존 순서로 선택한 뒤 현재 언어의 `GameText` 값을 조회한다. `HubIntroAfterDarkLordSequence`는 첫 진입 대사를 조회해 일반 말풍선과 크기를 미리 계산하는 말풍선에 같은 값을 전달한다.
- `GrandHallScribe.ink`의 `repeat` 분기에 첫 만남의 마지막 대사 키를 연결했다. Unity Ink 임포터와 같은 방문 횟수 옵션으로 런타임 JSON을 다시 컴파일했다.
- `DataSheets/Localization/GameText.csv`와 Unity `GameText` 공유 테이블 및 5개 언어 테이블에 새 키 3개를 추가했다. Unity 6000.4.2f1의 스크립트 컴파일과 CSV 가져오기가 완료됐다. 가져오기 과정에서 다시 저장된 기존 레코드를 보존하도록 새로 생성된 레코드만 적용하고, 신규 값 15개가 CSV와 일치하며 기존 레코드와 키 ID가 보존됐는지 확인했다. Ink JSON의 분기와 방문 플래그도 대조했다.
- Unity에서 최종 테이블과 Ink JSON을 다시 가져오고 생성 프로젝트 파일을 갱신했다. `Gameplay.csproj` MSBuild가 `Core` 및 `Ink-Libraries` 참조 빌드와 함께 성공했다. `git diff --check`를 통과했다.
- Unity Play Mode, 자동 테스트, Player 빌드는 실행하지 않았다. 말풍선이 이미 열린 순간의 언어 전환과, 키가 연결된 서기관 첫 만남·알현 분기의 사용자 증상은 실제 플레이 검증 대상으로 남아 있다.
- 문서 영향 점검은 SessionLog. ErrorLog와 DecisionLog 업데이트 및 Presentation HTML 갱신이 필요한 변경은 없었다.

## 2026-11-30 마왕 영어 호칭

- `DataSheets/Localization/GameText.csv`와 `Assets/_Project/Data/Localization/GameText_en.asset`의 기존 영어 키 62개를 갱신했다. 56개 키의 `Demon King`과 소유격을 `Demon Lord`로 바꾸고, 서기관·버피·멜타 대사 6개는 `Her Majesty`와 `her wishes`로 맞췄다.
- Unity 6000.4.2f1을 별도 작업 폴더에서 실행해 기존 영어 테이블 엔트리만 Unity API로 수정했다. 최종 영문 값은 CSV와 대조했고, 기존 키 ID, 다른 영어 값, 다른 언어 테이블, 기존 작업 파일의 보존을 확인했다. Play Mode, 자동 테스트, Player 빌드는 실행하지 않았다. 보스 이름표와 대사의 줄바꿈은 화면 확인 대상으로 남아 있다.
- 문서 영향 점검은 SessionLog. ErrorLog, DecisionLog, Presentation HTML 갱신은 필요 없다.

## 2026-11-30 영어·일본어·중국어 문구 검수 후속

- 뇌창 돌격은 실제 스킬 제목인 `Thunder Spear Rush`, `雷槍の突進`, `雷枪突击`, `雷槍突擊`에 맞췄다. 중국어 장소명의 스피리 표기는 NPC 이름 `斯皮莉`에 맞췄고, 일본어 알현실은 이동 경로 표기 `魔王の謁見の間`을 사용했다. 영어 마왕성 대사와 멜타의 시간 경고도 다듬었다.
- 번체 중국어 상점의 부족 재화 및 가방 가득 대사에 CSV 문구를 반영했다. 공용 구매 실패에는 재화를 특정하지 않는 `錢不夠啊！`를 사용한다.
- `GameText.csv`의 번역 값 18개와 영어·일본어·중국어 간체·번체 Unity 테이블 값 20개를 갱신했다. Unity 6000.4.2f1의 별도 작업 폴더에서 기존 엔트리를 저장했다. 프로젝트에 반영한 값의 CSV 일치, 기존 키 ID, 다른 번역 값, 치환 인자·연출 태그 및 기존 작업 파일의 보존을 확인했다. Play Mode, 자동 테스트, Player 빌드는 실행하지 않았다.
- 문서 영향 점검은 SessionLog. ErrorLog, DecisionLog 및 Presentation HTML 갱신은 필요 없다.
