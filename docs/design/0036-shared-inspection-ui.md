# 선택 표시와 상세 설명을 다른 게임에 재사용하기

2026-11-28. 체스에서 확인한 선택 식별·설명 계층·비실행 미리보기의 개선을 보드, 전략, RPG 인물/아이템 설명에 재사용한다. 기존 GFGameInfoCard의 짧은 소개 API는 유지한다.

## 추가 인터페이스

- `GFDetailSection.configure(title, body, tone="info", collapsible=false, expanded=false)`: 제목/본문을 구분하는 패널. info/success/warning/danger/neutral 톤과 선택적 펼침을 제공한다. configure는 트리 추가 전후 모두 가능하며 `content`에 게임 소유 버튼 등을 추가한다. 접기/펼치기는 콘텐츠 표시만 바꾸고 게임 명령을 실행하지 않는다. 색 외에 제목과 펼침 문구를 항상 표시한다.
- `GFSelectionOverlay.present(polygon, anchor, caption)` / `clear()`: Control 로컬 화면 좌표의 외곽선과 이름표를 표시한다. 밝고 어두운 배경을 위한 이중 선을 사용하고 이름표를 화면 안에 제한한다. 입력을 가로채지 않는다. 2D 위치 계산·3D Camera3D 투영·가림/화면 밖 판정·선택한 대상의 생명주기는 게임 소유다. 카메라/레이아웃 변경 시 다시 present한다.

실제 선택과 관찰, 미리보기와 실행, 합법 행동과 추천의 근거는 게임 연결부에서 구분한다. 체스 규칙·Stockfish·인물 배정·보드 카메라를 공통에 넣지 않는다. 현재 체스는 릴리스 SDK에 고정된 소비자이므로 설치본을 수정하거나 lock을 우회하지 않는다. 새 API는 다음 SDK 소비용이며 기존 체스의 지역 구현을 제거했다고 표시하지 않는다.

## 검증과 참조

Godot Control/PanelContainer/Label/Button을 조합한다. 공식 [Control 문서](https://docs.godotengine.org/en/stable/classes/class_control.html)의 mouse_filter와 컨테이너 배치를 확인했다. [Game Accessibility Guidelines](https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-fixed-colour-alone/)를 참고해 색 외에 제목·테두리·이름을 사용한다. 확인일 2026-11-28.

작은 샘플에서 390/1200 폭·긴 제목·색 대비·접기/펼치기·오버레이 아래 실제 클릭 전달을 검사한 뒤 패키지와 생성된 독립 프로젝트에서 로드한다. 자동 검사·네이티브 렌더·브라우저·휴대폰 확인은 구분한다. 두 컴포넌트는 UI만 제공하며 모든 장르의 학습/추천 엔진을 제공하지 않는다.
