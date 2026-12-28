class_name GFWorkbench
extends Control
## Reusable player/workbench. Examples provide only content paths.

@export var pack_paths: Array[String] = []

var session = GFSession.new()
var packs: Array = []
var selected = 0
var world: GFWorld
var scene_label: Label
var objective_label: Label
var hint_label: Label
var status_label: Label
var flags_label: Label
var dialogue_box: VBoxContainer
var dialogue_panel: PanelContainer
var viewport: SubViewport
var editor: Window
var character_select: OptionButton
var dialogue_select: OptionButton
var character_name: LineEdit
var character_color: ColorPickerButton
var character_speed: SpinBox
var dialogue_text: TextEdit
var edit_data: Dictionary
var game_column: VBoxContainer
var _touch_buttons: Dictionary = {}
var module_label: Label
var action_button: Button
var skin_select: OptionButton
var theme_select: OptionButton
var sound_enabled = false
var flow = GFPlayFlow.new()
var preferences = GFPreferences.new()
var library = GFProjectLibrary.new()
var tools_ui: GFWorkbenchTools
var picker: OptionButton
var play_panel: PanelContainer
var play_title: Label
var play_summary: Label
var play_buttons: HBoxContainer
var pause_button: Button
var interact_button: Button
var startup_errors: Array = []

func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_apply_theme()
	var pref_error = preferences.load_settings()
	if pref_error != "": startup_errors.append(pref_error)
	GFControls.apply(preferences.values.bindings)
	tools_ui = GFWorkbenchTools.new(self)
	for path in pack_paths:
		var loaded = GFContent.load_pack(path)
		if not loaded.errors.is_empty():
			_show_fatal("\n".join(loaded.errors))
			return
		var custom_path = "user://content_%s.json" % loaded.data.id
		if FileAccess.file_exists(custom_path):
			var custom = GFContent.load_pack(custom_path)
			if custom.errors.is_empty() and custom.data.id == loaded.data.id:
				loaded.data = custom.data
		packs.append(loaded.data)
	if packs.is_empty():
		_show_fatal("pack_paths에 콘텐츠 경로를 추가해 주세요.")
		return
	for pack in packs:
		library.reserved_ids.append(pack.id)
	var library_error = library.load_projects()
	if library_error != "": startup_errors.append(library_error)
	for project in library.projects:
		var content = project.duplicate(true)
		var override_path = "user://content_%s.json" % project.id
		if FileAccess.file_exists(override_path):
			var custom = GFContent.load_pack(override_path)
			if custom.errors.is_empty() and custom.data.id == project.id:
				content = custom.data
		packs.append(content)
	_build_ui()
	_apply_preferences()
	flow.changed.connect(_flow_changed)
	session.scene_changed.connect(_scene_changed)
	session.dialogue_changed.connect(_refresh_dialogue)
	session.changed.connect(_refresh_status)
	_select_pack(0)
	if not startup_errors.is_empty(): _message("\n".join(startup_errors))

func _apply_theme() -> void:
	var custom_theme = Theme.new()
	var font = FontVariation.new()
	font.base_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	font.variation_opentype = {TextServerManager.get_primary_interface().name_to_tag("wght"): 500.0}
	custom_theme.default_font = font
	custom_theme.default_font_size = 16
	for type in ["Label", "Button", "CheckButton", "LineEdit", "OptionButton", "TextEdit", "SpinBox"]:
		custom_theme.set_color("font_color", type, Color("e8eef8"))
	for type in ["Button", "OptionButton", "LineEdit", "TextEdit"]:
		custom_theme.set_stylebox("normal", type, _style("1a2940", "30425e"))
		custom_theme.set_stylebox("hover", type, _style("293e5b", "5c83aa"))
		custom_theme.set_stylebox("pressed", type, _style("235958", "70d8bd"))
		custom_theme.set_stylebox("focus", type, _style("22364e", "70d8bd"))
	custom_theme.set_color("background_color", "TextEdit", Color("142236"))
	theme = custom_theme
	ThemeDB.fallback_font = custom_theme.default_font

func _style(background: String, border: String) -> StyleBoxFlat:
	var style = StyleBoxFlat.new()
	style.bg_color = Color(background)
	style.border_color = Color(border)
	style.set_border_width_all(1)
	style.set_corner_radius_all(9)
	style.content_margin_left = 16
	style.content_margin_right = 16
	style.content_margin_top = 10
	style.content_margin_bottom = 10
	return style

func _label(text: String, size: int = 16, color: String = "e8eef8") -> Label:
	var label = Label.new()
	label.text = text
	label.add_theme_font_size_override("font_size", size)
	label.add_theme_color_override("font_color", Color(color))
	return label

func _button(text: String, callback: Callable, parent: Node) -> Button:
	var button = Button.new()
	button.text = text
	button.custom_minimum_size.y = 44
	button.focus_mode = Control.FOCUS_NONE
	button.pressed.connect(callback)
	parent.add_child(button)
	return button

func _build_ui() -> void:
	var background = ColorRect.new()
	background.color = Color("0c1422")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var scroll = ScrollContainer.new()
	scroll.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(scroll)
	var margin = MarginContainer.new()
	margin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for key in ["margin_left", "margin_right", "margin_top", "margin_bottom"]:
		margin.add_theme_constant_override(key, 28)
	scroll.add_child(margin)
	game_column = VBoxContainer.new()
	game_column.add_theme_constant_override("separation", 12)
	margin.add_child(game_column)
	var header = HBoxContainer.new()
	game_column.add_child(header)
	var title = _label("GAME FOUNDATION", 27)
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)
	header.add_child(_label("그래픽 · 시나리오 · 규칙", 15, "75d8c0"))
	game_column.add_child(_label("예제 복제 → 그래픽·시나리오 편집 → 플레이", 16, "91a6c1"))
	var toolbar = HBoxContainer.new()
	toolbar.add_theme_constant_override("separation", 8)
	game_column.add_child(toolbar)
	picker = OptionButton.new()
	picker.custom_minimum_size = Vector2(250, 44)
	for pack in packs:
		picker.add_item(pack.title)
	picker.item_selected.connect(_select_pack)
	toolbar.add_child(picker)
	pause_button = _button("일시정지", _toggle_pause, toolbar)
	_button("다시 시작", _retry, toolbar)
	_button("진행 저장", _save, toolbar)
	_button("이어 하기", _restore, toolbar)
	var spacer = Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	toolbar.add_child(spacer)
	_button("설정", tools_ui.open_settings, toolbar)
	var authoring_bar = HBoxContainer.new()
	authoring_bar.add_theme_constant_override("separation", 8)
	game_column.add_child(authoring_bar)
	_button("새 게임 만들기", tools_ui.open_clone, authoring_bar)
	_button("JSON 가져오기", tools_ui.open_import, authoring_bar)
	_button("콘텐츠 편집", _open_editor, authoring_bar)
	_button("자산 출처", tools_ui.open_credits, authoring_bar)
	var heading = HBoxContainer.new()
	game_column.add_child(heading)
	scene_label = _label("", 21)
	scene_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(scene_label)
	flags_label = _label("", 14, "91a6c1")
	heading.add_child(flags_label)
	objective_label = _label("", 16, "b3c4d8")
	game_column.add_child(objective_label)
	module_label = _label("", 18, "75d8c0")
	game_column.add_child(module_label)
	var frame = PanelContainer.new()
	frame.add_theme_stylebox_override("panel", _style("142033", "30425e"))
	game_column.add_child(frame)
	var container = SubViewportContainer.new()
	container.custom_minimum_size = Vector2(960, 500)
	container.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	# Fixed canvas; never resize physical world coordinates with the parent.
	container.stretch = true
	frame.add_child(container)
	viewport = SubViewport.new()
	viewport.process_mode = Node.PROCESS_MODE_PAUSABLE
	viewport.size = Vector2i(960, 500)
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	container.add_child(viewport)
	world = GFWorld.new()
	viewport.add_child(world)
	world.hint_changed.connect(func(text): hint_label.text = text.replace("E /", "%s /" % GFControls.key_label("gf_interact", preferences.values.bindings)))
	world.interacted.connect(_message)
	var controls = HBoxContainer.new()
	controls.add_theme_constant_override("separation", 7)
	game_column.add_child(controls)
	for item in [["←", Vector2.LEFT], ["↑", Vector2.UP], ["↓", Vector2.DOWN], ["→", Vector2.RIGHT]]:
		var direction: Vector2 = item[1]
		var button = _button(item[0], func(): pass, controls)
		button.custom_minimum_size.x = 48
		button.button_down.connect(func(): _touch_buttons[button] = direction; _update_touch())
		button.button_up.connect(func(): _touch_buttons.erase(button); _update_touch())
	interact_button = _button("상호작용 [E]", _interact, controls)
	action_button = _button("행동 [J]", _primary_action, controls)
	hint_label = _label("WASD / 방향키 이동 · 가까이에서 E", 14, "91a6c1")
	controls.add_child(hint_label)
	dialogue_panel = PanelContainer.new()
	dialogue_panel.add_theme_stylebox_override("panel", _style("152a35", "387265"))
	var overlay = VBoxContainer.new()
	overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	frame.add_child(overlay)
	var overlay_space = Control.new()
	overlay_space.mouse_filter = Control.MOUSE_FILTER_IGNORE
	overlay_space.size_flags_vertical = Control.SIZE_EXPAND_FILL
	overlay.add_child(overlay_space)
	overlay.add_child(dialogue_panel)
	dialogue_box = VBoxContainer.new()
	dialogue_box.add_theme_constant_override("separation", 8)
	dialogue_panel.add_child(dialogue_box)
	status_label = _label("", 14, "91a6c1")
	status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	game_column.add_child(status_label)
	get_window().focus_exited.connect(_focus_lost)
	var center = CenterContainer.new()
	center.mouse_filter = Control.MOUSE_FILTER_IGNORE
	frame.add_child(center)
	play_panel = PanelContainer.new()
	play_panel.add_theme_stylebox_override("panel", _style("152a35", "70d8bd"))
	play_panel.custom_minimum_size.x = 520
	center.add_child(play_panel)
	var menu = VBoxContainer.new()
	menu.add_theme_constant_override("separation", 16)
	play_panel.add_child(menu)
	play_title = _label("", 27)
	menu.add_child(play_title)
	play_summary = _label("", 16, "b3c4d8")
	play_summary.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	menu.add_child(play_summary)
	play_buttons = HBoxContainer.new()
	menu.add_child(play_buttons)
	var game_input = GFGameInput.new()
	game_input.flow = flow
	game_input.process_mode = Node.PROCESS_MODE_ALWAYS
	game_input.action_pressed.connect(_game_action)
	add_child(game_input)

func _select_pack(index: int) -> void:
	_touch_buttons.clear()
	selected = index
	picker.select(index)
	var errors = session.configure(packs[index])
	if not errors.is_empty():
		_message("\n".join(errors))
		return
	if world.session == null:
		world.bind_session(session)
	_update_action_label()
	flow.prepare()
	_message("%s · 플레이를 눌러 시작하세요." % session.pack.title)

func _scene_changed(_id: String) -> void:
	_touch_buttons.clear()
	hint_label.text = "방향키 / 설정한 키로 이동 · 상호작용 [%s]" % GFControls.key_label("gf_interact", preferences.values.bindings)
	scene_label.text = session.pack.scenes[session.scene_id].name
	objective_label.text = _key_hint(session.pack.scenes[session.scene_id].get("objective", ""))

func _refresh_status() -> void:
	var active = []
	for key in session.flags:
		if session.flags[key]:
			active.append(session.pack.get("flag_labels", {}).get(key, key))
	flags_label.text = "진행 · " + (" / ".join(active) if not active.is_empty() else "시작 전")
	world.queue_redraw()

func _refresh_dialogue() -> void:
	for child in dialogue_box.get_children():
		dialogue_box.remove_child(child)
		child.queue_free()
	dialogue_panel.visible = not flow.blocked() and session.dialogue_id != ""
	if session.dialogue_id == "":
		return
	var dialogue: Dictionary = session.pack.dialogues[session.dialogue_id]
	var speaker: Dictionary = session.pack.characters[dialogue.speaker]
	dialogue_box.add_child(_label(speaker.name, 15, speaker.color.trim_prefix("#")))
	var text = _label(_key_hint(dialogue.text), 18)
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	dialogue_box.add_child(text)
	var choices = session.visible_choices()
	for choice in choices:
		_button(choice.text, func(): _message(session.choose(choice.index)), dialogue_box)
	if choices.is_empty():
		dialogue_box.add_child(_label("현재 조건에서 가능한 선택지가 없습니다.", 15, "f6ce7e"))
		_button("대화 닫기", func(): session.dialogue_id = ""; session.dialogue_changed.emit(), dialogue_box)
	# Keep an opened dialogue in view on shorter windows.
	dialogue_panel.get_parent().queue_sort()

func _game_action(action: String) -> void:
	if action == "gf_pause":
		_toggle_pause()
	elif not flow.blocked():
		if action == "gf_interact":
			_interact()
		elif action == "gf_primary":
			_primary_action()

func _process(_delta: float) -> void:
	if module_label != null and session.module != null:
		module_label.text = session.module.status()
		if flow.phase == GFPlayFlow.Phase.PLAYING and session.module.result().complete:
			flow.finish()

func _primary_action() -> void:
	if not flow.blocked():
		_message(world.perform_action())

func _interact() -> void:
	if not flow.blocked():
		world.interact_nearest()

func _flow_changed() -> void:
	get_tree().paused = flow.blocked()
	_touch_buttons.clear()
	_update_touch()
	if world.actor != null: world.actor.velocity = Vector2.ZERO
	if play_panel == null: return
	play_panel.visible = flow.phase != GFPlayFlow.Phase.PLAYING
	pause_button.disabled = flow.phase in [GFPlayFlow.Phase.READY, GFPlayFlow.Phase.FINISHED]
	pause_button.text = "재개" if flow.phase == GFPlayFlow.Phase.PAUSED else "일시정지"
	for child in play_buttons.get_children():
		play_buttons.remove_child(child)
		child.queue_free()
	match flow.phase:
		GFPlayFlow.Phase.READY:
			play_title.text = session.pack.title
			play_summary.text = "플레이를 누르면 시간과 물리가 진행됩니다.\n설정에서 조작 키·음량을 바꿀 수 있습니다."
			_button("플레이", flow.start, play_buttons)
			_button("이어 하기", _restore, play_buttons)
		GFPlayFlow.Phase.PAUSED:
			play_title.text = "잠시 쉬는 중"
			play_summary.text = "시간과 물리가 멈춰 있습니다. 재개를 눌러 계속하세요."
			_button("재개", flow.start, play_buttons)
			_button("진행 저장", _save, play_buttons)
			_button("다시 시작", _retry, play_buttons)
		GFPlayFlow.Phase.FINISHED:
			var result = session.module.result()
			play_title.text = result.title
			play_summary.text = result.summary
			_button("다시 도전", _retry, play_buttons)
			_button("준비 화면", func(): session.restart(); flow.prepare(), play_buttons)
	# Dialogue choices cannot mutate the session behind a paused/result overlay.
	dialogue_panel.visible = not flow.blocked() and session.dialogue_id != ""

func _retry() -> void:
	session.restart()
	flow.start()

func _toggle_pause() -> void:
	if not flow.holds.is_empty(): return
	if flow.phase == GFPlayFlow.Phase.PLAYING:
		_autosave()
		flow.pause()
	elif flow.phase == GFPlayFlow.Phase.PAUSED:
		flow.start()

func _focus_lost() -> void:
	_touch_buttons.clear()
	_update_touch()
	if preferences.values.autopause and not flow.blocked():
		_autosave()
		flow.pause()

func _exit_tree() -> void:
	get_tree().paused = false

func _apply_preferences() -> void:
	GFControls.apply(preferences.values.bindings)
	sound_enabled = preferences.values.sound
	world.sound_enabled = sound_enabled
	world.effects_volume = preferences.values.volume
	world.shake_enabled = preferences.values.shake
	if world.feedback != null:
		world.feedback.sound_enabled = sound_enabled
		world.feedback.effects_volume = world.effects_volume
		world.feedback.shake_enabled = world.shake_enabled
		if not world.shake_enabled: world.feedback.camera.offset = Vector2.ZERO
	interact_button.text = "상호작용 [%s]" % GFControls.key_label("gf_interact", preferences.values.bindings)
	if session.module != null: _update_action_label()

func _update_action_label() -> void:
	action_button.text = session.module.action_label().split(" [")[0] + " [%s]" % GFControls.key_label("gf_primary", preferences.values.bindings)

func _modal(title: String, size: Vector2i, reason: String) -> Dictionary:
	flow.hold(reason)
	var window = Window.new()
	window.title = title
	window.size = size
	window.theme = theme
	window.transient = true
	window.exclusive = true
	window.process_mode = Node.PROCESS_MODE_ALWAYS
	add_child(window)
	window.close_requested.connect(func(): _close_modal(window, reason))
	var margin = MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for key in ["margin_left", "margin_right", "margin_top", "margin_bottom"]:
		margin.add_theme_constant_override(key, 22)
	window.add_child(margin)
	var column = VBoxContainer.new()
	column.add_theme_constant_override("separation", 10)
	margin.add_child(column)
	return {"window": window, "column": column}

func _close_modal(window: Window, reason: String) -> void:
	window.hide()
	window.queue_free()
	flow.release(reason)

func _add_project(data: Dictionary) -> void:
	packs.append(data.duplicate(true))
	picker.add_item(data.title)
	_select_pack(packs.size() - 1)

func _update_touch() -> void:
	if world == null or world.actor == null:
		return
	var direction = Vector2.ZERO
	for vector in _touch_buttons.values():
		direction += vector
	world.actor.touch_axis = Vector2.ZERO if flow.blocked() else direction.limit_length()

func _save_path() -> String:
	return "user://save_%s.json" % session.pack.id

func _save() -> void:
	session.module.checkpoint(world)
	var error = session.save_to(_save_path())
	_message("진행을 저장했습니다. 다음 실행에서 ‘이어 하기’를 누르세요." if error == "" else error)

func _autosave() -> void:
	if not preferences.values.autosave: return
	session.module.checkpoint(world)
	var error = session.save_to("user://autosave_%s.json" % session.pack.id)
	_message("자동 저장했습니다." if error == "" else error)

func _latest_save_path() -> String:
	var manual = _save_path()
	var automatic = "user://autosave_%s.json" % session.pack.id
	return GFStorage.latest_json_path([manual, automatic], manual)

func _restore() -> void:
	var error = session.load_from(_latest_save_path())
	if error == "":
		if session.module.result().complete: flow.finish()
		else: flow.start()
	_message("위치·진행·대화 선택지를 복원했습니다." if error == "" else error)

func _message(text: String) -> void:
	if text != "":
		status_label.text = text

func _show_fatal(text: String) -> void:
	var label = _label("콘텐츠를 실행할 수 없습니다.\n\n" + text, 19, "ffb3a7")
	label.position = Vector2(32, 32)
	add_child(label)

func _open_editor() -> void:
	flow.hold("editor")
	if editor != null:
		editor.queue_free()
	edit_data = packs[selected].duplicate(true)
	if not edit_data.has("presentation"):
		edit_data.presentation = {"theme": "meadow"}
	editor = Window.new()
	editor.title = "콘텐츠 편집 · 적용하면 새로 시작합니다"
	editor.size = Vector2i(620, 710)
	editor.theme = theme
	editor.transient = true
	editor.exclusive = true
	editor.process_mode = Node.PROCESS_MODE_ALWAYS
	editor.close_requested.connect(_close_editor)
	add_child(editor)
	var margin = MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for key in ["margin_left", "margin_right", "margin_top", "margin_bottom"]:
		margin.add_theme_constant_override(key, 24)
	editor.add_child(margin)
	var column = VBoxContainer.new()
	column.add_theme_constant_override("separation", 10)
	margin.add_child(column)
	var tabs = TabContainer.new()
	tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(tabs)
	var graphics_tab = VBoxContainer.new()
	graphics_tab.name = "그래픽"
	graphics_tab.add_theme_constant_override("separation", 16)
	tabs.add_child(graphics_tab)
	graphics_tab.add_child(_label("배경 테마", 23))
	theme_select = OptionButton.new()
	for key in GFArtLibrary.THEMES:
		theme_select.add_item(GFArtLibrary.THEMES[key])
	theme_select.select(GFArtLibrary.THEMES.keys().find(edit_data.presentation.get("theme", "meadow")))
	graphics_tab.add_child(theme_select)
	var graphics_note = _label("테마는 배경과 기본 외형을 바꿉니다.\n이동·충돌·점수·퀘스트 규칙은 그대로 사용합니다.\n\n특정 캐릭터의 외형은 ‘캐릭터’에서 선택하세요.", 16, "b3c4d8")
	graphics_tab.add_child(graphics_note)
	var preview = TextureRect.new()
	preview.texture = GFArtLibrary.frames_for("ranger").get_frame_texture("idle", 0)
	preview.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	preview.custom_minimum_size = Vector2(120, 180)
	preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	graphics_tab.add_child(preview)
	theme_select.item_selected.connect(func(index): edit_data.presentation.theme = GFArtLibrary.THEMES.keys()[index])
	var character_tab = VBoxContainer.new()
	character_tab.name = "캐릭터"
	character_tab.add_theme_constant_override("separation", 14)
	tabs.add_child(character_tab)
	var dialogue_tab = VBoxContainer.new()
	dialogue_tab.name = "시나리오"
	dialogue_tab.add_theme_constant_override("separation", 14)
	tabs.add_child(dialogue_tab)
	var rules_tab = VBoxContainer.new()
	rules_tab.name = "장르 규칙"
	rules_tab.add_theme_constant_override("separation", 10)
	tabs.add_child(rules_tab)
	character_tab.add_child(_label("캐릭터 선택", 23))
	character_select = OptionButton.new()
	for key in edit_data.characters:
		character_select.add_item(edit_data.characters[key].name)
		character_select.set_item_metadata(character_select.item_count - 1, key)
	character_select.select(edit_data.characters.keys().find(edit_data.player_character))
	character_tab.add_child(character_select)
	character_tab.add_child(_label("외형", 15))
	skin_select = OptionButton.new()
	for key in GFArtLibrary.SKINS:
		skin_select.add_item(GFArtLibrary.SKINS[key])
	skin_select.item_selected.connect(func(index): _editing_character()["skin"] = GFArtLibrary.SKINS.keys()[index])
	character_tab.add_child(skin_select)
	character_name = LineEdit.new()
	character_name.max_length = 40
	character_tab.add_child(_label("이름", 15))
	character_tab.add_child(character_name)
	character_color = ColorPickerButton.new()
	character_color.custom_minimum_size.y = 40
	character_tab.add_child(_label("표시색", 15))
	character_tab.add_child(character_color)
	character_tab.add_child(_label("이동 속도 · 40~400", 14, "91a6c1"))
	character_speed = SpinBox.new()
	character_speed.min_value = 40
	character_speed.max_value = 400
	character_tab.add_child(character_speed)
	dialogue_tab.add_child(_label("시나리오 대사", 23))
	dialogue_select = OptionButton.new()
	for key in edit_data.dialogues:
		var node = edit_data.dialogues[key]
		dialogue_select.add_item(edit_data.characters[node.speaker].name + " · " + node.text.left(22))
		dialogue_select.set_item_metadata(dialogue_select.item_count - 1, key)
	dialogue_tab.add_child(dialogue_select)
	dialogue_text = TextEdit.new()
	dialogue_text.custom_minimum_size.y = 130
	dialogue_text.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	dialogue_text.size_flags_vertical = Control.SIZE_EXPAND_FILL
	dialogue_tab.add_child(dialogue_text)
	var labels = {"duration": "제한 시간 (초)", "waves": "웨이브 수", "points": "수집 점수", "health": "플레이어 체력", "damage": "공격 피해", "attack_interval": "공격 간격 (초)", "enemy_speed": "표적 이동 속도", "coins": "시작 자원", "seed_cost": "씨앗 비용", "harvest_value": "수확 자원", "grow_seconds": "성장 시간 (초)", "target_harvests": "목표 수확 횟수", "quest_xp": "퀘스트 경험치", "level_xp": "레벨당 경험치", "target_score": "목표 득점", "kick_strength": "킥 세기"}
	var limits = session.module.config_limits()
	for key in limits:
		var rule_key: String = key
		var row = HBoxContainer.new()
		var label = _label(labels.get(key, key), 16)
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var value = SpinBox.new()
		value.min_value = limits[key][0]
		value.max_value = limits[key][1]
		value.step = 0.05 if key == "attack_interval" else 1
		value.value = session.module.config[key]
		value.custom_minimum_size.x = 160
		value.value_changed.connect(func(number): edit_data.rules[rule_key] = number)
		row.add_child(value)
		rules_tab.add_child(row)
	character_select.item_selected.connect(func(_index): _load_character_fields())
	dialogue_select.item_selected.connect(func(_index): _load_dialogue_field())
	character_name.text_changed.connect(func(value): _editing_character()["name"] = value)
	character_color.color_changed.connect(func(value): _editing_character()["color"] = "#" + value.to_html(false))
	character_speed.value_changed.connect(func(value): _editing_character()["speed"] = value)
	dialogue_text.text_changed.connect(func(): edit_data.dialogues[dialogue_select.get_item_metadata(dialogue_select.selected)]["text"] = dialogue_text.text)
	_load_character_fields()
	_load_dialogue_field()
	var note = _label("편집 중에는 게임이 멈춥니다. 적용하면 새로 시작합니다.\n행동·조건·장면 배치는 현재 JSON 파일에서 편집합니다.", 14, "91a6c1")
	column.add_child(note)
	var buttons = HBoxContainer.new()
	column.add_child(buttons)
	_button("적용 후 새로 시작", _apply_edits, buttons)
	_button("JSON 내보내기", _export_content, buttons)
	_button("원본 복원", _reset_content, buttons)
	editor.popup_centered()

func _close_editor() -> void:
	editor.hide()
	flow.release("editor")

func _editing_character() -> Dictionary:
	return edit_data.characters[character_select.get_item_metadata(character_select.selected)]

func _load_character_fields() -> void:
	var character = _editing_character()
	character_name.text = character.name
	character_color.color = Color(character.color)
	character_speed.set_value_no_signal(character.speed)
	var character_id = character_select.get_item_metadata(character_select.selected)
	var art = GFArtLibrary.theme_for(edit_data)
	var default_skin = art.default_skin if character_id == edit_data.player_character else art.npc_skin
	skin_select.select(GFArtLibrary.SKINS.keys().find(character.get("skin", default_skin)))

func _load_dialogue_field() -> void:
	dialogue_text.text = edit_data.dialogues[dialogue_select.get_item_metadata(dialogue_select.selected)].text

func _apply_edits() -> void:
	var errors = GFContent.validate(edit_data)
	if not errors.is_empty():
		editor.title = str(errors[0])
		return
	var path = "user://content_%s.json" % edit_data.id
	var error = GFStorage.write_json(path, edit_data)
	if error != "":
		editor.title = error
		return
	packs[selected] = edit_data.duplicate(true)
	_close_editor()
	_select_pack(selected)
	_message("콘텐츠를 적용했습니다. 수정 전 진행 저장은 콘텐츠가 달라 이어 할 수 없습니다.")

func _reset_content() -> void:
	var loaded: Dictionary
	if selected < pack_paths.size():
		loaded = GFContent.load_pack(pack_paths[selected])
	else:
		loaded = {"errors": ["원본을 찾을 수 없습니다."]}
		for project in library.projects:
			if project.id == packs[selected].id:
				loaded = {"errors": [], "data": project.duplicate(true)}
				break
	if not loaded.errors.is_empty():
		return
	DirAccess.remove_absolute("user://content_%s.json" % loaded.data.id)
	packs[selected] = loaded.data
	_close_editor()
	_select_pack(selected)
	_message("예제 콘텐츠를 원본으로 복원했습니다.")

func _export_content() -> void:
	var errors = GFContent.validate(edit_data)
	if not errors.is_empty():
		editor.title = str(errors[0])
		return
	var text = JSON.stringify(edit_data, "\t")
	if OS.has_feature("web"):
		JavaScriptBridge.download_buffer(text.to_utf8_buffer(), edit_data.id + ".json", "application/json")
	else:
		var path = "user://export_%s.json" % edit_data.id
		var file = FileAccess.open(path, FileAccess.WRITE)
		if file == null:
			editor.title = "내보낼 파일을 열 수 없습니다."
			return
		file.store_string(text)
		file.close()
		editor.title = "내보냄: " + ProjectSettings.globalize_path(path)

func _key_hint(text: String) -> String:
	# Compatibility for the original example prose; do not alter content/save hashes.
	var key = GFControls.key_label("gf_primary", preferences.values.bindings)
	return text.replace("Space로", key + "로").replace("Space를", key + "를")
