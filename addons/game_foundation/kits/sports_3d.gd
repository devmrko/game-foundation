class_name GFSports3DKit
extends GFGameKit
## Adapter: native 3D physics remains in GFSports3D; no fake shared physics engine.
var _world: WeakRef

func _init(world: GFSports3D) -> void:
	kit_id = "goal-practice-3d"
	_world = weakref(world)

func dispatch(player: String, command: Dictionary) -> GFGameResult:
	var world = _world.get_ref()
	if world == null: return rejected("경기장이 닫혔습니다.")
	if player != "player": return rejected("이 캐릭터를 조작할 수 없습니다.")
	if command.size() != 1 or command.get("type") != "kick": return rejected("지원하지 않는 경기 명령입니다.")
	if world.actor._busy: return rejected("발차기 동작 중입니다.")
	var error = world._kick()
	return accepted([{"type": "kick_started", "player": player}]) if error == "" else rejected(error)

func advance(seconds: float) -> Array:
	var world = _world.get_ref()
	if world == null: return []
	var before: int = world.score
	var was_finished: bool = world.finished
	world._advance_world(seconds)
	var events: Array = []
	if world.score != before: events.append({"type": "score_changed", "player": "player", "score": world.score})
	if world.finished and not was_finished: events.append({"type": "match_finished", "won": world.score >= world.config.target_score})
	return events

func view(_viewer: String) -> Dictionary:
	var world = _world.get_ref()
	if world == null: return {}
	return {"score": world.score, "remaining": world.remaining, "finished": world.finished, "target_score": world.config.target_score,
		"player_position": _array(world.actor.position), "ball_position": _array(world.ball.position)}

func snapshot() -> Dictionary:
	var world = _world.get_ref()
	if world == null: return {}
	return {"content": GFContent.fingerprint(world.config), "score": world.score, "remaining": world.remaining, "finished": world.finished, "contacts": world.contacts,
		"player_position": _array(world.actor.position), "player_facing": world.actor.model.rotation.y, "ball_position": _array(world.ball.position),
		"ball_velocity": _array(world.ball.linear_velocity), "ball_spin": _array(world.ball.angular_velocity)}

func restore(data: Dictionary) -> String:
	var world = _world.get_ref()
	if world == null: return "경기장이 닫혔습니다."
	if data.size() != 10 or data.get("content") != GFContent.fingerprint(world.config): return "콘텐츠가 다른 경기 저장입니다."
	if not GFContent.integer_valid(data.get("score"), 0, int(world.config.target_score)) or not GFContent.integer_valid(data.get("contacts"), 0, 1000000): return "득점 또는 접촉 횟수가 올바르지 않습니다."
	if not GFContent.is_number(data.get("remaining")) or data.remaining < 0 or data.remaining > world.config.duration or not data.get("finished") is bool: return "경기 시간이 올바르지 않습니다."
	if data.finished != (data.remaining <= 0 or data.score >= world.config.target_score): return "경기 종료 상태가 올바르지 않습니다."
	if not GFContent.is_number(data.get("player_facing")) or absf(data.player_facing) > TAU * 1000: return "바라보는 방향이 올바르지 않습니다."
	for key in ["player_position", "ball_position", "ball_velocity", "ball_spin"]:
		if not _vector_valid(data.get(key), 100 if key.ends_with("position") else 1000): return "3D 위치 또는 속도가 올바르지 않습니다."
	# All validation precedes mutation. Unfinished local animation is intentionally canceled.
	world.actor.cancel_action()
	world.actor.position = _vector(data.player_position)
	world.actor.model.rotation.y = data.player_facing
	world.actor.reset_physics_interpolation()
	world.ball.position = _vector(data.ball_position)
	world.ball.linear_velocity = _vector(data.ball_velocity)
	world.ball.angular_velocity = _vector(data.ball_spin)
	world.ball.reset_physics_interpolation()
	world.ball.sleeping = false
	world.score = int(data.score)
	world.remaining = data.remaining
	world.finished = data.finished
	world.contacts = int(data.contacts)
	world.changed.emit()
	return ""

static func _array(value: Vector3) -> Array:
	return [value.x, value.y, value.z]
static func _vector(value: Array) -> Vector3:
	return Vector3(value[0], value[1], value[2])
static func _vector_valid(value, limit: float) -> bool:
	if not value is Array or value.size() != 3: return false
	for number in value:
		if not GFContent.is_number(number) or absf(number) > limit: return false
	return true
