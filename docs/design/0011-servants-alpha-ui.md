# 여섯 하인 알파 플레이 화면

개발자가 조작/서버 상태를 확인하는 한 화면을 일반 플레이어가 한 판 시작하고 다시 할 수 있는 단계별 화면으로 바꾼다. 게임 규칙·친구 방·터치 입력을 다시 구현하지 않고 기존 GFServantsWorkbench/GFGameSession/GFServantsRooms를 연결한다. 공개 서비스 운영·계정·매칭 추가는 이번 범위가 아니다.

## 화면과 동작

시작(연습/친구 경기/게임 방법/설정) → 캐릭터 카드 선택 → 연습 시작 또는 친구 방 만들기/코드 참가 → 두 자리 준비 → 카운트다운/경주 → 결과/기록 → 다시 경기/캐릭터 변경/처음으로. 친구 방 생성/참가와 결과를 닫는 동작은 경로별로 구분한다. 서버의 left ACK 전에는 방 상태를 지우지 않는다. 오류·재접속은 현재 단계에서 가능한 복구 동작을 제공한다.

경기 화면에는 간결한 상단 상태, 트랙, 왼쪽 스틱/오른쪽 A/B, 메뉴 버튼만 둔다. 채팅은 방/경기 메뉴에서 열고 입력 중 이동을 차단한다. 준비 화면에 선택 캐릭터·양쪽 준비/접속·공유할 코드와 주요 버튼을 표시한다. 카운트다운 중 편집/이전 화면 조작이 되지 않게 한다. 결과는 순위·승패·경기 시간·내 진행률을 표시하고 재대전을 한 동작으로 연결한다.

## 재사용 경계

공통 UI 스타일(색·간격·터치 크기·버튼 상태·카드/패널)을 애드온에 둔다. 화면 전환은 공통 screen deck이 한 번에 하나만 표시한다. 캐릭터/계절/아이템/방 규칙은 경주가 소유한다. 카드 외형은 기존 캐릭터 텍스처를 AtlasTexture로 잘라 재사용한다. PNG 또는 CSS로 게임 UI 전체를 그려 넣지 않는다.

mobile-foundation은 사용자 지정 참조다. 현재 알려진 과거 경로/이 Mac의 작업 폴더에서 원본을 찾지 못해 경로를 문의했다. 지식 DB도 연결 실패로 현재 원문을 읽지 못했다. 원본을 읽기 전에는 mobile-foundation 적용 완료라고 쓰지 않는다. 기존 react-foundation의 토큰 파일과 Godot 공통 UI를 확인했다. 참조가 도착하면 실제 규칙에 맞춰 반영한다.

공개 참조(2026-11-26): Apple HIG Game controls https://developer.apple.com/design/human-interface-guidelines/game-controls.md 의 큰 터치 타깃·행동 심볼·주요/보조 조작 분리, Game Accessibility Guidelines Basic https://gameaccessibilityguidelines.com/basic/ 의 짧은 시작 경로·대비·명확한 입력, Nintendo 기초 안내 https://www.nintendo.com/jp/ichikara/aabpa/index_en.html 의 카운트다운/아이템 설명. 특정 게임의 원본 자산은 가져오지 않는다.

## 검증

실제 포인터로 시작→캐릭터→연습→정지→결과/다시 경기, 친구 방 상태에 따른 준비/재접속/퇴장 UI, 작은 논리 뷰포트의 주요 카드/버튼 잘림을 검사한다. 두 실제 클라이언트 검사는 기존 프로토콜과 별도이며 브라우저 실화면 검증으로 확대한 주장을 하지 않는다. 필수 전체 회귀/SDK 패키지/새 독립 소비 프로젝트 실행을 수행한다.

## 확인한 mobile-foundation 원본

사용자가 지정한 https://gittea.cloud-handson.com/joungmin/mobile-foundation 의 0de1baa3a16bbac418a7a061b4ab3deb3ac4177e를 build/references에 받아 README·tokens.css·components.css·frame_detail/frame_app·checklist·MIT 고지를 읽었다. 위의 원본 미확보는 조사 초기 기록이다. 애드온에 출처/리비전과 사용하는 토큰 일부·MIT 고지를 포함한다. Godot 어댑터는 같은 터치 크기48·간격8·본문16·모서리4/6·상단56·콘텐츠폭840과 드릴다운/하단동작 구조를 사용하며 게임 브랜드 주색만 변경한다. CSS/Jinja 실행을 Godot 지원으로 주장하지 않는다.

사용자 시각 검토에서 표지 그림의 crop과 얇은 폰트가 거부됐다. 표지는 KEEP_ASPECT_CENTERED로 전체 이미지를 표시하고, 기존 Foundation 화면이 쓰던 Noto Sans KR FontVariation을 재사용해 본문500·버튼600·제목650을 명시한다. 글꼴 원본의 가변 기본값100을 UI 기본 굵기로 사용하지 않는다.

실제 방 생성에서 코드는 숫자 전용이 아니라 기존 서버의 8자리 16진수(0–9,A–F)임을 확인했다. 참가 입력은 영문/숫자를 허용하고 대문자로 정규화한다. 오프라인 메뉴에는 친구 채팅을 표시하지 않는다.
