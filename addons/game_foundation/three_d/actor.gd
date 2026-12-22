class_name GFActor3D
extends CharacterBody3D

signal contact(direction: Vector3)
var profile: GFCharacterModel3D
var model: Node3D
var animation: AnimationPlayer
var camera: Camera3D
var speed = 5.0
var controllable = false
var display_name = "플레이어"
var touch_axis = Vector2.ZERO
var _busy = false
var _contact_sent = false
var _direction = Vector3.RIGHT
var _elapsed = 0.0

func _ready() -> void:
	var collider = CollisionShape3D.new()
	var shape = CapsuleShape3D.new()
	shape.radius = 0.3
	shape.height = 1.7
	collider.shape = shape
	collider.position.y = 0.85
	add_child(collider)
	if profile == null: profile = load("res://addons/game_foundation/three_d/rogue.tres")
	model = profile.scene.instantiate()
	model.scale = Vector3.ONE * profile.model_scale
	add_child(model)
	# The original GLB contains equipped accessory meshes; hide those only.
	for mesh in model.find_children("*", "MeshInstance3D", true, false):
		if mesh.name in ["Knife", "Knife_Offhand", "1H_Crossbow", "2H_Crossbow", "Throwable", "Staff", "Spellbook", "Spellbook_open", "Wand", "1H_Wand", "2H_Staff"]:
			mesh.visible = false
	animation = model.find_children("*", "AnimationPlayer", true, false)[0]
	animation.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	for clip in [profile.idle, profile.run]:
		animation.get_animation(clip).loop_mode = Animation.LOOP_LINEAR
	animation.play(profile.idle)
	animation.advance(0)
	var label = Label3D.new()
	label.text = display_name
	label.position.y = 2.6
	label.font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	label.font_size = 40
	label.pixel_size = 0.008
	label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	label.no_depth_test = true
	add_child(label)

func _physics_process(delta: float) -> void:
	if _busy:
		advance_action(delta)
	else:
		animation.advance(delta)
	if not controllable: return
	var axis = (Input.get_vector("gf_left", "gf_right", "gf_up", "gf_down") + touch_axis).limit_length()
	var movement = Vector3(axis.x, 0, axis.y)
	if camera != null:
		var right = camera.global_basis.x
		var back = camera.global_basis.z
		right.y = 0
		back.y = 0
		movement = (right.normalized() * axis.x + back.normalized() * axis.y).limit_length()
	if _busy: movement = Vector3.ZERO
	velocity.x = move_toward(velocity.x, movement.x * speed, delta * 30)
	velocity.z = move_toward(velocity.z, movement.z * speed, delta * 30)
	if not is_on_floor(): velocity.y -= 20 * delta
	else: velocity.y = -0.1
	move_and_slide()
	if not _busy:
		var moving = Vector2(velocity.x, velocity.z).length() > 0.1
		if moving and movement.length_squared() > 0.001: model.rotation.y = lerp_angle(model.rotation.y, atan2(movement.x, movement.z), minf(1, delta * 15))
		var next = profile.run if moving else profile.idle
		if animation.current_animation != next: animation.play(next, 0.15)

func start_kick(direction: Vector3) -> bool:
	if _busy: return false
	_direction = direction.normalized()
	model.rotation.y = atan2(direction.x, direction.z)
	_busy = true
	_contact_sent = false
	_elapsed = 0
	velocity.x = 0
	velocity.z = 0
	animation.play(profile.kick, 0.06, profile.animation_speed)
	animation.advance(0)
	return true

func advance_action(delta: float) -> void:
	if not _busy: return
	_elapsed += delta * profile.animation_speed
	animation.advance(delta)
	# Evaluate the new sample before contact, including manual/large-delta previews.
	animation.advance(0)
	if not _contact_sent and _elapsed >= profile.kick_contact:
		_contact_sent = true
		contact.emit(_direction)
	if _elapsed >= animation.get_animation(profile.kick).length:
		_busy = false
		animation.play(profile.idle, 0.12)

func cancel_action() -> void:
	_busy = false
	_elapsed = 0
	_contact_sent = false
	velocity = Vector3.ZERO
	touch_axis = Vector2.ZERO
	animation.play(profile.idle)
	animation.advance(0)
