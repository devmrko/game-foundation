# 공통 확인 도구

빌드한 폴더 열기, 켜 둔 브라우저에서 나눠 눌러 보기, 배포와 비교는 [웹 게임 도구](../../../tools/web/README.md)에 있습니다.

> 사계 마장, 여섯 하인, 한수씩 체스의 코드와 그림은 각각 다른 저장소에 있습니다. 아래의 `HorseRace`, `SixServants`, `games/...` 경로는 그 저장소의 것입니다.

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

## 실제 입력으로 웹 게임 해 보기 `web-capture/cdp-play.mjs`

게임에 캡처 코드가 없어도 됩니다. 헤드리스 크롬에 실제 마우스와 키 입력을 순서대로 보내고 화면을 저장합니다.

```
node experiments/unity_core/tools/web-capture/cdp-play.mjs <주소> <출력폴더> steps.json [폭 높이]
```

`steps.json` 예: `[["wait",8000],["shot","title"],["click",270,500],["down","ArrowUp"],["tap","KeyZ"],["film","run",30,100],["up","ArrowUp"]]`

## 밸런스 측정

게임 규칙이 있는 저장소에 둡니다. 사계 마장은 `tools/raceaudit`, 여섯 하인은 `tools/summer-balance`입니다. 선두가 바뀐 횟수는 공통 `LeadTracker`로 셉니다([재는 방법](../../../docs/race-games.md)).
