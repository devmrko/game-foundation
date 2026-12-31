# 사용 설명서

웹 게임 네 개(텍사스 홀덤, 한수씩 체스, 사계 마장, 여섯 하인)를 고치고, 확인하고, 공개하는 방법입니다.

- 처음이면 [전체 그림](#전체-그림)과 [낱말](#낱말)을 읽고 1번과 2번을 순서대로 따라 합니다.
- 명령만 찾는다면 [3번](#3-게임별-명령)으로 갑니다.
- 문제가 생겼다면 [6번](#6-자주-겪는-문제)을 봅니다.
- 캐릭터 그림이나 3D 모델을 만든다면 [캐릭터 그림 만들기](character-guide.md)를 봅니다. ComfyUI 설치부터 있습니다.
- 공통 코드를 고치거나 새 기능을 만든다면 [코드를 쓰는 사람을 위한 안내](developer-guide.md)를 봅니다.
- 폴더마다 무엇이 들어 있는지는 [구성과 재사용 안내](structure.md)에 있습니다.

## 전체 그림

게임은 하나마다 자기 저장소가 있습니다. 저장소는 파일과 그 파일이 바뀐 기록을 함께 보관하는 폴더입니다.

네 게임이 똑같이 쓰는 코드와 도구는 이 저장소(game-foundation)에 따로 모았습니다. 이것을 공통 저장소라고 부릅니다. 게임 저장소 안의 `foundation/` 폴더는 공통 저장소에서 받아 온 사본입니다. 원본이 바뀌어도, 게임이 새 버전을 받기 전에는 그대로입니다.

```
게임 저장소 (예: holdem)
├─ 그 게임만의 규칙, 화면, 그림
└─ foundation/   ← 공통 저장소에서 받아 온 사본
```

게임을 고칠 때는 늘 같은 순서로 갑니다.

1. **고치기**: 코드나 그림을 바꿉니다. 그림은 [이렇게](character-guide.md) 만듭니다.
2. **검사**: 고치다가 다른 곳을 망가뜨리지 않았는지 컴퓨터가 자동으로 확인합니다.
3. **빌드**: 고친 코드를 브라우저가 읽을 수 있는 파일로 바꿉니다.
4. **내 컴퓨터에서 해 보기**: 검사가 찾지 못하는 문제를 직접 찾습니다.
5. **공개**: 다른 사람도 할 수 있게 인터넷의 서버에 올립니다.

## 낱말

| 낱말 | 뜻 |
|---|---|
| 터미널 | 명령을 글자로 쳐서 컴퓨터에 일을 시키는 창 |
| 커밋 | 바뀐 내용을 저장소에 기록하는 일, 또는 그 기록 하나. 저마다 번호가 있습니다. 커밋은 내 컴퓨터에만 남고, `git push`로 올려야 다른 사람도 받습니다 |
| 서브모듈 | 저장소 안에 넣은 다른 저장소. 커밋 하나를 정해 가리키므로, 직접 바꾸기 전에는 내용이 그대로입니다 |
| 빌드 | 사람이 쓴 코드와 그림을 실행할 수 있는 파일로 바꾸는 일. 그 결과물도 빌드라고 합니다 |
| 규칙 검사, 화면 검사 | 규칙 검사는 화면 없이 규칙의 결과가 맞는지, 화면 검사는 글자가 잘리거나 겹치지 않는지 자동으로 봅니다 |
| 서버 | 다른 프로그램의 요청을 받아 답하는 프로그램. 그 프로그램이 도는 컴퓨터도 서버라고 합니다 |
| 방 서버 | 친구 방에 모인 사람들을 이어 주고, 게임 결과를 판정하는 서버 |
| 포트 | 한 컴퓨터 안에서 서버를 구별하는 번호. 두 서버가 같은 번호를 함께 쓸 수 없습니다 |
| `127.0.0.1` | 지금 쓰는 컴퓨터 자신을 가리키는 주소. 다른 컴퓨터에서는 열리지 않습니다 |

## 1. 처음 받기

### 1-1. 준비물 설치

홀덤을 혼자 해 보는 데는 표의 앞 네 가지(Git, Node, Python, Godot)만 설치하면 됩니다. 나머지는 그 일을 할 때 설치합니다.

| 필요한 것 | 무엇인가 | 언제 필요한가 |
|---|---|---|
| [Git](https://git-scm.com/downloads) | 저장소를 받고 기록하는 프로그램. Windows에서는 Git Bash라는 터미널도 함께 설치됩니다 | 모든 게임 |
| [Node](https://nodejs.org/) 22 이상 | JavaScript 코드를 실행하는 프로그램 | 모든 게임 |
| [Python](https://www.python.org/downloads/) 3.10 이상 | Python 코드를 실행하는 프로그램. 빌드 도구가 씁니다 | 모든 게임 |
| [Godot 4.7.2](https://github.com/godotengine/godot/releases/tag/4.7.2-stable) | 게임을 만드는 프로그램 | 홀덤, 체스 |
| [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) | C# 코드를 프로그램으로 만들고 실행하는 도구 | 친구 방(2-6), 사계 마장, 여섯 하인 |
| Unity 6000.6.11f1 (WebGL 모듈 포함) | 게임을 만드는 프로그램 | 사계 마장, 여섯 하인 |
| Chrome | 브라우저 | 화면을 자동으로 눌러 보기(4번) |

Windows용 Godot은 압축을 풀면 실행 파일이 두 개 나옵니다. 이름에 `console`이 있는 것을 씁니다. 진행 과정과 오류를 터미널에 보여 주기 때문입니다.

### 1-2. 터미널 열기

Windows는 시작 메뉴에서 **Git Bash**를, macOS는 **터미널**을 엽니다. 앞으로 나오는 명령은 모두 여기에 칩니다.

- 명령을 한 줄 넣고 Enter를 누릅니다. 끝나면 다시 입력할 수 있는 줄이 나옵니다.
- Git Bash에서 붙여 넣기는 Shift+Insert입니다.
- `#` 뒤의 글은 설명입니다. 함께 넣어도 실행되지 않습니다.
- `<게임 저장소 주소>`처럼 꺾쇠로 싼 부분은 꺾쇠까지 지우고 실제 값으로 바꿉니다.

설치가 됐는지 확인합니다. 줄마다 버전 번호가 나오면 됩니다.

```sh
git --version
node --version
python --version
```

`python`이 3.10보다 낮게 나오거나 없다고 나오면, 이 문서의 `python` 자리에 Windows는 `py -3`을, macOS는 `python3`를 씁니다. `py -3 --version`으로 그 버전도 3.10 이상인지 봅니다.

이제 글꼴 도구를 설치합니다. 홀덤과 체스의 글꼴에서 게임에 나오는 글자만 남겨, 게임을 열 때 받는 양을 줄여 줍니다.

```sh
python -m pip install fonttools
```

### 1-3. 게임 받기

게임을 둘 폴더로 간 다음 저장소를 받습니다. `cd`는 폴더를 옮기는 명령입니다. Windows에서도 위치는 `C:/games`처럼 `/`로 적습니다.

```sh
cd <게임을 둘 폴더>
git clone --recurse-submodules <게임 저장소 주소>
cd holdem
```

- 게임 저장소는 공개되어 있지 않습니다. 주소와 접근 권한은 저장소 관리자에게 받습니다.
- `--recurse-submodules`는 `foundation/`의 내용까지 함께 받으라는 뜻입니다. 그 폴더가 비어 있으면 게임 폴더에서 `git submodule update --init`을 실행합니다.
- 마지막 줄은 받은 게임 폴더로 들어가는 명령입니다. 다른 게임이면 `holdem` 대신 그 폴더 이름을 씁니다.

**여기부터 명령은 모두 게임 폴더 안에서 칩니다.** 터미널을 새로 열면 `cd <게임 폴더의 위치>`부터 합니다.

### 1-4. 웹 내보내기 템플릿 넣기

Godot 게임을 웹용으로 바꿀 때 쓰는 파일입니다. Unity 게임에는 필요 없습니다.

Windows: [Godot 4.7.2 받는 곳](https://github.com/godotengine/godot/releases/tag/4.7.2-stable)에서 `Godot_v4.7.2-stable_export_templates.tpz`를 받습니다(약 1.3GB). 아래 명령은 그 안에서 필요한 두 파일만 꺼내 놓습니다.

```sh
unzip -o "<받은 .tpz 파일의 위치>" 'templates/web_nothreads_*.zip' -d foundation/.tools
```

macOS: 아래 명령이 Godot과 템플릿을 함께 받아 놓습니다. 1-5는 건너뜁니다.

```sh
bash foundation/scripts/setup-godot.sh --web
```

`foundation/.tools/templates/`에 `web_nothreads_debug.zip`과 `web_nothreads_release.zip`이 있으면 됩니다. 이 두 파일의 압축은 풀지 않습니다.

### 1-5. Godot의 위치 알려 주기

Godot을 둔 곳은 컴퓨터마다 다릅니다. 그래서 `GODOT_BIN`이라는 이름으로 위치를 적어 둡니다. 이렇게 이름을 붙여 적어 두는 값을 환경 변수라고 합니다.

```sh
export GODOT_BIN="C:/Godot/Godot_v4.7.2-stable_win64_console.exe"   # 예. 실제 위치로 바꿉니다
"$GODOT_BIN" --version
```

첫 줄은 성공하면 아무것도 나오지 않습니다. 둘째 줄에서 `4.7.2`로 시작하는 글이 나오면 맞게 적은 것입니다.

이 값은 터미널을 닫으면 사라집니다. 새로 열면 다시 칩니다.

## 2. 홀덤으로 처음부터 따라 하기

1번을 마친 상태에서 게임 화면이 뜰 때까지 갑니다. 명령은 모두 `holdem` 폴더 안에서 칩니다.

### 2-1. 공통 코드를 Godot에 넣기

Godot은 자기 프로젝트 폴더인 `godot/` 안의 코드만 읽습니다. 그래서 `foundation/`에 있는 Godot용 공통 코드를 그 안으로 복사합니다.

```sh
python foundation/scripts/install-sdk.py godot
```

- **잘됐을 때**: `Shared SDK copied to …`가 나옵니다.
- **다시 할 때**: 게임을 새로 받은 뒤와 공통 버전을 올린 뒤입니다.

### 2-2. 규칙 검사

카드 비교, 칩 계산, 차례 같은 규칙이 맞는지 봅니다. 1~2분쯤 걸립니다.

```sh
node --test godot/games/holdem/web/*.test.mjs
```

- **잘됐을 때**: 끝부분에 `fail 0`이 나옵니다. `pass` 옆의 수는 통과한 검사 수입니다.
- **안 될 때**: `✖`가 붙은 줄이 틀린 검사입니다. 아무것도 고치지 않았는데 실패했다면 `node --version`이 22 이상인지 봅니다. 고친 뒤에 실패했다면 그 검사가 다루는 규칙을 방금 바꿨는지 봅니다.

### 2-3. 화면 검사

여러 화면 크기에서 글자와 단추가 잘리거나 겹치는지 봅니다. `echo $?`는 바로 앞 명령이 성공했는지 묻는 명령이므로, 검사가 끝난 직후에 칩니다.

```sh
bash godot/test.sh
echo $?
```

- **잘됐을 때**: 중간에 `HOLDEM SCREEN FAILURES 0`이 나오고, 마지막에 `0`이 나옵니다. `0`이 성공입니다.
- **안 될 때**: `SCRIPT ERROR`나 `ERROR`로 시작하는 줄을 찾습니다. `GF…`라는 이름을 못 찾았다면 2-1을 다시 합니다.

### 2-4. 웹 빌드

Godot(1-4 또는 1-5), 템플릿(1-4), fonttools(1-2)가 필요합니다.

```sh
python godot/scripts/build-holdem.py
```

- **잘됐을 때**: 끝에 `Web build: …`가 나옵니다. 결과는 `build/holdem/web`에 있습니다. 함께 나오는 `Try it with: …`는 2-5와 같은 일을 하는 명령입니다.
- **안 될 때**: 마지막에 나온 오류를 읽습니다. `fontTools is needed`는 fonttools가 없다는 뜻이고, `list[str]`이 들어간 오류는 Python이 3.10보다 낮다는 뜻입니다(1-2).

### 2-5. 내 컴퓨터에서 열기

빌드 폴더의 `index.html`을 두 번 눌러 열지 않습니다. 웹 게임은 서버가 파일을 보내 줘야 돌아갑니다. `serve.mjs`가 내 컴퓨터에서 그 서버 노릇을 합니다. `8088`은 포트입니다.

```sh
node foundation/tools/web/serve.mjs build/holdem/web 8088
```

- **잘됐을 때**: 터미널에 `http://127.0.0.1:8088/`이 나오고 멈춘 것처럼 보입니다. 서버가 켜져 있는 상태입니다. 브라우저에서 그 주소를 열면 "텍사스 홀덤"이라는 제목과 "첫 판 따라 하기" 단추가 보입니다.
- **안 될 때**: `EADDRINUSE`는 다른 프로그램이 그 포트를 쓰고 있다는 뜻입니다. `8088`을 다른 수로 바꾸고, 주소의 수도 똑같이 바꿉니다.
- **끝낼 때**: 터미널에서 Ctrl+C를 누릅니다.

혼자 하는 홀덤은 여기까지면 됩니다.

### 2-6. 친구 방까지 해 보기

친구 방에는 방 서버가 하나 더 필요합니다. 2-5의 서버를 끄고 .NET 8 SDK를 설치합니다. 설치가 끝나면 열려 있던 터미널을 닫고 새로 두 개를 엽니다. 먼저 열어 둔 터미널은 새로 설치한 프로그램을 찾지 못합니다. 둘 다 `cd <holdem 폴더의 위치>`로 게임 폴더에 들어간 뒤 시작하고, 끝날 때까지 닫지 않습니다.

첫째 터미널에서 방 서버를 켭니다.

```sh
dotnet run --project server/HoldemRooms
```

`Now listening on: http://127.0.0.1:5192`가 나오면 켜진 것입니다. 브라우저에서 `http://127.0.0.1:5192/holdem-rooms/health`를 열어도 확인할 수 있습니다. 방 서버가 살아 있는지 묻는 주소이고, `ok rooms=0 connections=0`처럼 답합니다.

둘째 터미널에서 게임을 엽니다. 끝의 `holdem-rooms=5192`는 친구 방 연결을 5192번 포트의 방 서버로 넘기라는 뜻입니다. 앞에 `/`를 붙이지 않습니다.

```sh
node foundation/tools/web/serve.mjs build/holdem/web 8088 holdem-rooms=5192
```

보통 창 하나와 시크릿 창 하나에서 `http://127.0.0.1:8088/`을 엽니다. 홀덤은 브라우저에 자리를 기억해 두므로, 보통 창만 두 개 열면 같은 사람으로 봅니다. 한쪽에서 방을 만들고 다른 쪽에서 방 코드로 들어갑니다. 두 창에 서로의 이름이 보이면 된 것입니다.

## 3. 게임별 명령

순서와 뜻은 2번과 같습니다. 명령은 그 게임의 폴더 안에서 칩니다. 방 서버와 게임 열기는 터미널을 따로 씁니다. 게임은 `http://127.0.0.1:8088/`에서 열립니다. 친구 방을 쓰지 않으면 방 서버를 켜지 않아도 됩니다.

### 텍사스 홀덤

```sh
export GODOT_BIN="<Godot 실행 파일의 위치>"          # 준비: 터미널을 새로 열 때마다(macOS에서 1-4를 했으면 필요 없음)
python foundation/scripts/install-sdk.py godot      # 준비: 받은 뒤, 공통 버전을 올린 뒤
node --test godot/games/holdem/web/*.test.mjs       # 규칙 검사
bash godot/test.sh                                  # 화면 검사
python godot/scripts/build-holdem.py                # 웹 빌드 → build/holdem/web
dotnet run --project server/HoldemRooms             # 방 서버
node foundation/tools/web/serve.mjs build/holdem/web 8088 holdem-rooms=5192   # 게임 열기
```

### 한수씩 체스

```sh
export GODOT_BIN="<Godot 실행 파일의 위치>"          # 준비: 터미널을 새로 열 때마다(macOS에서 1-4를 했으면 필요 없음)
python foundation/scripts/install-sdk.py godot      # 준비: 받은 뒤, 공통 버전을 올린 뒤
npm ci --prefix godot/games/chess_coach             # 준비: 받은 뒤. 다른 사람이 만든 체스 프로그램을 받습니다
node --test godot/games/chess_coach/web/*.test.mjs  # 규칙 검사
bash godot/test.sh                                  # 화면 검사
python godot/scripts/build-chess-coach.py           # 웹 빌드 → build/chess-coach/web
node foundation/tools/web/serve.mjs build/chess-coach/web 8088   # 게임 열기
```

- 화면 검사가 잘되면 `CHESS VIEW FAILURES: 0`이 나옵니다.
- 친구 방은 없습니다.

### 사계 마장

```sh
export UNITY_BIN="<Unity 실행 파일의 위치>"          # 준비: 터미널을 새로 열 때마다
dotnet run -c Release --project tests               # 규칙 검사
"$UNITY_BIN" -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod DerbyBuild.WebGL -logFile Logs/webgl.log   # 웹 빌드, 약 10분 → Builds/WebGL
dotnet run --project server/HorseRaceRooms          # 방 서버
node foundation/tools/web/serve.mjs Builds/WebGL 8088 derby-rooms=5190   # 게임 열기
```

- 규칙 검사가 잘되면 마지막 줄이 `DERBY RULES CHECKS: … FAILURES: 0`입니다.
- 화면은 [4번](#4-화면을-자동으로-눌러-보기)의 도구로 봅니다.
- 빌드하는 동안 터미널에는 아무것도 나오지 않습니다. 과정은 `Logs/webgl.log`에 적힙니다. 이 파일에 `WebGL build succeeded`가 있으면 된 것입니다.
- 빌드하면 `ProjectSettings/DynamicsManager.asset`도 바뀝니다. 직접 고친 것이 아니면 커밋하기 전에 되돌립니다.

### 여섯 하인

```sh
export UNITY_BIN="<Unity 실행 파일의 위치>"          # 준비: 터미널을 새로 열 때마다
dotnet run -c Release --project tests               # 규칙 검사
bash unity/web.sh                                   # 웹 빌드 → unity/Builds/WebGL
dotnet run --project server/ServantsRooms           # 방 서버
node foundation/tools/web/serve.mjs unity/Builds/WebGL 8088 servants-rooms=5191   # 게임 열기
```

- 규칙 검사가 잘되면 마지막 줄이 `SIX SERVANTS RULES CHECKS: … FAILURES: 0`입니다.
- 화면은 [4번](#4-화면을-자동으로-눌러-보기)의 도구로 봅니다.
- 빌드가 잘되면 결과 폴더의 크기가 나옵니다. 실패하면 오류 줄이 나오고, 전체 과정은 `unity/Logs/web.log`에 있습니다.
- Windows가 5191 포트를 막는 컴퓨터가 있습니다. 그때는 방 서버를 다른 포트로 켜고, 게임을 열 때도 `servants-rooms=8799`처럼 같은 수를 적습니다.

```sh
ROOMS_URL=http://127.0.0.1:8799 dotnet run --project server/ServantsRooms
```

## 4. 화면을 자동으로 눌러 보기

프로그램이 Chrome을 대신 누르고 화면을 그림 파일로 남깁니다. 먼저 `serve.mjs`로 게임을 열어 둡니다.

| 하고 싶은 일 | 도구 |
|---|---|
| 화면을 보면서 조금씩 눌러 보기 | `foundation/tools/web/browser.mjs` ([쓰는 법](../tools/web/README.md#눌러-보기)) |
| 정한 순서를 그대로 반복하기, 1초에 화면이 몇 번 바뀌는지 재기 | `foundation/experiments/unity_core/tools/web-capture/cdp-play.mjs` ([쓰는 법](../experiments/unity_core/tools/README.md)) |
| Unity 게임이 스스로 진행하며 찍기 | 같은 폴더의 `cdp-capture.mjs` ([쓰는 법](../experiments/unity_core/tools/README.md)) |
| 브라우저 여러 개로 친구 방 끝까지 하기 | 홀덤 `server/tests/play-browsers.mjs`, 여섯 하인 `tools/cdp-duo.mjs`, 사계 마장 `tools/room-run.sh` |
| 새 자동 시험 쓰기 | `foundation/tools/web/cdp.mjs`를 불러 씁니다. 파일 첫머리에 예가 있습니다 |

처음이라면 `browser.mjs`부터 써 봅니다. 아래는 휴대폰 크기로 게임을 열고 8초 뒤 화면을 `title.png`로 남기는 예입니다. `9701`은 이 브라우저에 붙인 번호입니다.

```sh
node foundation/tools/web/browser.mjs open 9701
node foundation/tools/web/browser.mjs 9701 390x844:phone go:http://127.0.0.1:8088/ wait:8000 shot:title.png
node foundation/tools/web/browser.mjs 9701 close
```

Chrome을 찾지 못하면 `export CHROME="<Chrome 실행 파일의 위치>"`로 알려 줍니다. 둘째 명령의 마지막 줄에 `errors 0`이 나오면 브라우저에서 오류가 없었다는 뜻입니다.

휴대폰 흉내는 실제 휴대폰에서 해 보는 일을 대신하지 못합니다.

## 5. 공개 서버에 올리기

공개 서버는 인터넷에서 누구나 게임을 열 수 있게 파일을 보내 주는 컴퓨터입니다. 접속 키를 가진 사람만 올릴 수 있습니다. 서버 주소와 접속 키는 저장소에 적지 않습니다.

**1) 검사하고 빌드합니다.** 규칙 검사와 화면 검사를 통과시킨 뒤 웹 빌드를 만듭니다.

**2) 빌드를 파일 하나로 묶습니다.** 이름은 아래 표를 따릅니다.

```sh
tar czf <묶음 이름> -C <빌드 결과> .
```

**3) 필요한 파일을 서버의 한 폴더에 모두 올립니다.** 네 게임의 스크립트 이름이 같으므로, 게임마다 다른 폴더를 씁니다.

```sh
scp <올릴 파일들> <서버>:<게임별 폴더>/
```

적용 스크립트는 게임의 `deploy/`에 있습니다. 이전 파일을 새 파일로 바꾸는 명령 모음입니다. 이 스크립트가 `foundation/tools/web`의 공통 스크립트를 부르므로 **같은 폴더**에 있어야 합니다.

| 올릴 것 | 묶음 이름 | 적용 스크립트 | 함께 올릴 공통 스크립트 |
|---|---|---|---|
| 홀덤 | `holdem-web.tar.gz` | `apply-on-vm.sh` | `swap-folder.sh`, `swap-routes.sh` |
| 체스 | `chess-web.tar.gz` | `apply-on-vm.sh` | `swap-folder.sh` |
| 사계 마장 | `derby-webgl.tar.gz` | `apply-on-vm.sh` | `swap-folder.sh`, `install-rooms.sh` |
| 여섯 하인 | `servants-webgl.tar.gz` | `apply-on-vm.sh` | `swap-folder.sh` |
| 홀덤, 여섯 하인의 방 서버 | `holdem-rooms.gz`, `servants-rooms.gz` | `apply-rooms-on-vm.sh` | `install-rooms.sh`, `swap-routes.sh` |

더 필요한 파일은 적용 스크립트 첫머리에 적혀 있습니다. 사계 마장은 게임 선택 화면도 함께 바꾸므로 그 저장소의 `deploy/README.md`를 먼저 읽습니다.

방 서버 묶음은 이렇게 만듭니다. 여섯 하인의 예이고, 홀덤은 `ServantsRooms`를 `HoldemRooms`로, `servants-rooms`를 `holdem-rooms`로 바꿉니다. 사계 마장은 `deploy/README.md`에 있습니다.

```sh
dotnet publish server/ServantsRooms -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=true -o build/release/servants-rooms
gzip -c build/release/servants-rooms/servants-rooms > servants-rooms.gz
```

**4) 서버에서 적용 스크립트를 실행합니다.** 홀덤과 체스는 뒤에 묶음 이름을 적고, 나머지는 적지 않습니다.

```sh
sudo sh apply-on-vm.sh holdem-web.tar.gz
```

`replaced: …`가 나오면 바뀐 것입니다. `old version: …`은 이전 게임을 남겨 둔 폴더입니다. 되돌리는 명령이 따로 나왔다면 그것을 쓰고, 없으면 아래처럼 두 폴더의 이름을 바꿉니다.

```sh
sudo mv <게임 폴더> <게임 폴더>.bad
sudo mv <old version에 나온 폴더> <게임 폴더>
```

**5) 올라간 파일을 비교합니다.** 내 컴퓨터에서 실행합니다. 인터넷에 있는 파일을 모두 받아 빌드한 것과 같은지 봅니다.

```sh
python foundation/tools/web/compare_site.py <빌드 결과> <공개 주소>
```

`87 files, 0 bad`처럼 `0 bad`가 나오면 모두 같습니다. 아니면 다른 파일의 이름이 나옵니다.

**6) 공개 주소에서 한 판을 해 봅니다.** 파일이 같아도 서버 설정 때문에 안 될 수 있습니다.

**공통 스크립트가 하는 일**

nginx(엔진엑스)는 공개 서버에서 브라우저의 요청을 받는 프로그램입니다. 경로 파일에는 주소의 어느 부분을 어느 폴더나 방 서버로 보낼지 적혀 있습니다.

| 공통 스크립트 | 하는 일 | 문제가 생기면 |
|---|---|---|
| `swap-folder.sh` | 게임 폴더를 한 번에 바꿈 | 꼭 있어야 할 파일이 빠졌으면 바꾸지 않음 |
| `install-rooms.sh` | 방 서버를 바꾸고 20번까지 대답을 확인함(보통 20초, 서버가 멈춰 있으면 1분) | 이전 것이 있으면 되돌리는 명령을 보여 주고 실패로 끝남 |
| `swap-routes.sh` | nginx 경로 파일을 바꿈 | nginx가 거절하면 원래 파일로 되돌림 |

**주의할 점**

- 방 규칙을 바꿨으면 웹과 방 서버를 함께 올립니다. 규칙이 양쪽에 다 들어 있어서, 한쪽만 올리면 화면과 판정이 달라집니다. 방 서버를 먼저 바꾸고, 대답하는 것을 확인한 뒤 웹을 바꿉니다.
- 방 서버를 바꾸면 하고 있던 방이 사라집니다.

## 6. 자주 겪는 문제

| 보이는 것 | 원인과 해결 |
|---|---|
| Godot에서 `GF…` 이름을 찾지 못함 | 공통 코드가 없거나 옛것입니다. `python foundation/scripts/install-sdk.py godot`을 다시 실행합니다 |
| 웹 화면이 "파일을 다 받지 못했습니다" | F12를 눌러 콘솔(오류가 적히는 칸)에서 못 받은 `.mjs` 파일을 찾습니다. 공통 파일이면 그 폴더를 빌드 스크립트의 `modules=`에 적습니다 |
| `EADDRINUSE` | 다른 프로그램이 그 포트를 쓰고 있습니다. 다른 번호를 씁니다([2-5](#2-5-내-컴퓨터에서-열기)) |
| `No such file` 또는 `Cannot find module` | 게임 폴더가 아닌 곳에서 명령을 쳤을 때 자주 나옵니다. `pwd`로 지금 폴더를 보고 `cd`로 옮깁니다 |
| 친구 방에 연결하지 못함 | `serve.mjs`에 방 주소와 포트를 적었는지 봅니다. 그다음 방 서버가 대답하는지 봅니다([2-6](#2-6-친구-방까지-해-보기)) |
| 친구와 순위나 카드가 다름 | 웹과 방 서버의 버전이 다릅니다. 함께 다시 올립니다 |
| `list[str]` 오류로 빌드가 멈춤 | `python`이 3.10보다 낮습니다. [1-2](#1-2-터미널-열기)를 봅니다 |
| `dotnet`이 `No .NET SDKs were found`를 보여 줌 | 실행만 하는 .NET이 있고 만드는 도구인 SDK가 없거나, 다른 곳에 설치한 SDK를 못 찾은 것입니다. `dotnet --list-sdks`에 `8.0`으로 시작하는 줄이 나와야 합니다 |
| Windows에서 파이썬 검사의 `bash` 부분이 실패 | `bash`가 Git Bash가 아니라 WSL(Windows 안에서 리눅스를 쓰는 기능)을 엽니다. WSL이 없거나 고장 난 컴퓨터에서 납니다. [GitHub 자동 검사](https://github.com/devmrko/game-foundation/actions)(macOS)의 결과를 봅니다 |
