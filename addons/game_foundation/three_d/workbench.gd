class_name GFWorkbench3D
extends Control
## Small 3D host; input, settings, lifecycle and storage use existing Foundation services.
@export var content_path = "res://examples/three_d/sports.json"
@export var save_namespace = ""
@export var auto_start = false
var config: Dictionary
var arena: GFArena3D
var viewport: SubViewport
var flow = GFPlayFlow.new()
var preferences = GFPreferences.new()
var status: Label
var hint: Label
var title: Label
var start_button: Button
var pause_button: Button
var kick_button: Button
var _saved_path = ""

func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var loaded = GFContent3D.load_pack(content_path)
	if not loaded.errors.is_empty():
		var error = Label.new()
		error.text = str(loaded.errors)
		add_child(error)
		return
	config = loaded.data
	_saved_path = "user://content3d_" + (str(config.id) + (":" + save_namespace if save_namespace != "" else "")).sha256_text() + ".json"
	if FileAccess.file_exists(_saved_path):
		var custom = GFContent3D.load_pack(_saved_path)
		if custom.errors.is_empty(): config = custom.data
	preferences.load_settings()
	GFControls.apply(preferences.values.bindings)
	var theme = Theme.new()
	theme.default_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	theme.default_font_size = 17
	self.theme = theme
	var background = ColorRect.new()
	background.color = Color("101b26")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var margin = MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]: margin.add_theme_constant_override("margin_" + side, 18)
	add_child(margin)
	var column = VBoxContainer.new()
	column.add_theme_constant_override("separation", 10)
	margin.add_child(column)
	var header = HBoxContainer.new()
	column.add_child(header)
	title = Label.new()
	title.text = config.title
	title.add_theme_font_size_override("font_size", 26)
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)
	var view_button = _button("가까이 보기", func(): pass, header)
	view_button.pressed.connect(func():
		arena.set_close_view(not arena.close_view)
		view_button.text = "전체 보기" if arena.close_view else "가까이 보기")
	_button("캐릭터·규칙", _open_editor, header)
	var viewport_container = SubViewportContainer.new()
	viewport_container.stretch = true
	viewport_container.size_flags_vertical = Control.SIZE_EXPAND_FILL
	viewport_container.custom_minimum_size = Vector2(480, 320)
	column.add_child(viewport_container)
	viewport = SubViewport.new()
	viewport.size = Vector2i(1100, 650)
	viewport.own_world_3d = true
	viewport.msaa_3d = Viewport.MSAA_2X
	viewport.process_mode = Node.PROCESS_MODE_PAUSABLE
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	viewport_container.add_child(viewport)
	var bar = HBoxContainer.new()
	bar.add_theme_constant_override("separation", 10)
	column.add_child(bar)
	start_button = _button("플레이", _start, bar)
	pause_button = _button("일시정지", _pause, bar)
	kick_button = _button("킥 [" + GFControls.key_label("gf_primary", preferences.values.bindings) + "]", _kick, bar)
	_button("다시 시작", _restart, bar)
	_button("진행 저장", _save_game, bar)
	_button("이어 하기", _load_game, bar)
	status = Label.new()
	status.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	status.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	bar.add_child(status)
	var touch = HBoxContainer.new()
	touch.add_theme_constant_override("separation", 6)
	column.add_child(touch)
	for entry in [["←", Vector2.LEFT], ["↑", Vector2.UP], ["↓", Vector2.DOWN], ["→", Vector2.RIGHT]]:
		var button = _button(entry[0], func(): pass, touch)
		var direction: Vector2 = entry[1]
		button.button_down.connect(func(): arena.actor.touch_axis = direction if not flow.blocked() else Vector2.ZERO)
		button.button_up.connect(func(): arena.actor.touch_axis = Vector2.ZERO)
	var controls = Label.new()
	controls.text = "WASD / 방향키 이동 · " + GFControls.key_label("gf_interact", preferences.values.bindings) + " 안내자 · Esc 정지"
	controls.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	touch.add_child(controls)
	hint = Label.new()
	hint.text = "플레이를 누른 뒤 공 가까이에서 킥하세요. 오른쪽 골문이 목표입니다."
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	hint.custom_minimum_size.y = 30
	column.add_child(hint)
	var credits = Label.new()
	credits.text = "3D 실험 · KayKit Adventurers 1.0 / Kay Lousberg · CC0"
	credits.add_theme_font_size_override("font_size", 13)
	credits.modulate = Color("94adb5")
	column.add_child(credits)
	_build_arena()
	flow.changed.connect(_sync)
	var input = GFGameInput.new()
	input.flow = flow
	input.action_pressed.connect(_on_action)
	add_child(input)
	_sync()
	if auto_start: _start()

func _button(text: String, callback: Callable, parent: Node) -> Button:
	var button = Button.new()
	button.text = text
	var style = StyleBoxFlat.new()
	style.bg_color = Color("235d68") if text.begins_with("플레이") or text.begins_with("킥") else Color("283e50")
	style.set_corner_radius_all(5)
	style.content_margin_left = 14
	style.content_margin_right = 14
	button.add_theme_stylebox_override("normal", style)
	var hover = style.duplicate()
	hover.bg_color = style.bg_color.lightened(0.16)
	button.add_theme_stylebox_override("hover", hover)
	button.add_theme_stylebox_override("pressed", hover)
	button.add_theme_color_override("font_color", Color("ecf4ef"))
	button.add_theme_color_override("font_hover_color", Color.WHITE)
	button.custom_minimum_size = Vector2(70, 40)
	button.pressed.connect(callback)
	parent.add_child(button)
	return button

func _build_arena() -> void:
	if arena != null:
		viewport.remove_child(arena)
		arena.queue_free()
	arena = GFArena3D.new()
	arena.config = config
	viewport.add_child(arena)
	arena.sports.message.connect(func(text): hint.text = text)
	arena.sports.game.occurred.connect(func(event):
		if event.type == "match_finished":
			hint.text = "목표 득점 달성! 다시 시작할 수 있습니다." if event.won else "시간이 끝났습니다. 다시 도전해 보세요."
			flow.finish())
	arena.sports.game.changed.connect(_update_status)
	_update_status()

func _update_status() -> void:
	var state = arena.sports.game.view("player").state
	status.text = "득점 %s / %s · %s초" % [state.score, int(state.target_score), ceili(state.remaining)]

func _sync() -> void:
	get_tree().paused = flow.blocked()
	if arena != null: arena.actor.touch_axis = Vector2.ZERO
	start_button.visible = flow.phase == GFPlayFlow.Phase.READY
	pause_button.disabled = flow.phase in [GFPlayFlow.Phase.READY, GFPlayFlow.Phase.FINISHED]
	pause_button.text = "재개" if flow.phase == GFPlayFlow.Phase.PAUSED else "일시정지"
	kick_button.disabled = flow.blocked()

func _start() -> void:
	flow.start()
	hint.text = "공 가까이에서 킥하세요. 오른쪽 골문이 목표입니다."

func _pause() -> void:
	if flow.phase == GFPlayFlow.Phase.PLAYING: flow.pause()
	elif flow.phase == GFPlayFlow.Phase.PAUSED: flow.start()

func _restart() -> void:
	get_tree().paused = false
	_build_arena()
	flow.prepare()
	hint.text = "플레이를 누르면 새 경기가 시작됩니다."
	if auto_start: _start()

func _kick() -> void:
	if flow.blocked(): return
	var response = arena.sports.kick()
	if response != "": hint.text = response

func _on_action(action: String) -> void:
	if action == "gf_pause": _pause()
	elif not flow.blocked() and action == "gf_primary": _kick()
	elif not flow.blocked() and action == "gf_interact":
		hint.text = config.guide_text if arena.actor.position.distance_to(arena.guide.position) < 3 else "안내자 가까이에서 대화하세요."

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and is_node_ready() and preferences.values.autopause and not flow.blocked(): flow.pause()

func _exit_tree() -> void:
	get_tree().paused = false

func _open_editor() -> void:
	flow.hold("editor3d")
	var dialog = ConfirmationDialog.new()
	dialog.title = "캐릭터·규칙"
	dialog.min_size = Vector2i(480, 440)
	dialog.process_mode = Node.PROCESS_MODE_ALWAYS
	dialog.ok_button_text = "적용 후 새로 시작"
	dialog.cancel_button_text = "닫기"
	var fields = VBoxContainer.new()
	fields.add_theme_constant_override("separation", 10)
	dialog.add_child(fields)
	var edits: Dictionary = {}
	for entry in [["player_name", "플레이어 이름"], ["guide_text", "안내자 대사"]]:
		var label = Label.new()
		label.text = entry[1]
		fields.add_child(label)
		var edit = LineEdit.new()
		edit.text = config[entry[0]]
		fields.add_child(edit)
		edits[entry[0]] = edit
	var choice = OptionButton.new()
	choice.add_item("모험가")
	choice.add_item("마법사")
	choice.select(0 if config.model == "rogue" else 1)
	fields.add_child(choice)
	for entry in [["player_speed", "이동 속도", 1, 10], ["target_score", "목표 득점", 1, 20], ["duration", "경기 시간", 10, 600], ["kick_strength", "킥 세기", 2, 18]]:
		var row = HBoxContainer.new()
		fields.add_child(row)
		var label = Label.new()
		label.text = entry[1]
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var edit = SpinBox.new()
		edit.min_value = entry[2]
		edit.max_value = entry[3]
		edit.value = config[entry[0]]
		row.add_child(edit)
		edits[entry[0]] = edit
	var close = func():
		flow.release("editor3d")
		dialog.queue_free()
	dialog.canceled.connect(close)
	dialog.close_requested.connect(close)
	dialog.confirmed.connect(func():
		var candidate = config.duplicate(true)
		for key in edits: candidate[key] = edits[key].text if edits[key] is LineEdit else edits[key].value
		candidate.model = "rogue" if choice.selected == 0 else "mage"
		var errors = GFContent3D.validate(candidate)
		if not errors.is_empty():
			hint.text = str(errors[0])
			close.call()
			return
		var error = GFStorage.write_json(_saved_path, candidate)
		if error == "":
			config = candidate
			_restart()
		else: hint.text = error
		close.call())
	add_child(dialog)
	dialog.popup_centered(Vector2i(500, 480))

func _progress_path() -> String:
	return "user://match3d_" + (str(config.id) + (":" + save_namespace if save_namespace != "" else "")).sha256_text() + ".json"

func _save_game() -> void:
	var error = GFStorage.write_json(_progress_path(), arena.sports.game.snapshot())
	hint.text = "진행을 저장했습니다." if error == "" else error

func _load_game() -> void:
	var loaded = GFStorage.read_json(_progress_path())
	if loaded.error != "":
		hint.text = loaded.error
		return
	if not loaded.data is Dictionary:
		hint.text = "저장 객체가 올바르지 않습니다."
		return
	var error = arena.sports.game.restore(loaded.data)
	if error != "":
		hint.text = error
		return
	if arena.sports.game.view("player").state.finished: flow.finish()
	else: flow.start()
	hint.text = "진행을 복원했습니다."
