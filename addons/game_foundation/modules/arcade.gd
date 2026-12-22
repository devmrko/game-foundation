extends GFModule

const POINTS = [Vector2(280, 170), Vector2(460, 340), Vector2(640, 180), Vector2(780, 350)]

func defaults() -> Dictionary:
	return {"duration": 60, "waves": 2, "points": 100}

func config_limits() -> Dictionary:
	return {"duration": [10, 600], "waves": [1, 10], "points": [1, 10000]}

func initial_state() -> Dictionary:
	return {"remaining": float(config.duration), "score": 0, "wave": 1, "collected": [false, false, false, false], "finished": false, "won": false}

func tick(delta: float, world: Node2D) -> void:
	if state.finished or game().dialogue_id != "":
		return
	state.remaining = maxf(0, state.remaining - delta)
	for index in range(POINTS.size()):
		if not state.collected[index] and world.actor.position.distance_to(POINTS[index]) < 28:
			state.collected[index] = true
			state.score += config.points
			feedback.emit("collect", POINTS[index])
	if not false in state.collected:
		if state.wave >= config.waves:
			state.finished = true
			state.won = true
		else:
			state.wave += 1
			state.collected = [false, false, false, false]
	if state.remaining <= 0:
		state.finished = true

func draw(world: Node2D) -> void:
	for index in range(POINTS.size()):
		if not state.collected[index]:
			var point: Vector2 = POINTS[index]
			world.draw_circle(point, 21, Color(1, 0.8, 0.3, 0.13))
			world.draw_texture_rect(world.art_theme.pickup, Rect2(point - Vector2(16, 22), Vector2(32, 32)), false)

func status() -> String:
	return "아케이드 · %s점 · 웨이브 %s/%s · %s초%s" % [int(state.score), int(state.wave), int(config.waves), ceili(state.remaining), " · 성공!" if state.won else (" · 시간 종료" if state.finished else "")]

func validate_state(value) -> String:
	var error = super.validate_state(value)
	if error != "": return error
	if value.remaining > config.duration or value.wave < 1 or value.wave > config.waves:
		return "아케이드의 시간·웨이브 범위가 올바르지 않습니다."
	return ""

