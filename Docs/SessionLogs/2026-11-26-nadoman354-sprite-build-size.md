# Windows 빌드와 스프라이트 용량 절감

2026-11-26에 `nadoman354` 요청으로 진행했다. 앞서 제안한 Windows LZ4HC 비교와 하트·서기·하피 에셋 최적화를 적용했다. 화면에 표시하는 픽셀, 현재 UI 배치에 필요한 비율과 참조를 보존하는 것이 기준이었다.

| 변경 | 이유와 보존 범위 |
|---|---|
| [하트 시트 PNG](../../Assets/_Project/Art/Sprites/UI/HeartUIAsset/Free%20Version%201.1/SpriteSheet/Spritesheet.png)와 [임포트 메타데이터](../../Assets/_Project/Art/Sprites/UI/HeartUIAsset/Free%20Version%201.1/SpriteSheet/Spritesheet.png.meta) | 5568×1520 원본에서 현재 참조가 확인된 사각형 5개를 여백과 함께 256×32로 재배치했다. Unity Sprite Editor 데이터 API로 사각형 위치를 갱신했다. PNG 경로·GUID·5개 Sprite ID·실제 중앙 피벗·사각형 크기·보더·PPU·텍스처 임포트 설정·Addressables 키가 일치한다. |
| [서기 PNG](../../Assets/_Project/Art/Sprites/NPC/Scribe/scribeStanding.png)와 [하피 PNG](../../Assets/_Project/Art/Sprites/Events/Parcel/Harpy_standing.png) | 균일한 10×10 픽셀 블록마다 한 픽셀을 남겨 220×156, 216×156으로 저장했다. 두 `.meta`의 바이트와 Main Sprite ID `21300000`, 정규화한 피벗, Point 필터와 PPU를 보존했다. 현재 대화·도감은 비율에 맞춰 배치한다. 동일한 PPU에서 Sprite 자체의 월드 크기는 축소되므로 향후 월드 렌더러에 재사용할 경우 표시 크기를 따로 설정한다. |
| 로컬 Windows Build Profile | Unity의 클래식 Windows 프로필 압축 값을 Default에서 LZ4HC로 저장했다. `Library`의 해당 프로필은 압축 값 한 줄만 달라졌다. 다른 PC에서는 해당 Windows 프로필의 압축 방식을 설정해야 한다. |

## 빌드 비교

Unity 6000.4.2f1로 현재 작업공간의 같은 13개 활성 씬을 StandaloneWindows64 Player로 빌드했다. 기준과 수정본의 Addressables를 각각 다시 만들었다. 두 Unity 실행 모두 종료 코드 0, 빌드 오류 0, 경고 15였다. 수정본에는 `data.unity3d`가 생성됐다.

| 측정 항목 | 기준 | 수정 |
|---|---:|---:|
| 전체 Player 폴더 실측 | 929.12 MiB | 412.42 MiB |
| 3개 텍스처의 Player 패킹 데이터 | 58.23 MiB | 0.29 MiB |
| Addressables 번들 33개 | 157.70 MiB | 156.71 MiB |

전체 폴더가 516.70 MiB, 55.61% 줄었다. 전체 수치는 스프라이트 수정과 LZ4HC의 합산 결과이며 비교용 리포트 파일은 폴더 집계에서 제외했다. 각 Player의 텍스처를 디코딩해 하트 5개 사각형의 픽셀과 서기·하피를 Point 방식으로 정규화한 픽셀을 대조했다. 완전 투명한 픽셀의 RGB를 제외한 표시 RGBA가 모두 일치했다. 원본 PNG 대조에서는 해당 영역 전체 RGBA가 일치했다.

비교 결과, 빌드 로그, 원본 백업, Windows 비교 산출물은 `Logs/sprite-size-optimization/`에 있다. 빌드가 자동 생성한 Addressables content state 캐시는 갱신됐다. 임시 Unity 작업 스크립트는 제거했다. 이전 Git 상태와 비교해 에셋 변경은 위 세 PNG와 하트 `.meta`로 한정됐다. 빌드 씬, 설정, 패키지, 기존 변경 파일 604개 경로는 작업 전 파일 상태와 대조했다. `git diff --check`와 이 문서의 로컬 링크 확인을 통과했다.

실제 플레이 화면과 로딩 시간은 측정하지 않았다. 자동 테스트도 실행하지 않았다. 픽셀 비교는 배포 텍스처를 확인한 결과이며 플레이 중 UI 상태를 포함하는 검증은 아니다.

Doc Impact는 이 SessionLog다. ErrorLog, DecisionLog, Architecture, Contracts 및 Presentation HTML 갱신은 필요하지 않았다.
