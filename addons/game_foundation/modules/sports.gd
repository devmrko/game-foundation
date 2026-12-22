extends GFModule

var ball: RigidBody2D
const KICK_REACH = 54.0
const MAX_BALL_SPEED = 720.0
var _ball_spin = 0.0
var _trail: Array[Vector2] = []

func defaults() -> Dictionary:
	return {"duration": 90, "target_score": 3, "kick_strength": 450}

func config_limits() -> Dictionary:
	return {"duration": [10, 600], "target_score": [1, 100], "kick_strength": [100, 1000]}

func initial_state() -> Dictionary:
	return {"remaining": float(config.duration), "score": 0, "ball_x": 480.0, "ball_y": 250.0, "velocity_x": 0.0, "velocity_y": 0.0, "finished": false, "won": false}

func attach_world(world: Node2D) -> void:
	_trail.clear()
	ball = RigidBody2D.new()
	ball.gravity_scale = 0
	ball.linear_damp = 0.6
	ball.lock_rotation = true
	ball.position = Vector2(state.ball_x, state.ball_y)
	ball.linear_velocity = Vector2(state.velocity_x, state.velocity_y)
	var material = PhysicsMaterial.new()
	material.bounce = 0.65
	material.friction = 0.2
	ball.physics_material_override = material
	var collider = CollisionShape2D.new()
	var circle = CircleShape2D.new()
	circle.radius = 12
	collider.shape = circle
	ball.add_child(collider)
	world.add_child(ball)
	ball.freeze = state.finished or game().dialogue_id != ""

func tick(delta: float, _world: Node2D) -> void:
	ball.freeze = state.finished or game().dialogue_id != ""
	if state.finished or game().dialogue_id != "": return
	_ball_spin += ball.linear_velocity.length() * delta / 12.0
	if ball.linear_velocity.length() > 80:
		_trail.push_front(ball.position)
		if _trail.size() > 6: _trail.pop_back()
	elif not _trail.is_empty(): _trail.pop_back()
	ball.linear_velocity = ball.linear_velocity.limit_length(MAX_BALL_SPEED)
	state.remaining = maxf(0, state.remaining - delta)
	checkpoint(_world)
	if ball.position.x > 895 and ball.position.y > 175 and ball.position.y < 325:
		state.score += 1
		feedback.emit("goal", Vector2(900, 250))
		state.ball_x = 480.0
		state.ball_y = 250.0
		state.velocity_x = 0.0
		state.velocity_y = 0.0
		ball.position = Vector2(480, 250)
		ball.linear_velocity = Vector2.ZERO
		ball.reset_physics_interpolation()
		_trail.clear()
		state.won = state.score >= config.target_score
		state.finished = state.won
	if state.remaining <= 0: state.finished = true

func checkpoint(_world: Node2D) -> void:
	if is_instance_valid(ball):
		state.ball_x = clampf(ball.position.x, 12, 948)
		state.ball_y = clampf(ball.position.y, 12, 488)
		state.velocity_x = ball.linear_velocity.x
		state.velocity_y = ball.linear_velocity.y

func primary_action(world: Node2D) -> String:
	if state.finished: return "경기가 끝났습니다. 새로 시작할 수 있습니다."
	if game().dialogue_id != "": return "대화를 먼저 마쳐 주세요."
	if world.actor.action_busy(): return "발차기 동작 중입니다."
	if world.actor.position.distance_to(ball.position) > KICK_REACH: return "공 가까이에서 킥해 주세요."
	var direction = world.actor.position.direction_to(ball.position)
	if direction.length() < 0.1: direction = Vector2.RIGHT
	world.actor.start_action("kick", direction, _kick_contact.bind(weakref(world)))
	return "오른쪽 골문을 노려 주세요."

func _kick_contact(direction: Vector2, world_ref: WeakRef) -> void:
	var world = world_ref.get_ref()
	if world == null or not is_instance_valid(ball) or state.finished or game().dialogue_id != "": return
	var offset: Vector2 = ball.position - world.actor.position
	if offset.length() > KICK_REACH or (offset.length() > 5 and offset.normalized().dot(direction) < 0.5): return
	# One timed contact; cap repeated acceleration without replacing native physics.
	ball.linear_velocity = (ball.linear_velocity + direction * config.kick_strength).limit_length(MAX_BALL_SPEED)
	ball.sleeping = false
	feedback.emit("kick", ball.position)

func draw(world: Node2D) -> void:
	world.draw_rect(Rect2(45, 45, 870, 410), Color(0.7, 1, 0.85, 0.35), false, 2)
	world.draw_line(Vector2(480, 45), Vector2(480, 455), Color(0.7, 1, 0.85, 0.3), 2)
	world.draw_arc(Vector2(480, 250), 65, 0, TAU, 40, Color(0.7, 1, 0.85, 0.3), 2)
	world.draw_rect(Rect2(895, 175, 40, 150), Color("75d8c0"), false, 3)
	if is_instance_valid(ball):
		for index in range(_trail.size()):
			world.draw_circle(_trail[index], 9 - index, Color(1, 1, 1, (6 - index) * 0.035))
		world.draw_set_transform(ball.position + Vector2(0, 11), 0, Vector2(1, 0.3))
		world.draw_circle(Vector2.ZERO, 12, Color(0, 0, 0, 0.25))
		world.draw_set_transform(ball.position, _ball_spin)
		world.draw_circle(Vector2.ZERO, 12, Color("f1f5fa"))
		world.draw_arc(Vector2.ZERO, 12, 0, TAU, 24, Color("698397"), 1.2, true)
		var patch = PackedVector2Array()
		for index in range(5): patch.append(Vector2.from_angle(index * TAU / 5) * 4.5)
		world.draw_colored_polygon(patch, Color("24354c"))
		for index in range(5):
			var edge = Vector2.from_angle(index * TAU / 5)
			world.draw_line(edge * 5, edge * 10, Color("698397"), 1, true)
		world.draw_set_transform(Vector2.ZERO)

func action_label() -> String: return "킥 [J]"

func status() -> String:
	return "스포츠 · 득점 %s/%s · %s초%s" % [int(state.score), int(config.target_score), ceili(state.remaining), " · 승리!" if state.won else (" · 경기 종료" if state.finished else "")]

func validate_state(value) -> String:
	# Velocities may be negative, unlike counters in the base validator.
	if not value is Dictionary: return "스포츠 상태 객체가 필요합니다."
	var safe = value.duplicate(true)
	for key in ["velocity_x", "velocity_y"]:
		if not safe.has(key) or not (safe[key] is float or safe[key] is int) or not is_finite(float(safe[key])) or absf(safe[key]) > 10000:
			return "공 속도가 올바르지 않습니다."
		safe[key] = absf(safe[key])
	var error = super.validate_state(safe)
	if error != "": return error
	if value.remaining > config.duration or value.score > config.target_score or value.ball_x < 12 or value.ball_x > 948 or value.ball_y < 12 or value.ball_y > 488:
		return "경기 시간·득점·공 위치가 올바르지 않습니다."
	return ""

