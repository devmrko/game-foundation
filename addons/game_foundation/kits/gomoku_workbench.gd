class_name GFGomokuWorkbench
extends Control
@export var content_path = ""
@export var save_namespace = ""
var game: GFGameSession
var board: GFGomokuBoard
var status: Label
var info: Label
var _options = {"size": 15, "win_length": 5}
var _save_path = "user://gomoku-progress.json"

func _ready() -> void:
	if content_path != "":
		var loaded = GFStorage.read_json(content_path)
		if loaded.error == "" and loaded.data is Dictionary:
			_options = loaded.data.get("options", _options)
			_save_path = "user://gomoku-" + str(loaded.data.get("id", "default")).sha256_text() + ".json"
	if save_namespace != "": _save_path = "user://gomoku-studio-" + save_namespace.sha256_text() + ".json"
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var theme = Theme.new()
	var font = FontVariation.new()
	font.base_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	font.variation_opentype = {TextServerManager.get_primary_interface().name_to_tag("wght"): 500}
	theme.default_font = font
	theme.default_font_size = 18
	self.theme = theme
	var background = ColorRect.new()
	background.color = Color("11212b")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var margin = MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for edge in ["left", "right", "top", "bottom"]: margin.add_theme_constant_override("margin_" + edge, 20)
	add_child(margin)
	var column = VBoxContainer.new()
	column.add_theme_constant_override("separation", 12)
	margin.add_child(column)
	status = Label.new()
	status.add_theme_font_size_override("font_size", 24)
	column.add_child(status)
	board = GFGomokuBoard.new()
	board.size_flags_vertical = Control.SIZE_EXPAND_FILL
	board.placed.connect(_place)
	column.add_child(board)
	var row = HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	column.add_child(row)
	for entry in [["새 대국", _new_game], ["진행 저장", _save], ["이어 하기", _load_game]]:
		var button = Button.new()
		button.text = entry[0]
		button.custom_minimum_size = Vector2(110, 42)
		button.pressed.connect(entry[1])
		row.add_child(button)
	info = Label.new()
	info.text = "같은 기기에서 두 사람이 번갈아 둡니다. 자유룰 · 금수 없음 · AI 없음"
	info.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(info)
	_new_game()

func _new_game() -> void:
	var kit = GFGomokuKit.new(_options)
	game = GFGameSession.new(kit)
	if kit.initialization_error != "":
		status.text = kit.initialization_error
		return
	game.changed.connect(_refresh)
	_refresh()

func _refresh() -> void:
	board.state = game.view().state
	board.queue_redraw()
	if board.state.finished:
		status.text = ("흑 승리" if board.state.winner == "black" else "백 승리") if board.state.winner != "" else "무승부"
	else: status.text = ("흑 차례" if board.state.turn == "black" else "백 차례") + " · " + str(board.state.moves.size()) + "수"

func _place(x: int, y: int) -> void:
	var current = game.view()
	var result = game.dispatch(current.state.turn, {"type": "place", "x": x, "y": y}, current.revision)
	if result.error != "": info.text = result.error

func _save() -> void:
	var error = GFStorage.write_json(_save_path, game.snapshot())
	info.text = "진행을 저장했습니다." if error == "" else error

func _load_game() -> void:
	var loaded = GFStorage.read_json(_save_path)
	if loaded.error != "": info.text = loaded.error
	elif not loaded.data is Dictionary: info.text = "저장 객체가 올바르지 않습니다."
	else:
		var error = game.restore(loaded.data)
		info.text = "진행을 복원했습니다." if error == "" else error
