extends GFModule

const PLOT = Vector2(520, 250)

func defaults() -> Dictionary:
	return {"coins": 10, "seed_cost": 2, "harvest_value": 5, "grow_seconds": 6, "target_harvests": 3}

func config_limits() -> Dictionary:
	return {"coins": [2, 10000], "seed_cost": [1, 100], "harvest_value": [1, 1000], "grow_seconds": [1, 120], "target_harvests": [1, 100]}

func initial_state() -> Dictionary:
	return {"coins": config.coins, "planted": false, "watered": false, "growth": 0.0, "harvests": 0, "finished": false}

func tick(delta: float, _world: Node2D) -> void:
	if state.finished or game().dialogue_id != "": return
	if state.planted and state.watered:
		state.growth = minf(config.grow_seconds, state.growth + delta)

func primary_action(world: Node2D) -> String:
	if game().dialogue_id != "": return "대화를 먼저 마쳐 주세요."
	if state.finished: return "목표 수확을 완료했습니다."
	if world.actor.position.distance_to(PLOT) > 105: return "밭 가까이 이동해 주세요."
	if not state.planted:
		if state.coins < config.seed_cost: return "씨앗을 살 자원이 부족합니다."
		state.coins -= config.seed_cost
		state.planted = true
		feedback.emit("plant", PLOT)
		return "씨앗을 심었습니다. 한 번 더 눌러 물을 주세요."
	if not state.watered:
		state.watered = true
		feedback.emit("water", PLOT)
		return "물을 주었습니다. 성장할 때까지 기다려 주세요."
	if state.growth < config.grow_seconds: return "아직 자라고 있습니다."
	state.coins += config.harvest_value
	state.harvests += 1
	state.planted = false
	state.watered = false
	state.growth = 0.0
	state.finished = state.harvests >= config.target_harvests
	feedback.emit("harvest", PLOT)
	return "수확했습니다."

func draw(world: Node2D) -> void:
	world.draw_rect(Rect2(PLOT - Vector2(55, 38), Vector2(110, 76)), Color("74543d"))
	for index in range(4):
		world.draw_line(PLOT + Vector2(-45, -26 + index * 17), PLOT + Vector2(45, -26 + index * 17), Color("a27a53"), 3)
	if state.planted:
		var tint = Color("f6ce7e") if state.growth >= config.grow_seconds else Color("75d8a3")
		var radius = 6 + 15 * state.growth / config.grow_seconds
		world.draw_line(PLOT, PLOT - Vector2(0, radius * 2), tint, 4)
		world.draw_circle(PLOT - Vector2(radius / 2, radius), radius / 2, tint)
		world.draw_circle(PLOT + Vector2(radius / 2, -radius), radius / 2, tint)
		if state.watered: world.draw_circle(PLOT + Vector2(43, -27), 5, Color("81a8ff"))

func action_label() -> String: return "심기 / 물 / 수확 [J]"

func status() -> String:
	return "시뮬레이션 · 자원 %s · 수확 %s/%s · 성장 %s%%%s" % [int(state.coins), int(state.harvests), int(config.target_harvests), int(state.growth / config.grow_seconds * 100), " · 목표 달성!" if state.finished else ""]

func validate_state(value) -> String:
	var error = super.validate_state(value)
	if error != "": return error
	if value.growth > config.grow_seconds or value.harvests > config.target_harvests:
		return "시뮬레이션의 성장·수확 범위가 올바르지 않습니다."
	return ""

