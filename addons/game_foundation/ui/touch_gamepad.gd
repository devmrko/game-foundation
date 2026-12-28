class_name GFTouchGamepad
extends Control
## Analog movement plus configurable actions. Touch indices never share ownership.
signal action_pressed(action: String)
var axis := Vector2.ZERO
var enabled := false:
	set(value):
		if enabled == value: return
		enabled = value
		if not enabled: reset()
		queue_redraw()
var actions: Array[Dictionary] = []
var owners: Dictionary = {}
var flash := 0.0
var stick_id := -2
var stick_position := Vector2.ZERO
var caption_font: Font
const MOUSE_ID := -1

func _ready() -> void:
	caption_font = GFMobileTheme.font(650)
	custom_minimum_size = Vector2(288,180)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	get_window().focus_exited.connect(reset)
	visibility_changed.connect(func():
		if not is_visible_in_tree(): reset())
	resized.connect(func(): reset(); queue_redraw())

func configure(definitions: Array[Dictionary]) -> void:
	reset(); actions = definitions.duplicate(true); queue_redraw()

func set_status(id: String, caption: String, available: bool, symbol := "", remaining := 0.0) -> void:
	for entry in actions:
		if entry.id == id:
			if entry.get("status","") == caption and entry.get("available",true) == available and entry.get("symbol","") == symbol and is_equal_approx(float(entry.get("remaining",0.0)),remaining): return
			if id == "race_item" and symbol != "bag" and symbol != "" and entry.get("symbol","") != symbol and enabled: flash = 0.55
			entry.status = caption; entry.available = available; entry.symbol = symbol; entry.remaining = remaining; queue_redraw(); return

func _process(delta: float) -> void:
	if flash > 0: flash = maxf(0,flash-delta); queue_redraw()

func stick_center() -> Vector2:
	return Vector2(62 if size.x < 356 else 78,size.y/2-4)

func button_center(index: int) -> Vector2:
	return Vector2(size.x-(44 if size.x < 356 else 66)-(actions.size()-1-index)*(82 if size.x < 356 else 100),size.y/2-4)

func reset() -> void:
	axis = Vector2.ZERO; owners.clear(); stick_id = -2; stick_position = Vector2.ZERO; queue_redraw()

func _input(event: InputEvent) -> void:
	if not enabled or not is_visible_in_tree(): return
	var consumed := false
	if event is InputEventScreenTouch:
		consumed = _pointer(event.index,event.position,event.pressed,event.canceled)
	elif event is InputEventScreenDrag:
		consumed = _drag(event.index,event.position)
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.device != InputEvent.DEVICE_ID_EMULATION:
		consumed = _pointer(MOUSE_ID,event.position,event.pressed,false)
	elif event is InputEventMouseMotion and event.device != InputEvent.DEVICE_ID_EMULATION:
		consumed = _drag(MOUSE_ID,event.position)
	if consumed: get_viewport().set_input_as_handled()

func _pointer(id: int, point: Vector2, down: bool, canceled: bool) -> bool:
	if not down or canceled:
		if not owners.has(id): return false
		owners.erase(id)
		if stick_id == id: stick_id = -2; axis = Vector2.ZERO; stick_position = Vector2.ZERO
		queue_redraw(); return true
	var local := get_global_transform_with_canvas().affine_inverse()*point
	if owners.has(id): return true
	if stick_id == -2 and local.distance_to(stick_center()) <= (54 if size.x < 356 else 68):
		stick_id = id; owners[id] = "stick"; _move_stick(local); return true
	for i in range(actions.size()):
		if local.distance_to(button_center(i)) <= (34 if size.x < 356 else 42):
			owners[id] = actions[i].id; queue_redraw()
			if actions[i].get("available",true) and owners.values().count(actions[i].id) == 1: action_pressed.emit(actions[i].id)
			return true
	return false

func _drag(id: int, point: Vector2) -> bool:
	if not owners.has(id): return false
	if stick_id == id: _move_stick(get_global_transform_with_canvas().affine_inverse()*point)
	return true

func _move_stick(local: Vector2) -> void:
	stick_position = (local-stick_center()).limit_length(48)
	var distance := stick_position.length()/48
	axis = Vector2.ZERO if distance <= 0.15 else stick_position.normalized()*((distance-0.15)/0.85)
	queue_redraw()

func _text(center: Vector2, text: String, font_size: int, color: Color) -> void:
	var font := caption_font
	draw_string(font,center-Vector2(font.get_string_size(text,HORIZONTAL_ALIGNMENT_LEFT,-1,font_size).x/2,0),text,HORIZONTAL_ALIGNMENT_LEFT,-1,font_size,color)

func _disc(at: Vector2, radius: float, fill: Color, pressed := false) -> void:
	draw_circle(at+Vector2(0,3 if pressed else 5),radius,Color(0.05,0.12,0.09,0.4))
	draw_circle(at,radius,Color("29493d"))
	draw_circle(at,radius-2,Color("d9c18b"))
	draw_circle(at,radius-5,fill)
	draw_arc(at,radius-7,PI*1.1,PI*1.85,32,Color(1,1,0.9,0.24),1.5,true)

func _caption(at: Vector2, text: String) -> void:
	var width := caption_font.get_string_size(text,HORIZONTAL_ALIGNMENT_LEFT,-1,12).x+20
	var rect := Rect2(at-Vector2(width/2,12),Vector2(width,24))
	var box := GFMobileTheme.panel(Color("244f46"),Color("cab888"),8,0)
	draw_style_box(box,rect)
	_text(at+Vector2(0,4),text,12,Color("fff5dc"))

func _draw() -> void:
	if caption_font == null: return
	var ink := Color("fff5dc")
	var center := stick_center()
	var stick_radius := 52.0 if size.x < 356 else 66.0
	_disc(center,stick_radius,Color(0.14,0.31,0.27,0.86),stick_id != -2)
	for direction in [Vector2.UP,Vector2.DOWN,Vector2.LEFT,Vector2.RIGHT]:
		var tip: Vector2 = center+direction*(stick_radius-13)
		draw_line(tip,tip-direction.rotated(0.65)*7,ink,2,true); draw_line(tip,tip-direction.rotated(-0.65)*7,ink,2,true)
	_disc(center+stick_position,24,Color("f3bf56") if stick_id != -2 else Color("ede0bb"),stick_id != -2)
	for i in range(actions.size()):
		var entry: Dictionary = actions[i]
		var at := button_center(i)
		var available: bool = enabled and entry.get("available",true)
		var pressed: bool = entry.id in owners.values()
		var radius := 34.0 if size.x < 356 else 42.0
		var fill := Color("f3bf56") if i == 0 else Color("fff0c9")
		if not available: fill = Color("a6afa2")
		elif pressed: fill = fill.darkened(0.16)
		_disc(at,radius,fill,pressed)
		if entry.get("symbol","") != "":
			var extent := radius*1.05
			draw_texture_rect(GFGameSymbols.texture(entry.symbol),Rect2(at-Vector2.ONE*extent/2,Vector2.ONE*extent),false,Color.WHITE if available else Color(0.7,0.74,0.69,0.8))
		else: _text(at+Vector2(0,8),str(entry.get("label","")),24,Color("263e39"))
		var badge := at+Vector2(radius*0.66,-radius*0.68)
		draw_circle(badge,11,Color("244f46")); draw_arc(badge,11,0,TAU,32,Color("d9c18b"),1.5,true)
		_text(badge+Vector2(0,4),str(entry.get("label","")),12,ink)
		if float(entry.get("remaining",0.0)) > 0:
			draw_arc(at,radius-1,-PI/2,-PI/2+TAU*clampf(entry.remaining,0,1),48,Color("f3bf56"),4,true)
			if str(entry.get("status","")).ends_with("초"):
				draw_circle(at,radius-7,Color(0.10,0.19,0.15,0.78))
				_text(at+Vector2(0,7),str(entry.status).trim_suffix("초"),20,ink)
		if i == actions.size()-1 and flash > 0:
			draw_arc(at,radius+3+(0.55-flash)*18,0,TAU,48,Color(1,0.86,0.43,flash/0.55),3,true)
		var caption := str(entry.get("name",""))
		if str(entry.get("status","")) in ["없음","개봉 중…"]: caption = str(entry.status)
		_caption(at+Vector2(0,radius+21),caption)
