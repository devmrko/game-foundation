# 캐릭터와 배경을 바꾸어 게임 화면 만들기

새 게임은 검증된 화면 구성·글꼴·입력·화면 전환을 재사용하고, 캐릭터·배경·스토리·게임 규칙을 설정한다. 화풍 예제는 여섯 하인의 타이틀이며 장르 전체의 공통 화면은 아니다. 보드·시뮬레이션·모험·스포츠 등은 [소비 안내](CONSUMER_GUIDE.md)의 장르별 책임과 흐름을 먼저 선택한다. 이 구성에 대한 사용자 시각 확인은2026-11-26에 받았으며, 모든 장르나 새 자산의 품질까지 승인된 것은 아니다.

## 적용 순서

1. 유사 장르의 공식 게임 화면을 직접 확인한다. 참조의 구도·선택 흐름과 가져올 자산의 라이선스를 구분해 [참조 양식](REFERENCE_TEMPLATE.md)에 기록한다.
2. 배경 하나와 캐릭터1~2명으로 타이틀을 만든다. 배경은 필요한 영역만 균일 배율로 채우고, 인물은 별도 전경으로 비율을 유지해 전체를 보여준다.
3. 타이틀→모드→캐릭터/규칙 선택→안내→플레이→결과→재도전을 잇는다. 도움말·설정은 보조 동작으로 분리한다. 온라인은 방·준비·복구·퇴장을 추가한다.
4. 작은 화면과 가로 화면에서 주요 버튼·인물·문자·안전 영역을 확인한다. 실제 내보낸 웹에서도 시작부터 복귀까지 실행한다.
5. 새 게임 고유 규칙과 자산을 확인한 뒤 확장한다. 공통 결함은 원본 Foundation에서 고치고 소비 게임 의존성을 갱신한다.

## 타이틀 연결 예제

```gdscript
var menu := GFGameTitleScreen.new()
menu.game_title = "새 게임"
menu.subtitle = "첫 번째 이야기"
menu.scenery = load("res://content/garden.png")
menu.figures.assign([load("res://content/hero.png")])
menu.primary_label = "이야기 시작"
menu.primary_action = "story"
menu.secondary_label = "친구와 도전"
menu.secondary_action = "challenge"
menu.build_label = "ALPHA"
menu.action_pressed.connect(func(action): print(action)) # 실제 화면 전환 연결
add_child(menu)
```

속성은 add_child 전에 지정한다. 전경은0~2개이며1개는 중앙,2개는 좌우 배치한다. 투명 PNG 또는 셀 경계를 확인한 AtlasTexture를 사용한다. 도움말/설정 행동 ID는 help/settings, 숨겨진 복귀 버튼은 reconnect다. 복구 가능한 게임이 있을 때만 resume_button.show()를 호출한다. 안전 영역은 set_safe_insets(Vector4(left,top,right,bottom))로 전달한다. 이 Control은 스토리 실행이나 멀티플레이 서버를 대신하지 않는다.

## 재사용할 구성

| 목적 | 공통 구성 | 게임에서 정할 내용 |
|---|---|---|
| 첫 화면 | GFGameTitleScreen | 이름·그림·모드 문구·행동 ID |
| 게임용 시각 스타일 | GFGameMenuSkin | 채택 여부. 현재 기본은 동화풍이며 장르별 새 스킨은 별도 |
| 터치 크기·글꼴·단계 화면 | GFMobileTheme / GFScreenDeck | 상세 내용과 다음 단계 |
| 이동·능력·아이템 | GFTouchGamepad / GFGameInput | 행동 목록·키 프로필·판정 연결 |
| 선택·상세 설명 | GFSelectionOverlay / GFDetailSection | 대상 좌표·이름·상태·행동과 규칙. [연결 기준](INSPECTION_GUIDE.md) |
| 효과 표시 | GFGameSymbols / GFVisualFeedback | 효과 의미·발생 시점·서버 판정 |
| 캐릭터·배경·스토리 | creation/templates와 creation/README.md | 자연어 제작 요청·자산·스토리·적용 버전 |

자연어 제작 양식과 생성 서비스 연결은 구분한다. 양식을 채우거나 샘플을 불러왔다고 이미지·3D 생성이 완료된 것은 아니다. 장르별 규칙·서버 연결·새 자산 제작은 선택한 키트의 지원 범위를 확인한다.

## 반복하지 않을 사항

- 모바일 사용성 기준을 흰 업무 앱 스타일로 해석하지 않는다. 색은 주요 동작·모드·상태를 구분하는 데 쓴다.
- 배경과 인물을 한 장으로 묶어 늘리거나 잘라 맞추지 않는다. 스프라이트 이웃 셀의 발 조각·알파 여백도 확인한다.
- 가변 글꼴 굵기는 GFMobileTheme.font를 쓴다. 문자열 wght 키를 직접 쓰지 않는다.
- 새 입력·화면 전환을 예제마다 복사하지 않는다. 메뉴·채팅·정지 중 게임 입력을 차단한다.
- FileAccess로 읽는 JSON·고지는 웹 내보내기 목록과 패키지에 포함한다. 종료0만 보고 Godot 성공을 판단하지 않는다.
- 테스트 통과·브라우저 관찰·실제 휴대폰·사용자 시각 승인을 구분한다. 이전 승인이 새 화면의 검증을 대체하지 않는다.

세부 계약은 [제작 기준](QUALITY_GATES.md), 인터페이스는 [UI 안내](ui/README.md)를 확인한다. 구도의 참조는 Nintendo 공식 [Kirby's Dream Buffet](https://www.nintendo.com/fr-fr/Jeux/Jeux-a-telecharger-sur-Nintendo-Switch/Kirby-s-Dream-Buffet-2238462.html) 메뉴다. 원본 게임 그림은 배포하지 않는다.
