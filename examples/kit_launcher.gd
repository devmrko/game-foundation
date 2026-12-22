extends Control
var host: Control
var menu: VBoxContainer
var back: Button

func _ready() -> void:
	var theme = Theme.new()
	theme.default_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	theme.default_font_size = 20
	self.theme = theme
	var background = ColorRect.new()
	background.color = Color("101b26")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var center = CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	menu = VBoxContainer.new()
	menu.add_theme_constant_override("separation", 18)
	center.add_child(menu)
	var title = Label.new()
	title.text = "게임 선택"
	title.add_theme_font_size_override("font_size", 32)
	menu.add_child(title)
	for entry in [["여섯 하인 · 사계절 경주", 3], ["3D 골 연습", 0], ["오목 · 같은 기기 2인", 1], ["캐릭터·배경·이야기", 2]]:
		var button = Button.new()
		button.text = entry[0]
		button.custom_minimum_size = Vector2(400, 76)
		button.pressed.connect(_open.bind(entry[1]))
		menu.add_child(button)
	back = Button.new()
	back.text = "게임 선택으로"
	back.position = Vector2(18, 10)
	back.custom_minimum_size = Vector2(140, 38)
	back.process_mode = Node.PROCESS_MODE_ALWAYS
	back.pressed.connect(_close)
	add_child(back)
	back.hide()
	if OS.has_feature("web"):
		var studio = JavaScriptBridge.eval("new URLSearchParams(window.location.search).get('studio') || ''")
		if studio is String and not studio.is_empty():
			menu.hide()
			var runtime := GFStudioRuntime.new()
			runtime.project_id = studio
			runtime.base_url = str(JavaScriptBridge.eval("new URLSearchParams(window.location.search).get('api') || window.location.origin"))
			add_child(runtime)
			return
		var kit = JavaScriptBridge.eval("new URLSearchParams(window.location.search).get('kit') || ''")
		if kit == "gomoku": _open(1)
		elif kit == "sports3d": _open(0)
		elif kit == "servants": _open(3)

func _open(kind: int) -> void:
	menu.hide()
	host = GFServantsWorkbench.new() if kind == 3 else GFWorkbench3D.new() if kind == 0 else GFGomokuWorkbench.new() if kind == 1 else GFCreationWorkbench.new()
	var embedded := kind == 3
	if OS.has_feature("web") and kind in [0, 1]:
		var project = JavaScriptBridge.eval("new URLSearchParams(window.location.search).get('project') || ''")
		if project is String:
			host.save_namespace = project
			embedded = not project.is_empty()
			if kind == 0: host.auto_start = embedded
	var frame = MarginContainer.new()
	frame.name = "GameFrame"
	frame.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	frame.add_theme_constant_override("margin_top", 0 if embedded else 52)
	add_child(frame)
	host.size_flags_vertical = Control.SIZE_EXPAND_FILL
	frame.add_child(host)
	back.visible = not embedded
	back.move_to_front()

func _close() -> void:
	get_tree().paused = false
	var frame = get_node("GameFrame")
	remove_child(frame)
	frame.queue_free()
	host = null
	menu.show()
	back.hide()
