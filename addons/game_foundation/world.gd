class_name GFWorld
extends Node2D

signal hint_changed(text: String)
signal interacted(message: String)

var session: GFSession
var actor: GFActor
var nearest = ""
var generation = 0
var art_theme: GFArtTheme
var ground_layer: TileMapLayer
var feedback: GFVisualFeedback
var sound_enabled = false
var effects_volume = 0.6
var shake_enabled = true

func bind_session(value: GFSession) -> void:
	if session != null and session.scene_changed.is_connected(_on_scene_changed):
		session.scene_changed.disconnect(_on_scene_changed)
	session = value
	session.scene_changed.connect(_on_scene_changed)
	build()

func _on_scene_changed(_id: String) -> void:
	build()

func build() -> void:
	generation += 1
	for child in get_children():
		remove_child(child)
		child.queue_free()
	nearest = ""
	art_theme = GFArtLibrary.theme_for(session.pack)
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	ground_layer = GFTerrain.build(self, art_theme)
	var camera = Camera2D.new()
	camera.position = Vector2(480, 250)
	add_child(camera)
	feedback = GFVisualFeedback.new()
	feedback.name = "VisualFeedback"
	feedback.z_index = 30
	feedback.camera = camera
	feedback.color = art_theme.particle_color
	feedback.sound_enabled = sound_enabled
	feedback.effects_volume = effects_volume
	feedback.shake_enabled = shake_enabled
	add_child(feedback)
	if not session.module.feedback.is_connected(_on_feedback):
		session.module.feedback.connect(_on_feedback)
	var scene: Dictionary = session.pack.scenes[session.scene_id]
	for rect in scene.obstacles:
		_add_wall(Rect2(rect[0], rect[1], rect[2], rect[3]))
	for rect in [Rect2(-30, -30, 1020, 30), Rect2(-30, 500, 1020, 30), Rect2(-30, 0, 30, 500), Rect2(960, 0, 30, 500)]:
		_add_wall(rect)
	for object in scene.objects:
		if object.behavior == "interact":
			var npc = _make_actor(object.character, art_theme.npc_skin)
			npc.position = Vector2(object.position[0], object.position[1])
			add_child(npc)
	actor = _make_actor(session.pack.player_character, art_theme.default_skin)
	actor.controllable = true
	actor.session = session
	actor.position = session.player_position
	add_child(actor)
	session.module.attach_world(self)
	queue_redraw()

func _make_actor(character_id: String, fallback_skin: String) -> GFActor:
	var character := GFActor.new()
	character.definition = session.pack.characters[character_id]
	character.skin_id = character.definition.get("skin", fallback_skin)
	character.art_theme = art_theme
	return character

func _on_feedback(kind: String, point: Vector2) -> void:
	feedback.play(kind, point)
	if kind == "hurt": actor.play_hit()
	if kind == "hit": actor.play_action()

func perform_action() -> String:
	return session.module.primary_action(self)

func _physics_process(delta: float) -> void:
	if session != null and actor != null:
		session.module.tick(delta, self)

func _add_wall(rect: Rect2) -> void:
	var body = StaticBody2D.new()
	body.position = rect.get_center()
	var collider = CollisionShape2D.new()
	var shape = RectangleShape2D.new()
	shape.size = rect.size
	collider.shape = shape
	body.add_child(collider)
	add_child(body)

func _process(_delta: float) -> void:
	if session == null or actor == null:
		return
	var closest = 78.0
	var next = ""
	var label = "캐릭터 가까이 이동해 대화하거나 출구를 이용하세요."
	for object in session.pack.scenes[session.scene_id].objects:
		var distance = actor.position.distance_to(Vector2(object.position[0], object.position[1]))
		if distance < closest:
			closest = distance
			next = object.id
			label = "E / 상호작용 · " + (session.pack.characters[object.character].name if object.behavior == "interact" else object.label)
	if next != nearest:
		nearest = next
		hint_changed.emit(label)
	queue_redraw()

func interact_nearest() -> void:
	if nearest == "":
		interacted.emit("대상 가까이 이동해 주세요.")
		return
	interacted.emit(session.interact(nearest))

func _draw() -> void:
	if session == null:
		return
	var scene: Dictionary = session.pack.scenes[session.scene_id]
	var base = Color(scene.color)
	for rect in scene.obstacles:
		var area = Rect2(rect[0], rect[1], rect[2], rect[3])
		draw_texture_rect(art_theme.wall, area, true)
		draw_rect(area, Color(0.05, 0.05, 0.05, 0.45), false, 2)
	for object in scene.objects:
		if object.behavior != "portal":
			continue
		var pos = Vector2(object.position[0], object.position[1])
		var tint = Color("81a8ff") if session.matches(object.get("when", {})) else Color("68768b")
		draw_circle(pos, 32, Color(tint, 0.12))
		draw_arc(pos, 26, 0, TAU, 40, tint, 3, true)
		draw_line(pos + Vector2(-8, 0), pos + Vector2(9, 0), tint, 3)
		draw_line(pos + Vector2(3, -6), pos + Vector2(9, 0), tint, 3)
		draw_line(pos + Vector2(3, 6), pos + Vector2(9, 0), tint, 3)
		var font = preload("res://addons/game_foundation/fonts/NotoSansKR.ttf")
		var width = font.get_string_size(object.label, HORIZONTAL_ALIGNMENT_LEFT, -1, 16).x
		draw_string(font, pos + Vector2(-width / 2, 52), object.label, HORIZONTAL_ALIGNMENT_LEFT, -1, 16, tint)
	session.module.draw(self)

func _obstacle_style(base: Color) -> StyleBoxFlat:
	var style = StyleBoxFlat.new()
	style.bg_color = base.lightened(0.12)
	style.border_color = base.lightened(0.23)
	style.set_border_width_all(2)
	style.set_corner_radius_all(10)
	style.shadow_color = Color(0, 0, 0, 0.2)
	style.shadow_size = 5
	return style
