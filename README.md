# Game Foundation

게임 규칙과 캐릭터·배경·이야기를 분리해 재사용하는 Godot 기반과 웹 제작 Studio입니다. Studio에서는 프로젝트를 만들고 이미지 버전을 골라 이동·대화가 있는 2D 모험에 적용하며, 오목 친구 방과 2인 사계절 경주는 규칙 키트를 서버에서 실행합니다.

현재는 **제작 알파**입니다. 자연어 이미지 생성·수정 어댑터는 있으나 실제 API 계정 연결 검증을 마치지 않았습니다. Meshy/3D 생성·자연어 이야기 생성은 미구현입니다. 온라인 예제는 오목과2인 경주 범위입니다. 장기 목표와 [다장르 공통화 설계](docs/design/0007-multi-genre-foundation.md)를 현재 기능으로 계산하지 않습니다. 레이싱은 여섯 하인의 2D 달리기 예제이며 자동차 물리·도시 키트는 없습니다. 농구·RTS·체스·홀덤 키트도 아직 없습니다.

**처음 보시면 [구성과 재사용 안내](docs/structure.md)부터 읽으세요.** 폴더별로 무엇이 있고 다른 게임에서 어떻게 가져다 쓰는지 정리했습니다.

## 공통 패키지와 게임 소스

`addons/game_foundation`은 공통 SDK이고, 여섯 하인의 능력·규칙·화면·그림·이야기는 별도 [게임 소스](games/six_servants/README.md)에 있습니다. SDK 0.8 패키지에는 이 게임을 포함하지 않습니다. 생성 게임은 ZIP 패키지의 버전·SHA-256과 설치 파일 해시를 고정하며, 다른 게임을 만들 때 여섯 하인의 코드를 함께 수정할 필요가 없습니다.

기존 `--template servants`는 별도 게임 소스를 배치하는 옵션으로 유지합니다. 일반 템플릿에는 여섯 하인 소스·자산을 복사하지 않습니다. 검토한 외부 ZIP은 생성기에 `--foundation-archive`와 `--foundation-sha256`으로 지정할 수 있습니다. 설치·갱신과 수정 경계는 [소비 프로젝트 안내](addons/game_foundation/CONSUMER_GUIDE.md)를 따릅니다.

## 첫 독립 게임 실행

Python3.10+와 Godot4.7.2가 필요합니다. 기본 SDK/단일 기기 예제에는 Studio·Java·React·생성 API 계정이 필요하지 않습니다. 저장소는 공개입니다.

macOS에서 새 폴더에 가져와 실행하는 기본 경로입니다.

```sh
git clone https://github.com/devmrko/game-foundation.git
cd game-foundation
bash scripts/setup-godot.sh
export GODOT_BIN="$PWD/.tools/Godot.app/Contents/MacOS/Godot"
python3 scripts/new-game.py --template arcade --id my-game --title '나의 게임' --output ../my-game
python3 ../my-game/addons/game_foundation/verify_dependency.py ../my-game
"$GODOT_BIN" --path ../my-game
```

Linux/Windows는 Godot4.7.2를 직접 설치하고 GODOT_BIN에 실행 파일 경로를 지정합니다. Windows에서는 생성·해시 검사는 Python으로, 실행은 Godot 편집기에서 project.godot 열기→F5로 진행할 수 있습니다. 위 전체 자동 검사는 현재 macOS에서 확인합니다.

수정할 곳은 새 게임의 content/·main.gd·자체 장면입니다. addons/game_foundation/은 잠근 공통 의존성이므로 원본에서 고치고 명시적으로 재설치합니다. [소비 프로젝트 안내](addons/game_foundation/CONSUMER_GUIDE.md)에11개 템플릿별 실제 범위·변경 경계·독립 실행·장르별 체크리스트가 있습니다.

|만들려는 예제|생성 템플릿|현재 범위|
|---|---|---|
|수집·액션·작은 정원|arcade / action / simulation|2D 규칙·맵 예제|
|대화·퀘스트|forest / orbit|2D 이야기·조건·결과|
|골 연습|sports / sports3d|2D/3D 물리·득점 예제|
|자유룰 오목|gomoku|같은 기기2인, 온라인 서버 별도|
|인물·배경·이야기 소재 연결|adventure2d / adventure3d|준비된 소재와 이야기 미리보기|
|인물 능력·아이템 달리기|servants|2D 경주 예제|

템플릿은 명령의 --template 값입니다. RTS·국가 경영·체스·홀덤·완성형 농구는 아직 없습니다. 레이스를 다른 장르의 공통 승패·조작 모델로 강제하지 않습니다.

Foundation 자체 예제 선택기는 `bash scripts/godot.sh`로 엽니다. 웹 제작 도구는 [Studio 시작 안내](studio/README.md)의 **추가 의존성**을 준비한 뒤 `bash scripts/studio.sh build`와 `bash scripts/studio.sh run`을 실행합니다. Studio는 고정된 Foundation 의존성·Java/Node·Web export template 준비가 추가로 필요하며 기본 SDK 실행과 구분합니다.

## 간결한 공통 인터페이스

[GFGameKit](addons/game_foundation/kits/game_kit.gd)의 실행 계약은 dispatch·advance·view·snapshot·restore 다섯 개입니다. [GFGameSession](addons/game_foundation/kits/game_session.gd)이 버전·복사 격리·리비전·공통 이벤트를 관리합니다. 오목은 화면 없는 규칙, 3D는 기존 물리 어댑터로 연결합니다.

```gdscript
var game = GFGameSession.new(GFGomokuKit.new({"size": 15}))
var result = game.dispatch("black", {"type": "place", "x": 7, "y": 7})
var visible = game.view("white")
var saved = game.snapshot()
var error = game.restore(saved)
```

[실행 계약 안내](addons/game_foundation/kits/README.md)에서 책임과 검증 범위를 확인하세요. [GFRoomService](addons/game_foundation/network/room_service.gd)는 이 세션에 방/자리/준비/재접속/채팅을 연결합니다. 계정 인증·공개 매칭·운영 랭킹은 포함하지 않습니다.

[공통 캐릭터 설정](addons/game_foundation/characters/README.md)은 기본 능력치·환경 보정·일시 효과와 2D 외형 변형을 분리합니다. 경주가 이 설정을 사용하며 충돌·프레임·입자는 Godot 기능을 재사용합니다. 설정만으로 새 능력 로직이나 3D 애니메이션을 자동 생성하지는 않습니다.

## 캐릭터·배경·이야기 만들기

Studio의 캐릭터/배경 상세에서 설명·참조·버전을 관리하고 게임 역할에 적용합니다. 계정 미연결이면 생성 불가로 표시하며 PNG/JPEG 가져오기로 연결 경로를 사용할 수 있습니다. 생성 시안은 정적 이미지이며 움직이는 캐릭터·충돌 맵을 자동 완성한 것으로 표시하지 않습니다. 2D 모험은 적용한 PNG와 출처를 포함해 독립 Godot 프로젝트로 내보낼 수 있습니다. 가져온 캐릭터 이미지는 이동하는 정적 외형으로 쓰이며 보행 프레임을 자동 생성하지 않습니다. [전체 제작 설계](docs/design/0009-authoring-studio.md)를 참고하세요.

다음은 Godot 리소스를 직접 다루는 개발자용 하위 템플릿입니다.

[제작 틀 안내](addons/game_foundation/creation/README.md)에는 공식 도구 조사와 2D/3D 원본 템플릿·검사기·실행 샘플이 있습니다. 기본은 PNG/SpriteFrames, GLB/glTF, Godot 장면과 기존 이야기 실행기입니다. Aseprite·Blender·LDtk·Dialogue Manager·Dialogic·Ink의 역할과 미연동 범위를 구분합니다.

```sh
python3 scripts/new-game.py --template adventure2d --id my-adventure --title '나의 이야기' --output build/my-adventure
```

경주 예제는 servants, 3D 소재는 adventure3d, 오목은 gomoku, 3D 경기는 sports3d를 선택합니다. 기존 2D 템플릿 arcade·action·simulation·forest·orbit·sports도 유지합니다.

생성 프로젝트의 content/에는 자체 캐릭터/배경 정의, 외형 .tres, 배경 .tscn, story.json, story_brief.md가 들어갑니다. 모델·프레임·공통 코드는 버전이 고정된 애드온에서 재사용합니다. [제작 원칙](addons/game_foundation/CREATION_GUIDE.md)에 따라 원본 참조→작은 샘플→실제 장면 검토 후 확장합니다.

[공통 제작·검증 기준](addons/game_foundation/QUALITY_GATES.md)은 이번에 드러난 그림/글꼴·입력·알파 화면·멀티플레이 문제를 기본 컴포넌트와 재현 검사에 연결합니다. 새로 생성한 게임에도 함께 포함됩니다.

## 검증과 범위

```sh
bash scripts/check-quality.sh
python3 scripts/package-addon.py
```

2D·3D 회귀 검사, 공통 계약·합법 착수·승패·실제 마우스·복원 원자성·소재 참조와 11개 프로젝트 템플릿을 검사하고 임시 디렉터리에 각각 생성해 엔진 import/90프레임 실행까지 확인합니다. 실제 실행 결과와 브라우저 수동 확인은 [검증 기록](docs/validation.md)에 있습니다.

기본 브랜치 main은 최신 검증 소스이며 feature/six-servants-race는 경주 작업 이력을 보존합니다. prototype/3d는 이전 0.6.0 시점, prototype/2d는 2D 0.4.2를 보존합니다. 공통 계약을 기존 2D 모듈 전체에 일괄 적용하지 않았으며 자유 이동 3D 게임의 전체 캠페인·자동차 레이싱·팀 스포츠는 아직 없습니다. 온라인은 오목과 2인 달리기 손님 방 범위입니다. 2D/3D 제작 미리보기는 같은 이야기 논리를 기존 소재에 연결하지만 새 스토리 도구 importer나 도시/지형 생성기를 포함하지 않습니다.

출처·라이선스는 [외부 구성요소](addons/game_foundation/THIRD_PARTY_NOTICES.md)를 따릅니다. 기존 2D 실행은 `bash scripts/godot.sh res://examples/launcher.tscn`입니다. 웹은 `bash scripts/export-web.sh` 뒤 `python3 -m http.server 8877 --bind 127.0.0.1 --directory build/web3d`로 실행합니다.

## 공통 품질 검사

공통 구성을 사용하면서 필수 검증이 빠지는 문제를 줄이기 위해 `bash scripts/check-quality.sh`를 실행합니다. 기술별 적용 범위와 수동 확인 항목은 [품질 계약](docs/design/quality-contract.md)에 정리했습니다.

## 코드와 자산 라이선스

자체 코드·직접 작성 문서는 [MIT](LICENSE)로 재사용할 수 있습니다. 외부 글꼴·그림·생성 자산은 [개별 고지](addons/game_foundation/THIRD_PARTY_NOTICES.md)를 따릅니다. 사용자 제공 BGM은 자유 재배포 자산으로 취급하지 않으며 새 게임에 기본 복사하지 않습니다. 필요한 사용 권리를 확인한 경우에만 servants 생성에 --include-example-audio를 명시합니다.

음악은 Suno·ElevenLabs Music으로 생성해 가져올 수 있습니다. [음악 제작 안내](addons/game_foundation/MUSIC_GUIDE.md)에 자연어 프롬프트·사용 조건·파일 적용·재생 확인 절차가 있습니다. 두 서비스의 자동 생성 API 연결은 제공하지 않습니다.

개발 시 재사용할 구성과 변경·검증 순서는 [개발 절차](addons/game_foundation/DEVELOPMENT.md)에 있습니다.

## 배포 의존성

v0.7.0-alpha.3의 Studio는 버전·해시를 고정한 Spring 0.2.0 Maven 번들과 React 패키지를 사용합니다. `bash scripts/prepare-studio.sh`로 번들을 설치하고 `bash scripts/check-studio.sh`로 독립 소비를 검사합니다. 다른 비공개 저장소를 읽는 토큰은 필요하지 않습니다. Godot 게임은 기존 키트를 상속하고 콘텐츠·정책을 조합하는 개발 경로를 유지합니다.

## 점검·배포 중 안내

앱이 중단되어도 정적 안내와 API JSON 503을 제공하는 공통 도구를 포함합니다. 계획된 점검 전환과 열린 화면의 입력 보존 도우미는 [배포 안내](docs/maintenance.md)를 따릅니다.
