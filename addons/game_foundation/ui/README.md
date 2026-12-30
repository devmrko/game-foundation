# 공통 터치 조작부

인물 소개에는 `GFCharacterPortrait.set_portrait(texture, visible_bounds)`를 쓸 수 있다. 같은 높이224 영역에서 투명 여백을 제외한 인물 범위를 비율 유지로 맞추고 발을 아래 중앙에 정렬한다. `visible_bounds`는 선택한 텍스처 내부 좌표이며 생략하면 엔진의 알파 사용 범위로 계산한다. 경주용 스프라이트의 크기·충돌 판정과 별개다.

GFTouchGamepad는 왼쪽 아날로그 스틱과 오른쪽 행동 버튼을 한 조작부로 제공한다. 게임 규칙을 넣지 않고 axis와 action_pressed를 노출하므로 장르별 이동/행동 명령에 연결해 재사용한다.

```gdscript
var pad := GFTouchGamepad.new()
add_child(pad)
pad.configure([
    {"id":"use", "label":"B", "name":"아이템", "keys":"키 S"}
])
pad.enabled = true
pad.action_pressed.connect(func(action): print(action))
pad.set_status("use", "질주", true, "boost")
var movement: Vector2 = pad.axis
```

기본 배치는 스틱+행동2개를 288×180 논리 좌표부터 지원한다. configure의 행동 배열·이름·키 안내·심볼은 게임이 정한다. 더 많은 행동을 추가하면 호스트가 폭과 배치를 조정해야 한다. 키는 GFControls.ensure_profile로 격리된 InputMap 동작을 등록하고 GFGameInput.actions로 해당 동작만 전달한다. 기존 게임의 키 설정을 덮어쓰지 않는다.

손가락별 index를 추적하며 이동과 버튼을 동시에 누를 수 있다. 버튼은 누를 때 한 번 발생하며 중간에 끌어 다른 행동을 연속 발동하지 않는다. 손 뗌/취소/포커스 이탈/숨김/disabled 전환에서 상태를 초기화한다. 호스트는 정지·채팅·결과·연결 끊김에 enabled를 내려야 한다. 마우스 드래그도 지원하고 터치에서 파생된 마우스는 중복 처리하지 않는다.

GFGameSymbols는 이 프로젝트에서 작성한 SVG 경로를 텍스처로 캐시한다. 상자·잠·축소·물·질주·보호막·캐릭터 행동을 색과 모양으로 구분한다. 다른 게임의 원본 아이콘을 복사하지 않았다. set_status는 표시·사용 가능 여부·심볼·남은 시간 비율을 갱신한다. 실제 버프/디버프 효과와 서버 권위는 게임 키트가 담당한다.

웹 실행기는 안전 영역과 화면 크기를 읽어 배치한다. 320/390 폭과 가로 크기는 엔진에서 검사했으며 실제 휴대폰의 안전 영역·키보드·엄지 도달성은 별도 검증이 필요하다. 합성 터치 이벤트 검사가 실기 검사를 대신하지 않는다.


## 긴 설명을 한눈에 보이게

`GFTextFit.fit(label, room, wanted)`는 줄바꿈된 글 전체가 `room` 안에 들어가는 가장 큰 글자 크기를 고른다. `room`은 보이는 자리의 크기이며 보통 `ScrollContainer.size`다. 기본 13보다 작게 하지 않고, 그래도 넘치면 스크롤에 맡긴다. 글이나 화면 크기가 바뀔 때 다시 부른다.

## 단계별 알파 화면

GFScreenDeck은 상단 뒤로가기, 스크롤 본문, 하단 고정 주요 버튼을 제공한다. GFMobileTheme은 mobile-foundation의 실제 토큰/화면 틀을 Godot에 연결한다. ui/mobile_foundation/tokens.json에 출처·원본 리비전·사용한 값, LICENSE.txt에 MIT 고지를 포함했다. 기본 터치48·간격8·본문16·상단56·최대 콘텐츠840을 사용하며 게임의 브랜드색을 지정할 수 있다.

Godot UI 어댑터이며 CSS/Jinja 템플릿을 실행하지 않는다. 브라우저 rem/OS 글자 확대·스크린리더 접근성을 그대로 지원한다고 계산하지 않는다. 가변 글꼴의 weight는 TextServer.name_to_tag("wght")의 숫자 태그로 지정한다. 문자열 키는 실제 굵기에 적용되지 않으므로 설정값만 검사하지 말고 TextServer의 실제 variation coordinates와 실화면을 확인한다.

## 게임 타이틀과 시각 테마

GFGameTitleScreen은 정원 같은 배경, 원래 비율의 전경 캐릭터, 게임 이름, 두 주요 모드와 도움말/설정을 배치한다. scenery·figures·game_title·subtitle을 지정하고 action_pressed를 게임 화면 전환에 연결한다. 배경만 균일 배율로 crop하며 캐릭터는 별도 영역 안에 맞춘다. 세로/가로 배치와 안전 영역을 지원한다.

GFGameMenuSkin은 공통 모바일 입력·크기 규칙 위에 얹는 선택형 동화풍 테마다. GFMobileTheme의 기본 스타일을 모든 게임의 외형으로 강제하지 않는다. FileAccess로 읽는 ui/mobile_foundation/tokens.json과 LICENSE.txt는 웹 export의 include_filter에도 포함해야 한다.

게임별 모드 문구·행동 ID·버전 표시도 교체할 수 있다. 전경은0~2개이며1개일 때 중앙에 배치한다. [공통 화면 제작 안내](../GAME_UI_GUIDE.md)의 예제와 지원 범위를 확인한다.

GFGameTitleScreen.story_label을 지정하면 왼쪽 위에 선택형 이야기 버튼이 표시되고 story 행동을 보낸다. 기본값은 빈 문자열로 숨김이며 실제 페이지와 콘텐츠는 소비 게임이 연결한다.

GFGameInfoCard는 선택한 캐릭터·아이템·모드의 이름/요약/능력을 하나의 패널로 표시한다. add_child 후 set_content(제목,설명,능력)를 호출한다. 게임별 프로필과 텍스트 해석은 연결부가 담당한다.

터치 조작부는 게임 메뉴와 같은 녹색·크림·금색 계열을 사용한다. 큰 행동 아이콘, 작은 A/B 배지, 단일 캡션을 표시하고 키 설명은 도움말에 둔다. 사용 불가는 채워진 회색 바닥과 낮은 채도 아이콘, 대기는 버튼 안 숫자와 원형 진행 표시로 구분한다. 기존 손가락별 입력 소유권과 판정 반경은 유지한다.

## 선택과 상세 설명

여러 정보를 한 문단에 붙이는 대신 `GFDetailSection`으로 역할·현재 상태·가능/제한 등을 구분한다. 기존 `GFGameInfoCard`는 짧은 소개에 사용하고 긴 설명은 별도 섹션으로 나눈다.

```gdscript
var section := GFDetailSection.new()
section.configure("사용 제한", "이 장비는 이동 중 사용할 수 없습니다.", "warning", true)
add_child(section) # configure는 추가 전후 모두 가능
# section.content에 게임 소유 버튼을 추가할 수 있다.
section.set_expanded(true)
```

톤은 info/success/warning/danger/neutral이다. 색 외에 제목을 항상 쓴다. 접히는 제목 버튼은48px이며 펼치기/접기를 표시한다. `content`와 `body_label`은 노드가 ready된 뒤 사용할 수 있다. configure를 다시 호출하면 제목·본문·톤·펼침 설정을 갱신하고 content에 추가한 게임 버튼은 유지한다. body가 빈 문자열이면 본문 Label을 숨긴다. 기본은 접기 기능 없이 내용을 표시한다. 장르 고유의 역할·수치·규칙·추천 문장은 소비 게임이 제공한다.

`GFSelectionOverlay`는 클릭을 가로채지 않는 선택 외곽선과 불투명 이름표다. 전체 화면이 아니라 해당 판/월드 표시 Control 위에 자식으로 배치한다.

```gdscript
var overlay := GFSelectionOverlay.new()
board_view.add_child(overlay)
overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
# board_view 로컬 화면 좌표. 3D라면 해당 Camera3D로 먼저 투영한다.
overlay.present(PackedVector2Array([
    Vector2(20,20), Vector2(80,20), Vector2(80,80), Vector2(20,80)
]), Vector2(50,20), "선택됨 · 보병")
# 대상 제거·빈 곳 선택·장면 전환 시:
overlay.clear()
```

외곽선 좌표·이름표 anchor는 같은 로컬 화면 좌표다. 이름표는 가장자리 안에 배치하고 긴 이름은 줄인다. 카메라 뒤/화면 밖의 대상은 게임이 clear하고 카메라·레이아웃이 바뀌면 좌표를 다시 전달한다. 월드 투영, 대상 찾기, 실제 선택/관찰 권한, 이동 가능 칸은 이 컴포넌트의 책임이 아니다. 3D 모델의 밑동 링은 월드 렌더러에서 별도로 그린다.

연결 원칙과 검사 범위는 [선택·설명 제작 기준](../INSPECTION_GUIDE.md)을 확인한다. 두 API는 작업 소스에 추가된 기능이며 기존0.8.0-alpha.1 릴리스 ZIP을 덮어쓰지 않는다. 고정 SDK를 쓰는 게임은 이 API를 포함한 후속 SDK를 설치·검증한 뒤 도입한다.
