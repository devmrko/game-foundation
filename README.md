# Game Foundation

여러 게임을 만들 때 반복되는 부분을 공통으로 모아 둔 저장소입니다. 게임 규칙을 화면과 분리해 같은 규칙을 화면·서버·검사에서 함께 쓰고, 방 서버·화면 부품·확인 도구를 게임마다 다시 만들지 않게 합니다.

**하고 싶은 일의 명령은 [사용 설명서](docs/manual.md), 폴더별 구성과 다른 게임에서 가져다 쓰는 법은 [구성과 재사용 안내](docs/structure.md), 게임 만들기 전체 흐름에서 공통이 맡는 부분과 더 필요한 것은 [게임 만들기 흐름](docs/game-process.md)에 정리했습니다.**

## 들어 있는 것

| 구성 | 위치 | 하는 일 |
|---|---|---|
| Godot 공통 SDK | `addons/game_foundation` | 실행 계약(키트·세션), 방 서비스, 장르 모듈, 캐릭터 설정, 화면 부품 |
| Unity·C# 공통 | `experiments/unity_core/packages/com.devmrko.game-foundation` | 엔진 없는 C# 규칙 틀(실행 계약, 방 계약, 아이템 획득, 끌기·이름표 정리)과 Unity 화면 부품 |
| 방 서버 | `experiments/unity_core/server` | 친구 방 .NET 서버 틀. 게임 규칙을 넣으면 서버가 판정 |
| 확인 도구 | `experiments/unity_core/tools`, `scripts` | 웹 화면 자동 캡처, 품질 검사 |
| 제작 도구 Studio | `studio` | 캐릭터·배경 이미지 버전 관리와 2D 모험 적용(웹, 알파) |
| 제작 도구 | `tools` | ComfyUI로 인물·배경 그림, 3D 모델, 음악을 만드는 스크립트 |
| 웹 게임 도구 | `tools/web`, `scripts/godot_web.py` | 빌드한 게임 열기·눌러 보기·올리기·공개 파일 비교, Godot 웹 빌드 |
| 브라우저 코드 | `web` | 친구 방 들어가기, 진행 저장 |
| 카드 규칙 | `rules/playing_cards` | 족보, 확률, 여러 명 홀덤 규칙(JavaScript) |

이 저장소에는 여러 게임이 함께 쓰는 코드와 도구만 있습니다. 게임은 각각 다른 저장소에 있고, 이 저장소를 버전 고정으로 연결해 씁니다([연결 방법](docs/structure.md#게임-저장소에서-연결하기)).

| 이 저장소로 만든 게임 | 엔진 | 내용 |
|---|---|---|
| 사계 마장 | Unity 6 WebGL | 3D 경마 관전·예측, 친구 방. [casualaigame.online/derby](https://casualaigame.online/derby/) |
| 여섯 하인 | Unity 6 WebGL, Godot | 인물 능력·아이템 2D 달리기, 2인 온라인 |
| 한수씩 체스 | Godot Web | 초보자용 체스 연습. [casualaigame.online/chess](https://casualaigame.online/chess/) |
| 텍사스 홀덤 | Godot Web | 족보·확률·블러핑 연습, 1:1과 4명 테이블. [casualaigame.online/holdem](https://casualaigame.online/holdem/) |

## 바로 써 보기

### Godot: 템플릿으로 새 게임 만들기

Python 3.10 이상, Godot 4.7.2가 필요합니다.

```sh
git clone https://github.com/devmrko/game-foundation.git
cd game-foundation
bash scripts/setup-godot.sh            # macOS. 다른 OS는 Godot 4.7.2를 설치하고 python3 scripts/make-placeholder-assets.py 실행
export GODOT_BIN="$PWD/.tools/Godot.app/Contents/MacOS/Godot"
python3 scripts/new-game.py --template arcade --id my-game --title '나의 게임' --output ../my-game
python3 ../my-game/addons/game_foundation/verify_dependency.py ../my-game
"$GODOT_BIN" --path ../my-game
```

- 고칠 곳은 새 게임의 `content/`, `main.gd`, 자체 장면입니다.
- `addons/game_foundation/`은 버전이 고정된 공통 의존성이라, 원본에서 고친 뒤 다시 설치합니다.
- Windows는 생성·해시 검사를 Python으로 하고, Godot 편집기에서 `project.godot`을 열어 F5로 실행합니다.

| 만들려는 것 | 템플릿 |
|---|---|
| 수집·액션·작은 정원 | `arcade` / `action` / `simulation` |
| 대화·퀘스트 | `forest` / `orbit` |
| 골 연습(2D/3D 물리) | `sports` / `sports3d` |
| 자유룰 오목(같은 기기 2인) | `gomoku` |
| 인물·배경·이야기 소재 연결 | `adventure2d` / `adventure3d` |

자세히: [소비 프로젝트 안내](addons/game_foundation/CONSUMER_GUIDE.md)

### Unity: 공통 패키지 연결하기

Unity 6(사계 마장은 6000.6.11f1)에서 프로젝트의 `Packages/manifest.json`에 한 줄을 넣습니다. 경로는 프로젝트 위치에 맞춥니다.

```json
"com.devmrko.game-foundation": "file:<저장소 경로>/experiments/unity_core/packages/com.devmrko.game-foundation"
```

`using GameFoundation.Core...;`(규칙), `using GameFoundation.Unity;`(화면 부품)로 씁니다. 자세히: [Unity 코어 안내](experiments/unity_core/README.md)

### C# 공통 규칙 검사와 방 서버

.NET 8 SDK가 필요합니다.

```sh
cd experiments/unity_core/tests/GameFoundation.Core.Tests && dotnet run -c Release   # 엔진 없이 공통 검사
```

방 서버 실행 파일은 각 게임 저장소에 있습니다. 공통 규칙을 바꾸면 서버도 다시 배포해야 화면과 결과가 맞습니다. 자세히: [방 서버 안내](experiments/unity_core/server/README.md)

### Studio

Java·Node와 Web 내보내기 준비가 추가로 필요합니다. [Studio 시작 안내](studio/README.md)를 따른 뒤 `bash scripts/studio.sh build`, `bash scripts/studio.sh run`을 실행합니다.

## 현재 범위

- 단계는 **알파**입니다.
- 온라인은 친구 방까지입니다. 계정 인증·공개 매칭·랭킹은 없습니다.
- Studio의 이미지 생성·수정 연결은 실제 API 계정 연결 검증을 마치지 않았습니다. 3D 생성·자연어 이야기 생성은 없습니다.
- 자동차 레이싱, RTS, 완성형 농구 키트는 없습니다. 홀덤은 규칙만 있고(`rules/playing_cards`) 화면은 없습니다.
- 실제 확인 범위는 [검증 기록](docs/validation.md)에 있습니다.

## 검사

```sh
bash scripts/check-quality.sh     # Godot 회귀·템플릿 생성·엔진 실행 검사(macOS에서 확인)
python3 scripts/package-addon.py  # 공통 SDK 패키지 생성
```

깃허브에 올리면 위 Godot 검사와 Studio 검사(`verify`), 보안 검사(`security`)가 자동으로 돕니다. C# 공통 검사(`experiments/unity_core/tests`)와 Unity 빌드는 아직 자동 검사에 없어 직접 실행합니다. 기준은 [품질 계약](docs/design/quality-contract.md)과 [공통 제작·검증 기준](addons/game_foundation/QUALITY_GATES.md)에 있습니다.

코드 정렬은 [코드를 쓰는 사람을 위한 안내](docs/developer-guide.md#3-코드-모양)를 따릅니다.

## 라이선스

- 자체 코드와 직접 작성한 문서는 [MIT](LICENSE)입니다.
- 외부 글꼴·그림·생성 자산은 [개별 고지](addons/game_foundation/THIRD_PARTY_NOTICES.md)를 따릅니다.
- AI로 만든 그림은 넣지 않습니다. 템플릿의 두 인물은 단색 임시 그림으로 표시됩니다: [생성 자산 안내](docs/generated-assets.md)

## 더 읽을 문서

- [사용 설명서](docs/manual.md): 받기, 검사, 빌드, 올리기
- [캐릭터 그림 만들기](docs/character-guide.md): ComfyUI 설치, 그림 뽑기, 고르기, 3D로 바꾸기
- [코드를 쓰는 사람을 위한 안내](docs/developer-guide.md): 공통 코드 고치기, 이미 있는 부품, 코드 모양
- [구성과 재사용 안내](docs/structure.md): 처음 보는 분용 지도
- [게임 만들기 흐름](docs/game-process.md): 단계별로 공통이 해 주는 것, 게임이 직접 할 것, 공통에 더 필요한 것
- [게임을 만든 기술과 도구](docs/tech-and-tools.md): 툴박스에서 가져와 적용한 것, ComfyUI로 그림·3D·음악을 만든 방법, 친구 방의 통신 방식
- [배우는 게임, 카드·보드게임을 만드는 방법](docs/learning-games.md): 초보자에게 가르치는 순서, 추천이 맞는지 확인하는 법, 화면 검사, 초등학생 눈높이 테스트, 웹에 올리는 순서
- [앞서거니 뒤서거니 하는 경주를 만드는 방법](docs/race-games.md): 선두가 바뀌는 횟수 재기, 뒤진 쪽이 따라가는 규칙, 코스를 바꿀 때 친구 방
- [개발 절차](addons/game_foundation/DEVELOPMENT.md): 재사용 구성과 변경·검증 순서
- [콘텐츠 바꾸기와 장르 확장](docs/how-to.md), [그래픽 자산 연결](docs/graphics.md)
- [제작 틀 안내](addons/game_foundation/creation/README.md), [제작 원칙](addons/game_foundation/CREATION_GUIDE.md), [음악 제작 안내](addons/game_foundation/MUSIC_GUIDE.md)
- [점검·배포 안내](docs/maintenance.md)
