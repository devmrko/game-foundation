# 여섯 하인 Unity UI 리뷰와 보완 순서

화면 왜곡과 잘못된 상태 표시가 남아 있어 **현재 UI는 릴리스 인수 불합격**이다. 외부 지침을 대조한 검토이며 자체 100점표를 만들거나 코어 검사 통과 수로 UI 점수를 주지 않는다. 2026-11-30 Windows Unity 6000.6.11f1의 미커밋 실험 작업본을 검토했다. 공개 Godot 배포본의 판정과 혼동하지 않는다.

[공통 검토 기준·출처](../references/casual-game-quality.md#2026-11-30-적용-외부-원문으로-판정하는-ui-리뷰), [상태·기대 결과·의존성을 포함한 목록 JSON](six-servants-unity-ui-backlog.json).

## 판정 범위

총 18건: 확정 결함 13건, 개선 필요 3건, 미검증 2건. 소스 위반·계산·실제 화면 관찰을 구분한다. 이전 턴의 첫 화면에서 스트레치를 관찰했지만 캐릭터 선택/도움말/경기/결과 전체를 실제 브라우저에서 이번에 클릭해 검증한 것은 아니다. 독립 브라우저 access host가 unavailable여서 새로운 브라우저 검사는 수행하지 못했다. 따라서 미검증을 정상으로 표시하지 않는다.

## 우선순위 목록

| ID | 순서 | 판정 | 현재 문제 | 기준 |
|---|---|---|---|---|
| UI-01 | P0 | 확정 결함 | 글자·버튼을 가로/세로로 다르게 늘림 | U1, U2 |
| UI-02 | P0 | 확정 결함 | 캐릭터 카드 안에서도 원본 비율을 다시 바꿈 | U2 |
| UI-03 | P0 | 확정 결함 | 세로 화면용 구성이 없음 | U2, A1, A2 |
| UI-04 | P0 | 확정 결함 | 시간·쿨다운 숫자 형식 오류 | F1, N1 |
| UI-05 | P0 | 확정 결함 | 제한시간 종료도 완주·동시 통과로 표시 | X112, N1 |
| UI-06 | P1 | 확정 결함 | 도움말과 실제 키가 불일치 | X112, N1 |
| UI-07 | P1 | 확정 결함 | 경기 중 설정 변경이 예고 없이 새 경기를 시작 | X112, N1 |
| UI-08 | P1 | 개선 필요 | 홈·인물·플레이 화면의 정보 계층이 약함 | N1, D1, X112 |
| UI-09 | P1 | 확정 결함 | 메뉴·터치 조작의 누름/포커스 표시 부족 | A1, X112 |
| UI-10 | P1 | 확정 결함 | 사용 불가 표시와 입력 요청이 분리됨 | X112, N1 |
| UI-11 | P1 | 확정 결함 | 상자 극성과 함정 종류의 시각 구분 부족 | G1, A1 |
| UI-12 | P1 | 미검증 | 최종 화면의 글자 크기·대비 미측정 | X101, X102 |
| UI-13 | P1 | 확정 결함 | 안전 영역·손가락 크기를 반영하지 않은 조작 배치 | A1, G1 |
| UI-14 | P2 | 확정 결함 | 이야기 요구와 현재 고정 요약 화면의 차이 | X101, G1, D1 |
| UI-15 | P1 | 개선 필요 | 초보자를 위한 실제 조작 학습이 없음 | A2, G1 |
| UI-16 | P2 | 개선 필요 | 오디오·모션 설정이 단일 토글에 머묾 | G1, A2 |
| UI-17 | P0 | 미검증 | 실제 한 판·재도전이 UI에서 검증되지 않음 | X112, G1 |
| UI-18 | P1 | 확정 결함 | 웹 템플릿이 메뉴까지 확대·기본 제스처를 전역 차단 | X101, A2, G1 |

## 결함별 증거와 완료 조건

### UI-01 · 글자·버튼을 가로/세로로 다르게 늘림

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:121`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:65`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TouchControlsHud2D.cs:83`
- 현재 증거: Screen.width/1280와 Screen.height/720을 별도 배율로 적용. 이전 Chrome 첫 화면에서도 세로로 늘어난 글자·캐릭터를 관찰했다.
- 완료 조건: 공통 uGUI 화면 셸과 Canvas Scaler/앵커/레이아웃 적용. 전체 메뉴·HUD·조작부에서 비균등 배율을 제거하고 검증 크기별 실제 렌더와 클릭 위치를 확인한다.
- 선행 항목: 없음

### UI-02 · 캐릭터 카드 안에서도 원본 비율을 다시 바꿈

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:338`
- 현재 증거: 543×724 셀을 타이틀의 144×168 이미지 사각형에 바로 채운다. 바깥 UI 배율을 고쳐도 약 14%의 가로 비율 오차가 남는 별도 결함이다.
- 완료 조건: 프레임 UV와 원본 셀 비율을 유지하는 네이티브 Image preserveAspect/AspectRatioFitter 적용. 빈 여백을 허용하고 얼굴·발·실루엣이 잘리지 않는지 원본과 비교한다.
- 선행 항목: UI-01

### UI-03 · 세로 화면용 구성이 없음

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TouchControlsHud2D.cs`
- 현재 증거: 1280×720 상수와 고정 Rect가 모든 종횡비에서 그대로 사용된다. 균등 축소만 하면 작은 화면의 글자·조작부가 함께 작아지므로 비율 수정만으로 완료할 수 없다.
- 완료 조건: 세로는 읽기/선택 흐름을 한 열로, 가로는 필요한 패널을 분리하는 적응형 배치. 390×844와844×390에서 내용 잘림·가림·스크롤/입력 이탈 없이 과업을 수행한다.
- 선행 항목: UI-01, UI-02

### UI-04 · 시간·쿨다운 숫자 형식 오류

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:165`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:315`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:161`
- 현재 증거: Windows .NET에서 74.44를 0.1f로 포맷하면 741f, 6.5를 0.1로 포맷하면 71. F1은 74.4를 반환했다.
- 완료 조건: 공통 표시 함수로 F1/0.0 사용. 0·0.1·6.5·74.44·180 등의 실제 기대 문자열을 테스트하고 UI의 시간·거리·쿨다운에서 같은 규칙을 사용한다.
- 선행 항목: 없음

### UI-05 · 제한시간 종료도 완주·동시 통과로 표시

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:304`
- 현재 증거: DrawResult가 winner만 읽고 finish_reason을 사용하지 않는다. 타임아웃을 완주 시간으로, 같은 거리 타임아웃을 동시 통과로 표시할 수 있다. 실제 해당 화면을 플레이해 확인한 것은 아니다.
- 완료 조건: finish/timeout/draw/중단 사유별 제목·기록을 구분한다. 큰 거리 차에서 두 주자를 결승선에 붙이지 않고, 완주하지 않은 패자는 미완주/남은 거리로 표시한다.
- 선행 항목: UI-04

### UI-06 · 도움말과 실제 키가 불일치

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:265`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/SixServantsUnityDemo.cs`
- 현재 증거: 아이템 Space 바인딩을 제거한 뒤에도 도움말에 S, Space가 남아 있다. 이전 수정에서 안내까지 함께 고치지 못한 결함이다.
- 완료 조건: 실제 바인딩 정의로 도움말·버튼·입문 안내를 생성한다. 모든 화면의 키 안내와 실제 입력을 대조하고 프로젝트의 Space 예약 규칙을 유지한다.
- 선행 항목: 없음

### UI-07 · 경기 중 설정 변경이 예고 없이 새 경기를 시작

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:122`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:135`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/SixServantsUnityDemo.cs:104`
- 현재 증거: 캐릭터 선택과 슬롯 전환 콜백이 StartPlayWithCharacter를 호출한다. 슬롯 UI는 전환이라고만 표시하지만 진행 상황이 초기화된다.
- 완료 조건: 캐릭터·규칙 변경을 경기 전/설정 화면으로 이동한다. 진행을 버리는 동작은 결과를 명확히 알리고 복귀/취소 가능하게 한다.
- 선행 항목: 없음

### UI-08 · 홈·인물·플레이 화면의 정보 계층이 약함

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:148`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:103`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/SixServantsUnityDemo.cs:337`
- 현재 증거: 홈에서 월드 주자와 두 미리보기 카드가 중복 노출됐다. 경기 HUD에도 캐릭터 변경·슬롯 정책·재시작·소리 설정이 상시 노출된다. 정보량 판단은 사용성 리뷰이며 원문이 특정 좌표를 강제하지 않는다.
- 완료 조건: 홈은 시작과 보조 탐색, 인물 선택은 현재 인물+능력/상성/원작 상세, 플레이는 순위·진행·아이템·능력·메뉴로 구분한다. 장식 전 사용자 과업으로 동선을 비교한다.
- 선행 항목: UI-01, UI-03, UI-07

### UI-09 · 메뉴·터치 조작의 누름/포커스 표시 부족

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:397`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TouchControlsHud2D.cs:91`
- 현재 증거: 메뉴 버튼의 normal/hover/active 배경·문자 색을 같게 설정한다. 터치 조작은 GUI.Box이며 누름 상태를 Draw에 전달하지 않는다. 실제 키보드 이동 경로는 아직 미검증이다.
- 완료 조건: 네이티브 Button/Selectable로 hover·pressed·selected·disabled를 구분하고 보이는 포커스를 제공한다. 키/포인터/터치 누름과 해제·취소를 확인한다.
- 선행 항목: UI-01

### UI-10 · 사용 불가 표시와 입력 요청이 분리됨

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:159`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TouchControlsHud2D.cs:108`
- 현재 증거: skillReady와 hasItem은 스타일만 바꾸며 눌림 콜백/입력 축적은 계속 발생한다. 코어가 거절하는 것과 UI가 불가 상태를 명확히 안내하는 것은 다른 문제다.
- 완료 조건: 사용 불가 조작은 요청을 발행하지 않거나 동일 거절 사유로 설명한다. 물 없음·쿨다운·빈 슬롯·개봉 중·카운트다운·결승 상태를 각각 확인한다.
- 선행 항목: UI-06, UI-09

### UI-11 · 상자 극성과 함정 종류의 시각 구분 부족

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TrackWorldRenderer2D.cs:131`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TrackWorldRenderer2D.cs:163`
- 현재 증거: 귀 밝은 하인의 극성은 같은 링의 초록/빨강으로만 구분한다. 잠/축소 함정도 같은 스프라이트로 표시한다.
- 완료 조건: 강화/방해에 색 외의 모양·아이콘·표식을 제공한다. 획득→슬롯→사용→바닥 효과→명중/방어/만료에서 같은 아이템 의미를 유지한다.
- 선행 항목: UI-08, UI-09

### UI-12 · 최종 화면의 글자 크기·대비 미측정

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:380`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/RaceHud2D.cs:282`
- 현재 증거: 기본 fontSize 값은 있지만 최종 합성 화면의 플랫폼별 출력 크기와 대비 측정이 없다. 이전 테스트 213개가 이를 검증하지 않는다.
- 완료 조건: 비율/배치 수정 뒤 화면별 본문·보조문·버튼·비활성 문자의 실제 크기와 대비를 측정한다. 반투명 배경·밝은/어두운 계절·글자 확대에서도 내용 유실이 없어야 한다.
- 선행 항목: UI-01, UI-03, UI-08

### UI-13 · 안전 영역·손가락 크기를 반영하지 않은 조작 배치

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TouchControlsHud2D.cs:37`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TouchControlsHud2D.cs:112`
- 현재 증거: 고정 좌표의 패드/버튼과 독립 축 변환만 사용하고 Screen.safeArea 처리가 없다. 390 CSS px 폭에 대응시키면 행동 버튼 가로 폭은 약33px로 계산되지만 Apple pt와의 물리적 동등성·실기기는 따로 측정해야 한다.
- 완료 조건: 실기기 논리 크기/DPI·safe area에 맞춘 손가락 조작부. 엄지 도달·두 손가락 이동+행동·화면 끝·시스템 제스처·취소/포커스 이탈을 검증한다.
- 선행 항목: UI-01, UI-03, UI-09

### UI-14 · 이야기 요구와 현재 고정 요약 화면의 차이

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:216`
- 현재 증거: 이야기 화면은 짧은 고정 요약과 인물 설명이며 story.json의 전체 장을 읽지 않는다. 원작 인물 6명과 플레이 가능 4명의 구분은 이미 표시한다.
- 완료 조건: 사용자가 요청한 전체 재서술 콘텐츠를 챕터/인물 탐색과 읽기 속도에 맞는 ScrollRect로 제공한다. 전체 이야기 요구는 사용자 범위이며 외부 지침의 의무로 둔갑시키지 않는다.
- 선행 항목: UI-01, UI-03, UI-12

### UI-15 · 초보자를 위한 실제 조작 학습이 없음

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:250`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/SixServantsUnityDemo.cs`
- 현재 증거: 정적 도움말은 있지만 이동→상자 획득→사용을 직접 해보며 확인하는 단계가 없다.
- 완료 조건: 첫 판에서 맥락에 맞는 짧은 이동/획득/사용 안내와 성공 피드백을 제공한다. 다시 보기·건너뛰기를 지원하고 안내가 조작부를 가리지 않게 한다.
- 선행 항목: UI-06, UI-08, UI-10, UI-11

### UI-16 · 오디오·모션 설정이 단일 토글에 머묾

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/WebGameLifecycle2D.cs:109`, `experiments/unity_core/packages/com.devmrko.game-foundation/Runtime/Unity/TitleAndMenuHud2D.cs:278`
- 현재 증거: 소리 전체 토글 위주이며 음악/효과음 별도 조절·화면 흔들림 감소 설정은 없다. 실제 음량 균형은 미청취다.
- 완료 조건: 존재하는 오디오 채널별 조절/음소거와 흔들림 감소를 설정 화면에서 제공하고 저장·재실행을 확인한다. 없는 채널을 작동하는 설정처럼 표시하지 않는다.
- 선행 항목: UI-08

### UI-17 · 실제 한 판·재도전이 UI에서 검증되지 않음

- 근거 파일: `docs/reviews/unity-remote-audit-20261130.md`
- 현재 증거: 첫 화면·컴파일·코어 검사와 실제 시작→플레이→결과→재도전을 구분해야 한다. 현재 후자의 증거가 없다. 이번 독립 브라우저 연결도 access host unavailable로 실패했다.
- 완료 조건: 개선 후 고정된 산출물에서 실제 메뉴 선택·이동·획득/사용·피격·중단/복귀·승/패/타임아웃·결과·재시작을 실행한다. 두 화면 방향·실기기 항목을 별도 기록한다.
- 선행 항목: UI-01, UI-02, UI-03, UI-04, UI-05, UI-06, UI-07, UI-08, UI-09, UI-10, UI-11, UI-12, UI-13, UI-14, UI-15, UI-16, UI-18

### UI-18 · 웹 템플릿이 메뉴까지 확대·기본 제스처를 전역 차단

- 근거 파일: `experiments/unity_core/packages/com.devmrko.game-foundation/WebGLTemplates~/GameFoundation/index.html`
- 현재 증거: maximum-scale=1, user-scalable=no, html/body touch-action:none이 화면 구분 없이 적용된다. 메뉴 내부 글자 확대/긴 본문 읽기를 대체할 기능도 없다.
- 완료 조건: 플레이 캔버스의 제스처 소유와 메뉴 읽기/스크롤을 분리한다. 글자 확대 시 내용을 읽을 수 있고 터치 스크롤과 게임 조작이 서로 먹지 않도록 확인한다.
- 선행 항목: UI-01, UI-03, UI-14

## 보완 실행 순서

1. **화면 기반과 종횡비** — UI-01, UI-02, UI-03. 네이티브 uGUI 공통 셸·비율 보존 인물·가로/세로 작은 샘플. 아직 미착수.
2. **표시 내용의 진실성** — UI-04, UI-05, UI-06. 공통 수치/결과/키 표시 모델과 기대 문자열·상태 검사
3. **메뉴와 플레이 정보 계층** — UI-07, UI-08. 홈→인물→연습 경주→결과→재도전 동선과 간결한 HUD
4. **입력과 아이템 피드백** — UI-09, UI-10, UI-11, UI-13, UI-15. 누름·포커스·불가·획득/사용/방어 상태와 첫 판 학습
5. **읽기·설정·콘텐츠** — UI-12, UI-14, UI-16, UI-18. 크기/대비 측정·긴 본문 탐색·설정 저장
6. **한 판으로 인수 판정** — UI-17. 고정 빌드의 실제 입력·승패·재시작 기록. 미검증을 통과로 바꾸지 않음

첫 묶음은 제목 화면 하나를 먼저 네이티브 uGUI로 구성해 세로/가로에서 비율·읽힘·입력을 검증하고, 같은 셸을 나머지 메뉴와 HUD로 확장한다. 이번 작업은 기준·리뷰·순서 확정이며 위 항목의 구현을 완료로 표시하지 않았다. 새로운 화면을 많이 만든 뒤 마지막에 검수하는 방식으로 진행하지 않는다.

## 공통으로 남길 구현 단위

화면 셸(Canvas Scaler/앵커/safe area), 종횡비 보존 미리보기, 버튼 상태/포커스, 설명 섹션/스크롤, 실제 바인딩 기반 키 안내, 수치/결과 표시 모델, 아이템 상태 시각화, 검증 매트릭스를 Foundation의 재사용 부품으로 연결한다. 특정 동화·경주 규칙은 소비 게임에 둔다. Unity UI 연결부를 엔진 중립 코어라고 표시하지 않는다.

공통 문서 가이드 DB 조회는 연결 실패로 원문을 읽지 못했다. 확인 가능한 저장소 제작 가이드와 위 공식 원문을 바탕으로 작성했다. 이 제한이 외부 지침을 읽지 않았다는 뜻은 아니다.
