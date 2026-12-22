# 사계 마장

8마리 말의 경주를 보고 우승마를 예측하는 Unity 6 WebGL 게임입니다. 혼자 하거나, 친구 방에서 여러 사람이 같은 경주를 함께 봅니다.

- 플레이: https://casualaigame.online/derby/
- 엔진: Unity 6000.6.11f1, WebGL(휴대폰·PC 브라우저)
- 경주 규칙: 공통 C# 코어 `experiments/unity_core`의 `HorseRace`

## 게임 흐름

1. **시작:** 이름을 정하고 혼자 하기 또는 친구 방(만들기·코드로 들어가기)을 고릅니다.
2. **패독:** 8마리의 각질(도주·선행·선입·추입), 기수 성향, 컨디션 힌트, 예상 배당을 보고 한 마리를 골라 포인트를 겁니다. 처음 포인트는 1,000입니다.
3. **경주:** 1,600m, 약 1분입니다.
   - 화면을 좌우로 끌면 다른 순위의 말을 따라가 볼 수 있습니다. 손을 떼고 4초가 지나면 자동 중계로 돌아갑니다.
   - 휘청임, 부딪힘, 넘어짐 같은 돌발 사건이 일어날 수 있습니다.
4. **결과:** 착순, 마신 차이, 기록과 정산이 나오고 다음 경주로 넘어갑니다.

말 이름과 의상은 실제 IT 인물을 패러디했고, 말 색은 해당 회사의 대표 색입니다(`HorseCostume.cs`).

## 구성

| 부분 | 위치 | 하는 일 |
|---|---|---|
| 경주 규칙 | 공통 `Runtime/Core/HorseRace` | 순위·시간·돌발 사건을 시드로 결정. 같은 시드면 어느 기기에서도 같은 경주 |
| 친구 방 서버 | 공통 `experiments/unity_core/server/HorseRaceRooms` | 방·참가자·마감·포인트·정산. 같은 경주 규칙으로 착순 확인 |
| 게임 진행 | `Assets/Scripts/Derby/DerbyGame*.cs` | 화면 단계, 예측, 친구 방 연결(`.Room`), 끌어서 보기(`.Watch`) |
| 말과 기수 | `DerbyHorse.cs`, `PhysicsHorse.cs`, `JockeyRig.cs`, `HorseCostume.cs` | 물리 말(연출만, 결과는 바꾸지 않음), 기수, 패러디 의상, 이름표 |
| 경주장과 카메라 | `DerbyTrack.cs`, `DerbyCamera.cs` | 1,600m 타원 트랙, 중계·추적·근접·직선·우승 장면 |
| 화면 UI | `DerbyUi.cs`, `DerbyText.cs` | 패독, 경주 정보, 결과 화면, 한국어 문구 |
| 자동 확인 | `DerbyCapture.cs`, `tools/` | 사람처럼 눌러 가며 장면 캡처, 친구 방 착순 비교 |

공통 부분에서 가져다 쓰는 것([단계별 정리](../../docs/game-process.md#예-사계-마장은-어디까지-공통을-썼나)): 경주 규칙, 방 서버, 끌어서 고르기(`DragStepper`), 이름표 겹침 정리(`LabelDeclutter`), UI 틀(`NativeUiSurface`), 캡처 연결(`CaptureProbe`). 저장소 전체 구성은 [구성과 재사용 안내](../../docs/structure.md)에 있습니다.

## 빌드와 실행

Unity 프로젝트의 `Packages/manifest.json`이 공통 패키지를 상대 경로로 참조하므로, 저장소 전체를 받은 상태에서 엽니다.

```sh
# WebGL 빌드 (약 10분) → Builds/WebGL
"<Unity 경로>/Unity.exe" -batchmode -quit -projectPath games/derby_unity -executeMethod DerbyBuild.WebGL -logFile Logs/webgl.log

# 로컬에서 띄우기 (기본 포트 8090, /derby-rooms는 ROOMS_PORT 5190의 방 서버로 전달)
cd games/derby_unity && PORT=5180 node serve-webgl.mjs

# 친구 방 서버 (로컬)
cd experiments/unity_core && dotnet run --project server/HorseRaceRooms
```

- 일괄 빌드는 `ProjectSettings/DynamicsManager.asset`을 바꿉니다. 커밋 전에 되돌립니다.
- 경주 규칙(`HorseRace*.cs`)을 바꾸면 친구 방 서버도 같은 코어로 다시 배포해야 착순이 맞습니다.

## 외형 바꿔 보기 (빌드 없이)

말 모델, 의상, 색, 물리 자세를 바꿀 때는 10분짜리 빌드 전에 에디터 렌더로 먼저 봅니다. Unity 일괄 실행이라 한 번에 1~2분입니다.

```sh
U="<Unity 경로>/Unity.exe"; P=games/derby_unity
"$U" -batchmode -quit -projectPath $P -executeMethod DerbyStudio.Render -studio-out out/studio            # 말·기수를 정해진 각도로
"$U" -batchmode -quit -projectPath $P -executeMethod DerbyStudio.RenderCostumes -studio-out out/costumes  # 8마리 의상 옆·앞
"$U" -batchmode -quit -projectPath $P -executeMethod DerbyPhysicsStudio.Render -studio-out out/physics    # 물리 말 자세(옆)
"$U" -batchmode -quit -projectPath $P -executeMethod DerbyModelProbe.Weights -logFile -                   # 뼈별 가중치 출력([Probe])
```

- 렌더가 괜찮으면 빌드하고 휴대폰 흉내 캡처로 실제 장면을 봅니다.
- 물리를 바꿨다면 정지 화면만 보지 말고 `?derby-physics` 실험 화면과 `[DerbyPhys] reset` 로그 횟수도 봅니다.
- 말 외형이 지금 모습이 되기까지의 과정과 배운 점은 [게임 만들기 흐름](../../docs/game-process.md)의 "사계 마장 말 외형이 바뀐 과정"에 있습니다.
- 일괄 실행 뒤에는 `ProjectSettings/DynamicsManager.asset`을 되돌립니다.

## 주소 옵션

| 옵션 | 하는 일 |
|---|---|
| `?room=<코드>` | 친구 방 초대 링크 |
| `?derby-incidents` | 넘어짐·부딪힘·휘청임을 일부러 일으킴 |
| `?derby-anim` | 물리 말 대신 애니메이션 말 |
| `?derby-physics` | 물리 말 실험 화면 |
| `?derby-capture` | 자동 플레이 캡처(`derby-drag=1`, `derby-room`, `derby-name`과 함께) |

## 확인

- **자동 캡처:** `node ../../experiments/unity_core/tools/web-capture/cdp-capture.mjs "http://localhost:5180/?derby-capture" out/phone 390 844 3 1`
  - 휴대폰 화면 흉내로 시작부터 결과까지 찍습니다.
  - `out/phone/console.log`에 오류가 0건이어야 합니다.
- **친구 방 착순 비교:** `sh tools/room-run.sh "https://casualaigame.online/derby/" out/room`
  - 세 화면이 서버와 같은 착순이면 통과입니다.
- **경주 밸런스:** 공통 C# 검사 `experiments/unity_core/tests/GameFoundation.Core.Tests`(1만 경주 승률 검사 포함), 접전 측정 `experiments/unity_core/tools/raceaudit`

자세한 사용법은 [확인 도구](tools/README.md)에 있습니다. 실제 휴대폰에서의 손가락 조작은 아직 확인하지 않았습니다.

## 배포

casualaigame.online의 공개 VM에 정적 파일과 친구 방 서버를 올립니다. 절차는 [배포 안내](deploy/README.md)에 있습니다. 접속 키 파일은 저장소에 없으며 배포하는 사람이 따로 가지고 있습니다.

## 문서

- [개발 기록](docs/dev-log.md): 결정과 시행착오(물리 말, 친구 방, 밸런스, 휴대폰 화면, 공통 모듈 분리)
- [경마 규칙 설계](../../docs/design/0041-horse-race-core.md): 경주 규칙, 튜닝 근거, 측정 결과
- 모델 출처: `Assets/Resources/Derby/Models/CREDITS.txt`(Quaternius, CC0), 글꼴: `Assets/Resources/Derby/OFL-GameFoundationKR.txt`
