# 여섯 하인 — Foundation을 참조하는 게임

이 디렉터리는 공통 SDK가 아니라 한 게임의 소스입니다. 인물별 능력·계절·아이템·화면·원화·이야기는 이곳에서 소유하고, 입력·캐릭터 효과·UI·저장·방·통신은 Foundation 패키지를 참조합니다. 요구 버전은 foundation.json, 실제 설치 패키지와 파일 해시는 생성 프로젝트의 foundation.lock.json에 있습니다.

저장소 루트에서 독립 프로젝트를 생성합니다.

```sh
python3 scripts/new-game.py --template servants --id my-race --title '나의 경주' --output build/my-race
python3 build/my-race/addons/game_foundation/verify_dependency.py build/my-race
```

Godot에서 build/my-race/project.godot을 열어 실행합니다. 새 게임에서 content/game.json·content/story.json과 games/six_servants/의 코드·그림을 수정할 수 있습니다. addons/game_foundation은 직접 수정하지 않고 검토한 패키지로 명시적으로 갱신합니다. 원본 체크아웃에서의 모음 실행과 독립 게임 실행을 구분합니다.

foundation.json의 release에는 권장 패키지 URL과 SHA-256을 기록합니다. 기본 생성은 현재 SDK 소스를 패키징하는 개발 경로이며, 배포한 버전을 재현할 때는 해당 ZIP과 고정 해시를 명시합니다.

별도로 받은 패키지를 참조할 때 생성기에 --foundation-archive와 --foundation-sha256을 함께 전달합니다. 갱신은 설치된 addons/game_foundation/install_dependency.py의 --archive·--sha256·--version·--project·--update로 수행합니다. 기존 공통 파일을 직접 수정했다면 갱신을 거부합니다.

독립 프로젝트에서 온라인 서버는 설치한 Godot으로 실행합니다.

```sh
"$GODOT_BIN" --headless --path build/my-race --script res://games/six_servants/server.gd
```

서버는 독립 프로젝트의 content/game.json을 읽습니다. 기본은127.0.0.1:8891이며 WebSocket 프록시/공개 배포는 별도입니다. 방·캐릭터·플레이어 수 정책은 이 게임의 규칙입니다. 음악은 기본 제외하며 사용 조건을 확인한 경우에만 --include-example-audio를 사용합니다. 그림·음악 고지는 THIRD_PARTY_NOTICES.md와 audio/NOTICE.md를 따릅니다.

## 플레이 화면

시작 → 캐릭터 카드 선택 → 연습 시작 또는 친구 방 생성/참가 → 준비 → 경주 → 결과/다시 경기로 이어진다. 경기 메뉴에서 정지/복귀·게임 방법·효과음을 고른다. 온라인의 경기 메뉴는 서버 시간을 멈추지 않으며, 메뉴를 보는 동안 이동 입력은 중립이다. 친구 채팅은 온라인 대기실/경기 메뉴에 표시한다.

현재 방 코드는 고정 `oci`이며 두 자리만 지원한다. 대소문자와 앞뒤 공백은 정규화한다. 원래 런처의 게임 선택 버튼은 이 경주 직접 링크에서 표시하지 않는다.

## 실행

원본 저장소에서 `bash scripts/studio.sh run`으로 경주 서버 8891과 Studio proxy를 함께 실행합니다. 다른 서비스가 켜져 있으면 중복 실행하지 않습니다. 웹은 `http://127.0.0.1:8878/game/?kit=servants`입니다. 연습은 같은 규칙의 AI 상대이며 온라인은 두 사람이 방 코드로 참가해 각각 준비합니다. 방은 메모리 손님 방이며 서버 재시작 시 사라집니다.

독립 연습 게임 생성:

```sh
python3 scripts/new-game.py --template servants --id my-race --title '나의 경주' --output build/my-race
```

이 프로젝트는 content/game.json을 읽습니다. 새 능력 종류는 키트 처리기를 추가하고 수치·반응·외형은 프로필로 설정합니다. 독립 생성물의 온라인에는 일치하는 콘텐츠의 방 서버와 WebSocket proxy를 별도로 연결해야 합니다.

## 공통 계약과 한계

저장하는 하인의 능력은 트랙의 파란 물 자동 섭취→배 팽창→A/J로 뒤로 분사해 가속→물웅덩이 설치다. 물 없이 능력으로 저장할 수 없다. 섭취 후 대기는 resources.water.intake_seconds, 분사 시간은 ability.duration, 분사 후 대기는 ability.cooldown이다. 가속 배율은 states.active에서 정한다. 분사 중에는 방향 입력을 놓아도 잠시 앞으로 나가며 판정은 서버/연습에서 같은 코드를 쓴다. 변경한 캐릭터 수치는 scripts/audit-race-balance.gd의 동일 입력 비교로 확인한다. 이 비교는 실제 대인 승률 검사가 아니다.

첫 화면의 이야기·인물에서 출발부터 결말까지12장의 전체 이야기, 여섯 동료의 원작 능력과 경주 각색을 확인한다. story.json의 chapters(title/body)·외형 설명·원작 역할·게임 능력을 교체할 수 있다. 현재4명은 게임 그림으로, 나머지2명은 능력 심볼과 경주 미등장 설명으로 소개한다. 원작은 협력 이야기이며 경주는 별도 각색이다.

GFServantsKit은 GFGameKit 다섯 연산/GFGameSession을 사용합니다. view(viewer)는 비공개 상대 아이템과 함정 위치를 서버에서 제거합니다. snapshot은 권위 내부 상태이며 클라이언트로 보내지 않습니다. 현재 저장 restore는 명시적 미지원 오류로 거부하며 재접속은 서버의 진행 중 상태로 돌아갑니다.

GFServantsRooms는 기존 GFRoomService의 자리·준비·토큰·채팅·퇴장을 재사용합니다. 입력은 자리/round/단조 증가 seq로 판정하고 시간은 서버만 진행합니다. 두 사람이 연결돼 있지 않으면 시계/이동을 정지합니다. 소켓 OPEN이 최신 상태 도착을 보장하지 않아 웹 포커스 복귀·긴 처리 공백 뒤 큐를 비우고 sync를 요청합니다.

그림은 내장 이미지 생성 도구로 제작한 프로젝트 시안에서 파생했습니다. art/provenance.json과 upward-provenance.json에 생성 방법·프롬프트·수정 범위를 기록했습니다. 걷기/달리기는 4포즈이며 회전·점프·정교한 피격 동작 전체를 갖춘 캐릭터가 아닙니다. 공개 매칭·계정·운영 랭킹·실제 모바일·외부망 운영은 포함하지 않습니다.

## 소리

사용자 제공75초 ElevenLabs BGM을 첫 버튼 조작 뒤 반복 재생합니다. 설정에서 배경음악과 효과음의 음소거·음량을 따로 조절하며 공유 설정 저장소에 저장합니다. effects 기본0.8, 음악 기본0.3입니다. 음악 원본 이용권은 games/six_servants/audio/NOTICE.md를 확인하세요. servants 생성은 기본적으로 음원을 제외하며 권리를 확인한 경우에만 --include-example-audio를 명시합니다.

## 상자 감별과 이동 배경

귀 밝은 하인은 traits.sense.pickups와 range에 따라 상자의 소리를 듣고 강화(초록 +)/방해(붉은 −)를 구별합니다. 서버가 미리 정한 내용과 실제 획득 내용은 같으며, 감지 범위 밖이나 다른 인물에게는 분류를 공개하지 않습니다. 현재 방해 아이템은 상대용 함정이며 수집한 사람에게 바로 걸리는 저주가 아닙니다. 슬롯이 차면 상자를 소비하지 않고 사용 안내를 표시합니다.

계절의 scenery_region은 원화 atlas의 정규화 영역입니다. GFScrollingScenery2D가 원화 비율을 유지하고 이동 거리에 맞춰 반복 경계를 혼합합니다. 시계만으로 배경을 움직이지 않습니다. 연습 상대도 플레이어의 거리와 관계없이 전진하며, 명시적 메뉴 일시정지는 연습 전체를 멈춥니다.
