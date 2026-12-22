# 공통 확인 도구

여러 게임에서 쓰는 자동 확인 도구입니다. 게임 쪽 연결은 공통 패키지(`com.devmrko.game-foundation`)의 `GameFoundation.Unity.CaptureProbe`를 씁니다.

## 웹 화면 캡처 `web-capture/cdp-capture.mjs`

헤드리스 크롬으로 Unity WebGL 페이지를 열고, 게임이 콘솔에 남기는 줄에 맞춰 동작합니다. 콘솔 전체는 `<출력폴더>/console.log`에 남습니다.

| 게임 로그 | 도구 동작 |
|---|---|
| `[<이름>Capture] shot <장면>` | `<장면>-<폭>x<높이>.png` 저장 |
| `[<이름>Capture] drag back` / `drag front` | 화면 가운데에서 왼쪽 / 오른쪽 끝으로 실제 끌기(휴대폰 흉내면 터치, 아니면 마우스) |
| `[<이름>Capture] finished` | 종료 |

```
node experiments/unity_core/tools/web-capture/cdp-capture.mjs "<주소>" <출력폴더> [폭 높이 배율 휴대폰(1)]
node experiments/unity_core/tools/web-capture/cdp-capture.mjs "http://localhost:5180/?derby-capture" out/phone 390 844 3 1
```

- Node 22 이상(내장 WebSocket)이 필요합니다. 크롬 경로가 다르면 환경 변수 `CHROME`에 지정합니다.
- 끝나면 `console.log`에서 `error|exception`이 0건인지 봅니다.

게임 쪽 예:

```csharp
if (!CaptureProbe.Requested("mygame-capture")) return;     // 주소에 mygame-capture 또는 -mygame-capture 인자
var dir = CaptureProbe.Folder("mygame-capture");            // 데스크톱 저장 폴더
CaptureProbe.Shot("MyGameCapture", dir, "01-title");        // WebGL은 도구가, 데스크톱은 게임이 찍음
CaptureProbe.Say("MyGameCapture", "finished");
```

## 경주 접전 측정 `raceaudit`

공통 경마 코어(`Runtime/Core/HorseRace`)로 경주를 여러 번 돌려 1·2위 차이, 1마신 안 접전 비율, 1위와 꼴찌 차이, 남은 600·300m 선두의 우승 비율, 말별 승률을 냅니다. 튜닝 값을 덮어써 비교할 수 있습니다.

```
cd experiments/unity_core/tools/raceaudit
dotnet build -c Release
dotnet bin/Release/net8.0/RaceAudit.dll 2000
dotnet bin/Release/net8.0/RaceAudit.dll 2000 PackPull=0.004 KickGain=0.08 MiddleFactor=1.015,0.99,0.985,0.98
```

기본값을 바꾼 뒤에는 `tests/GameFoundation.Core.Tests`의 밸런스 검사도 통과해야 합니다.
