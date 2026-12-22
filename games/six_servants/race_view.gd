class_name GFServantsRaceView
extends Control
## Reads only the authorized viewer state; never holds the full online simulation.
var content_path := GFServantsKit.CONFIG_PATH
var state: Dictionary = {}
var viewer := "black"
var config: Dictionary
var atlas: Texture2D
var backdrop: Texture2D
var layout := GFTrackLayout2D.new()
var clock := 0.0
var actors: Dictionary = {}
var feedback: GFVisualFeedback
var previous: Dictionary = {}
var avoided: Dictionary = {}
var playing := false
var foot_clock := 0.0
var bursts: Array = []
var caption_font: Font = GFMobileTheme.font(650)
var scenery_layers: Array[GFScrollingScenery2D] = []
var warning_overlay: Control

func _ready() -> void:
	config = JSON.parse_string(FileAccess.get_file_as_string(content_path))
	atlas = load("res://games/six_servants/art/servants-v1.png")
	backdrop = load("res://games/six_servants/art/seasons-vertical-v1.png")
	layout.orientation = str(config.get("orientation","vertical"))
	layout.scenery_curve = Curve.new()
	for entry in config.seasons:
		layout.scenery_curve.add_point(Vector2(float(entry.from)/float(config.length),float(entry.get("scenery_position",float(entry.from)/float(config.length)))),0,0,Curve.TANGENT_LINEAR,Curve.TANGENT_LINEAR)
	layout.scenery_curve.add_point(Vector2.ONE,0,0,Curve.TANGENT_LINEAR,Curve.TANGENT_LINEAR)
	for entry in config.seasons:
		var layer := GFScrollingScenery2D.new()
		layer.z_index = 0
		layer.show_behind_parent = true
		add_child(layer)
		scenery_layers.append(layer)
	warning_overlay = Control.new()
	warning_overlay.name = "LandingWarnings"
	warning_overlay.z_index = 30
	warning_overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	warning_overlay.draw.connect(_draw_landing_warnings)
	add_child(warning_overlay)
	feedback = GFVisualFeedback.new()
	feedback.sound_enabled = true
	feedback.effects_volume = 0.35
	feedback.z_index = 20
	add_child(feedback)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	clip_contents = true
	custom_minimum_size = Vector2(240,160)

func _process(delta: float) -> void:
	clock += delta
	warning_overlay.queue_redraw()
	for burst in bursts: burst.age += delta
	bursts = bursts.filter(func(b): return b.age < 0.6)
	if state.is_empty():
		for actor in actors.values(): actor.hide()
		previous = {}
		queue_redraw()
		return
	var me: Dictionary = state.racers[viewer]
	layout.configure(size,Vector2(backdrop.get_size()),float(state.length),_camera_progress())
	_update_scenery()
	for seat in state.racers:
		var r: Dictionary = state.racers[seat]
		if not actors.has(seat):
			actors[seat] = GFDeformableCharacter2D.new()
			add_child(actors[seat])
		var actor: GFDeformableCharacter2D = actors[seat]
		if actor.get_meta("kind","") != r.kind:
			actor.configure(config.characters[r.kind],"up" if layout.orientation == "vertical" else "right"); actor.set_meta("kind",r.kind)
		actor.show()
		actor.position = _visual_position(seat)
		actor.play_outcome(("draw" if state.winner == "" else "win" if seat == state.winner else "lose") if state.finished else "")
		actor.z_index = 1+int(clampf(actor.position.y,0,size.y)/24)
		if r.kind == "frost" and GFServantsKit.season_at(config,r.x).id == "summer" and playing: actor.position.x += sin(clock*35)*1.8
		actor.update_state(r,delta,playing and state.countdown<=0 and not state.finished)
		var tint := Color.WHITE
		for effect in r.effects:
			var colors := {"sleep":Color("b7a5ef"),"shrink":Color("f3a5dd"),"water":Color("8ecdf5"),"boost":Color("ffe5a0"),"shield":Color("b0f8db")}
			tint = tint*colors.get(effect.id,Color.WHITE)
		actor.modulate = tint
	if playing and not previous.is_empty(): _effects(me,delta)
	previous = state.duplicate(true)
	queue_redraw()

func _effects(me: Dictionary, delta: float) -> void:
	if not previous.racers.has(viewer): return
	var old: Dictionary = previous.racers[viewer]
	var point := layout.project(me.x,me.y)-Vector2(0,38)
	if old.get("opening",0) <= 0 and me.get("opening",0) > 0: _emit("collect",point,"상자 개봉",Color("fbe197"))
	if old.item == "" and me.item != "": _emit("collect",point,config.items[me.item].name+" 획득",Color("fbe197"))
	if old.item != "" and me.item == "": _emit("reward" if config.items[old.item].get("target") == "self" else "plant",point,config.items[old.item].name+" 사용",Color("bd88da"))
	for effect in me.effects:
		var prior: Array = old.effects.filter(func(entry): return entry.id == effect.id)
		if prior.is_empty() or effect.remaining > prior[0].remaining+0.1:
			var positive: bool = effect.get("polarity") == "buff"
			_emit("reward" if positive else "hurt",point,config.items[effect.id].name,Color("7de2ca") if positive else Color("ec7383"))
	if me.notice == "보호막으로 함정 방어" and old.notice != me.notice: _emit("reward",point,"방어",Color("7de2ca"))
	if me.notice == "청각 회피 · 디버프 무효" and old.notice != me.notice: _emit("reward",point,"청각 회피",Color("c8b3f1"))
	if old.cooldown <= 0 and me.cooldown > 0: _emit("reward",point,"능력",Color("9ae5d8"))
	if old.water != me.water: _emit("collect" if me.water else "water",point,"물 마심" if me.water else "물 분사 가속!",Color("79cbed"))
	for trap in previous.traps:
		if trap.owner == viewer or avoided.has(trap.id): continue
		if old.x <= trap.x and me.x > trap.x and absf(me.y-trap.y) > 28 and absf(me.y-trap.y) < 100:
			avoided[trap.id] = true
			_emit("kick",point,"회피",Color("99df8b"))
	foot_clock += delta*absf(me.vx)/200.0
	if foot_clock > 0.32:
		foot_clock = 0
		feedback.play_sound("step")

func _emit(kind: String, point: Vector2, caption: String, tint: Color) -> void:
	var options := {"color":tint,"intensity":1.8,"font_size":22}
	if kind == "water": options.merge({"direction":Vector2.DOWN if layout.orientation == "vertical" else Vector2.LEFT,"spread":28,"speed":210})
	feedback.play(kind,point,caption,options)
	bursts.append({"point":point,"age":0.0,"color":tint})

func _text(point: Vector2, value: String, color := Color("19313b"), pixels := 18) -> void:
	var font := caption_font
	draw_string_outline(font,point,value,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels,3,Color("fff7df"))
	draw_string(font,point,value,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels,color)

func _hud_text(point: Vector2, value: String, color: Color, pixels: int) -> void:
	draw_string(caption_font,point,value,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels,color)

func standings() -> Array:
	if state.is_empty(): return []
	var order: Array = state.racers.keys()
	order.sort_custom(func(a,b):
		if a == b: return false
		if state.finished and state.winner != "": return a == state.winner
		return state.racers[a].x > state.racers[b].x)
	var tied: bool = (state.finished and state.winner == "") or absf(state.racers[order[0]].x-state.racers[order[1]].x) < 0.01
	var rows: Array = []
	for i in range(order.size()):
		var r: Dictionary = state.racers[order[i]]
		rows.append({"seat":order[i],"rank":1 if tied else i+1,"tied":tied,"percent":mini(100 if r.x >= state.length else 99,int(floor(float(r.x)/float(state.length)*100)))})
	return rows

func _draw() -> void:
	if config == null: return
	if state.is_empty(): return
	var me: Dictionary = state.racers[viewer]
	# Scenery already contains the central path; only mark collision-lane boundaries.
	var side := layout.road_width/2
	for sign in [-1,1]:
		draw_line(Vector2(size.x/2+sign*side,0),Vector2(size.x/2+sign*side,size.y),Color(0.25,0.27,0.20,0.25),2)
	for source in state.get("water_sources",[]):
		if state.finished or not source.available or absf(source.x-me.x) > 1400: continue
		var water_at := layout.project(source.x,source.y)
		draw_ellipse(water_at,42,17,Color("3e9dc0"))
		draw_ellipse(water_at-Vector2(0,3),34,11,Color("8edcea"))
		draw_texture_rect(GFGameSymbols.texture("water"),Rect2(water_at-Vector2(16,28),Vector2(32,32)),false)
	for pickup in state.pickups:
		if state.finished or pickup.ready > 0 or absf(pickup.x-me.x) > 1400: continue
		var pos := layout.project(pickup.x,pickup.y)
		pos.y -= 20+sin(clock*3+pickup.x)*4
		draw_circle(pos,24,Color(0.16,0.12,0.25,0.8))
		draw_arc(pos,24,0,TAU,32,Color("ffe2a2"),2,true)
		draw_texture_rect(GFGameSymbols.texture("box"),Rect2(pos-Vector2(20,20),Vector2(40,40)),false)
		if pickup.has("preview_polarity"):
			var helpful: bool = pickup.preview_polarity == "buff"
			var marker_color := Color("4fe0af") if helpful else Color("ff788c")
			draw_arc(pos,28,0,TAU,40,marker_color,3,true)
			var badge := pos+Vector2(20,-20)
			draw_circle(badge,10,Color("243a43"))
			draw_line(badge-Vector2(5,0),badge+Vector2(5,0),marker_color,3,true)
			if helpful: draw_line(badge-Vector2(0,5),badge+Vector2(0,5),marker_color,3,true)
	for trap in state.traps:
		if state.finished: continue
		var pos := layout.project(trap.x,trap.y)
		if trap.get("landing",false) and trap.armed > 0: continue
		var color := Color("4f9dcd") if trap.item == "water" else Color("ad487e")
		draw_ellipse(pos,33,9,Color(color,0.7))
		draw_texture_rect(GFGameSymbols.texture(trap.item),Rect2(pos-Vector2(15,30),Vector2(30,30)),false)
		_text(pos+Vector2(-21,-35),"내 함정" if trap.owner == viewer else "감지!",color,15)
	var order: Array = state.racers.keys()
	order.sort_custom(func(a,b): return state.racers[a].y < state.racers[b].y)
	for seat in order:
		var racer: Dictionary = state.racers[seat]
		var pos := _visual_position(seat)
		if pos.y < -50 or pos.y > size.y+180: continue
		var height := 140.0
		draw_ellipse(pos+Vector2(0,8),28,7,Color(0,0,0,0.2))
		if not state.finished and racer.kind == "listener" and seat == viewer: draw_arc(pos-Vector2(0,50),73,-0.9,0.9,22,Color("765498"),2,true)
		if not state.finished and racer.kind == "frost" and racer.active > 0: draw_arc(pos-Vector2(0,50),60,0,TAU,32,Color("b4e7ff"),4,true)
		if not state.finished and racer.kind == "stout" and racer.active > 0:
			for jet in range(7):
				var start := pos+Vector2((jet-3)*5,4)
				var end := start+Vector2((jet-3)*7,65+sin(clock*30+jet)*12)
				draw_line(start,end,Color(0.35,0.8,1,0.75),5,true)
		if seat == viewer:
			var marker := pos+Vector2(0,23)
			draw_colored_polygon(PackedVector2Array([marker+Vector2(0,-5),marker+Vector2(-6,4),marker+Vector2(6,4)]),Color("244f46"))
			draw_colored_polygon(PackedVector2Array([marker+Vector2(0,-2),marker+Vector2(-3,2),marker+Vector2(3,2)]),Color("f3bf56"))
		var status_index := 0
		for effect in racer.effects:
			if state.finished: continue
			var effect_at := pos+Vector2(-35+status_index*42,-height-14)
			draw_texture_rect(GFGameSymbols.texture(effect.id),Rect2(effect_at,Vector2(28,28)),false)
			_text(effect_at+Vector2(0,42),"%.1f"%effect.remaining,Color("243a43"),13)
			if effect.id == "shield": draw_arc(pos-Vector2(0,55),65,0,TAU,48,Color(0.48,0.95,0.84,0.65),3,true)
			if effect.id == "shield":
				draw_arc(pos-Vector2(0,60),83+sin(clock*4)*3,0,TAU,64,Color(0.65,1,0.82,0.8),5,true)
			if effect.id == "sleep": _text(pos+Vector2(18,-105-sin(clock*3)*8),"Z z",Color("a887df"),30)
			if effect.id == "water":
				for ripple in range(3): draw_ellipse(pos+Vector2(0,ripple*9),26+ripple*9,7,Color(0.3,0.7,1,0.6-ripple*0.15))
			if effect.id == "boost":
				for offset in [-32,-16,0,16,32]: draw_line(pos+Vector2(offset,8),pos+Vector2(offset,65+sin(clock*25+offset)*14),Color(1,0.85,0.4,0.8),4,true)
			status_index += 1
	for burst in bursts:
		draw_arc(burst.point,12+burst.age*100,0,TAU,36,Color(burst.color,1-burst.age/0.6),3,true)
	var finish := layout.project(state.length,0)
	if finish.y > 65 and finish.y < size.y:
		var cells := 12
		var cell_width := side*2/cells
		for row in range(2):
			for cell in range(cells):
				draw_rect(Rect2(finish+Vector2(-side+cell*cell_width,row*7-7),Vector2(cell_width+0.5,7)),Color("fff4da") if (row+cell)%2 == 0 else Color("29493d"))
	var standings_at := Vector2(maxf(8,size.x-138),10)
	var panel := _box(Color("243a43")); panel.bg_color.a = 0.92
	draw_style_box(panel,Rect2(standings_at,Vector2(128,76)))
	_hud_text(standings_at+Vector2(10,18),"순위",Color("fff4de"),12)
	var rows := standings()
	for i in range(rows.size()):
		var row: Dictionary = rows[i]
		var caption := ("=1" if row.tied else str(row.rank))+"  "+("나" if row.seat == viewer else "상대")
		_hud_text(standings_at+Vector2(10,40+i*23),caption,Color("f7d488") if row.seat == viewer else Color("fff4de"),14)
		_hud_text(standings_at+Vector2(91,40+i*23),str(row.percent)+"%",Color("fff4de"),11)
	if state.countdown > 0:
		_text(size/2-Vector2(20,0),str(ceili(state.countdown)),Color("764d27"),70)

func _draw_landing_warnings() -> void:
	if state.is_empty() or state.finished: return
	for trap in state.traps:
		if not trap.get("landing",false) or trap.armed <= 0: continue
		var pos := layout.project(trap.x,trap.y)
		var ready: float = clampf(1.0-float(trap.armed)/float(trap.throw_seconds),0,1)
		var danger := Color("ff788c")
		warning_overlay.draw_circle(pos,30,Color(0.16,0.08,0.12,0.65))
		warning_overlay.draw_arc(pos,29,0,TAU*ready,36,danger,4,true)
		warning_overlay.draw_line(pos-Vector2(9,0),pos+Vector2(9,0),danger,3,true)
		warning_overlay.draw_line(pos-Vector2(0,9),pos+Vector2(0,9),danger,3,true)
		var launch := layout.project(float(trap.launch_x),float(trap.launch_y))
		var airborne := launch.lerp(pos,ready)-Vector2(0,sin(ready*PI)*95)
		warning_overlay.draw_texture_rect(GFGameSymbols.texture(trap.item),Rect2(airborne-Vector2(16,16),Vector2(32,32)),false)
		warning_overlay.draw_string_outline(caption_font,pos+Vector2(-17,-36),"회피!",HORIZONTAL_ALIGNMENT_LEFT,-1,16,3,Color("243a43"))
		warning_overlay.draw_string(caption_font,pos+Vector2(-17,-36),"회피!",HORIZONTAL_ALIGNMENT_LEFT,-1,16,danger)

func _camera_progress() -> float:
	if state.is_empty(): return 140.0
	if state.finished and state.winner != "": return float(state.racers[state.winner].x)
	return float(state.racers[viewer].x)

func _update_scenery() -> void:
	var progress := _camera_progress()
	var active_index := 0
	for i in range(config.seasons.size()):
		if progress >= float(config.seasons[i].from): active_index = i
	var active: Dictionary = config.seasons[active_index]
	var blend := 1.0 if active_index == 0 else smoothstep(float(active.from),float(active.from)+float(active.get("transition_distance",400)),progress)
	for i in range(scenery_layers.size()):
		var entry: Dictionary = config.seasons[i]
		var layer := scenery_layers[i]
		layer.visible = i == active_index or (i == active_index-1 and blend < 1.0)
		if not layer.visible: continue
		var region: Array = entry.get("scenery_region",[0,0,1,1])
		layer.configure(backdrop,Rect2(region[0],region[1],region[2],region[3]),size,progress,absf(layout.transform.x.y))
		layer.modulate.a = blend if i == active_index else 1.0

func _visual_position(seat: String) -> Vector2:
	return layout.project(state.racers[seat].x,state.racers[seat].y)

func _box(color: Color) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = color
	style.border_color = Color("85572f")
	style.set_border_width_all(2)
	style.set_corner_radius_all(6)
	return style
