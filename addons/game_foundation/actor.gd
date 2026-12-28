class_name GFActor
extends CharacterBody2D
## Native movement/collision with replaceable SpriteFrames presentation.

var definition: Dictionary = {}
var controllable = false
var session: GFSession
var touch_axis = Vector2.ZERO
var skin_id = "knight"
var sprite: AnimatedSprite2D
var weapon: Sprite2D
var art_theme: GFArtTheme
var _hit_time = 0.0
var _layers: Array[AnimatedSprite2D] = []
var _facing = "down"
var look_override: GFCharacterLook
var look: GFCharacterLook
var caption_visible := true
var action_player: AnimationPlayer
var motion_offset = Vector2.ZERO
var _contact_callback: Callable
var _action_direction = Vector2.RIGHT
var _contact_sent = false
const KICK_CONTACT = 0.10
const KICK_DURATION = 0.36

func _ready() -> void:
	var shape = CollisionShape2D.new()
	var circle = CircleShape2D.new()
	circle.radius = 14
	shape.shape = circle
	add_child(shape)
	sprite = AnimatedSprite2D.new()
	sprite.name = "CharacterAnimation"
	sprite.sprite_frames = GFArtLibrary.frames_for(skin_id)
	look = look_override if look_override != null else GFArtLibrary.look_for(skin_id)
	if look != null: sprite.sprite_frames = look.frames
	sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	sprite.scale = Vector2(2, 2)
	sprite.position = Vector2(0, -18)
	add_child(sprite)
	sprite.play("idle")
	if look != null:
		sprite.texture_filter = look.texture_filter
		_layout_sprite()
	elif GFArtLibrary.is_human(skin_id):
		sprite.position.y = -48
		for frames in GFArtLibrary.layers_for(skin_id):
			var layer = AnimatedSprite2D.new()
			layer.sprite_frames = frames
			sprite.add_child(layer)
			_layers.append(layer)
		sprite.frame_changed.connect(_sync_layers)
		sprite.animation_changed.connect(_sync_layers)
		_sync_layers()
	if art_theme != null:
		weapon = Sprite2D.new()
		weapon.texture = art_theme.weapon
		weapon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		weapon.scale = Vector2(2, 2)
		weapon.position = Vector2(20, -18)
		if GFArtLibrary.is_human(skin_id): weapon.position = Vector2(24, -30)
		if look != null: weapon.position = look.weapon_offset
		weapon.visible = false
		add_child(weapon)
	action_player = AnimationPlayer.new()
	action_player.callback_mode_method = AnimationMixer.ANIMATION_CALLBACK_MODE_METHOD_IMMEDIATE
	action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_PHYSICS
	add_child(action_player)
	action_player.animation_finished.connect(_finish_action)
	GFControls.ensure_defaults()

func _physics_process(delta: float) -> void:
	update_animation(delta)
	if not controllable or session == null:
		return
	var movement = Vector2.ZERO
	if session.dialogue_id == "" and session.module.can_move() and not action_busy():
		movement = Input.get_vector("gf_left", "gf_right", "gf_up", "gf_down") + touch_axis
	velocity = movement.limit_length() * float(definition.get("speed", 160))
	move_and_slide()
	position = position.clamp(Vector2(24, 24), GFContent.WORLD_SIZE - Vector2(24, 24))
	session.player_position = position
	update_animation(0)
	queue_redraw()

func update_animation(delta: float, external_velocity: Vector2 = Vector2.ZERO) -> void:
	if sprite == null:
		return
	if action_busy():
		_layout_sprite()
		return
	_hit_time = maxf(0, _hit_time - delta)
	var direction = velocity if external_velocity == Vector2.ZERO else external_velocity
	if absf(direction.x) > 0.1:
		sprite.flip_h = direction.x < 0
	var next = "hit" if _hit_time > 0 else ("run" if direction.length() > 1 else "idle")
	if GFArtLibrary.is_human(skin_id):
		sprite.flip_h = false
		if direction.length() > 1:
			if absf(direction.y) > absf(direction.x): _facing = "down" if direction.y > 0 else "up"
			else: _facing = "right" if direction.x > 0 else "left"
		next += "_" + _facing
	if sprite.animation != next:
		sprite.play(next)
	_layout_sprite()
	_sync_layers()

func _layout_sprite() -> void:
	if look != null:
		sprite.scale = Vector2.ONE * look.sprite_scale(sprite.animation)
		sprite.position = look.sprite_offset(sprite.animation) + motion_offset

func _sync_layers() -> void:
	for layer in _layers:
		layer.animation = sprite.animation
		layer.frame = sprite.frame
		layer.flip_h = sprite.flip_h

func play_hit() -> void:
	_hit_time = 0.22
	if sprite != null:
		sprite.modulate = Color("ffb2b2")
		create_tween().tween_property(sprite, "modulate", Color.WHITE, 0.22)

func action_busy() -> bool:
	return action_player != null and action_player.is_playing()

func start_action(kind: String, direction: Vector2, on_contact: Callable) -> bool:
	if kind != "kick" or action_busy(): return false
	_action_direction = direction.normalized() if direction.length() > 0.1 else Vector2.RIGHT
	_facing = ("down" if direction.y > 0 else "up") if absf(direction.y) > absf(direction.x) else ("right" if direction.x >= 0 else "left")
	var animation = "kick_" + _facing
	var authored = sprite.sprite_frames.has_animation(animation)
	if not authored: animation = "run_" + _facing if GFArtLibrary.is_human(skin_id) else "run"
	sprite.animation = animation
	sprite.pause()
	sprite.flip_h = not GFArtLibrary.is_human(skin_id) and direction.x < 0
	sprite.frame = 0
	_contact_callback = on_contact
	_contact_sent = false
	velocity = Vector2.ZERO
	if weapon != null: weapon.visible = false
	var clip = Animation.new()
	clip.length = KICK_DURATION
	var frames_track = clip.add_track(Animation.TYPE_VALUE)
	clip.track_set_path(frames_track, NodePath("CharacterAnimation:frame"))
	clip.value_track_set_update_mode(frames_track, Animation.UPDATE_DISCRETE)
	clip.track_insert_key(frames_track, 0.0, 0)
	clip.track_insert_key(frames_track, KICK_CONTACT, 1)
	clip.track_insert_key(frames_track, 0.20, 2)
	var offset_track = clip.add_track(Animation.TYPE_VALUE)
	clip.track_set_path(offset_track, NodePath(".:motion_offset"))
	clip.track_insert_key(offset_track, 0.0, Vector2.ZERO)
	clip.track_insert_key(offset_track, 0.06, -_action_direction * 2)
	clip.track_insert_key(offset_track, KICK_CONTACT, _action_direction * 7)
	clip.track_insert_key(offset_track, 0.23, _action_direction * 2)
	clip.track_insert_key(offset_track, KICK_DURATION, Vector2.ZERO)
	var contact_track = clip.add_track(Animation.TYPE_METHOD)
	clip.track_set_path(contact_track, NodePath("."))
	clip.track_insert_key(contact_track, KICK_CONTACT, {"method": "_action_contact", "args": []})
	var library = AnimationLibrary.new()
	library.add_animation("kick", clip)
	if action_player.has_animation_library(""): action_player.remove_animation_library("")
	action_player.add_animation_library("", library)
	action_player.play("kick")
	action_player.advance(0)
	_layout_sprite()
	return true

func _action_contact() -> void:
	if _contact_sent: return
	_contact_sent = true
	_layout_sprite()
	if _contact_callback.is_valid(): _contact_callback.call(_action_direction)
	_contact_callback = Callable()

func _finish_action(_name: StringName) -> void:
	motion_offset = Vector2.ZERO
	_contact_callback = Callable()
	update_animation(0)

func play_action() -> void:
	if weapon == null:
		return
	weapon.visible = true
	weapon.rotation = -0.9
	var tween = create_tween()
	tween.tween_property(weapon, "rotation", 1.2, 0.14)
	tween.tween_callback(func(): weapon.visible = false)

func _draw() -> void:
	var tint = Color(definition.get("color", "#75dfbe"))
	draw_set_transform(Vector2(0, 16), 0, Vector2(1, 0.35))
	draw_circle(Vector2.ZERO, 21, Color(0, 0, 0, 0.25))
	draw_set_transform(Vector2.ZERO)
	if controllable:
		draw_arc(Vector2.ZERO, 23, 0, TAU, 32, Color(tint, 0.5), 2, true)
	if not caption_visible: return
	var font = preload("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	var name_text = str(definition.get("name", ""))
	var width = font.get_string_size(name_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 14).x
	draw_string_outline(font, Vector2(-width / 2, 35), name_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 14, 4, Color("172033"))
	draw_string(font, Vector2(-width / 2, 35), name_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 14, tint)
	if not controllable:
		var marker_y = -104 if GFArtLibrary.is_human(skin_id) else -64
		if look != null: marker_y = -look.marker_height
		var marker_x = look.marker_offset_x if look != null else 0.0
		draw_circle(Vector2(marker_x, marker_y), 10, Color("f6ce7e"))
		draw_string(font, Vector2(marker_x - 2, marker_y + 5), "!", HORIZONTAL_ALIGNMENT_LEFT, -1, 15, Color("172033"))

