# 캐주얼 게임 화면·조작 검토 기준

게임을 처음 연 사람이 시작 방법과 행동 결과를 이해하고, 휴대폰에서도 한 판을 조작할 수 있게 만드는 검토 항목이다. 단일 공인 인증이나 업계 공통 점수표가 아니라 아래 공개 지침·게임 사례를 이 프로젝트에 적용한 기준이다. 조회일 2026-11-26.

| 우선순위 | 확인할 경험 | 여섯 하인에 적용할 기준 |
|---|---|---|
| 1 | 시작·진행·종료가 구별됨 | 연습/친구 경기 선택 → 캐릭터/준비 → 카운트다운 → 경주 → 순위/기록 → 재대전. 경기 중 방 설정과 긴 설명은 접기 |
| 1 | 달리면서 아이템을 알아봄 | 동일한 상자 → 개봉 → 고유 아이콘 공개. 트랙/슬롯/함정/상태에서 같은 그림을 사용. 색 외에 실루엣으로 구분 |
| 1 | 내 조작이 먹혔는지 보임 | 누름 상태, 사용 불가 상태, 능력 대기시간 링. 획득 시 슬롯 확대·링·짧은 이름/효과음. 피격과 버프 발동의 반응 구분 |
| 1 | 두 손가락으로 조작됨 | 왼쪽 이동 + 오른쪽 행동. 다른 손가락을 떼도 이동 유지. 취소·포커스 이탈·정지/채팅 시 중립 |
| 2 | 레이스 상황을 바로 읽음 | 순위·결승까지 거리·상대 위치 방향을 간결하게 표시. 보이지 않는 상대 아이템은 계속 비공개 |
| 2 | 첫 판에 규칙을 익힘 | 짧은 체험 안내로 이동 → 상자 획득 → 사용을 각각 수행. 긴 설명문으로 대체하지 않음 |
| 2 | 터치가 편하고 읽을 수 있음 | 실제 화면에서 주요 조작 44pt 수준 이상을 목표로 크기·간격 검토. safe area·양손 도달성·문자 대비·가로/세로 전환 확인 |
| 3 | 다시 할 이유와 공정함 | 기록·재대전·역전 가능성, 캐릭터/아이템별 승률과 방해 빈도를 플레이로 조정 |

기준을 적은 것과 구현/실기 검증은 다르다. 순위 연출·튜토리얼·좌우 손잡이 설정·스틱 감도/재배치·모션 감소·진동·실제 모바일 장시간 확인은 아직 구현 또는 검증이 남아 있다. 3D·새 장르까지 완료한 것으로 확대하지 않는다.


## 2026-11-30 적용: 외부 원문으로 판정하는 UI 리뷰

Unity 이식에서도 같은 시행착오가 반복되어 실제 엔진 버전(Unity 6.6)의 공식 문서와 아래 원문을 다시 확인했다. 기존 내부 배점표나 테스트 개수로 UI에 점수를 부여하지 않는다. 외부 지침은 출처의 적용 범위를 유지하며, 이 프로젝트의 구현 선택·우선순위와 구분한다. 미검증 항목은 통과가 아니다.

### 참조 원문과 적용 범위

| ID | 공개 원문 | 이 프로젝트에 적용할 내용 |
|---|---|---|
| U1 | [Unity 6.6 UI system comparison](https://docs.unity.com/en-us/engine/6000.6/manual/uitoolkits/ui-system-compare), [IMGUI 용도](https://docs.unity.com/en-us/engine/6000.6/manual/uitoolkits/ui-imgui/guiscripting-guide) | 플레이어용 UI에는 런타임 UI 체계를 사용한다. Unity 6.6은 uGUI를 권장하고 UI Toolkit을 대안으로 제시한다. IMGUI를 유일한 완성 화면 틀로 배포하지 않는다. uGUI 선택은 현재 게임의 구현 결정이며 모든 엔진의 유일한 정답이라는 뜻은 아니다. |
| U2 | [Canvas Scaler](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-CanvasScaler.html), [여러 해상도 설계](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/HOWTO-UIMultiResolution.html) | 가로·세로 독립 배율로 글자·이미지를 변형하지 않는다. 앵커와 레이아웃으로 화면 비율에 적응한다. 16:9 화면을 그대로 축소하는 것과 세로 화면에 적응하는 것을 구분한다. |
| X101 | [Xbox text display](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/101) | 실제 출력에서 글자를 읽을 수 있고, 크기를 조절해도 내용·기능이 유실되지 않아야 한다. 문서의 플랫폼·해상도·DPI 조건을 함께 적용한다. |
| X102 | [Xbox contrast](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/102) | 일반 중요 텍스트·시각 요소 4.5:1, 해당 문서가 정의한 큰 요소 3:1을 측정한다. 반투명 UI는 실제 합성된 배경에서 측정하며 팔레트 색만으로 통과시키지 않는다. |
| X112 | [Xbox UI navigation](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/112), [focus handling](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/113), [UI context](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/114) | 화면 이동·복귀와 현재 포커스가 명확해야 하며, 누르기 전 결과를 예측할 수 있어야 한다. 메뉴의 실제 키·포인터 경로로 확인한다. |
| A1 | [Apple game controls](https://developer.apple.com/design/human-interface-guidelines/game-controls), [게임 메뉴](https://developer.apple.com/design/human-interface-guidelines/menus) | 엄지 도달·안전 영역·누름 반응·행동을 나타내는 그림을 검토한다. 주요 터치 조작 44×44pt는 Apple 논리 단위 기준이다. Unity 단위/화면 픽셀/CSS px에 숫자만 복사하지 않는다. |
| A2 | [Apple designing for games](https://developer.apple.com/design/human-interface-guidelines/designing-for-games) | 플랫폼 입력 방식에 맞추고 작은 화면의 메뉴를 다시 배치한다. 규칙은 문서뿐 아니라 실제 플레이 과정에서 배울 수 있게 한다. |
| G1 | [Game Accessibility Guidelines Basic](https://gameaccessibilityguidelines.com/basic/) | 색·소리 하나에만 의존하지 않는 정보, 크고 떨어진 조작부, 읽기 쉬운 텍스트, 직접 해보는 안내, 오디오별 조절을 검토한다. 접근성 지침이 재미·미술의 공인 점수표는 아니다. |
| N1 | [Nielsen Norman Group 10 heuristics](https://www.nngroup.com/articles/ten-usability-heuristics/) | 상태 가시성, 예측 가능한 동작, 일관성, 오류 예방, 불필요한 정보 축소를 적용한다. 일반 사용성 원칙이며 게임 전용 인증이 아니다. |
| D1 | [Unity 공식 Dragon Crashers UI 샘플 안내](https://discussions.unity.com/t/the-unity-ui-toolkit-sample-dragon-crashers-a-mini-manual/316300), [공식 샘플](https://marketplace.unity.com/packages/templates/packs/dragon-crashers-ui-toolkit-sample-project-231178) | 홈·인물 상세·설정을 나누고 인물의 수치/능력/배경을 탭으로 제공하는 구성의 참조다. 구조를 참고하며 그림·폰트·샘플 자산의 사용권을 자동으로 취득한 것으로 보지 않는다. 상점 등 이 게임에 필요 없는 기능은 가져오지 않는다. |
| F1 | [.NET 숫자 형식](https://learn.microsoft.com/en-us/dotnet/standard/base-types/standard-numeric-format-strings), [사용자 지정 형식](https://learn.microsoft.com/en-us/dotnet/standard/base-types/custom-numeric-format-strings) | 실제 수치와 표시 값이 일치해야 한다. 소수 한 자리는 F1 또는 0.0처럼 유효한 형식을 사용한다. |

### 판정과 증거

- **확정 결함:** 실제 화면·동작 또는 특정 소스/계산으로 위반을 확인했다. 소스 확인을 실기기 관찰로 표시하지 않는다.
- **개선 필요:** 목적·동선을 해치지만 원문이 특정 배치나 색을 강제하는 것은 아니다. 적용 이유와 대안을 기록한다.
- **미검증:** 해상도·기기·입력·측정 근거가 없다. 이 상태로 릴리스 합격을 선언하지 않는다.
- **통과:** 해당 기대 결과를 실제 대상 환경에서 확인하고 증거를 남겼다. 다른 화면·다른 기기까지 확대하지 않는다.

P0/P1/P2는 이 저장소의 수정 순서다. P0는 화면 왜곡·잘못된 핵심 상태 표시처럼 기본 경험을 막는 항목, P1은 입력·읽힘·피드백·동선을 해치는 항목, P2는 이후 콘텐츠·설정 보강이다. 외부 기관의 점수나 인증 등급으로 표현하지 않는다. Space 금지 같은 기존 사용자 결정도 외부 공통 표준과 구분한다.

### 수정 순서와 완료 조건

1. 실제 결함을 ID로 등록한다: 원문 근거 → 현행 파일/화면 → 재현 → 기대 결과 → 우선순위 → 의존 항목 → 검증 기록.
2. 화면 기반/비율 → 의미가 맞는 상태·수치 → 메뉴·HUD 구성 → 입력·상태 피드백 → 콘텐츠·오디오 → 한 판 재검증 순서로 진행한다. 선행 결함이 열려 있으면 후속 장식으로 합격시키지 않는다.
3. 한 화면의 작은 uGUI 샘플로 시작해 다른 크기에서 확인한 뒤 같은 공통 부품을 선택·도움말·설정·결과로 확장한다. 가로·세로 변형은 별도 배치를 두고 입력 좌표도 함께 확인한다.
4. 검사 대상 크기는 이 프로젝트의 검증 매트릭스로 390×844, 844×390, 1280×720, 1920×1080, 자유 창 크기를 사용한다. 이는 업계의 고정 해상도 목록이 아니다. 실기기 DPI·safe area는 별도 확인한다.
5. 같은 ID에서 실패 재현 → 수정 → 자동 검사 → 엔진 렌더 → 실제 포인터/키/터치 경로를 기록한다. 해당 증거가 없는 단계는 완료로 바꾸지 않는다. 최종적으로 시작→선택→플레이→결과→재도전을 실행한다.

현재 적용 리뷰: [여섯 하인 Unity UI 리뷰](../reviews/six-servants-unity-ui-review-20261130.md), [처리 목록 JSON](../reviews/six-servants-unity-ui-backlog.json). 이전 제작 경험 인수 계약의 자체 100점 배점은 이 UI 리뷰에 사용하지 않는다.

## 기존 장르·조작 참조

- [Apple HIG Game controls](https://developer.apple.com/design/human-interface-guidelines/game-controls): 엄지 도달 위치, 주요 터치 조작 최소44×44pt, 누름 반응, 행동을 나타내는 그림, 상황에 따른 조작부 표시. A/B는 사용자가 요청한 보조 표기로 유지하고 실제 행동 아이콘을 함께 둔다. Apple 수치는 CSS 픽셀과 동일한 물리 크기를 보장하지 않는다.
- [Game Accessibility Guidelines — Basic](https://gameaccessibilityguidelines.com/basic/): 넓고 떨어진 가상 조작부, 단순한 입력, 키 재설정, 대비, 색/소리 하나에만 의존하지 않는 정보, 직접 해보는 안내. 접근성 지침이며 재미나 미술 품질의 인증은 아니다.
- [Nintendo Mario Kart 8 Deluxe 기초 안내](https://www.nintendo.com/jp/ichikara/aabpa/index_en.html), [공식 아이템 안내](https://www.nintendo.com/my/switch/aabp/item/index.html): 아이템 상자와 효과가 다른 소품, 자기 강화와 상대 방해를 경주 선택지로 연결한 참조. 게임 이미지/캐릭터를 가져오지 않고 흐름만 참고한다.
- [Godot TouchScreenButton](https://docs.godotengine.org/en/stable/classes/class_touchscreenbutton.html), [InputEventScreenTouch](https://docs.godotengine.org/en/stable/classes/class_inputeventscreentouch.html): 일반 메뉴 버튼과 실제 멀티터치의 차이, 손가락 index와 canceled 처리. 스틱은 연속 드래그가 필요해 엔진 터치 이벤트를 직접 연결한다.
