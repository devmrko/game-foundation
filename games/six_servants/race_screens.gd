class_name GFServantsScreens
extends GFScreenDeck
signal intent(action: String, value: String)
var title_screen: GFGameTitleScreen
var config: Dictionary
var selected := "stretch"
var mode := "practice"
var next_action := ""
var primary_button: Button
var cards: Dictionary = {}
var character_grid: GridContainer
var character_info: GFGameInfoCard
var notice: Label
var room_label: Label
var seats_label: Label
var code_input: LineEdit
var result_label: Label
var result_detail: Label
var room_ready: Button
var sound_button: Button
var music_button: Button
var music_volume: HSlider
var effects_volume: HSlider
var reconnect_button: Button
var resume_room_button: Button
var room_chat: Label
var menu_chat: Label
var menu_back := "home"
var story: Dictionary
var story_overview: VBoxContainer
var story_people: VBoxContainer
var story_picture: GFCharacterPortrait
var story_appearance: Label
var story_info: GFGameInfoCard
var story_buttons: Dictionary = {}
var story_grid: GridContainer
var story_selected := ""
func _ready() -> void:
	super._ready(); theme = GFGameMenuSkin.create(); background.color = GFGameMenuSkin.PAPER; z_index = 200
	_build_home(); _build_characters(); _build_story(); _build_friends(); _build_room(); _build_help(); _build_settings(); _build_menu(); _build_result()
	notice = label("",14); notice.add_theme_color_override("font_color",Color("a8201a")); footer.add_child(notice)
	primary_button = button("",func(): intent.emit(next_action,""),footer,true)
	back_requested.connect(func(): intent.emit("back",""))
	resized.connect(_resize_cards)
	show_screen("home")
func label(text: String, pixels := 16) -> Label:
	var node := Label.new(); node.text = text; node.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART; node.add_theme_font_size_override("font_size",pixels); node.add_theme_font_override("font",GFMobileTheme.font(650 if pixels >= 20 else 500)); return node
func button(text: String, callback: Callable, parent: Node, primary := false) -> Button:
	var node := Button.new(); node.text = text; node.custom_minimum_size.y = 48; node.focus_mode = Control.FOCUS_NONE; node.pressed.connect(callback); parent.add_child(node)
	if primary: GFGameMenuSkin.action(node,true)
	return node
func _build_home() -> void:
	add_page("home","여섯 하인")
	title_screen = GFGameTitleScreen.new(); title_screen.game_title = config.get("title","여섯 하인"); title_screen.subtitle = "사계절 경주"
	title_screen.primary_label = "혼자 연습"; title_screen.primary_action = "practice"
	title_screen.secondary_label = "친구와 경기"; title_screen.secondary_action = "friends"
	title_screen.resume_label = "이전 경기로 돌아가기"; title_screen.build_label = "ALPHA"
	title_screen.story_label = "이야기·인물"
	title_screen.scenery = load("res://games/six_servants/art/seasons-vertical-v1.png")
	for id in ["stretch","stout"]:
		var profile: Dictionary = config.characters[id]
		var texture: Texture2D = load(profile.presentation.texture)
		var atlas := AtlasTexture.new(); atlas.atlas = texture
		var cell: float = float(texture.get_width())/profile.presentation.frames
		atlas.region = Rect2(cell*1.07,0,cell*0.86,texture.get_height())
		title_screen.figures.append(atlas)
	add_child(title_screen)
	title_screen.action_pressed.connect(func(action):
		if action in ["practice","friends"]: intent.emit("choose",action)
		else: intent.emit(action,""))
	resume_room_button = title_screen.resume_button
func _build_characters() -> void:
	var page := add_page("characters","캐릭터 선택")
	character_grid = GridContainer.new(); character_grid.columns = 2; character_grid.add_theme_constant_override("h_separation",8); character_grid.add_theme_constant_override("v_separation",8); page.add_child(character_grid)
	for id in config.characters:
		var key: String = id; var profile: Dictionary = config.characters[id]
		var card := button("",func(): intent.emit("select",key),character_grid); card.size_flags_horizontal = Control.SIZE_EXPAND_FILL; card.custom_minimum_size.y = 188; cards[id] = card
		var col := VBoxContainer.new(); col.mouse_filter = Control.MOUSE_FILTER_IGNORE; col.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); col.offset_left = 8; col.offset_right = -8; col.offset_top = 8; col.offset_bottom = -8; card.add_child(col)
		var picture := TextureRect.new(); var atlas := AtlasTexture.new(); var texture: Texture2D = load(profile.presentation.texture); atlas.atlas = texture; var cell: float = float(texture.get_width())/profile.presentation.frames; atlas.region = Rect2(cell*1.07,0,cell*0.86,texture.get_height())
		picture.texture = atlas; picture.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; picture.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; picture.size_flags_vertical = Control.SIZE_EXPAND_FILL; picture.mouse_filter = Control.MOUSE_FILTER_IGNORE; col.add_child(picture)
		var name_label := label(profile.name,17); name_label.add_theme_font_override("font",GFMobileTheme.font(750)); name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER; name_label.mouse_filter = Control.MOUSE_FILTER_IGNORE; col.add_child(name_label)
	character_info = GFGameInfoCard.new(); page.add_child(character_info)
func _resize_cards() -> void:
	if character_grid != null: character_grid.columns = 4 if size.x >= 760 else 2
	if story_grid != null: story_grid.columns = 1 if size.x < 380 else 2
func select_character(id: String) -> void:
	selected = id
	for key in cards:
		cards[key].add_theme_stylebox_override("normal",GFMobileTheme.panel(Color("f9e2a6") if key == id else Color("fffbef"),Color("9b6e29") if key == id else Color("cbb98b"),6,8))
	var lines: PackedStringArray = str(config.characters[id].description).split("\n",false,1)
	character_info.set_content(config.characters[id].name,lines[0],"능력 · "+(lines[1].trim_prefix("A/J: ").replace("다시 A/J:","다시 사용:") if lines.size() > 1 else ""))
func _build_friends() -> void:
	var page := add_page("friends","친구와 경기")
	page.add_child(label("고정 방 · oci",22)); page.add_child(label("방 코드는 oci입니다. 방이 없으면 만들고, 이미 있으면 빈자리에 참가합니다. 두 사람 모두 준비하면 시작합니다."))
	button("방 만들기",func(): intent.emit("create",""),page,true)
	page.add_child(HSeparator.new()); page.add_child(label("코드로 참가",22))
	page.add_child(label("방 코드")); code_input = LineEdit.new(); code_input.text = GFServantsRooms.FIXED_ROOM_CODE; code_input.editable = false; code_input.custom_minimum_size.y = 48; page.add_child(code_input)
	button("참가하기",func(): intent.emit("join",code_input.text),page)
func _portrait(id: String) -> Texture2D:
	var profile: Dictionary = config.characters[id]
	var texture: Texture2D = load(profile.presentation.texture)
	var atlas := AtlasTexture.new(); atlas.atlas = texture
	var cell: float = float(texture.get_width())/profile.presentation.frames
	atlas.region = Rect2(cell*1.07,0,cell*0.86,texture.get_height()); return atlas
func _build_story() -> void:
	story = JSON.parse_string(FileAccess.get_file_as_string(str(config.get("story","res://games/six_servants/content/story.json"))))
	var page := add_page("story","이야기·인물")
	var tabs := HBoxContainer.new(); page.add_child(tabs)
	for tab in [{"id":"overview","label":"전체 이야기"},{"id":"people","label":"여섯 인물"}]:
		var key: String = tab.id
		var node := button(tab.label,func(): _story_tab(key),tabs); node.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	story_overview = VBoxContainer.new(); story_overview.add_theme_constant_override("separation",16); page.add_child(story_overview)
	var cover := TextureRect.new(); cover.texture = load("res://games/six_servants/art/approved-concept-v1.png"); cover.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; cover.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; cover.custom_minimum_size.y = 180; story_overview.add_child(cover)
	story_overview.add_child(label(story.title,24)); story_overview.add_child(label(story.intro))
	var overview := GFGameInfoCard.new(); story_overview.add_child(overview); overview.set_content("함께 해결한 시험",story.tasks,story.adaptation)
	button("인물과 능력 보기",func(): _story_tab("people"),story_overview,true)
	for chapter in story.get("chapters",[]):
		var panel := PanelContainer.new(); panel.add_theme_stylebox_override("panel",GFMobileTheme.panel(Color("fffbef"),Color("cbb98b"),12,16)); story_overview.add_child(panel)
		var column := VBoxContainer.new(); column.add_theme_constant_override("separation",12); panel.add_child(column)
		column.add_child(label(chapter.title,22)); column.add_child(label(chapter.body,17))
	button("여섯 동료 다시 보기",func(): _story_tab("people"),story_overview,true)
	story_people = VBoxContainer.new(); story_people.add_theme_constant_override("separation",12); page.add_child(story_people)
	story_grid = GridContainer.new(); story_grid.columns = 2; story_grid.add_theme_constant_override("h_separation",8); story_grid.add_theme_constant_override("v_separation",8); story_people.add_child(story_grid)
	for entry in story.characters:
		var key: String = entry.id
		var node := button(entry.name,func(): _select_story_person(key),story_grid); node.size_flags_horizontal = Control.SIZE_EXPAND_FILL; node.add_theme_font_size_override("font_size",14); story_buttons[key] = node
	story_picture = GFCharacterPortrait.new(); story_people.add_child(story_picture)
	story_appearance = label("",14); story_appearance.custom_minimum_size.y = 72; story_appearance.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER; story_people.add_child(story_appearance)
	story_info = GFGameInfoCard.new(); story_people.add_child(story_info)
	page.add_child(label(story.source,12))
	_select_story_person("stout"); _story_tab("overview")
func _story_tab(id: String) -> void:
	story_overview.visible = id == "overview"; story_people.visible = id == "people"; scroll.scroll_vertical = 0
func _select_story_person(id: String) -> void:
	for entry in story.characters:
		if entry.id != id: continue
		story_selected = id
		var picture: Texture2D = load(entry.portrait) if entry.has("portrait") else _portrait(entry.playable_id) if entry.has("playable_id") else GFGameSymbols.texture(entry.symbol)
		var region: Array = entry.get("portrait_bounds",[])
		story_picture.set_portrait(picture,Rect2(region[0],region[1],region[2],region[3]) if region.size() == 4 else Rect2())
		story_appearance.text = entry.appearance
		story_info.set_content(entry.name,"원작 · "+entry.original+"\n\n"+entry.episode,"경주 · "+entry.game)
		for key in story_buttons:
			story_buttons[key].add_theme_stylebox_override("normal",GFMobileTheme.panel(Color("f9e2a6") if key == id else Color("fffbef"),Color("9b6e29") if key == id else Color("cbb98b"),8,10))
		return
func _build_room() -> void:
	var page := add_page("room","친구 대기실")
	room_label = label("연결 중…",26); page.add_child(room_label)
	button("방 코드 복사",func(): intent.emit("copy",""),page)
	seats_label = label("친구를 기다리고 있습니다.",18); page.add_child(seats_label)
	room_ready = button("준비하기",func(): intent.emit("ready",""),page,true)
	reconnect_button = button("다시 연결",func(): intent.emit("reconnect",""),page); reconnect_button.hide()
	room_chat = _chat(page)
	button("방 나가기",func(): intent.emit("leave",""),page)
func _chat(parent: Node) -> Label:
	var chat := label("",14); parent.add_child(chat)
	var row := HBoxContainer.new(); parent.add_child(row)
	var entry := LineEdit.new(); entry.placeholder_text = "친구에게 메시지"; entry.custom_minimum_size.y = 48; entry.size_flags_horizontal = Control.SIZE_EXPAND_FILL; row.add_child(entry)
	chat.set_meta("input_row",row)
	var send := func():
		intent.emit("chat",entry.text); entry.clear(); entry.release_focus()
	entry.text_submitted.connect(func(_text): send.call())
	entry.focus_entered.connect(func(): intent.emit("chat_focus","")); entry.focus_exited.connect(func(): intent.emit("chat_blur",""))
	button("전송",send,row)
	return chat
func _build_help() -> void:
	var page := add_page("help","게임 방법")
	for entry in [["1. 위로 달리기","왼쪽 스틱을 위로 밀거나 키보드 ↑를 누르세요. 좌우로 상자와 함정을 향해 이동합니다."],["2. 고유 능력 쓰기","오른쪽 A 버튼 또는 키보드 A/J. 캐릭터마다 효과가 다르고, 테두리 링이 차면 다시 쓸 수 있습니다."],["3. 상자 먹고 아이템 쓰기","상자에 닿으면 개봉 후 하나를 보관합니다. 보관 중에는 B 버튼 또는 S/E로 써야 다음 상자를 얻습니다. 질주·보호막은 자신에게, 잠·축소·물웅덩이는 상대용 함정입니다. 상대가 가까이 앞서면 진행 방향 앞에 던지고, 앞서 달릴 때는 뒤에 설치합니다. 붉은 착지 표시를 보면 옆으로 피하세요. 귀 밝은 하인은 상자 소리로 강화(초록 +)/방해(붉은 −)를 미리 구별합니다."],["4. 결승까지 먼저 도착하기","계절에 따라 특성이 바뀝니다. 발밑 기준점이 먼저 결승선을 통과하면 이깁니다. 제한시간에는 이동 거리로 판정합니다."]]:
		page.add_child(label(entry[0],20)); page.add_child(label(entry[1]))
func _build_settings() -> void:
	var page := add_page("settings","설정")
	sound_button = button("효과음: 켜짐",func(): intent.emit("sound",""),page)
	effects_volume = _volume_control(page,"효과음 음량","effects_volume")
	music_button = button("배경음악: 켜짐",func(): intent.emit("music",""),page)
	music_volume = _volume_control(page,"배경음악 음량","music_volume")
	page.add_child(label("키보드: 방향키 이동 · A/J 능력 · S/E 아이템 · Esc 메뉴",16))
func _volume_control(page: Node, caption: String, action: String) -> HSlider:
	page.add_child(label(caption,16))
	var slider := HSlider.new(); slider.min_value = 0; slider.max_value = 100; slider.step = 5; slider.custom_minimum_size.y = 48
	page.add_child(slider)
	slider.value_changed.connect(func(value): intent.emit(action,str(value/100.0)))
	return slider
func _build_menu() -> void:
	var page := add_page("menu","경기 메뉴")
	button("경기로 돌아가기",func(): intent.emit("continue",""),page,true)
	button("게임 방법",func(): intent.emit("help",""),page)
	button("효과음 켜기 / 끄기",func(): intent.emit("sound",""),page)
	button("소리 설정",func(): intent.emit("settings",""),page)
	menu_chat = _chat(page)
	button("경기 나가기",func(): intent.emit("exit",""),page)
func _build_result() -> void:
	var page := add_page("result","경기 결과")
	result_label = label("",36); page.add_child(result_label)
	result_detail = label("",20); page.add_child(result_detail)
	button("캐릭터 바꾸기",func(): intent.emit("change_character",""),page)
	button("처음으로",func(): intent.emit("exit",""),page)
func show_screen(id: String) -> void:
	show_page(id,id == "home" or id == "result")
	title_screen.visible = id == "home"
	content.visible = id != "home"
	notice.text = ""; primary_button.hide(); next_action = ""
	if id == "characters":
		select_character(selected); primary_button.text = "연습 시작" if mode == "practice" else "이 캐릭터로 계속"; next_action = "confirm_character"; primary_button.show()
	if id == "result": primary_button.text = "다시 경기"; next_action = "rematch"; primary_button.show()
	_resize_cards()
func room_state(value: Dictionary, seat: String) -> void:
	room_label.text = "방 코드  "+str(value.get("code",""))
	var lines := PackedStringArray()
	for key in ["black","white"]:
		var player: Dictionary = value.get("players",{}).get(key,{})
		if player.is_empty(): lines.append("친구 · 참가 대기"); continue
		var kind: String = player.get("character","stretch")
		lines.append(("나" if key == seat else "친구")+" · "+config.characters[kind].name+" · "+("연결 끊김" if not player.connected else "준비 완료" if player.ready else "준비 전"))
	seats_label.text = "\n\n".join(lines)
	var me: Dictionary = value.get("players",{}).get(seat,{})
	room_ready.text = "준비 취소" if me.get("ready",false) else "준비하기"
	room_ready.disabled = me.is_empty()
	var messages := PackedStringArray()
	for entry in value.get("chat",[]).slice(-4): messages.append(("나" if entry.seat == seat else "친구")+": "+entry.text)
	room_chat.text = "\n".join(messages); menu_chat.text = room_chat.text

func _unhandled_key_input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event is InputEventKey or not event.pressed or event.echo: return
	if event.physical_keycode == KEY_ESCAPE:
		intent.emit("continue" if route == "menu" else "back","")
		get_viewport().set_input_as_handled()

func set_safe_insets(value: Vector4) -> void:
	super.set_safe_insets(value)
	if title_screen != null: title_screen.set_safe_insets(value)
