# 기존 Foundation으로 독립 게임 만들기

Game Foundation은 Godot 개발자가 실행·입력·화면·콘텐츠·규칙을 재사용하는 출발점입니다. 이 안내는 새 게임의 addon에도 포함됩니다. 가까운 템플릿을 고르고 게임 소유의 content/와 스크립트를 수정하세요. 현재 개발자용 알파이며 새 능력과 미구현 장르 규칙에는 프로그래밍이 필요합니다.

## 1. 출발점 선택

|템플릿|실제 제공 범위|먼저 바꿀 내용|별도 구현할 내용|
|---|---|---|---|
|arcade|2D 수집·점수·시간 예제|content/game.json 규칙·대상·맵|다른 아케이드 규칙|
|action|2D 훈련장·피해·적 이동|규칙·적·배치|플랫폼 점프/등반/격투|
|simulation|2D 정원·비용·성장·수확|경제 수치·성장 시간·목표|도시/국가 경영|
|forest / orbit|2D 퀘스트·대화·조건·결과|인물·장소·이야기 ID|전술 RPG 전투|
|sports|2D 골 연습|득점·시간·킥 규칙|농구·팀·공 소유·패스|
|sports3d|3D 골 연습·Godot 물리|content/game.json과 게임 소유 장면|팀 스포츠·온라인 물리 예측|
|gomoku|같은 기기2인 자유룰 오목|options.size / win_length|금수·AI·독립 배포 서버|
|adventure2d / adventure3d|2D/3D 소재와 같은 이야기 논리 미리보기|content/의 인물/세계 JSON·tres·tscn·story.json|자연어 완성·자유 이동3D 캠페인|
|servants|2D 인물 능력·계절·아이템 달리기|인물·효과·계절·자원·규칙|자동차 물리·도시 트랙|

11개 템플릿을11개 완성 장르로 계산하지 않습니다. RTS·국가 경영·격자 전술 전투·체스·홀덤·완성형 농구 규칙은 없습니다. 제목이나 genre만 바꾸어 새 장르를 지원한다고 표시하지 않습니다.

## 2. 독립 실행과 수정 경계

Foundation 0.8.0부터 여섯 하인은 공통 애드온 밖의 `games/six_servants`에서 소유합니다. `servants` 생성 옵션은 이 별도 게임의 소스와 콘텐츠를 함께 배치하며, 다른 템플릿에는 복사하지 않습니다. 새 게임의 Foundation은 ZIP에서 설치하고 버전·아카이브 SHA-256·각 파일 해시를 `foundation.lock.json`으로 고정합니다. 원본 폴더를 직접 참조하는 심볼릭 링크가 아닙니다.

검토한 ZIP은 원본 생성기의 `--foundation-archive`와 `--foundation-sha256`으로 지정합니다. 기존 게임에서 공통 버전만 갱신하려면 설치한 도구를 사용합니다.

```sh
python3 addons/game_foundation/install_dependency.py --archive /path/to/reviewed.zip --sha256 "$FOUNDATION_SHA256" --version 0.8.0-alpha.1 --project . --update
```

FOUNDATION_SHA256에는 신뢰하는 배포 경로로 확인한 해시를 넣습니다. 변경된 공통 파일이 있으면 갱신을 거부하며, 게임 소유 콘텐츠는 덮어쓰지 않습니다. 버전을 올릴 때는 게임의 동작 호환성을 별도로 확인합니다.

Python3.10+와 Godot4.7.2가 필요합니다. SDK와 생성한 단일 기기 예제에는 Studio·Java·React·생성 서비스 계정이 필요하지 않습니다. 생성 프로젝트 디렉터리에서 실행하세요.

```sh
python3 addons/game_foundation/verify_dependency.py
# GODOT_BIN은 설치한 Godot 실행 파일의 전체 경로입니다.
"$GODOT_BIN" --headless --editor --path . --import --quit
"$GODOT_BIN" --headless --path . --quit-after 90
"$GODOT_BIN" --path .
```

Windows PowerShell에서는 실행 파일 호출을 `& $env:GODOT_BIN --path .` 형식으로 바꾸세요. 그래픽 실행 후 시작→실제 조작→종료→재시도를 직접 확인합니다. import/90프레임은 자원과 시작 검사이며 입력·시각 품질·게임성·온라인 확인이 아닙니다.

- content/·main.gd·자체 장면/스크립트는 게임 소유이며 편집할 수 있습니다.
- addons/game_foundation/은 잠근 의존성입니다. 공통 결함은 원본 Foundation에서 수정하고 명시적으로 재설치해 검사합니다. lock을 재작성해 변경을 숨기지 않습니다. 검사는 addon 파일 변경·누락·추가를 감지하고 엔진 import 메타데이터는 제외합니다.
- 기존2D 모듈은 GFSession, 새 규칙 키트는 GFGameKit/GFGameSession의 dispatch·advance·view·snapshot·restore를 씁니다. 두 API가 통합됐다고 가정하지 말고 대응 README를 읽으세요. restore 지원 여부도 키트마다 다릅니다.
- 필요한 구성만 연결할 수 있지만 현재 생성기는 전체 addon을 복사합니다. 모듈별 최소 패키징은 제공하지 않습니다.

## 3. 새 기능 전에 읽을 것

CREATION_GUIDE.md·QUALITY_GATES.md·GAME_UI_GUIDE.md를 읽고 REFERENCE_TEMPLATE.md에 참조·사용자 조작·작은 샘플·완료 조건을 적습니다. 이어 선택한 기능의 kits/README.md·characters/README.md·creation/README.md·three_d/README.md를 읽습니다. 모두 addon 안에 있으므로 개인 지식 DB에 접속하지 않아도 개발 규칙을 적용할 수 있습니다.

|적용할 게임|먼저 재사용할 구성|게임에서 정할 내용|
|---|---|---|
|전체|GFPlayFlow·입력 profile·설정/저장·화면/글꼴/피드백|시작 조건·승패/완료·점수 의미·선택 내용|
|액션·모험·스포츠·경주|Godot CharacterBody/RigidBody·SpriteFrames·캐릭터 profile/효과 합성|능력 처리·접촉 시점·자원 전제·균형|
|정원·경영 예제|시간 진행·저장 경계|비용·성장·정지/오프라인 진행 정책·목표|
|보드·턴제·향후 카드|GFGameKit/GFGameSession·합법 명령·시야 경계|차례·합법 행동·종료 이유·숨긴 패 규칙|
|온라인이 필요한 게임|GFRoomService·서버 view/명령 검사|인증/매칭/배포·장르별 동기화·복구 검사|

보드에 캐릭터 선택을, 시뮬레이션에 랩 표시를 강제하지 않습니다. 공 그림 변경만으로 새 스포츠 규칙이 생기지 않습니다. 싱글플레이에는 채팅/서버가 필수가 아닙니다.2D/3D는 상태 의미를 공유할 수 있지만 물리 좌표와 동작 자산은 각각 연결해야 합니다.

## 4. 실패를 다음 프로젝트의 검사로 연결

|실패 사례|장르 공통 기준/구성|원본 실행 검사|
|---|---|---|
|그림 늘어남·인물 잘림·얇은 글꼴|비율/발 기준점 유지, GFMobileTheme·GFTrackLayout2D·캐릭터 렌더러|run_servants_ui.gd·run_touch_controls.gd. 다른 화풍은 새 시각 검사 필요|
|Space/문자키와 메뉴·입력창 충돌|GFControls profile·GFGameInput, 입력창 소유권 분리|run_play_paths.gd·run_servants_ui.gd|
|메뉴 드래그 불가·터치 고착|GFScreenDeck의 Godot 스크롤 전달, GFTouchGamepad 손가락 소유권/취소|run_screen_scroll.gd·run_touch_controls.gd|
|3D 진입 후 미시작·정지 중 조작|READY/PLAYING/PAUSED/FINISHED 구분, 실제 키/포인터 확인|run_play_paths.gd·run_3d.gd|
|외형만 변경·원인 없는 팽창|profile과 키트 분리, 소비/획득/효과의 인과·판정·표시 연결|run_servants.gd. 다른 키트는 자체 행동 검사 필요|
|동시 도착 오판·즉시 결과·중복 결과|권위 판정1회, 장르에 맞는 종료 피드백과 다음 행동. 경주 공식을 공통 승패로 강제하지 않음|run_servants.gd·run_servants_ui.gd·run_kits.gd|
|복구 후 결과 유실·상대 정보 노출·퇴장 잔류|서버 view·round/revision·left ACK, GFRoomService|run_rooms.gd·check-room-protocol.mjs·check-race-protocol.mjs|
|원본만 실행되고 새 게임 실패|의존성 고정·배포 지침/고지·임시 폴더 독립 import/실행|test_tools.py·test_dependency_quality.py·check-consumers.py|

검사 파일은 원본 저장소 tests/ 또는 scripts/에 있으며 독립 게임에 포함하지 않습니다. 표는 이미 다룬 결함의 연결이고 모든 템플릿이 모든 기능을 가진다는 뜻이 아닙니다. 새 시각/조작은 자기 게임 크기에서 검증하고 headless를 브라우저·실기기·미술 평가로 대체하지 않습니다.

## 5. 자산과 사용 조건

음악은 **Suno 또는 ElevenLabs Music에서 자연어로 생성하고 파일로 가져와 사용할 수 있습니다.** 장르별 프롬프트·요금제별 권한 확인·다운로드·게임 연결·실제 재생 검사는 [음악 제작 안내](MUSIC_GUIDE.md)를 따릅니다. 자동 생성 API 연동은 현재 제공하지 않습니다.

Foundation 자체 코드·직접 작성 문서는 LICENSE.txt의 MIT입니다. 외부 글꼴·LPC/CC0/기타 그림·생성 소재는 THIRD_PARTY_NOTICES.md와 개별 고지를 따릅니다. MIT가 외부 자산을 다시 허가하지 않습니다.

생성 프로젝트는 사용자 제공 ElevenLabs 예제 음악을 기본 복사하지 않습니다. 본인의 사용 권리를 확인한 경우에만 생성 시 --include-example-audio(servants 전용)를 선택하세요. 이 옵션이 권리를 부여하지는 않습니다. 직접 사용 가능한 음악을 content/에 놓고 경주의 music.stream을 res://content/...로 연결할 수도 있습니다. 미설정이면 배경음악 없음으로 표시하며 효과음은 별도로 사용할 수 있습니다. API 키는 콘텐츠나 배포물에 넣지 않습니다.

## 6. 다른 장르에서 참고할 것

아래는 공식 자료/원본 코드 참조이며 현재 웹 흐름을 모두 직접 조작한 기록이 아닙니다. 라이브러리 통합이나 원본 자산 복제 허가로 계산하지 않습니다. 더 자세한 근거와 미검증 범위는 원본 저장소 docs/references/web-game-flows.md·docs/design/0007-multi-genre-foundation.md를 읽으세요.

- 아케이드/퍼즐: [2048 원작자 프로젝트](https://github.com/gabrielecirulli/2048). 입력·상태/점수·저장·재시작의 책임 분리. 현재2048 키트는 없습니다.
- 액션: [Godot Platformer demo](https://github.com/godotengine/godot-demo-projects/tree/master/2d/platformer)·[InputEvent](https://docs.godotengine.org/en/stable/tutorials/inputs/inputevent.html). 엔진 이동/입력 경계. 훈련장 예제를 해당 플랫폼 액션으로 보지 않습니다.
- 스포츠: [Google Basketball2012](https://doodles.google/doodle/basketball-2012/)·[Basket Bros](https://basketbros.io/). 운동 목표와 전용 조작. 골 연습이 농구 규칙을 제공하지 않습니다.
- 턴제/보드: [Lichess source](https://lichess.org/source). 규칙·보드 표현·엔진·저장의 책임 구분. 현재 키트는 자유룰 오목입니다.
- RTS: [OpenRA Traits](https://docs.openra.net/en/release/traits/). 능력/선행 의존성의 자료 참조. RTS 키트는 미구현입니다.
- 전술 이야기: [Wesnoth WML](https://wiki.wesnoth.org/ReferenceWML). 시나리오·유닛·이벤트 분리. 격자 전술 전투는 미구현입니다.
- 국가 경영: [Freeciv](https://freeciv.org/). 국가·도시·경제의 구분. 정원 예제를 국가 경영으로 계산하지 않습니다.
- 경주: [Kart Bros](https://kartbros.io/). 레이싱 흐름의 참조이며 servants는 달리기 예제입니다.
