class_name GFStudioRuntime
extends Control
## Playable Studio adventure. GFWorld owns movement/collision; GFSession owns story/save state.
var manifest: Dictionary = {}
var session := GFSession.new()
var flow := GFPlayFlow.new()
var images: Dictionary = {}
var base_url := ""
var project_id := ""
var viewport: SubViewport
var world: GFStudioWorld
var title: Label
var line: Label
var choices: VBoxContainer
var notice: Label
var status: Label
var stage: Control
var dialogue_panel: GFDialoguePanel
var result_panel: PanelContainer
var result_text: Label
var resume_button: Button
var pause_button: Button
var interact_button: Button
var movement_controls: HFlowContainer

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var ui_theme := Theme.new()
	ui_theme.default_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	ui_theme.default_font_size = 19
	ui_theme.set_color("font_color", "Label", Color("f0f4f8"))
	ui_theme.set_color("font_color", "Button", Color("f0f4f8"))
	ui_theme.set_color("font_hover_color", "Button", Color.WHITE)
	ui_theme.set_color("font_pressed_color", "Button", Color.WHITE)
	theme = ui_theme
	GFControls.ensure_defaults()
	var margin := MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]: margin.add_theme_constant_override("margin_" + side, 12)
	add_child(margin)
	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 8)
	margin.add_child(column)
	var bar := HFlowContainer.new()
	column.add_child(bar)
	title = Label.new()
	title.text = "프로젝트를 불러오는 중…"
	bar.add_child(title)
	pause_button = _button("일시정지", _pause, bar)
	_button("진행 저장", _save, bar)
	_button("이어 하기", _restore, bar)
	_button("다시 시작", _restart, bar)
	status = Label.new()
	status.add_theme_font_size_override("font_size", 16)
	column.add_child(status)
	stage = Control.new()
	stage.size_flags_vertical = Control.SIZE_EXPAND_FILL
	stage.custom_minimum_size.y = 200
	column.add_child(stage)
	var container := SubViewportContainer.new()
	container.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	container.stretch = true
	stage.add_child(container)
	viewport = SubViewport.new()
	viewport.size = Vector2i(960, 500)
	viewport.world_2d = World2D.new()
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	container.add_child(viewport)
	viewport.size_changed.connect(_fit_world)
	dialogue_panel = GFDialoguePanel.new()
	stage.add_child(dialogue_panel)
	line = dialogue_panel.line
	choices = dialogue_panel.choices
	dialogue_panel.selected.connect(_choose)
	dialogue_panel.dismissed.connect(_close_dialogue)
	dialogue_panel.hide()
	var controls := HFlowContainer.new()
	movement_controls = controls
	column.add_child(controls)
	for entry in [["←", Vector2.LEFT], ["↑", Vector2.UP], ["↓", Vector2.DOWN], ["→", Vector2.RIGHT]]:
		var button := _button(entry[0], func(): pass, controls)
		var direction: Vector2 = entry[1]
		button.button_down.connect(func():
			if world != null and not flow.blocked(): world.actor.touch_axis = direction)
		button.button_up.connect(func():
			if world != null: world.actor.touch_axis = Vector2.ZERO)
	interact_button = _button("상호작용 [E]", _interact, controls)
	var instruction := Label.new()
	instruction.text = "WASD / 방향키 이동 · 가까이에서 E · Esc 정지"
	instruction.add_theme_font_size_override("font_size", 15)
	controls.add_child(instruction)
	notice = Label.new()
	notice.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	notice.add_theme_font_size_override("font_size", 16)
	column.add_child(notice)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	center.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(center)
	result_panel = PanelContainer.new()
	var result_style := StyleBoxFlat.new()
	result_style.bg_color = Color("142536")
	result_style.border_color = Color("6f91ac")
	result_style.set_border_width_all(1)
	result_style.set_corner_radius_all(12)
	result_style.set_content_margin_all(24)
	result_panel.add_theme_stylebox_override("panel", result_style)
	result_panel.custom_minimum_size = Vector2(430, 240)
	center.add_child(result_panel)
	var result_column := VBoxContainer.new()
	result_column.add_theme_constant_override("separation", 12)
	result_panel.add_child(result_column)
	result_text = Label.new()
	result_text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	result_text.custom_minimum_size.y = 135
	result_column.add_child(result_text)
	resume_button = _button("계속하기", _pause, result_column)
	_button("다시 플레이", _restart, result_column)
	result_panel.hide()
	flow.changed.connect(_sync)
	session.changed.connect(_refresh)
	session.scene_changed.connect(func(_id): _fit_world.call_deferred())
	var input := GFGameInput.new()
	input.flow = flow
	input.action_pressed.connect(func(action: String):
		if action == "gf_pause": _pause()
		elif action == "gf_interact" and not flow.blocked(): _interact())
	add_child(input)
	if not project_id.is_empty(): await load_project(project_id, base_url)
	else:
		for argument in OS.get_cmdline_user_args():
			if argument.begins_with("--studio-manifest="):
				load_manifest_file(argument.trim_prefix("--studio-manifest="))

func _button(text: String, callback: Callable, parent: Node) -> Button:
	var button := Button.new()
	button.text = text
	button.custom_minimum_size = Vector2(46, 42)
	button.focus_mode = Control.FOCUS_NONE
	button.pressed.connect(callback)
	parent.add_child(button)
	return button

func _fetch(url: String) -> Array:
	var request := HTTPRequest.new()
	request.timeout = 20
	request.body_size_limit = 20000000
	add_child(request)
	var error := request.request(url)
	if error != OK:
		request.queue_free()
		return []
	var response: Array = await request.request_completed
	request.queue_free()
	return response if response[0] == HTTPRequest.RESULT_SUCCESS and response[1] == 200 else []

func load_project(id: String, origin: String) -> void:
	project_id = id
	base_url = origin
	var response := await _fetch(origin + "/api/runtime/" + id.uri_encode())
	if response.is_empty():
		notice.text = "프로젝트를 불러오지 못했습니다. 제작 화면에서 다시 열어 주세요."
		return
	var value = JSON.parse_string(response[3].get_string_from_utf8())
	if not value is Dictionary or not value.get("images") is Dictionary:
		notice.text = "프로젝트 형식을 확인해 주세요."
		return
	images.clear()
	for role in value.images:
		images[role] = null
		var path = value.images[role]
		if not path is String or not path.begins_with("/api/assets/") or not path.ends_with("/image"): continue
		var content := await _fetch(origin + path)
		if content.is_empty(): continue
		var image := Image.new()
		if image.load_png_from_buffer(content[3]) == OK: images[role] = ImageTexture.create_from_image(image)
	configure(value)
	for role in images:
		if images[role] == null: notice.text = "일부 적용 소재를 불러오지 못했습니다: " + str(role)

func load_manifest_file(path: String) -> Array:
	var loaded := GFStorage.read_json(path, 1048576)
	if loaded.error != "": return [loaded.error]
	var value: Dictionary = loaded.data
	images.clear()
	for role in value.get("images", {}):
		var relative = value.images[role]
		if relative is String and relative.begins_with("assets/") and relative.ends_with(".png") and not ".." in relative:
			var full_path := path.get_base_dir().path_join(relative)
			if ResourceLoader.exists(full_path, "Texture2D"): images[role] = load(full_path)
			elif FileAccess.file_exists(full_path):
				var image := Image.new()
				if image.load_png_from_buffer(FileAccess.get_file_as_bytes(full_path)) == OK: images[role] = ImageTexture.create_from_image(image)
	return configure(value)

func configure(value: Dictionary) -> Array:
	if not value.get("story") is Dictionary: return ["이야기 데이터가 없습니다."]
	var errors := GFContent.validate(value.story)
	if not errors.is_empty():
		notice.text = "이야기 검사 실패: " + str(errors)
		return errors
	manifest = value.duplicate(true)
	project_id = str(value.get("id", "local"))
	if world != null:
		if session.scene_changed.is_connected(world._on_scene_changed): session.scene_changed.disconnect(world._on_scene_changed)
		viewport.remove_child(world)
		world.queue_free()
		world = null
	session.configure(value.story)
	world = GFStudioWorld.new()
	world.images = images
	viewport.add_child(world)
	world.hint_changed.connect(func(text): notice.text = text)
	world.interacted.connect(func(text):
		if text != "": notice.text = text)
	world.built.connect(_fit_world)
	world.bind_session(session)
	title.text = str(value.get("title", value.story.title))
	flow.start()
	_refresh()
	notice.text = "방향키로 안내자에게 다가가 E를 누르세요."
	return []

func _fit_world() -> void:
	if world == null: return
	for child in world.get_children():
		if child is Camera2D:
			child.zoom = Vector2.ONE * minf(viewport.size.x / 960.0, viewport.size.y / 500.0)

func _refresh() -> void:
	if session.pack.is_empty() or world == null: return
	if world.actor != null: world.actor.touch_axis = Vector2.ZERO
	dialogue_panel.visible = session.dialogue_id != ""
	if session.dialogue_id != "":
		var dialogue: Dictionary = session.pack.dialogues[session.dialogue_id]
		dialogue_panel.show_line(session.pack.characters[dialogue.speaker], dialogue.text, session.visible_choices())
	else:
		line.text = ""
		notice.text = session.pack.scenes[session.scene_id].objective
	if session.flags.get("complete", false) and session.dialogue_id == "":
		session.module.tick(0, world)
		flow.finish()
	status.text = session.pack.scenes[session.scene_id].name + " · " + session.module.status()
	_sync()

func _sync() -> void:
	if world != null and world.actor != null: world.actor.touch_axis = Vector2.ZERO
	viewport.process_mode = Node.PROCESS_MODE_DISABLED if flow.blocked() else Node.PROCESS_MODE_INHERIT
	pause_button.text = "재개" if flow.phase == GFPlayFlow.Phase.PAUSED else "일시정지"
	dialogue_panel.visible = not flow.blocked() and session.dialogue_id != ""
	notice.visible = session.dialogue_id == ""
	movement_controls.visible = session.dialogue_id == "" and not flow.blocked()
	interact_button.disabled = flow.blocked() or (session.dialogue_id != "" and session.visible_choices().size() != 1)
	interact_button.text = "대화 진행 [E]" if session.dialogue_id != "" else "상호작용 [E]"
	result_panel.visible = flow.phase in [GFPlayFlow.Phase.PAUSED, GFPlayFlow.Phase.FINISHED]
	resume_button.visible = flow.phase == GFPlayFlow.Phase.PAUSED
	result_text.text = "일시정지" if flow.phase == GFPlayFlow.Phase.PAUSED else "이야기 완료\n" + session.module.status()

func _interact() -> void:
	if world == null or flow.blocked(): return
	if session.dialogue_id == "": world.interact_nearest()
	elif session.visible_choices().size() == 1: _choose(session.visible_choices()[0].index)

func _choose(index: int) -> void:
	if flow.blocked(): return
	var error := session.choose(index)
	if error != "": notice.text = error

func _close_dialogue() -> void:
	if flow.blocked(): return
	session.dialogue_id = ""
	session.dialogue_changed.emit()
	session.changed.emit()

func _unhandled_key_input(event: InputEvent) -> void:
	if flow.blocked() or session.dialogue_id == "" or not event is InputEventKey: return
	if not event.pressed or event.echo or event.ctrl_pressed or event.meta_pressed or event.alt_pressed: return
	var index: int = event.physical_keycode - KEY_1
	var options := session.visible_choices()
	if index >= 0 and index < mini(9, options.size()):
		get_viewport().set_input_as_handled()
		_choose(options[index].index)

func _pause() -> void:
	if flow.phase == GFPlayFlow.Phase.PLAYING: flow.pause()
	elif flow.phase == GFPlayFlow.Phase.PAUSED: flow.start()

func _path() -> String:
	return "user://studio_story_" + project_id.sha256_text().substr(0, 16) + ".json"

func _save() -> void:
	if session.pack.is_empty(): return
	var error := session.save_to(_path())
	notice.text = "진행을 저장했습니다." if error == "" else error

func _restore() -> void:
	if session.pack.is_empty(): return
	var error := session.load_from(_path())
	if error == "":
		if not session.flags.get("complete", false): flow.start()
		notice.text = "진행을 복원했습니다."
	else: notice.text = error

func _restart() -> void:
	if not session.pack.is_empty():
		session.restart()
		flow.start()
		_refresh()
