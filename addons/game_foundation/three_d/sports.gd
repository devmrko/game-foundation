class_name GFSports3D
extends Node3D
## Native 3D physics and one timed contact; no 2D save/schema changes.
signal changed
signal message(text: String)
signal completed(won: bool)
var config: Dictionary
var actor: GFActor3D
var ball: RigidBody3D
var score = 0
var remaining = 90.0
var finished = false
var contacts = 0
var game: GFGameSession
const REACH = 1.15

func _ready() -> void:
	remaining = config.duration
	ball = RigidBody3D.new()
	ball.mass = 0.45
	ball.linear_damp = 0.4
	ball.angular_damp = 0.2
	ball.continuous_cd = true
	var material = PhysicsMaterial.new()
	material.bounce = 0.48
	material.friction = 0.65
	ball.physics_material_override = material
	var collider = CollisionShape3D.new()
	var shape = SphereShape3D.new()
	shape.radius = 0.25
	collider.shape = shape
	ball.add_child(collider)
	var mesh = MeshInstance3D.new()
	var sphere = SphereMesh.new()
	sphere.radius = 0.25
	sphere.height = 0.5
	mesh.mesh = sphere
	var surface = StandardMaterial3D.new()
	surface.albedo_color = Color("f4ead3")
	surface.roughness = 0.8
	mesh.material_override = surface
	ball.add_child(mesh)
	# Raised dark patches rotate with the real rigid body.
	for axis in [Vector3.UP, Vector3.DOWN, Vector3.LEFT, Vector3.RIGHT, Vector3.FORWARD, Vector3.BACK]:
		var patch = MeshInstance3D.new()
		var detail = SphereMesh.new()
		detail.radius = 0.065
		detail.height = 0.13
		patch.mesh = detail
		patch.position = axis * 0.2
		var dark = StandardMaterial3D.new()
		dark.albedo_color = Color("203341")
		patch.material_override = dark
		ball.add_child(patch)
	add_child(ball)
	reset_ball()
	actor.contact.connect(_contact)
	game = GFGameSession.new(GFSports3DKit.new(self))

func reset_ball() -> void:
	ball.position = Vector3(-2.3, 0.3, 1.2)
	ball.linear_velocity = Vector3.ZERO
	ball.angular_velocity = Vector3.ZERO
	ball.reset_physics_interpolation()

func _physics_process(delta: float) -> void:
	game.advance(delta)

func _advance_world(delta: float) -> void:
	if finished: return
	remaining = maxf(0, remaining - delta)
	if ball.position.x > 8.95 and absf(ball.position.z) < 1.7 and ball.position.y < 2.2:
		score += 1
		message.emit("골! %s / %s" % [score, config.target_score])
		reset_ball()
		if score >= config.target_score: finish(true)
	if ball.position.y < -3 or absf(ball.position.x) > 12 or absf(ball.position.z) > 9: reset_ball()
	ball.linear_velocity = ball.linear_velocity.limit_length(18)
	if remaining <= 0: finish(false)
	changed.emit()

func kick() -> String:
	return game.dispatch("player", {"type": "kick"}).error

func _kick() -> String:
	if finished: return "경기가 끝났습니다."
	if actor._busy: return ""
	var offset = ball.global_position - actor.global_position
	offset.y = 0
	if offset.length() > REACH: return "공에 조금 더 가까이 가세요."
	if offset.length() < 0.1: offset = Vector3.RIGHT
	actor.start_kick(offset)
	return ""

func _contact(direction: Vector3) -> void:
	if finished: return
	var offset = ball.global_position - actor.global_position
	offset.y = 0
	if offset.length() > REACH or ball.position.y > 0.9 or offset.normalized().dot(direction) < 0.4: return
	ball.sleeping = false
	ball.linear_velocity = (direction * config.kick_strength + Vector3.UP * 0.65 + ball.linear_velocity * 0.2).limit_length(18)
	ball.angular_velocity = Vector3(direction.z, 0, -direction.x) * 18
	contacts += 1

func finish(won: bool) -> void:
	if finished: return
	finished = true
	completed.emit(won)
