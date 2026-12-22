class_name GFServantsWorkbench
extends Control
var content_path := GFServantsKit.CONFIG_PATH
var flow := GFPlayFlow.new()
var game: GFGameSession
var view_state: Dictionary = {}
var seat := "black"
var selected := "stretch"
var config: Dictionary
var screens: GFServantsScreens
var play_column: VBoxContainer
var after_leave := "home"
var return_screen := "home"
var track: GFServantsRaceView
var hud: Label
var message: Label
var lobby: VBoxContainer
var race_controls: HFlowContainer
var gamepad: GFTouchGamepad
var title: Label
var chat_row: HBoxContainer
const RACE_KEYS = {"race_left":[KEY_LEFT],"race_right":[KEY_RIGHT],"race_up":[KEY_UP],"race_down":[KEY_DOWN],"race_skill":[KEY_A,KEY_J],"race_item":[KEY_S,KEY_E],"gf_pause":[KEY_ESCAPE]}
var previous_scale_size := Vector2i.ZERO
var modal: PanelContainer
var result: Label
var resume: Button
var ready_button: Button
var selection: OptionButton
var code_entry: LineEdit
var chat_entry: LineEdit
var chat_log: Label
var socket: WebSocketPeer
var online := false
var room: Dictionary = {}
var room_code := ""
var token := ""
var pending_action := ""
var seq := 0
var bot_seq := 0
var clock := 0.0
var skill_pending := false
var item_pending := false
var connected := false
var leaving := false
var elapsed_disconnected := 0.0
var dismissed_round := -1
var room_toolbar: HFlowContainer
var last_poll_msec := 0
var sync_pending := false
var last_sequence := -1
var visibility_callback: JavaScriptObject
var music: GFMusicPlayer
var audio_preferences := GFPreferences.new()
var outro_key := ""
var outro_ready := false
var outro_tween: Tween
const OUTRO_SECONDS := 3.2

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	config = JSON.parse_string(FileAccess.get_file_as_string(content_path))
	theme = GFMobileTheme.create()
	GFControls.ensure_defaults()
	GFControls.ensure_profile(RACE_KEYS)
	previous_scale_size = get_window().content_scale_size
	var bg := ColorRect.new(); bg.color = Color.WHITE; bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); add_child(bg)
	var margin := MarginContainer.new(); margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for edge in ["left","right","top","bottom"]: margin.add_theme_constant_override("margin_"+edge,16)
	add_child(margin)
	var column := VBoxContainer.new(); play_column = column; column.add_theme_constant_override("separation",10); margin.add_child(column)
	title = Label.new(); title.text = "여섯 하인 · 사계절 쟁탈 경주"; title.add_theme_font_size_override("font_size",24); title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART; column.add_child(title)
	lobby = VBoxContainer.new(); column.add_child(lobby)
	var row := HFlowContainer.new(); lobby.add_child(row)
	selection = OptionButton.new(); selection.custom_minimum_size.y = 44
	for key in config.characters: selection.add_item(config.characters[key].name)
	selection.item_selected.connect(func(i):
		selected = config.characters.keys()[i]
		if online and connected and room_code != "": _send({"type":"setup","command":{"type":"select","kind":selected}})
		_refresh())
	row.add_child(selection)
	_button("혼자 연습 · AI 상대",_practice,row)
	_button("온라인 방 만들기",func(): _connect("create"),row)
	code_entry = LineEdit.new(); code_entry.text = GFServantsRooms.FIXED_ROOM_CODE; code_entry.editable = false; code_entry.custom_minimum_size = Vector2(180,44); row.add_child(code_entry)
	_button("방 참가",func(): _connect("join"),row)
	ready_button = _button("준비 / 재대전",func(): _send({"type":"ready"}),row); ready_button.hide()
	room_toolbar = HFlowContainer.new(); column.add_child(room_toolbar)
	_button("재접속",_reconnect,room_toolbar)
	_button("방 나가기",_leave,room_toolbar)
	hud = Label.new(); hud.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART; column.add_child(hud)
	track = GFServantsRaceView.new(); track.content_path = content_path; track.size_flags_vertical = Control.SIZE_EXPAND_FILL; column.add_child(track)
	race_controls = HFlowContainer.new(); column.add_child(race_controls)
	_button("메뉴",_pause,race_controls)

	gamepad = GFTouchGamepad.new(); add_child(gamepad)
	gamepad.z_index = 50
	gamepad.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	gamepad.offset_top = -196; gamepad.offset_bottom = -16; gamepad.offset_left = 16; gamepad.offset_right = -16
	gamepad.configure([
		{"id":"race_skill","label":"A","name":"능력","keys":"키 "+GFControls.profile_label("race_skill",RACE_KEYS)},
		{"id":"race_item","label":"B","name":"아이템","keys":"키 "+GFControls.profile_label("race_item",RACE_KEYS)}])
	gamepad.action_pressed.connect(func(action):
		if not flow.blocked():
			if action == "race_skill": skill_pending = true
			if action == "race_item": item_pending = true)
	message = Label.new(); message.add_theme_font_size_override("font_size",15); message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART; column.add_child(message)
	chat_row = HBoxContainer.new(); column.add_child(chat_row)
	chat_entry = LineEdit.new(); chat_entry.placeholder_text = "방 채팅 (Enter 전송)"; chat_entry.size_flags_horizontal = Control.SIZE_EXPAND_FILL; chat_row.add_child(chat_entry)
	chat_entry.text_submitted.connect(func(_text): _chat())
	chat_entry.focus_entered.connect(func(): flow.hold("chat"); _clear_actions())
	chat_entry.focus_exited.connect(func(): flow.release("chat"))
	_button("전송",_chat,chat_row)
	chat_log = Label.new(); chat_log.add_theme_font_size_override("font_size",15); column.add_child(chat_log)
	var center := CenterContainer.new(); center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); center.mouse_filter = Control.MOUSE_FILTER_IGNORE; center.z_index = 100; add_child(center)
	modal = PanelContainer.new(); modal.custom_minimum_size.x = minf(420,maxf(300,get_viewport_rect().size.x-32))
	var style := StyleBoxFlat.new(); style.bg_color = Color("203a42"); style.set_corner_radius_all(12); style.set_content_margin_all(24); modal.add_theme_stylebox_override("panel",style); center.add_child(modal)
	var content := VBoxContainer.new(); content.add_theme_constant_override("separation",12); modal.add_child(content)
	result = Label.new(); result.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER; result.add_theme_font_size_override("font_size",26); content.add_child(result)
	resume = _button("계속하기",_pause,content)
	_button("다시 선택 / 재대전",_retry,content)
	modal.hide()
	var input := GFGameInput.new(); input.flow = flow; input.actions = RACE_KEYS.keys()
	input.action_pressed.connect(func(action):
		if action == "gf_pause": _pause()
		elif not flow.blocked():
			if action == "race_skill": skill_pending = true
			if action == "race_item": item_pending = true)
	add_child(input)
	get_window().focus_entered.connect(func(): sync_pending = true)
	get_window().focus_exited.connect(_clear_actions)
	if OS.has_feature("web"):
		visibility_callback = JavaScriptBridge.create_callback(func(_args): sync_pending = true)
		var document := JavaScriptBridge.get_interface("document")
		document.addEventListener("visibilitychange",visibility_callback)
	column.move_child(race_controls,0)
	column.move_child(message,2)
	_load_token()
	screens = GFServantsScreens.new(); screens.config = config; add_child(screens)
	music = GFMusicPlayer.new(); add_child(music)
	audio_preferences.path = "user://servants-audio.cfg"
	audio_preferences.values.sound = true; audio_preferences.values.volume = 0.8
	audio_preferences.load_settings()
	var audio: Dictionary = config.get("music",{})
	var music_error := music.configure(str(audio.get("stream","")),float(audio_preferences.values.music_volume))
	if not music_error.is_empty(): screens.notice.text = music_error
	music.set_enabled(audio_preferences.values.music)
	track.feedback.sound_enabled = audio_preferences.values.sound
	track.feedback.effects_volume = audio_preferences.values.volume
	track.feedback.gain_db = -6
	screens.effects_volume.set_value_no_signal(audio_preferences.values.volume*100)
	screens.music_volume.set_value_no_signal(audio_preferences.values.music_volume*100)
	_refresh_audio_labels()
	screens.intent.connect(_screen_intent)
	get_window().size_changed.connect(_fit_window)
	_fit_window()
	_show_screen("home")
	_refresh()

func _button(text: String, callback: Callable, parent: Node) -> Button:
	var button := Button.new(); button.text = text; button.custom_minimum_size = Vector2(48,48); button.focus_mode = Control.FOCUS_NONE; button.pressed.connect(callback); parent.add_child(button); return button

func _clear_actions() -> void:
	skill_pending = false; item_pending = false
	if gamepad != null: gamepad.reset(); gamepad.enabled = false

func _practice() -> void:
	_reset_outro()
	if online:
		message.text = "먼저 방에서 나가 주세요."
		return
	game = GFGameSession.new(GFServantsKit.new(content_path))
	game.dispatch("black",{"type":"select","kind":selected})
	game.dispatch("white",{"type":"select","kind":"stout" if selected != "stout" else "stretch"})
	game.dispatch("authority",{"type":"start"})
	seat = "black"; seq = 0; bot_seq = 0; skill_pending = false; item_pending = false
	flow.start(); modal.hide(); _show_play(); _refresh()

func _process(delta: float) -> void:
	var now := Time.get_ticks_msec()
	if last_poll_msec > 0 and now-last_poll_msec > 1000: sync_pending = true
	last_poll_msec = now
	if socket != null:
		socket.poll()
		var open := socket.get_ready_state() == WebSocketPeer.STATE_OPEN
		if open and not connected:
			connected = true
			if pending_action == "resume": _send({"type":"resume","code":room_code,"token":token})
			elif pending_action == "join": _send({"type":"join","code":code_entry.text.strip_edges()})
			else: _send({"type":"create"})
		var latest: Dictionary = {}
		var polled_socket := socket
		while socket != null and socket == polled_socket and socket.get_ready_state() == WebSocketPeer.STATE_OPEN and socket.get_available_packet_count() > 0:
			var value = JSON.parse_string(socket.get_packet().get_string_from_utf8())
			if not value is Dictionary: continue
			if value.get("type") == "state":
				if int(value.get("sequence",-1)) > int(latest.get("sequence",-1)): latest = value
			else:
				if value.get("type") in ["welcome","left"]: latest = {}
				_receive(value)
		if socket != null and socket == polled_socket and not latest.is_empty(): _receive(latest)
		if connected and sync_pending:
			sync_pending = false
			_send({"type":"sync"})
		if socket != null and socket.get_ready_state() == WebSocketPeer.STATE_CLOSED and online:
			if connected:
				connected = false; flow.prepare(); _refresh()
			message.text = "접속이 끊겼습니다. 재접속 버튼으로 기존 경기에 복귀하세요."; leaving = false
			if screens != null: _show_screen("room"); screens.notice.text = "연결이 끊겼습니다. 다시 연결해 주세요."
	gamepad.enabled = flow.phase == GFPlayFlow.Phase.PLAYING and flow.holds.is_empty()
	if flow.phase != GFPlayFlow.Phase.PLAYING: return
	clock += delta
	if clock < 0.05: return
	var dt := minf(clock,0.1); clock = 0
	var axis := track.layout.input_axis(Input.get_vector("race_left","race_right","race_up","race_down") + gamepad.axis)
	if not flow.holds.is_empty(): axis = Vector2.ZERO; skill_pending = false; item_pending = false
	seq += 1
	var command := {"type":"input","seq":seq,"x":clampf(axis.x,-1,1),"y":clampf(axis.y,-1,1),"skill":skill_pending,"item":item_pending}
	skill_pending = false; item_pending = false
	if online:
		if connected: _send({"type":"input","round":room.get("round",0),"command":command})
	elif game != null:
		game.dispatch(seat,command)
		bot_seq += 1
		var bot: Dictionary = game.view("white").state.racers.white
		game.dispatch("white",_practice_bot_input(bot))
		game.advance(dt)
		view_state = game.view(seat).state
		_refresh()

func _practice_bot_input(bot: Dictionary) -> Dictionary:
	var target := -65.0 if int(bot.x/500) % 2 == 0 else 65.0
	return {"type":"input","seq":bot_seq,"x":1.0,"y":clampf((target-bot.y)/30,-1,1),"skill":bot.cooldown <= 0,"item":not str(bot.get("item","")).is_empty()}

func _refresh() -> void:
	if hud == null: return
	if view_state.is_empty() or not view_state.get("finished",false): _reset_outro()
	if not online and game != null: view_state = game.view(seat).state
	var playing: bool = not view_state.is_empty() and view_state.started and not view_state.finished and (not online or (connected and room.get("phase") == "playing"))
	lobby.hide()
	room_toolbar.hide()
	selection.disabled = online and playing
	ready_button.visible = online and connected and not playing and not room_code.is_empty()
	title.hide()
	gamepad.visible = playing
	chat_row.hide()
	chat_log.hide()
	if screens != null:
		screens.resume_room_button.visible = not token.is_empty()
		screens.sound_button.text = "효과음: "+("켜짐" if track.feedback.sound_enabled else "꺼짐")
		screens.menu_chat.visible = online
		screens.menu_chat.get_meta("input_row").visible = online
		screens.reconnect_button.visible = online and not connected
		if not room.is_empty(): screens.room_state(room,seat)
	gamepad.enabled = playing and flow.phase == GFPlayFlow.Phase.PLAYING and flow.holds.is_empty()
	if view_state.is_empty():
		gamepad.set_status("race_skill","준비",false)
		gamepad.set_status("race_item","없음",false)
		track.playing = false
		hud.text = config.characters[selected].description
		message.text = "캐릭터를 고르고 연습하거나 방을 만드세요. 방향키/스틱 이동 · A 능력 · S 아이템"
		return
	track.state = view_state; track.viewer = seat
	track.playing = flow.phase == GFPlayFlow.Phase.PLAYING
	var me: Dictionary = view_state.racers[seat]
	var rival: Dictionary = view_state.racers["white" if seat == "black" else "black"]
	var item: String = "없음" if me.item == "" else config.items[me.item].name
	var enemy_item: String = "비공개"
	if rival.has("item"): enemy_item = "없음" if rival.item == "" else config.items[rival.item].name
	var needs_water: bool = config.characters[me.kind].ability.get("requires_resource","") == "water" and not me.water
	gamepad.set_status("race_skill","물 필요" if needs_water else "준비" if me.cooldown <= 0 else "%.1f초"%me.cooldown,playing and me.cooldown <= 0 and not needs_water,{"stretch":"boot","stout":"water","listener":"ear","frost":"snow"}[me.kind],float(me.cooldown)/float(config.characters[me.kind].ability.cooldown))
	var opening: bool = me.get("opening",0.0) > 0
	gamepad.set_status("race_item","개봉 중…" if opening else item,playing and me.item != "","box" if opening else me.item if me.item != "" else "bag",float(me.get("opening",0.0))/float(config.box_open_seconds))
	var climate_effect := ""
	if me.kind == "frost": climate_effect = " · 냉기로 둔화" if _season(me.x).id == "summer" else " · 열기로 가속" if _season(me.x).id == "winter" else ""
	hud.text = "남은 %.0f초%s" % [maxf(0,view_state.duration-view_state.time),climate_effect]
	if me.kind == "listener": hud.text += "\n상대 아이템: "+enemy_item
	message.text = me.notice if me.notice != "" else "앞으로 이동하며 아이템 상자를 획득하세요."
	if online:
		var both: bool = room.get("players",{}).size() == 2
		for p in room.get("players",{}).values(): both = both and p.connected
		if not both: message.text = "방 %s · 상대 연결 대기 / 경기 시간 정지"%room_code
		elif room.phase != "playing" and room.phase != "finished": message.text = "방 %s · 나 %s / 상대 %s · 두 사람 모두 준비하면 시작"%[room_code,"준비" if room.players[seat].ready else "대기","준비" if room.players["white" if seat == "black" else "black"].ready else "대기"]
	if view_state.finished and (not online or dismissed_round != int(room.get("round",0))):
		flow.finish(); modal.hide(); resume.hide()
		var key := "%s:%d:%.5f:%s"%[room_code,int(room.get("round",0)),float(view_state.time),str(view_state.winner)]
		if outro_key != key: _begin_outro(key)
		gamepad.hide()
		if not outro_ready:
			hud.text = ""
			message.text = "제한시간 종료 · 거리 판정" if view_state.get("finish_reason","") == "timeout" else "동시에 결승선 통과" if view_state.winner == "" else "내가 먼저 결승선 통과" if view_state.winner == seat else "상대가 먼저 결승선 통과"
			return
		result.text = ("무승부" if view_state.winner == "" else "승리" if view_state.winner == seat else "패배")+"\n기록 %.1f초"%view_state.time
		if screens != null:
			screens.result_label.text = "무승부" if view_state.winner == "" else "1위 · 승리" if view_state.winner == seat else "2위 · 패배"
			var reason := "제한시간 종료 · 이동 거리 판정" if view_state.get("finish_reason","") == "timeout" else "발밑 기준점의 결승선 통과 순서"
			screens.result_detail.text = "%s\n경기 시간 %.2f초 · 거리 차 %.1f\n내 남은 거리 %.1f"%[reason,view_state.time,float(view_state.get("finish_gap",absf(me.x-rival.x))),maxf(0,view_state.length-me.x)]
			if screens.route != "result" or not screens.visible: _show_screen("result")
			modal.hide()

func _reset_outro() -> void:
	if outro_tween != null: outro_tween.kill()
	outro_tween = null; outro_key = ""; outro_ready = false

func _begin_outro(key: String) -> void:
	_reset_outro()
	outro_key = key
	_show_play(); gamepad.hide()
	outro_tween = create_tween()
	outro_tween.tween_interval(OUTRO_SECONDS)
	outro_tween.tween_callback(func():
		if outro_key != key: return
		outro_ready = true
		_refresh())

func _season(x: float) -> Dictionary:
	return GFServantsKit.season_at(config,x)

func _pause() -> void:
	if screens != null and screens.visible and screens.route == "menu":
		_screen_intent("continue",""); return
	if flow.phase == GFPlayFlow.Phase.PLAYING:
		if not online: flow.pause()
		_show_screen("menu")
	elif flow.phase == GFPlayFlow.Phase.PAUSED:
		flow.start(); _show_play()
	_refresh()

func _retry() -> void:
	modal.hide()
	if online:
		dismissed_round = int(room.get("round",0)); view_state = {}; flow.prepare(); lobby.show(); ready_button.show(); _refresh()
	else: game = null; view_state = {}; track.state = {}; flow.prepare(); _refresh()

func _endpoint() -> String:
	if OS.has_feature("web"):
		var protocol: String = JavaScriptBridge.eval("window.location.protocol")
		var host: String = JavaScriptBridge.eval("window.location.host")
		return ("wss://" if protocol == "https:" else "ws://")+host+"/race-rooms"
	return "ws://127.0.0.1:8891"

func _connect(action: String) -> void:
	if online:
		message.text = "기존 방에서 나간 뒤 참가해 주세요."
		return
	game = null; view_state = {}; flow.prepare(); online = true; pending_action = action; connected = false; room = {}; room_code = ""; token = ""; leaving = false
	socket = _new_socket()
	var error := socket.connect_to_url(_endpoint())
	message.text = "방 서버에 연결 중…" if error == OK else "방 서버에 연결하지 못했습니다."
	if error != OK: online = false; socket = null

func _new_socket() -> WebSocketPeer:
	var peer := WebSocketPeer.new()
	peer.inbound_buffer_size = 4*1024*1024
	peer.max_queued_packets = 1024
	peer.heartbeat_interval = 5
	return peer

func _send(value: Dictionary) -> void:
	if socket != null and socket.get_ready_state() == WebSocketPeer.STATE_OPEN: socket.send_text(JSON.stringify(value))

func _receive(value: Dictionary) -> void:
	match value.get("type",""):
		"welcome":
			room_code = value.code; seat = value.seat; token = value.token; last_sequence = -1; _save_token()
			if screens != null: _show_screen("room")
			if pending_action != "resume":
				dismissed_round = -1
				_send({"type":"setup","command":{"type":"select","kind":selected}})
		"state":
			if int(value.get("sequence",-1)) <= last_sequence: return
			last_sequence = int(value.sequence)
			room = value; room_code = value.code; view_state = value.game.state
			seq = maxi(seq,int(view_state.racers[seat].get("last_seq",-1)))
			if value.phase == "playing":
				flow.start(); modal.hide(); resume.hide()
				if screens != null and screens.route in ["home","characters","friends","room","result"]: _show_play()
			else: flow.prepare()
			chat_log.text = ""
			for entry in value.chat.slice(-2): chat_log.text += ("나" if entry.seat == seat else "상대")+": "+entry.text+"\n"
			_refresh()
		"left":
			if socket != null: socket.close()
			socket = null; online = false; connected = false; leaving = false; room = {}; room_code = ""; token = ""; view_state = {}; track.state = {}; flow.prepare(); _save_token(); _refresh(); _show_screen(after_leave)
		"error":
			message.text = str(value.message)
			if screens != null: screens.notice.text = str(value.message)

func _reconnect() -> void:
	if room_code.is_empty() or token.is_empty():
		message.text = "이 탭에 저장된 재접속 정보가 없습니다."
		return
	if socket != null and socket.get_ready_state() == WebSocketPeer.STATE_OPEN:
		sync_pending = true; message.text = "연결된 방의 최신 상태를 다시 요청합니다."
		return
	online = true; connected = false; pending_action = "resume"; leaving = false
	socket = _new_socket(); socket.connect_to_url(_endpoint())

func _leave() -> void:
	if connected and room_code != "":
		leaving = true; _send({"type":"leave"}); message.text = "퇴장 확인 중…"
	else:
		if socket != null: socket.close()
		socket = null; online = false; leaving = false; room_code = ""; token = ""; _save_token(); game = null; view_state = {}; track.state = {}; flow.prepare(); _refresh()

func _chat() -> void:
	var text := chat_entry.text.strip_edges()
	if text != "" and connected: _send({"type":"chat","text":text}); chat_entry.clear(); chat_entry.release_focus()

func _save_token() -> void:
	if OS.has_feature("web"):
		JavaScriptBridge.eval("sessionStorage.setItem('gf-servants-room',"+JSON.stringify(JSON.stringify({"code":room_code,"token":token}))+ ")")

func _load_token() -> void:
	if OS.has_feature("web"):
		var text = JavaScriptBridge.eval("sessionStorage.getItem('gf-servants-room') || ''")
		var data = JSON.parse_string(str(text))
		if data is Dictionary: room_code = str(data.get("code","")); token = str(data.get("token",""))

func _exit_tree() -> void:
	get_window().content_scale_size = previous_scale_size
	if visibility_callback != null and OS.has_feature("web"): JavaScriptBridge.get_interface("document").removeEventListener("visibilitychange",visibility_callback)
	if socket != null: socket.close()

func _show_screen(route: String) -> void:
	if screens == null: return
	_clear_actions(); flow.hold("screen"); modal.hide(); play_column.hide(); gamepad.hide()
	screens.show_screen(route)

func _show_play() -> void:
	if screens == null: return
	screens.hide(); play_column.show(); gamepad.show(); flow.release("screen"); flow.release("chat"); modal.hide()

func _screen_intent(action: String, value: String) -> void:
	if music != null: music.unlock()
	match action:
		"choose":
			if online:
				screens.notice.text = "친구 방에서 나간 뒤 새 경기를 시작해 주세요."; return
			screens.mode = value; _show_screen("characters")
		"select": selected = value; screens.select_character(value)
		"confirm_character":
			if screens.mode == "practice": _practice()
			elif online:
				_send({"type":"setup","command":{"type":"select","kind":selected}}); _show_screen("room")
			else: _show_screen("friends")
		"create", "join":
			if action == "join":
				var code := value.strip_edges().to_lower()
				if code != GFServantsRooms.FIXED_ROOM_CODE: screens.notice.text = "방 코드는 oci입니다."; return
				code_entry.text = code
			_connect(action); _show_screen("room"); screens.room_label.text = "연결 중…"; screens.room_ready.disabled = true
		"ready": _send({"type":"ready"})
		"copy":
			if not room_code.is_empty(): DisplayServer.clipboard_set(room_code); screens.notice.text = "방 코드를 복사했습니다."
		"reconnect": _show_screen("room"); _reconnect()
		"help", "settings", "story": return_screen = screens.route; _show_screen(action)
		"sound":
			track.feedback.sound_enabled = not track.feedback.sound_enabled
			screens.sound_button.text = "효과음: "+("켜짐" if track.feedback.sound_enabled else "꺼짐")
			audio_preferences.values.sound = track.feedback.sound_enabled; _save_audio()
		"music": music.set_enabled(not music.enabled); audio_preferences.values.music = music.enabled; _save_audio()
		"music_volume": music.set_level(float(value)); audio_preferences.values.music_volume = music.level; _save_audio()
		"effects_volume":
			track.feedback.effects_volume = clampf(float(value),0,1)
			audio_preferences.values.volume = track.feedback.effects_volume; _save_audio()
		"continue":
			if not online and game != null: flow.start()
			_show_play(); _refresh()
		"rematch":
			if online:
				_retry(); _show_screen("room"); _send({"type":"ready"})
			else: _practice()
		"change_character":
			_retry(); screens.mode = "friends" if online else "practice"; _show_screen("characters")
		"exit", "leave":
			after_leave = "home"
			if online:
				_leave()
				if online: screens.notice.text = "방에서 나가는 중…"
				else: _show_screen("home")
			else:
				game = null; view_state = {}; track.state = {}; flow.prepare(); _show_screen("home")
		"chat":
			if connected and not value.strip_edges().is_empty(): _send({"type":"chat","text":value.strip_edges()})
		"chat_focus": flow.hold("chat"); _clear_actions()
		"chat_blur": flow.release("chat")
		"back":
			match screens.route:
				"characters": _show_screen("home")
				"friends": _show_screen("characters")
				"room": _screen_intent("leave","")
				"help", "settings", "story": _show_screen(return_screen)
				"menu": _screen_intent("continue","")
				_: _show_screen("home")

func _save_audio() -> void:
	var error := audio_preferences.commit(audio_preferences.values)
	if not error.is_empty(): screens.notice.text = error
	_refresh_audio_labels()

func _refresh_audio_labels() -> void:
	var available := music.stream != null
	screens.music_button.text = "배경음악: "+(("켜짐" if music.enabled else "꺼짐") if available else "없음")
	screens.music_button.disabled = not available
	screens.music_volume.editable = available
	screens.sound_button.text = "효과음: "+("켜짐" if track.feedback.sound_enabled else "꺼짐")

func _fit_window() -> void:
	if not OS.has_feature("web"): return
	var width := int(JavaScriptBridge.eval("window.innerWidth"))
	var height := int(JavaScriptBridge.eval("window.innerHeight"))
	var logical := Vector2i(maxi(320,width),maxi(320,height))
	if get_window().content_scale_size != logical: get_window().content_scale_size = logical
	var values = JSON.parse_string(str(JavaScriptBridge.eval("JSON.stringify((()=>{let d=document.createElement('div');d.style.cssText='position:fixed;visibility:hidden;padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left)';document.body.appendChild(d);let s=getComputedStyle(d),v=[s.paddingLeft,s.paddingTop,s.paddingRight,s.paddingBottom].map(v=>parseFloat(v)||0);d.remove();return v;})())")))
	if values is Array and values.size() == 4 and screens != null:
		screens.set_safe_insets(Vector4(values[0],values[1],values[2],values[3]))
		gamepad.offset_top = -196-values[3]; gamepad.offset_bottom = -16-values[3]
