class_name GFChessCoachBoard
extends Control
signal move_requested(from: String, to: String)
signal square_selected(square: String)
var view_3d: GFChessBoard3D
var use_3d := true
var touch_origin := Vector2.ZERO
var touch_dragged := false
var state: Dictionary = {}
var selected := ""
var inspected := ""
var selection_overlay: Control
var candidate: Dictionary = {}
var show_threats := false
var art: Dictionary = {}
var side := 0.0
var origin := Vector2.ZERO
var font: Font = GFMobileTheme.font(600)
func _ready() -> void:
	mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	tooltip_text = "말을 누르면 역할과 이동 규칙을 확인합니다."
	custom_minimum_size = Vector2(280,280)
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for color in ["w","b"]:
		for piece in ["K","Q","R","B","N","P"]:
			art[color+piece.to_lower()] = load("res://games/chess_coach/art/"+color+piece+".svg")
	view_3d = GFChessBoard3D.new(); add_child(view_3d); view_3d.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	selection_overlay = Control.new(); selection_overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	selection_overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); add_child(selection_overlay)
	selection_overlay.draw.connect(_draw_selection_overlay)
	resized.connect(queue_redraw)
func configure(value: Dictionary) -> void:
	if state.get("fen","") != value.get("fen",""): inspected = ""; selected = ""
	state = value
	if view_3d != null: view_3d.configure(state,inspected if inspected != "" else selected,candidate,show_threats)
	if selected != "" and not state.get("board",[]).any(func(p): return p.square == selected and p.color == "w"): selected = ""
	queue_redraw()
func point(square: String) -> Vector2:
	return origin+Vector2("abcdefgh".find(square[0])+0.5,8-int(square[1])+0.5)*side
func piece_at(square: String) -> Dictionary:
	for p in state.get("board",[]):
		if p.square == square: return p
	return {}
func clear_selection() -> void:
	selected = ""; inspected = ""; candidate = {}; queue_redraw()
func set_dimension(enabled: bool) -> void:
	use_3d = enabled; view_3d.visible = enabled
	view_3d.stop_animations(); queue_redraw()
func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch:
		if event.pressed: touch_origin = event.position; touch_dragged = false; return
		if not touch_dragged: activate_at(event.position); accept_event()
	elif event is InputEventScreenDrag:
		if event.position.distance_to(touch_origin) > 12: touch_dragged = true
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and not event.pressed and event.device != -1:
		activate_at(event.position); accept_event()
func activate_at(at: Vector2) -> void:
	if state.is_empty() or (use_3d and view_3d.animating): return
	var square := ""
	if use_3d: square = view_3d.square_at(at)
	else:
		var pos := at-origin
		var cell := Vector2i(floori(pos.x/side),floori(pos.y/side))
		if cell.x >= 0 and cell.x <= 7 and cell.y >= 0 and cell.y <= 7: square = "abcdefgh"[cell.x]+str(8-cell.y)
	if square == "": return
	var piece := piece_at(square)
	var may_move: bool = not state.get("busy",false) and state.get("turn","w") == "w" and not state.get("over",false)
	var legal_target: bool = state.get("legal",[]).any(func(m): return m.from == selected and m.to == square)
	if may_move and selected != "" and legal_target:
		var from := selected; clear_selection(); move_requested.emit(from,square)
	else:
		selected = square if may_move and not piece.is_empty() and piece.color == "w" else ""
		inspected = square if not piece.is_empty() else ""
		square_selected.emit(inspected)
	queue_redraw()
func _arrow(from: String, to: String, color: Color) -> void:
	var a := point(from); var b := point(to); var direction := (b-a).normalized()
	b -= direction*side*0.18
	draw_line(a,b,color,maxf(3,side*0.075),true)
	var edge := direction.orthogonal()*side*0.14
	draw_colored_polygon(PackedVector2Array([b,b-direction*side*0.22+edge,b-direction*side*0.22-edge]),color)
func _draw() -> void:
	if selection_overlay != null: selection_overlay.queue_redraw()
	if use_3d:
		if view_3d != null: view_3d.configure(state,inspected if inspected != "" else selected,candidate,show_threats)
		return
	side = maxf(1,minf(size.x-24,size.y-24)/8)
	origin = Vector2((size.x-side*8)/2,(size.y-side*8)/2-2)
	draw_style_box(GFMobileTheme.panel(Color("253e38"),Color("253e38"),8,0),Rect2(origin-Vector2.ONE*5,Vector2.ONE*(side*8+10)))
	var last = state.get("lastMove")
	for rank in range(8):
		for file in range(8):
			var square: String = "abcdefgh"[file]+str(8-rank)
			var rect := Rect2(origin+Vector2(file,rank)*side,Vector2.ONE*side)
			draw_rect(rect,Color("ede5d0") if (file+rank)%2 == 0 else Color("6b8a75"))
			if last is Dictionary and (square == last.from or square == last.to): draw_rect(rect,Color(0.95,0.80,0.28,0.32))
			if square == selected: draw_rect(rect.grow(-2),Color("f1c65b"),false,3)
			if rank == 7: draw_string(font,rect.position+Vector2(3,side-4),"abcdefgh"[file],HORIZONTAL_ALIGNMENT_LEFT,-1,11,Color("183b31"))
			if file == 0: draw_string(font,rect.position+Vector2(3,13),str(8-rank),HORIZONTAL_ALIGNMENT_LEFT,-1,11,Color("183b31"))
	if show_threats:
		for threat in state.get("threats",[]):
			var at := point(threat.square)
			draw_circle(at,side*0.43,Color(0.83,0.19,0.18,0.16))
			draw_arc(at,side*0.42,0,TAU,40,Color("b34036"),3,true)
	for piece in state.get("board",[]):
		var red: bool = state.get("theme","") == "looking-glass" and piece.color == "b"
		var texture: Texture2D = art.get(("w" if red else piece.color)+piece.type)
		if texture != null: draw_texture_rect(texture,Rect2(point(piece.square)-Vector2.ONE*side*0.43,Vector2.ONE*side*0.86),false,Color("bd625c") if red else Color.WHITE)
	for move in state.get("legal",[]):
		if move.from != selected: continue
		var at := point(move.to)
		if piece_at(move.to).is_empty(): draw_circle(at,side*0.12,Color(0.1,0.25,0.17,0.48))
		else: draw_arc(at,side*0.44,0,TAU,36,Color("e3ae45"),4,true)
	if candidate.has("from") and candidate.has("to"): _arrow(candidate.from,candidate.to,Color(0.95,0.65,0.14,0.85))

func _draw_selection_overlay() -> void:
	var active := inspected if inspected != "" else selected
	if active == "" or piece_at(active).is_empty(): return
	var points := PackedVector2Array()
	var anchor: Vector2
	if use_3d:
		var center := GFChessBoard3D.world_point(active)+Vector3(0,.08,0)
		for delta in [Vector3(-.48,0,-.48),Vector3(.48,0,-.48),Vector3(.48,0,.48),Vector3(-.48,0,.48)]: points.append(view_3d.camera.unproject_position(center+delta))
		var height := float(view_3d.pieces[active].get_meta("height",1.7)) if view_3d.pieces.has(active) else 1.7
		anchor = view_3d.camera.unproject_position(center+Vector3(0,height+.1,0))
	else:
		var center := point(active)
		for delta in [Vector2(-.48,-.48),Vector2(.48,-.48),Vector2(.48,.48),Vector2(-.48,.48)]: points.append(center+delta*side)
		anchor = center-Vector2(0,side*.6)
	points.append(points[0])
	selection_overlay.draw_polyline(points,Color("12394f"),8,true)
	selection_overlay.draw_polyline(points,Color("65d5f4"),4,true)
	var role := {"p":"폰","n":"나이트","b":"비숍","r":"룩","q":"퀸","k":"킹"}
	var caption: String = str(role[piece_at(active).type])+" · "+active
	if state.get("story") is Dictionary:
		for actor in state.story.characters:
			if actor.alive and actor.square == active: caption = actor.name+" · "+caption; break
	var extent := font.get_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,14)+Vector2(20,14)
	var at := Vector2(clampf(anchor.x-extent.x/2,4,maxf(4,size.x-extent.x-4)),clampf(anchor.y-extent.y,4,maxf(4,size.y-extent.y-4)))
	selection_overlay.draw_style_box(GFMobileTheme.panel(Color("173e55"),Color("65d5f4"),6,0),Rect2(at,extent))
	selection_overlay.draw_string(font,at+Vector2(10,extent.y-8),caption,HORIZONTAL_ALIGNMENT_LEFT,-1,14,Color.WHITE)
