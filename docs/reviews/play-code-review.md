# 플레이·대화창 수정 독립 코드 리뷰

2026-11-26의 미커밋 diff와 신규 GFStudioWorld/GFDialoguePanel을 직접 읽었다. 제품 코드 변경·테스트 실행·브라우저 사용 없음. QA agent의 브라우저 검증과 분리한 정적 검토이다.

**이번 변경에서 구체적 반례로 확정할 P1/P2는 발견하지 못했다.** 아래는 확인한 경계와 정적 검토의 한계이며, 전체 제품 완료나 시각 품질 합격 판정은 아니다.

## 정지·대화 입력·닫기

- `creation/studio_runtime.gd:240`–`:250`은 정지 시 월드 SubViewport만 비활성화하고 대화 패널을 숨기며 재개 UI를 노출한다. 부모 UI/입력 노드를 함께 멈추지 않으므로 재개 경로가 남아 있다.
- `_choose(:257)`, `_close_dialogue(:262)`, `_unhandled_key_input(:268)`은 모두 flow.blocked를 확인한다. 정지 중 E는 입력 라우터에서 `_interact`로 전달하지 않는다(`:119`–`:121`). 따라서 숨겨진 대화의 숫자키/선택/닫기 입력이 정지 상태의 진행을 바꾸는 직접 경로는 보이지 않는다.
- Esc는 GFGameInput에서 계속 `_pause`로 전달되고(`:119`–`:121`) PLAYING↔PAUSED만 전환한다(`:277`–`:279`). 대화 중 일시정지 후 재개해 기존 dialogue_id를 다시 표시할 수 있다.
- 닫기는 dialogue_id만 비우고 상태 신호를 보낸다(`:262`–`:266`). ‘편지 받기’ 선택 전에 닫아도 has_letter를 설정하지 않는다. 이미 complete를 설정한 뒤 닫으면 `_refresh`가 모듈 tick을 거쳐 보상과 종료를 반영하며, 기존 RPG tick의 quest_rewarded 가드 때문에 보상을 반복 지급하는 경로는 보이지 않는다.

## 레이아웃·표시

GFDialoguePanel은 하단 여백·최대 폭·내용 높이와 스크롤을 사용한다. content.minimum_size_changed→deferred _fit 연결(`presentation/dialogue_panel.gd:59`)과 show_line 후 deferred fit(`:99`)이 있고, 프레임마다 show_line을 호출하는 루프는 없다. `_fit(:101)` 자체는 레이아웃 값을 갱신하지만 이 소스만으로 무한 재배치를 확정할 근거는 없다. 실제 프레임 안정성·긴 대사 wrapping·낮은 화면 높이의 조작부 가림은 독립 브라우저 QA가 확인해야 한다.

GFStudioWorld는 기존 GFWorld의 이동·충돌·근접 판정과 GFActor를 재사용한다. 적용 이미지는 idle/run/hit에 동일 프레임을 넣는 정적 외형으로 연결한다(`creation/studio_world.gd:34`–`:48`). 생성 보행 애니메이션을 새로 제공하는 구현은 아니다. 적용 배경 아래 기존 장애물/포털 논리는 유지하며, UI 설명도 그림과 충돌 맵을 구분한다.

## 내보낸 런타임·공통 코드 회귀

- 새 GFStudioRuntime은 서버 프로젝트 로드와 로컬 manifest 로드가 모두 configure로 합류한다(`:175`–`:216`). 로컬 PNG는 ResourceLoader 및 원시 PNG 바이트 fallback을 사용하므로 소스 프로젝트 import 상태에만 의존하는 경로를 피했다.
- 기존 ProjectExport의 main.gd가 `extends GFStudioRuntime`와 load_manifest_file을 사용하므로 같은 실행기를 소비한다. 새 world/panel은 애드온 내부 파일이며 외부 UI 프레임워크나 서버 키에 의존하지 않는다. 실제 배포 ZIP에 신규 파일이 포함됐는지와 독립 consumer 실행은 별도 packaging/QA 결과로 판단해야 한다.
- GFWorld의 기존 actor 생성 로직은 `_make_actor`로 이동했으며 정의·skin fallback·art_theme 설정을 유지한다(`world.gd:69`–`:74`). Studio만 override한다. caption_visible은 기본 true라 기존 소비자의 이름 표시 기본값도 유지한다.
- Studio 런타임의 저장은 기존 GFSession을 사용하여 플레이어 위치·대화·플래그·모듈 상태를 보관한다. content fingerprint가 달라진 과거 저장의 거절은 기존 계약이며, 이번 내용 변경 이전 저장을 그대로 복원하는 migration은 추가되지 않았다.

## 3D 자동 시작의 범위

`three_d/workbench.gd:6`의 auto_start 기본값은 false이다. 웹 런처는 project query가 비어 있지 않은 Studio kit 진입에서만 이를 true로 설정한다(`examples/kit_launcher.gd:55`–`:61`). READY 초기 UI 구성 후 `_start`하고, 재시작도 새 경기장 생성·flow.prepare 후 auto_start 조건에서 `_start`한다. 따라서 기본 독립 3D 예제를 전부 자동 시작으로 바꾸는 변경은 아니다.

이번 소스 검토로 입력·닫기·복원·내보내기 수명주기의 명백한 P1/P2를 추가하지 않았다. 실제 웹에서 시작 직후 보이는 게임, 클릭/키 입력 소유권, 긴 대화의 스크롤, 정지·재개, 퀘스트 종료 및 새 export의 실기동은 QA가 관찰한 결과를 따로 제시해야 한다.
