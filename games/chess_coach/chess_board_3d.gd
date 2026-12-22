class_name GFChessBoard3D
extends SubViewportContainer
## Presentation only. Receives the same authoritative view as the 2D board.
var viewport: SubViewport
var stage: Node3D
var camera: Camera3D
var pieces: Dictionary = {}
var highlights: Node3D
var markers_key := ""
var position_key := ""
var tweens: Array[Tween] = []
var overhead := false
var animating := false
var last_state: Dictionary = {}

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE; stretch = true
	viewport = SubViewport.new(); viewport.own_world_3d = true; viewport.handle_input_locally = false
	viewport.render_target_update_mode = SubViewport.UPDATE_WHEN_VISIBLE
	viewport.msaa_3d = Viewport.MSAA_2X; add_child(viewport)
	stage = Node3D.new(); viewport.add_child(stage)
	var environment := WorldEnvironment.new(); var sky := Environment.new()
	sky.background_mode = Environment.BG_COLOR; sky.background_color = Color("1b2930")
	sky.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; sky.ambient_light_color = Color("d3e1dd"); sky.ambient_light_energy = .35
	sky.tonemap_mode = Environment.TONE_MAPPER_LINEAR; environment.environment = sky; stage.add_child(environment)
	var light := DirectionalLight3D.new(); light.rotation_degrees = Vector3(-58,-28,0); light.light_color = Color("fff0d5"); light.light_energy = .65; light.shadow_enabled = true; stage.add_child(light)
	var fill := DirectionalLight3D.new(); fill.rotation_degrees = Vector3(-38,140,0); fill.light_color = Color("bad4e0"); fill.light_energy = .18; stage.add_child(fill)
	GFSceneBuilder3D.box(stage,Vector3(0,-.42,0),Vector3(200,.25,200),Color("223138"))
	stage.add_child(GFChessPiece3D.create_board())
	for i in range(8):
		label("abcdefgh"[i],Vector3(i-3.5,.035,4.55))
		label(str(8-i),Vector3(-4.55,.035,i-3.5))
	highlights = Node3D.new(); stage.add_child(highlights)
	camera = Camera3D.new(); camera.projection = Camera3D.PROJECTION_ORTHOGONAL; camera.keep_aspect = Camera3D.KEEP_WIDTH; camera.current = true; stage.add_child(camera)
	resized.connect(fit_camera); fit_camera()

func label(value: String, at: Vector3) -> void:
	var node := Label3D.new(); node.text = value; node.font = GFMobileTheme.font(650); node.font_size = 42; node.pixel_size = .006; node.modulate = Color("eadbbc"); node.outline_size = 0
	node.position = at; node.rotation_degrees.x = -90; stage.add_child(node)

func fit_camera() -> void:
	if camera == null: return
	camera.position = Vector3(0,16,0.01) if overhead else Vector3(1.8,15,9)
	camera.look_at(Vector3(0,.12,0),Vector3.UP)
	camera.size = maxf(10.25,10.6*size.x/maxf(1,size.y)) if overhead else maxf(11.6,11.0*size.x/maxf(1,size.y))

func toggle_angle() -> void:
	overhead = not overhead; fit_camera()

static func world_point(square: String) -> Vector3:
	return Vector3("abcdefgh".find(square[0])-3.5,0,8-int(square[1])-3.5)

func screen_point(square: String) -> Vector2:
	return camera.unproject_position(world_point(square))*size/Vector2(viewport.size)

func square_at(at: Vector2) -> String:
	if camera == null or size.x <= 0 or size.y <= 0: return ""
	# Input is in container pixels; camera rays use the rendered viewport size.
	var pixel := at*Vector2(viewport.size)/size
	var origin := camera.project_ray_origin(pixel); var direction := camera.project_ray_normal(pixel)
	var best := INF; var hit_square := ""
	for square in pieces:
		var node: Node3D = pieces[square]
		var mesh: MeshInstance3D = node.get_child(0)
		var inverse := node.global_transform.affine_inverse()
		var local_origin := inverse*origin
		var local_direction := (inverse.basis*direction).normalized()
		var hit := GFChessPiece3D.pick_surface(mesh).intersect_ray(local_origin,local_direction)
		if not hit.is_empty():
			var distance := origin.distance_to(node.global_transform*hit.position)
			if distance < best: best = distance; hit_square = square
	if hit_square != "": return hit_square
	var hit = Plane(Vector3.UP,.04).intersects_ray(origin,direction)
	if not hit is Vector3: return ""
	var file := floori(hit.x+4); var rank := floori(hit.z+4)
	if file < 0 or file > 7 or rank < 0 or rank > 7: return ""
	return "abcdefgh"[file]+str(8-rank)

func stop_animations() -> void:
	for tween in tweens:
		if tween.is_valid(): tween.kill()
	tweens.clear(); animating = false
	for node in stage.get_children():
		if node.has_meta("captured"): node.queue_free()
	for square in pieces: pieces[square].position = world_point(square); pieces[square].scale = Vector3.ONE

func configure(state: Dictionary, selected: String, candidate: Dictionary, show_threats: bool) -> void:
	if stage == null: return
	var key := str(state.get("theme",""))+str(state.get("fen",JSON.stringify(state.get("board",[]))))
	if key != position_key:
		_sync_pieces(state); position_key = key
	last_state = state
	var next_markers := key+selected+JSON.stringify(candidate)+str(show_threats)
	if next_markers == markers_key: return
	markers_key = next_markers
	for child in highlights.get_children(): highlights.remove_child(child); child.queue_free()
	var last = state.get("lastMove")
	if last is Dictionary:
		mark(last.from,Color("bb9850"),true); mark(last.to,Color("bb9850"),true)
	if show_threats:
		for threat in state.get("threats",[]): mark(threat.square,Color("d26354"),true)
	if selected != "":
		mark(selected,Color("4bc9ef"),true)
		var ring := TorusMesh.new(); ring.inner_radius = .38; ring.outer_radius = .45; ring.rings = 32; ring.ring_segments = 12
		var surface := GFChessPiece3D.material(Color("4bc9ef")); surface.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		GFChessPiece3D.part(highlights,ring,world_point(selected)+Vector3(0,.13,0),surface)
		for move in state.get("legal",[]):
			if move.from == selected: mark(move.to,Color("4acfb2"),false)
	if candidate.has("from") and candidate.has("to"): arrow(candidate.from,candidate.to)

func _sync_pieces(state: Dictionary) -> void:
	stop_animations()
	if state.get("theme","") != last_state.get("theme",""):
		for node in pieces.values(): node.queue_free()
		pieces.clear()
	var target: Dictionary = {}
	for p in state.get("board",[]): target[p.square] = p
	var last = state.get("lastMove")
	var can_animate: bool = not position_key.is_empty() and last is Dictionary and pieces.has(last.from) and target.has(last.to)
	# Only forward one-ply transitions animate. Undo/restores snap to their exact state.
	can_animate = can_animate and state.get("history",[]).size() == last_state.get("history",[]).size()+1
	if can_animate:
		if pieces.has(last.to): _capture(last.to)
		var moving: Node3D = pieces[last.from]
		var destination_piece: Dictionary = target[last.to]
		if moving.get_meta("identity","") != destination_piece.color+destination_piece.type:
			var origin := moving.position; moving.queue_free()
			moving = GFChessPiece3D.create(destination_piece.type,destination_piece.color,state.get("theme","") == "looking-glass")
			moving.set_meta("identity",destination_piece.color+destination_piece.type); moving.set_meta("kind",destination_piece.type)
			moving.position = origin; stage.add_child(moving)
		pieces.erase(last.from); pieces[last.to] = moving
		_move(moving,world_point(last.to))
		if str(moving.get_meta("kind","")) == "k" and absf(world_point(last.to).x-world_point(last.from).x) > 1:
			var rank: String = last.to[1]; var rook_from := ("h" if last.to[0] == "g" else "a")+rank; var rook_to := ("f" if last.to[0] == "g" else "d")+rank
			if pieces.has(rook_from):
				var rook: Node3D = pieces[rook_from]; pieces.erase(rook_from); pieces[rook_to] = rook; _move(rook,world_point(rook_to))
	for square in pieces.keys():
		if not target.has(square):
			if can_animate: _capture(square)
			else: pieces[square].queue_free(); pieces.erase(square)
	for square in target:
		var p: Dictionary = target[square]
		if pieces.has(square) and pieces[square].get_meta("identity","") != p.color+p.type:
			pieces[square].queue_free(); pieces.erase(square)
		if not pieces.has(square):
			var node := GFChessPiece3D.create(p.type,p.color,state.get("theme","") == "looking-glass"); node.set_meta("identity",p.color+p.type); node.set_meta("kind",p.type)
			node.position = world_point(square); stage.add_child(node); pieces[square] = node

func _move(node: Node3D, destination: Vector3) -> void:
	animating = true
	var tween := create_tween(); tweens.append(tween)
	tween.tween_property(node,"position",node.position+Vector3(0,.22,0),.08)
	tween.tween_property(node,"position",destination+Vector3(0,.22,0),.18).set_trans(Tween.TRANS_SINE)
	tween.tween_property(node,"position",destination,.09)
	tween.tween_callback(func(): animating = false)

func _capture(square: String) -> void:
	var node: Node3D = pieces[square]; pieces.erase(square); node.set_meta("captured",true)
	var tween := create_tween(); tweens.append(tween)
	tween.tween_property(node,"scale",Vector3.ONE*.05,.20)
	tween.tween_callback(node.queue_free)

func mark(square: String, tint: Color, border: bool) -> void:
	var at := world_point(square)+Vector3(0,.055,0)
	var surface := GFChessPiece3D.material(tint); surface.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	if border:
		for data in [[Vector3(0,0,-.46),Vector3(.94,.018,.035)],[Vector3(0,0,.46),Vector3(.94,.018,.035)],[Vector3(-.46,0,0),Vector3(.035,.018,.94)],[Vector3(.46,0,0),Vector3(.035,.018,.94)]]:
			GFChessPiece3D.box(highlights,at+data[0],data[1],surface)
	else:
		var mesh := CylinderMesh.new(); mesh.top_radius = .13; mesh.bottom_radius = .13; mesh.height = .02
		GFChessPiece3D.part(highlights,mesh,at,surface)

func arrow(from: String, to: String) -> void:
	var a := world_point(from)+Vector3(0,.12,0); var b := world_point(to)+Vector3(0,.12,0)
	var direction := (b-a).normalized(); b -= direction*.22
	var surface := GFChessPiece3D.material(Color("edb33e")); surface.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	var shaft := CylinderMesh.new(); shaft.top_radius = .045; shaft.bottom_radius = .045; shaft.height = a.distance_to(b)-.2
	var line := GFChessPiece3D.part(highlights,shaft,(a+b-direction*.2)/2,surface); line.quaternion = Quaternion(Vector3.UP,direction)
	var tip := CylinderMesh.new(); tip.top_radius = 0; tip.bottom_radius = .16; tip.height = .32
	var head := GFChessPiece3D.part(highlights,tip,b-direction*.1,surface); head.quaternion = Quaternion(Vector3.UP,direction)
