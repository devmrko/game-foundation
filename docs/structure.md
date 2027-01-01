# 구성과 재사용 안내

하고 싶은 일의 명령을 찾는다면 [사용 설명서](manual.md)를 보세요.

이 저장소는 게임을 여러 개 만들 때 반복되는 부분을 공통으로 모아 둔 곳입니다. **게임마다 다른 것**(규칙 세부, 그림, 이야기)은 각 게임 저장소에 두고, **여러 게임이 같이 쓰는 것**(실행 계약, 방 서버, 화면 부품, 확인 도구)은 공통 폴더에 둡니다.

엔진에 따라 두 갈래로 나뉩니다.

| 갈래 | 공통 부분 | 이 공통 부분을 쓰는 게임 예 |
|---|---|---|
| Godot | `addons/game_foundation` | 여섯 하인 Godot판(2D 경주), 한수씩 체스(웹 체스) |
| Unity·C# | `experiments/unity_core` | 사계 마장(3D 경마, [casualaigame.online/derby](https://casualaigame.online/derby/)), 여섯 하인 Unity판 |

게임 만들기 단계별로 이 공통 부분이 어디에 쓰이고 무엇이 더 필요한지는 [게임 만들기 흐름](game-process.md)에 있습니다.

## 한눈에 보기

```
addons/game_foundation/        Godot 공통 SDK
  kits/                        게임 실행 계약(GameKit·GameSession)과 오목·3D 스포츠 키트
  network/                     방 서버·방 서비스(방 만들기, 자리, 재접속, 채팅)
  web/                         JavaScript 규칙을 쓰는 웹 게임의 연결(GFWebKit·GFWebPage)
  modules/                     장르 모듈(아케이드, 액션, RPG, 시뮬레이션, 스포츠)
  characters/  ui/  three_d/   캐릭터 설정, 화면 부품, 3D 보조
web/                           브라우저에서 쓰는 코드: 방 들어가기(rooms), 진행 저장(browser)
rules/playing_cards/           카드·족보·확률·여러 명 홀덤 규칙(JavaScript)
experiments/unity_core/        Unity·C# 공통
  packages/com.devmrko.game-foundation/
    Runtime/Core/              엔진 없는 C# 규칙(Unity·서버 공용)
      GameContract.cs          게임 실행 계약
      Network/                 방 규칙 계약(IRoomGame), 방 클라이언트(이름 있는 방, 이름 없는 2인 방)
      View/                    끌어서 고르기, 이름표 겹침 정리
      Arcade/ Pickup/          구간 효과·순위 보정·뒤쫓기·선두 교체 세기·아이템 획득
    Runtime/Unity/             Unity 화면 부품(UI, 캡처 연결, 2D 렌더)
    Editor/                    Unity 웹 빌드(GameBuild)
    WebGLTemplates~/           Unity 게임이 함께 쓰는 웹 페이지. 빌드할 때 게임으로 복사됨
  server/                      .NET 방 서버 틀
  tests/                       엔진 없이 도는 공통 검사(dotnet run)
  tools/                       웹 화면 자동 캡처
tools/                         인물·배경 그림, 3D, 음악 생성(엔진 무관)
  web/                         웹 게임 열기·눌러 보기·올리기·비교(엔진 무관)
studio/                        웹 제작 도구(Java + React)
scripts/  docs/                생성·검사·Godot 웹 빌드 스크립트, 설계·검증 문서
```

## 구성 요소별 재사용 방법

### 1. 게임 실행 계약 — 규칙과 화면을 나누는 틀

- **하는 일:** 게임 규칙을 화면 없이 돌립니다. 모든 규칙은 다섯 동작으로 다룹니다.
  - `dispatch`: 명령 넣기
  - `advance`: 시간 진행
  - `view`: 보이는 상태 받기
  - `snapshot`: 저장
  - `restore`: 복원
- **장점:** 같은 규칙을 화면, 서버, 테스트에서 그대로 씁니다.
- **위치:** Godot `addons/game_foundation/kits/`, C# `Runtime/Core/GameContract.cs`
- **쓰는 법:** 새 게임 규칙을 키트 하나로 만들고 세션에 넣습니다.

```gdscript
var game = GFGameSession.new(GFGomokuKit.new({"size": 15}))
game.dispatch("black", {"type": "place", "x": 7, "y": 7})
```

- 자세히: [실행 계약 안내](../addons/game_foundation/kits/README.md)

### 2. 방 서버 — 친구와 같이 하는 게임

- **하는 일:** 방을 만들고, 코드로 들어가고, 모두에게 같은 상태를 보냅니다. 서버가 규칙을 실행해 판정합니다.
- **위치:**
  - Godot: `addons/game_foundation/network/`
  - C#: `Runtime/Core/Network/IRoomGame.cs`(규칙 계약), `NamedRoomClient.cs`(이름을 쓰는 방의 클라이언트), `GuestRoomClient.cs`(이름 없는 2인 방, 재접속), `experiments/unity_core/server/`(.NET 서버)
  - 웹: `web/rooms/room-client.mjs`(브라우저 클라이언트), `table-room.mjs`·`room-view.mjs`·`room-page.mjs`(카드 게임의 친구 방에서 게임마다 같은 부분). 규칙을 JavaScript로 쓴 게임은 `GameFoundation.Rooms.Script`로 서버에서 그대로 실행합니다.
- **쓰는 법:** 새 게임은 `IRoomGame`을 구현한 규칙 클래스 하나만 만들면 됩니다. 방 관리와 접속은 공통 서버가 맡습니다.
- 자세히: [방 서버 안내](../experiments/unity_core/server/README.md)

### 3. 엔진 없는 C# 규칙 — Unity와 서버가 같은 결과를 내게

- **하는 일:** `Runtime/Core`는 Unity를 참조하지 않습니다. 같은 코드를 Unity 게임과 .NET 서버가 함께 씁니다.
  - 같은 시드면 어디서 돌려도 같은 결과가 나옵니다.
  - 그래서 "서버와 화면 결과가 다르다"는 문제가 생기지 않습니다.
- **예:**
  - `Pickup/ItemPickupKit`: 아이템에 닿음 → 승인·거절 → 열림까지의 규칙
  - `View/DragStepper`: 화면을 좌우로 끌어 목록에서 한 칸씩 고르기
  - `View/LabelDeclutter`: 화면에서 겹치는 이름표를 우선순위대로 숨기기
- **쓰는 법:**
  - Unity 프로젝트의 `Packages/manifest.json`에 한 줄을 넣습니다.
    ```json
    "com.devmrko.game-foundation": "file:../foundation/experiments/unity_core/packages/com.devmrko.game-foundation"
    ```
  - 서버나 도구에서는 `experiments/unity_core/src/GameFoundation.Core/GameFoundation.Core.csproj`를 참조합니다.
- **규칙을 바꾸면:**
  - `cd experiments/unity_core/tests/GameFoundation.Core.Tests && dotnet run -c Release`로 검사를 돌립니다.
  - 같은 코어를 쓰는 서버도 다시 배포해야 결과가 맞습니다.
- 자세히: [Unity 코어 안내](../experiments/unity_core/README.md)

### 4. Unity 화면 부품

- **하는 일:** 여러 Unity 게임이 같이 쓰는 화면 코드입니다.

| 부품 | 하는 일 |
|---|---|
| `NativeUiSurface` | 코드로 만드는 UI 틀(패널, 버튼, 글꼴) |
| `CaptureProbe` | 자동 플레이 캡처 연결 |
| `PointerInput` | 손가락이나 마우스가 버튼 위인지 확인 |
| `JsonRoomTransport` | 방 서버와 웹소켓 통신 |
| `GameBuild` (에디터) | 웹 빌드, 첫 장면 만들기, 필요한 셰이더 넣기 |
| `SecondViewCamera` | 화면 밖으로 나간 것(1등 등)을 작은 창에 그리기 |

- **위치:** `Runtime/Unity/`
- **쓰는 법:** 패키지를 연결하면 `using GameFoundation.Unity;`로 바로 씁니다.

### 5. 확인 도구 — 사람이 화면을 일일이 보지 않고 확인

- **웹 화면 자동 캡처**(`tools/web-capture`)
  - 헤드리스 크롬으로 게임을 열고, 게임이 남기는 로그에 맞춰 장면을 찍습니다.
  - 휴대폰 화면 흉내와 실제 터치 끌기도 됩니다.
  - 게임 쪽에서는 `CaptureProbe.Shot(...)`만 부르면 됩니다.
- 자세히: [공통 도구 안내](../experiments/unity_core/tools/README.md)
- **웹 게임 도구**(`tools/web`): 빌드한 폴더 열기, 브라우저를 켜 둔 채 눌러 보기, 폴더 바꾸기, 공개 파일 비교. Unity와 Godot 모두에 씁니다. [안내](../tools/web/README.md)

### 6. Godot 장르 모듈과 새 게임 만들기

- **하는 일:** 템플릿으로 새 Godot 게임 폴더를 만듭니다. 공통 SDK는 버전과 해시가 고정된 의존성으로 들어갑니다.
- **쓰는 법:**

```sh
python3 scripts/new-game.py --template arcade --id my-game --title '나의 게임' --output ../my-game
```

- 고칠 곳은 새 게임의 `content/`와 `main.gd`입니다.
- 공통 SDK(`addons/game_foundation/`)는 원본에서 고친 뒤 다시 설치합니다.
- 자세히: [소비 프로젝트 안내](../addons/game_foundation/CONSUMER_GUIDE.md)

이미 있는 Godot 게임 저장소는 `python foundation/scripts/install-sdk.py <Godot 폴더>`로 SDK를 복사하고, 웹 빌드는 `foundation/scripts/godot_web.py`의 `build()`를 부릅니다. 글꼴 줄이기, 이용 조건 페이지, 압축, 파일 해시까지 합니다.

### 7. 카드 규칙과 만드는 방법

- `rules/playing_cards`: 족보, 확률, 여러 명 홀덤 규칙. [안내](../rules/playing_cards/README.md)
- 방법 문서: [배우는 게임, 카드·보드게임](learning-games.md), [앞서거니 뒤서거니 하는 경주](race-games.md)

## 게임 저장소에서 연결하기

게임마다 저장소를 따로 만들고, 이 저장소를 `foundation/` 폴더에 git 서브모듈로 넣습니다. 서브모듈은 정해진 커밋을 가리키므로, 공통 코드가 바뀌어도 게임이 직접 올리기 전에는 달라지지 않습니다.

```sh
git submodule add https://github.com/devmrko/game-foundation.git foundation
```

| 게임 종류 | 연결하는 곳 |
|---|---|
| Unity | `Packages/manifest.json`에 `"com.devmrko.game-foundation": "file:../foundation/experiments/unity_core/packages/com.devmrko.game-foundation"` |
| .NET 규칙·서버 | `foundation/experiments/unity_core/src/GameFoundation.Core`와 `server/GameFoundation.Rooms`의 프로젝트 파일을 참조 |
| Godot | `python foundation/scripts/install-sdk.py <Godot 폴더>`로 게임의 `addons/`에 복사 |

공통 버전을 올릴 때:

```sh
git -C foundation fetch && git -C foundation checkout <커밋>
git add foundation && git commit -m "Update game-foundation"
```

| 게임 | 엔진 | 공통에서 가져다 쓰는 것 | 게임 저장소에 있는 것 |
|---|---|---|---|
| 사계 마장 | Unity WebGL | 방 서버 틀, 끌기·이름표 정리, UI 틀, 캡처, 1등을 비추는 작은 창, 웹 빌드와 웹 페이지 | 경마 규칙, 3D 말·기수, 카메라 연출, 그림·소리 |
| 여섯 하인 | Unity WebGL, Godot | 실행 계약, 방 서버 틀과 2인 방 클라이언트, 아이템 획득, 뒤쫓기, 선두 교체 세기, 화면 부품, 웹 빌드와 웹 페이지 | 달리기 규칙, 인물 능력, 그림, 이야기, 음악 |
| 한수씩 체스 | Godot Web | 키트·세션, 웹 연결, 진행 저장, 테마, 글꼴, 웹 빌드 | 체스 규칙, 학습 과제, 기물 그림 |
| 텍사스 홀덤 | Godot Web | 웹 연결, 진행 저장, 테마, 글꼴, 글자 맞추기, 카드·홀덤 규칙, 방 서버 틀과 웹 클라이언트, 웹 빌드 | 가르치는 순서, 상대의 성격, 추천, 카드와 인물 그림 |

네 게임 모두 배포 스크립트가 `tools/web`의 공통 부분을 부릅니다.

### 공통으로 옮기지 않은 것 (2026-12-31 확인)

네 게임과 이 저장소를 중복 검사 도구(jscpd, 60낱말 이상 같은 부분)로 비교하고, 비슷한 역할의 파일을 읽어 정했습니다.

| 남긴 것 | 이유 |
|---|---|
| 경마·달리기·체스·홀덤 규칙, 그림, 카메라, 이야기 | 한 게임만 씁니다 |
| 홀덤의 1:1 탁자(`table.mjs`)와 공통의 여러 명 탁자(`ring.mjs`)에서 비슷한 두 곳(18줄) | 칩을 거는 순서가 달라 합치면 조건문이 늘어납니다 |
| 체스와 홀덤의 단추·글자 만들기 | 색과 크기가 게임마다 다르고, 판 모양은 이미 `GFMobileTheme`를 씁니다 |
| 두 Unity 게임의 친구 방 화면 | 이름이 있는 여러 명 방과 이름 없는 2인 방으로 흐름이 다릅니다. 통신은 공통입니다 |
| Godot 방 서버와 .NET 방 서버 | 여섯 하인 Godot판만 앞의 것을 쓰고, 지금 공개한 게임은 모두 뒤의 것을 씁니다 |

## 공통에 새로 넣을 때 기준

- **두 게임 이상이 쓸 것**만 공통으로 옮깁니다. 한 게임 전용 규칙과 연출은 그 게임 저장소에 둡니다.
- **규칙은 엔진 없는 코어에** 넣고 공통 검사를 붙입니다(`tests/`). Unity나 Godot에 묶이는 코드는 화면 쪽(`Runtime/Unity`, `addons/...`)에 둡니다.
- **계정 정보와 비밀값은 저장소에 넣지 않습니다.** 배포에 필요한 값은 환경 변수로 받습니다.
