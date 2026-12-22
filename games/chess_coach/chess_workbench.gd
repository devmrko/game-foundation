class_name GFChessCoachWorkbench
extends Control
var session: GFGameSession
var state: Dictionary = {}
var selected_candidate := {}
var timer := 0.0
var last_key := ""
var scroll: ScrollContainer
var pages: Dictionary = {}
var home: VBoxContainer
var lesson_list: VBoxContainer
var play: VBoxContainer
var arrangement: BoxContainer
var board: GFChessCoachBoard
var sidebar_scroll: ScrollContainer
var board_column: VBoxContainer
var sidebar_column: VBoxContainer
var sidebar_tabs: Dictionary = {}
var active_tab := "도움"
var detail_open := false
var records: VBoxContainer
var opponent_label: Label
var player_label: Label
var coach: VBoxContainer
var status_label: Label
var coach_title: Label
var coach_text: Label
var reply_text: Label
var feedback: Label
var lesson_prompt: Label
var candidate_list: VBoxContainer
var candidate_detail: Label
var primary: Button
var hint_button: Button
var try_button: Button
var threat_button: Button
var history_label: Label
var load_button: Button
var promotion: AcceptDialog
var pending_promotion := {}
var inspected_square := ""
var inspection: GFChessPieceInspector
var piece_title: Label
var piece_body: Label
var special_body: Label
var view_2d: Button
var view_3d: Button
var angle_button: Button
var story_intro: VBoxContainer
var story_start: Button
var story_intro_text: Label
var story_card: VBoxContainer
var story_scene: Label
var story_paragraph: Label
var story_log: VBoxContainer
var story_result: VBoxContainer
var story_result_title: Label
var story_result_body: Label
var manual_reply: CheckButton
var dismissed_result := ""

func text(value: String, size_value := 16) -> Label:
	var node := Label.new(); node.text = value; node.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART; node.add_theme_font_size_override("font_size",size_value); node.mouse_filter = Control.MOUSE_FILTER_IGNORE; return node
func button(value: String, action: Callable, parent: Node, accent := false) -> Button:
	var node := Button.new(); node.text = value; node.custom_minimum_size.y = 48; node.pressed.connect(action)
	node.add_theme_stylebox_override("normal",GFMobileTheme.panel(Color("285748") if accent else Color("fffdf5"),Color("b6c2ae"),10,12))
	if accent: node.add_theme_color_override("font_color",Color("fff9e8")); node.add_theme_color_override("font_hover_color",Color("183d30"))
	parent.add_child(node); return node
func card(parent: Node) -> VBoxContainer:
	var panel := PanelContainer.new(); panel.add_theme_stylebox_override("panel",GFMobileTheme.panel(Color("fffdf5"),Color("d9d7c8"),12,18)); parent.add_child(panel)
	var column := VBoxContainer.new(); column.theme = GFMobileTheme.create(); column.add_theme_constant_override("separation",12); panel.add_child(column); return column
func player_strip(title: String, parent: Node, icon: String) -> Label:
	var panel := PanelContainer.new(); panel.add_theme_stylebox_override("panel",GFMobileTheme.panel(Color("20323e"),Color("344c59"),8,8)); parent.add_child(panel)
	var row := HBoxContainer.new(); row.add_theme_constant_override("separation",10); panel.add_child(row)
	var portrait := TextureRect.new(); portrait.texture = load("res://games/chess_coach/art/wN.svg"); portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; portrait.custom_minimum_size = Vector2(24,24); portrait.modulate = Color("89c8db") if icon.begins_with("b") else Color.WHITE; row.add_child(portrait)
	var name_label := text(title,14); name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL; row.add_child(name_label); return name_label

func show_sidebar(tab: String) -> void:
	active_tab = tab
	if coach == null: return
	coach.visible = tab == "도움" and not detail_open
	inspection.visible = tab == "도움" and detail_open
	story_card.get_parent().visible = tab == "이야기" and state.get("story") is Dictionary
	records.visible = tab == "기록"
	for title in sidebar_tabs:
		sidebar_tabs[title].disabled = title == "이야기" and not state.get("story") is Dictionary
		sidebar_tabs[title].set_pressed_no_signal(title == tab)
	sidebar_scroll.scroll_vertical = 0

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); theme = GFMobileTheme.create()
	theme.set_color("font_color","Label",Color("e5edee"))
	# The game's ivory/green tooltip skin also works with its pinned SDK release.
	theme.set_stylebox("panel","TooltipPanel",GFMobileTheme.panel(Color("fff9e8"),Color("9aafa3"),6,12))
	theme.set_color("font_color","TooltipLabel",Color("183d30"))
	theme.set_font_size("font_size","TooltipLabel",16)
	var bg := ColorRect.new(); bg.color = Color("111e27"); bg.mouse_filter = Control.MOUSE_FILTER_IGNORE; bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); add_child(bg)
	var margin := MarginContainer.new(); margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); add_child(margin)
	for edge in ["left","right","top","bottom"]: margin.add_theme_constant_override("margin_"+edge,16)
	scroll = ScrollContainer.new(); scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED; scroll.scroll_deadzone = 12; margin.add_child(scroll)
	var center := CenterContainer.new(); center.size_flags_horizontal = Control.SIZE_EXPAND_FILL; scroll.add_child(center)
	var content := VBoxContainer.new(); content.size_flags_horizontal = Control.SIZE_EXPAND_FILL; content.add_theme_constant_override("separation",16); center.add_child(content)
	var top := HBoxContainer.new(); content.add_child(top)
	var logo := TextureRect.new(); logo.texture = load("res://games/chess_coach/art/wK.svg"); logo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; logo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; logo.custom_minimum_size = Vector2(36,36); top.add_child(logo)
	var brand := text("한수씩 체스",20); brand.size_flags_horizontal = Control.SIZE_EXPAND_FILL; top.add_child(brand)
	button("처음",func(): command({"type":"home"}),top)
	status_label = text("체스 규칙과 분석 엔진을 준비하고 있습니다.",14); content.add_child(status_label)
	home = VBoxContainer.new(); home.add_theme_constant_override("separation",20); content.add_child(home); pages.home = home
	var intro := card(home); intro.add_child(text("두면서 익히는 체스",30)); intro.add_child(text("상대가 무엇을 노리는지 살피고, 가능한 대응을 직접 비교합니다."))
	var banner := HBoxContainer.new(); banner.alignment = BoxContainer.ALIGNMENT_CENTER; intro.add_child(banner)
	for id in ["wK","wN","bQ"]:
		var piece := TextureRect.new(); piece.texture = load("res://games/chess_coach/art/"+id+".svg"); piece.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; piece.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; piece.custom_minimum_size = Vector2(84,100); banner.add_child(piece)
	button("거울 나라의 대국",func(): show_page("story_intro"),intro,true)
	button("기초부터 · 6개 짧은 연습",func(): show_page("lessons"),intro)
	button("설명을 보며 한 판 두기",func(): command({"type":"start","mode":"play"}),intro)
	load_button = button("저장한 대국 이어하기",load_game,intro)
	var method := card(home); method.add_child(text("한 수를 보기 전에",20)); method.add_child(text("① 내 킹이 체크인가요?\n② 잡힐 수 있는 내 말이 있나요?\n③ 피하기·지키기·상대 말 잡기 중 무엇이 가능한가요?"))
	method.add_child(text("처음에는 기물 연습을, 규칙을 알면 설명 대국을 선택하세요. 후보 수는 요청할 때만 열립니다.",14))
	story_intro = VBoxContainer.new(); content.add_child(story_intro); pages.story_intro = story_intro; story_intro.hide()
	var prologue_card := card(story_intro); prologue_card.add_child(text("거울 나라의 대국",28))
	var illustration := TextureRect.new(); illustration.texture = load("res://games/chess_coach/art/looking_glass/running.jpg"); illustration.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; illustration.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; illustration.custom_minimum_size.y = 180; prologue_card.add_child(illustration)
	story_intro_text = text("이야기를 준비하고 있습니다.",16); prologue_card.add_child(story_intro_text)
	story_start = button("흰 편으로 시작",func(): command({"type":"start","mode":"play","theme":"looking-glass"}),prologue_card,true); story_start.disabled = true
	button("돌아가기",func(): show_page("home"),prologue_card)
	story_log = VBoxContainer.new(); content.add_child(story_log); pages.story_log = story_log; story_log.hide()
	story_result = VBoxContainer.new(); content.add_child(story_result); pages.story_result = story_result; story_result.hide()
	var ending := card(story_result); story_result_title = text("",28); ending.add_child(story_result_title)
	story_result_body = text("",17); ending.add_child(story_result_body)
	button("한 차례 되돌려 다른 선택",func(): command({"type":"undo"}),ending,true)
	button("새 대국",func(): command({"type":"start","mode":"play","theme":"looking-glass"}),ending)
	button("끝난 판 살펴보기",func(): dismissed_result = str(state.fen); show_page("play"),ending)
	button("처음으로",func(): command({"type":"home"}),ending)
	lesson_list = VBoxContainer.new(); lesson_list.add_theme_constant_override("separation",12); content.add_child(lesson_list); pages.lessons = lesson_list; lesson_list.hide()
	lesson_list.add_child(text("기초 연습",26)); lesson_list.add_child(text("작은 국면에서 목표를 해결한 뒤, 왜 그런 수인지 확인합니다."))
	play = VBoxContainer.new(); play.add_theme_constant_override("separation",12); content.add_child(play); pages.play = play; play.hide()
	lesson_prompt = text("",18); play.add_child(lesson_prompt)
	story_card = card(play); story_card.get_parent().hide()
	story_scene = text("",20); story_card.add_child(story_scene)
	story_paragraph = text("",15); story_card.add_child(story_paragraph)
	var story_controls := HBoxContainer.new(); story_card.add_child(story_controls)
	button("이야기 일지",show_story_log,story_controls)
	manual_reply = CheckButton.new(); manual_reply.text = "한 수씩 확인"; manual_reply.custom_minimum_size.y = 48
	manual_reply.toggled.connect(func(enabled):
		if state.get("autoReply",false) == enabled: command({"type":"auto","enabled":not enabled}))
	story_controls.add_child(manual_reply)
	var views := HBoxContainer.new(); views.add_theme_constant_override("separation",8); play.add_child(views)
	view_2d = button("2D",func(): change_view(false),views)
	view_3d = button("3D",func(): change_view(true),views); view_3d.disabled = true
	angle_button = button("위에서 보기",func():
		board.view_3d.toggle_angle(); board.queue_redraw(); angle_button.text = "비스듬히 보기" if board.view_3d.overhead else "위에서 보기",views)
	arrangement = BoxContainer.new(); arrangement.add_theme_constant_override("separation",20); play.add_child(arrangement)
	board_column = VBoxContainer.new(); board_column.add_theme_constant_override("separation",8); board_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL; board_column.size_flags_stretch_ratio = 1.65; arrangement.add_child(board_column)
	opponent_label = player_strip("상대 · Stockfish",board_column,"bN")
	board = GFChessCoachBoard.new(); board.size_flags_horizontal = Control.SIZE_EXPAND_FILL; board_column.add_child(board)
	player_label = player_strip("나 · 흰 편",board_column,"wN")
	views.reparent(board_column)
	sidebar_column = VBoxContainer.new(); sidebar_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL; arrangement.add_child(sidebar_column)
	var tabs := HBoxContainer.new(); sidebar_column.add_child(tabs)
	for title in ["도움","이야기","기록"]:
		var tab_title: String = title
		sidebar_tabs[title] = button(title,func(): show_sidebar(tab_title),tabs)
		sidebar_tabs[title].size_flags_horizontal = Control.SIZE_EXPAND_FILL
		sidebar_tabs[title].toggle_mode = true
		sidebar_tabs[title].add_theme_stylebox_override("pressed",GFMobileTheme.panel(Color("286477"),Color("6bafc0"),8,12))
		sidebar_tabs[title].add_theme_color_override("font_pressed_color",Color.WHITE)
	board.move_requested.connect(request_move); board.square_selected.connect(select_square)
	sidebar_scroll = ScrollContainer.new(); sidebar_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	sidebar_scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL; sidebar_column.add_child(sidebar_scroll)
	coach = card(sidebar_scroll); coach.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sidebar_scroll.get_child(0).size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var coach_card := coach
	inspection = GFChessPieceInspector.new(); coach_card.add_child(inspection); inspection.hide()
	piece_title = inspection.heading; piece_body = inspection.bio; special_body = inspection.special_body
	inspection.close_requested.connect(func(): detail_open = false; show_sidebar("도움"))
	inspection.analysis_requested.connect(func(): detail_open = false; show_sidebar("도움"); command({"type":"hint"}))
	inspection.preview_requested.connect(func(from,to): board.candidate = {"from":from,"to":to}; board.queue_redraw())
	coach = VBoxContainer.new(); coach.add_theme_constant_override("separation",12); coach_card.add_child(coach)
	coach_title = text("먼저 살펴볼 것",22); coach.add_child(coach_title)
	coach_text = text("",16); coach.add_child(coach_text)
	threat_button = button("공격받는 말 표시",toggle_threats,coach)
	reply_text = text("",14); coach.add_child(reply_text)
	feedback = text("",16); coach.add_child(feedback)
	primary = button("후보 살펴보기",primary_action,coach,true)
	hint_button = button("생각할 순서 · 힌트",func(): command({"type":"hint"}),coach)
	candidate_list = VBoxContainer.new(); candidate_list.add_theme_constant_override("separation",8); coach.add_child(candidate_list)
	candidate_detail = text("",15); coach.add_child(candidate_detail)
	try_button = button("이 수를 직접 두기",func():
		if selected_candidate.has("from"): request_move(selected_candidate.from,selected_candidate.to),coach,true); try_button.hide()
	story_card.get_parent().reparent(coach_card)
	records = VBoxContainer.new(); coach_card.add_child(records); records.hide()
	var tools := HBoxContainer.new(); board_column.add_child(tools)
	button("한 차례 되돌리기",func(): command({"type":"undo"}),tools).size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button("대국 저장",save_game,tools).size_flags_horizontal = Control.SIZE_EXPAND_FILL
	history_label = text("",15); records.add_child(text("착수 기록",20)); records.add_child(history_label)
	coach.add_child(text("Stockfish의 제한된 탐색 후보입니다. 설명은 확인한 규칙·공격 관계를 다룹니다.",12))
	promotion = AcceptDialog.new(); promotion.title = "승격할 말"; promotion.dialog_text = "폰이 끝줄에 도착했습니다. 바꿀 말을 선택하세요."; add_child(promotion)
	for entry in [["퀸","q"],["룩","r"],["비숍","b"],["나이트","n"]]: promotion.add_button(entry[0],false,entry[1])
	promotion.custom_action.connect(func(action):
		promotion.hide(); command({"type":"move","from":pending_promotion.from,"to":pending_promotion.to,"promotion":action}); pending_promotion = {})
	promotion.get_ok_button().hide()
	resized.connect(fit); fit()
	if not OS.has_feature("web"): status_label.text = "Web 전용 시제품입니다. build-chess-coach.py로 만든 Web 주소에서 실행하세요."

func fit() -> void:
	if OS.has_feature("web"):
		get_window().content_scale_size = Vector2i(maxi(320,int(JavaScriptBridge.eval("window.innerWidth"))),maxi(320,int(JavaScriptBridge.eval("window.innerHeight"))))
	if board == null: return
	var width := get_viewport_rect().size.x-32
	arrangement.vertical = width < 900
	board.custom_minimum_size = Vector2(280,minf(width,390) if arrangement.vertical else minf(560,get_viewport_rect().size.y*.60))
	sidebar_column.custom_minimum_size.x = 0 if arrangement.vertical else 340
	sidebar_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED if arrangement.vertical else ScrollContainer.SCROLL_MODE_AUTO
	sidebar_scroll.custom_minimum_size = Vector2.ZERO if arrangement.vertical else Vector2(340,minf(560,width*.53))
	if arrangement.vertical: sidebar_scroll.scroll_vertical = 0
	coach.get_parent().custom_minimum_size.x = 0 if arrangement.vertical else 340
	var parent := home.get_parent() as VBoxContainer
	parent.custom_minimum_size.x = minf(1160,width)

func show_page(id: String) -> void:
	for key in pages: pages[key].visible = key == id
	scroll.scroll_vertical = 0

func _process(delta: float) -> void:
	if not OS.has_feature("web"): return
	timer += delta
	if timer < 0.15: return
	timer = 0
	if session == null:
		if str(JavaScriptBridge.eval("typeof window.chessBridge")) != "object": return
		session = GFGameSession.new(GFChessCoachKit.new()); _build_lessons()
	var next: Dictionary = session.view("learner").state
	if next.is_empty(): return
	var key := str(next.revision)+str(next.engineStatus)+str(next.mode)+str(next.get("saveStatus",""))
	if key == last_key: return
	last_key = key; state = next; refresh()

func _build_lessons() -> void:
	var current: Dictionary = session.view("learner").state
	for entry in current.lessons:
		var id: String = entry.id
		button(entry.title+"  ·  "+entry.topic,func(): command({"type":"start","mode":"lesson","lesson":id}),lesson_list)

func command(value: Dictionary) -> void:
	if session == null: status_label.show(); status_label.text = "준비 중입니다. 잠시 후 다시 눌러 주세요."; return
	var result := session.dispatch("learner",value)
	detail_open = false; inspection.hide(); coach.show()
	selected_candidate = {}; board.candidate = {}; candidate_detail.text = ""; try_button.hide()
	if value.type in ["start","home","undo","move"]: board.clear_selection()
	if value.type == "home": show_page("home")
	if value.type in ["start","undo"]: dismissed_result = ""
	state = session.view("learner").state; refresh()
	if result.error != "": feedback.text = result.error

func request_move(from: String, to: String) -> void:
	var promotions: Array = state.get("legal",[]).filter(func(m): return m.from == from and m.to == to and m.promotion != "")
	if not promotions.is_empty(): pending_promotion = {"from":from,"to":to}; promotion.popup_centered(Vector2i(mini(340,int(get_viewport_rect().size.x)-32),170)); return
	command({"type":"move","from":from,"to":to})

func change_view(enabled: bool) -> void:
	board.set_dimension(enabled); view_3d.disabled = enabled; view_2d.disabled = not enabled; angle_button.visible = enabled

func select_square(square: String) -> void:
	if square.is_empty(): detail_open = false; inspection.hide(); coach.show(); return
	if not OS.has_feature("web"): return
	var info = JSON.parse_string(str(JavaScriptBridge.eval("window.chessBridge.inspect("+JSON.stringify(square)+")")))
	if not info is Dictionary:
		inspection.hide(); coach.show(); return
	inspected_square = square
	display_piece_info(info)

func display_piece_info(info: Dictionary) -> void:
	if str(inspection.info.get("square","")) != str(info.square): sidebar_scroll.scroll_vertical = 0
	inspection.display(info); detail_open = true; show_sidebar("도움")
	board.inspected = str(info.square); board.queue_redraw()

func toggle_threats() -> void:
	board.show_threats = not board.show_threats; threat_button.text = "공격받는 말 숨기기" if board.show_threats else "공격받는 말 표시"; board.queue_redraw()

func primary_action() -> void:
	if state.get("lesson") is Dictionary and state.lesson.done:
		var ids: Array = state.lessons.map(func(l): return l.id); var index := ids.find(state.lesson.id)
		if index+1 < ids.size(): command({"type":"start","mode":"lesson","lesson":ids[index+1]})
		else: command({"type":"home"})
	elif state.turn == "b": command({"type":"reply"})
	else: command({"type":"hint"})

func refresh() -> void:
	if state.is_empty(): return
	if state.mode == "home":
		var content_info: Dictionary = state.get("storyContent",{})
		story_intro_text.text = str(content_info.get("intro",""))+"\n\n"+str(content_info.get("rule",""))
		story_start.disabled = state.engineStatus != "준비됨"
		if state.engineStatus == "실패": story_intro_text.text += "\n\n상대 엔진을 준비하지 못했습니다. 페이지를 새로고침해 다시 시도하세요."
		if not lesson_list.visible and not story_intro.visible: show_page("home")
		status_label.visible = true; status_label.text = "상대 · "+str(state.engineStatus); return
	var themed: bool = state.get("story") is Dictionary
	story_card.get_parent().visible = themed
	if themed:
		story_scene.text = state.story.current.title
		story_paragraph.text = state.story.current.text
		manual_reply.set_pressed_no_signal(not state.autoReply); manual_reply.disabled = state.busy
		if state.story.outcome is Dictionary and dismissed_result != str(state.fen):
			story_result_title.text = state.story.outcome.title
			story_result_body.text = state.story.outcome.text+"\n\n총 "+str(state.history.size())+"회 착수 · 남은 말 "+str(int(state.story.alive))+"개"
			show_page("story_result")
		else: show_page_if_needed()
	else: show_page_if_needed()
	status_label.visible = str(state.get("saveStatus","")) != ""
	opponent_label.text = ("붉은 편" if themed else "상대")+" · Stockfish"+(" · 생각 중" if state.busy and state.turn == "b" else " · 둘 차례" if state.turn == "b" else "")
	player_label.text = str(state.status) if state.over else "나 · 흰 편"+(" · 체크" if state.check and state.turn == "w" else " · 둘 차례" if state.turn == "w" else "")
	status_label.text = str(state.status)+( "  ·  분석 중…" if state.busy else "")
	if themed and str(state.get("saveStatus","")) != "": status_label.text += "  ·  "+str(state.saveStatus)
	board.configure(state)
	if inspection.visible and inspected_square != "": select_square(inspected_square)
	var lesson = state.get("lesson")
	var is_lesson: bool = lesson is Dictionary
	lesson_prompt.visible = is_lesson
	show_sidebar(active_tab)
	lesson_prompt.text = lesson.title+"\n"+lesson.prompt if is_lesson else "흰 편 · 나   /   붉은 편 · 상대" if themed else "상대 수를 본 뒤, 내 대응을 먼저 생각해 보세요."
	coach_title.text = "해결했습니다" if is_lesson and lesson.done else "생각할 순서" if is_lesson else "현재 국면"
	if is_lesson: coach_text.text = "되돌려 다른 선택을 비교하거나 다음 연습으로 넘어가세요." if lesson.done else lesson.hint if lesson.hint != "" else "목표를 읽고 말을 선택하세요.\n막히면 힌트를 한 단계씩 열 수 있습니다."
	else:
		var danger: Array = state.get("threats",[])
		coach_text.text = "내 킹이 체크입니다. 킹 이동·공격 말 잡기·공격선 막기를 확인하세요." if state.check and state.turn == "w" else "① 체크  ② 공격받는 말  ③ 가능한 대응"
		for i in range(mini(2,danger.size())): coach_text.text += "\n"+str(danger[i].text)
	reply_text.text = str(state.lastReply); reply_text.visible = not reply_text.text.is_empty()
	feedback.text = str(state.analysisError) if state.analysisError != "" else str(state.feedback)
	primary.text = "다음 연습" if is_lesson and lesson.done else "상대 계속" if state.turn == "b" else "후보 살펴보기"
	primary.disabled = state.busy or state.over and not is_lesson
	primary.visible = not is_lesson or lesson.done
	hint_button.disabled = state.busy or state.over or state.turn != "w"; hint_button.visible = not is_lesson or not lesson.done
	for child in candidate_list.get_children(): candidate_list.remove_child(child); child.queue_free()
	for entry in state.get("candidates",[]):
		var value: Dictionary = entry
		button(str(int(value.rank))+". "+value.title,func():
			selected_candidate = value; board.candidate = value; board.queue_redraw(); candidate_detail.text = value.detail; try_button.show(),candidate_list)
	var moves := PackedStringArray()
	for index in range(0,state.history.size(),2):
		moves.append(str(index/2+1)+".  "+str(state.history[index])+("    "+str(state.history[index+1]) if index+1 < state.history.size() else ""))
	history_label.text = "\n".join(moves) if not moves.is_empty() else "아직 둔 수가 없습니다."

func show_page_if_needed() -> void:
	if not play.visible and not story_log.visible: show_page("play")

func save_game() -> void:
	if OS.has_feature("web"):
		detail_open = false; show_sidebar("도움")
		var error := str(JavaScriptBridge.eval("window.chessBridge.save()")); feedback.text = "이 브라우저에 저장했습니다." if error == "" else error
func load_game() -> void:
	if not OS.has_feature("web") or session == null: return
	var error := str(JavaScriptBridge.eval("window.chessBridge.load()"))
	if error != "": status_label.text = error
	else: state = session.view("learner").state; refresh()

func show_story_log() -> void:
	for child in story_log.get_children(): story_log.remove_child(child); child.queue_free()
	button("대국으로",func(): show_page("play"),story_log)
	story_log.add_child(text("이야기 일지",26))
	var plate := TextureRect.new(); plate.texture = load("res://games/chess_coach/art/looking_glass/red-queen-alice.jpg")
	plate.expand_mode = TextureRect.EXPAND_IGNORE_SIZE; plate.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED; plate.custom_minimum_size.y = 180; story_log.add_child(plate)
	story_log.add_child(text("원작 삽화 · 앨리스와 붉은 여왕 · John Tenniel",12))
	if state.get("story") is Dictionary:
		for scene in state.story.log:
			var entry := card(story_log); entry.add_child(text(scene.title,20)); entry.add_child(text(scene.text,15))
	show_page("story_log")
