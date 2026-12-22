extends GFModule

const TARGETS = [Vector2(360, 170), Vector2(570, 340), Vector2(760, 200)]
var targets: Array = []

func defaults() -> Dictionary:
	return {"health": 5, "damage": 1, "attack_interval": 0.4, "enemy_speed": 45}

func config_limits() -> Dictionary:
	return {"health": [1, 20], "damage": [1, 3], "attack_interval": [0.1, 3], "enemy_speed": [10, 100]}

func initial_state() -> Dictionary:
	return {"health": config.health, "defeated": [false, false, false], "enemy_0_health": 3, "enemy_1_health": 3, "enemy_2_health": 3, "x0": 360.0, "y0": 170.0, "x1": 570.0, "y1": 340.0, "x2": 760.0, "y2": 200.0, "cooldown": 0.0, "invulnerability": 0.0, "finished": false, "won": false}

func attach_world(world: Node2D) -> void:
	targets.clear()
	for index in range(TARGETS.size()):
		var body = GFActor.new()
		body.definition = {"name": "표적 " + str(index + 1), "color": "#ed8594"}
		body.skin_id = world.art_theme.enemy_skin
		body.art_theme = world.art_theme
		body.position = Vector2(state["x%s" % index], state["y%s" % index])
		world.add_child(body)
		targets.append(body)
		body.set_meta("index", index)
		if state.defeated[index]:
			body.collision_layer = 0
			body.collision_mask = 0
			body.visible = false

func tick(delta: float, world: Node2D) -> void:
	if state.finished or game().dialogue_id != "": return
	state.cooldown = maxf(0, state.cooldown - delta)
	state.invulnerability = maxf(0, state.invulnerability - delta)
	for index in range(targets.size()):
		if state.defeated[index]: continue
		var body: CharacterBody2D = targets[index]
		body.velocity = body.position.direction_to(world.actor.position) * config.enemy_speed
		body.move_and_slide()
		body.position = body.position.clamp(Vector2(24, 24), Vector2(936, 476))
		state["x%s" % index] = body.position.x
		state["y%s" % index] = body.position.y
		if body.position.distance_to(world.actor.position) < 39 and state.invulnerability <= 0:
			state.health = maxf(0, state.health - 1)
			state.invulnerability = 1.0
			feedback.emit("hurt", world.actor.position)
	if state.health <= 0:
		state.finished = true

func primary_action(world: Node2D) -> String:
	if state.finished: return "새로 시작해서 다시 도전하세요."
	if game().dialogue_id != "": return "대화를 먼저 마쳐 주세요."
	if state.cooldown > 0: return "다음 공격을 준비하고 있습니다."
	state.cooldown = config.attack_interval
	for index in range(targets.size()):
		if not state.defeated[index] and targets[index].position.distance_to(world.actor.position) < 90:
			state["enemy_%s_health" % index] = maxf(0, state["enemy_%s_health" % index] - config.damage)
			targets[index].play_hit()
			feedback.emit("hit", targets[index].position)
			if state["enemy_%s_health" % index] <= 0:
				state.defeated[index] = true
				targets[index].collision_layer = 0
				targets[index].collision_mask = 0
				targets[index].visible = false
			if not false in state.defeated:
				state.finished = true
				state.won = true
			return "표적을 제압했습니다." if state.defeated[index] else "공격 적중 · 남은 체력 %s" % int(state["enemy_%s_health" % index])
	return "공격 범위 안에 표적이 없습니다."

func draw(world: Node2D) -> void:
	for index in range(targets.size()):
		if state.defeated[index]: continue
		var point: Vector2 = targets[index].position
		world.draw_rect(Rect2(point + Vector2(-15, -56), Vector2(30, 4)), Color("3f2338"))
		world.draw_rect(Rect2(point + Vector2(-15, -56), Vector2(10 * state["enemy_%s_health" % index], 4)), Color("f38c8c"))
	if state.cooldown > config.attack_interval * 0.6:
		world.draw_arc(world.actor.position, 80, 0, TAU, 32, Color("f6ce7e"), 3, true)

func action_label() -> String: return "공격 [J]"

func status() -> String:
	return "액션 · 체력 %s/%s · 제압 %s/3%s" % [int(state.health), int(config.health), state.defeated.count(true), " · 승리!" if state.won else (" · 패배" if state.finished else " · 근접 공격")]

func validate_state(value) -> String:
	var error = super.validate_state(value)
	if error != "": return error
	if value.health > config.health or value.cooldown > config.attack_interval or value.invulnerability > 1:
		return "액션의 체력·공격 간격이 올바르지 않습니다."
	return ""

