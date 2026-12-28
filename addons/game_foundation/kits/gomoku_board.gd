class_name GFGomokuBoard
extends Control
signal placed(x: int, y: int)
var state: Dictionary = {}

func _ready() -> void:
	custom_minimum_size = Vector2(360, 360)
	mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	resized.connect(queue_redraw)

func _geometry() -> Rect2:
	var edge = minf(size.x, size.y) - 48
	return Rect2((size - Vector2.ONE * edge) / 2, Vector2.ONE * edge)

func _gui_input(event: InputEvent) -> void:
	if state.is_empty() or state.finished: return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		var area = _geometry()
		var cell = area.size.x / (state.size - 1)
		var point = (event.position - area.position) / cell
		var x = roundi(point.x)
		var y = roundi(point.y)
		if x >= 0 and y >= 0 and x < state.size and y < state.size and point.distance_to(Vector2(x, y)) < 0.45:
			placed.emit(x, y)
			accept_event()

func _draw() -> void:
	if state.is_empty(): return
	var area = _geometry()
	var cell = area.size.x / (state.size - 1)
	draw_style_box(_surface(), Rect2(Vector2.ZERO, size))
	for index in range(state.size):
		var step = index * cell
		draw_line(area.position + Vector2(step, 0), area.position + Vector2(step, area.size.y), Color("876342"), 1, true)
		draw_line(area.position + Vector2(0, step), area.position + Vector2(area.size.x, step), Color("876342"), 1, true)
	var center = int(state.size) / 2
	for point in [Vector2i(center, center), Vector2i(3, 3), Vector2i(state.size - 4, 3), Vector2i(3, state.size - 4), Vector2i(state.size - 4, state.size - 4)]:
		if state.size >= 9: draw_circle(area.position + Vector2(point) * cell, 3, Color("735239"))
	for y in range(state.size):
		for x in range(state.size):
			var value = int(state.board[y * state.size + x])
			if value == 0: continue
			var point = area.position + Vector2(x, y) * cell
			draw_circle(point + Vector2(1, 2), cell * 0.42, Color(0, 0, 0, 0.18))
			draw_circle(point, cell * 0.42, Color("222b33") if value == 1 else Color("faf7ee"), true, -1, true)
			draw_arc(point, cell * 0.42, 0, TAU, 32, Color("141b22") if value == 1 else Color("c3baa5"), 1, true)
	if not state.moves.is_empty():
		var last = state.moves.back()
		draw_circle(area.position + Vector2(last[1], last[2]) * cell, 3, Color("e08b53"))
	if state.line.size() == 2:
		draw_line(area.position + Vector2(state.line[0][0], state.line[0][1]) * cell, area.position + Vector2(state.line[1][0], state.line[1][1]) * cell, Color("d98435"), 3, true)

func _surface() -> StyleBoxFlat:
	var style = StyleBoxFlat.new()
	style.bg_color = Color("dbb783")
	style.set_corner_radius_all(8)
	return style
