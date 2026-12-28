class_name GFModule
extends RefCounted
## A replaceable rules module. Engine nodes are never serialized.

signal feedback(kind: String, position: Vector2)

var config: Dictionary = {}
var state: Dictionary = {}
var _owner: WeakRef

func defaults() -> Dictionary:
	return {}

func config_limits() -> Dictionary:
	return {}

func initial_state() -> Dictionary:
	return {}

func setup(owner_session, settings: Dictionary) -> void:
	_owner = weakref(owner_session)
	config = defaults().duplicate(true)
	config.merge(settings, true)
	state = initial_state()

func game():
	return _owner.get_ref()

func validate_config(settings) -> Array:
	if not settings is Dictionary:
		return ["rules: 설정 객체가 필요합니다."]
	var errors: Array = []
	var limits = config_limits()
	for key in settings:
		if not limits.has(key):
			errors.append("rules.%s: 이 모듈에 없는 설정입니다." % key)
			continue
		var value = settings[key]
		if not (value is int or value is float) or not is_finite(float(value)):
			errors.append("rules.%s: 유한한 숫자가 필요합니다." % key)
		elif value < limits[key][0] or value > limits[key][1]:
			errors.append("rules.%s: %s~%s 범위여야 합니다." % [key, limits[key][0], limits[key][1]])
		elif key in ["waves", "points", "health", "damage", "coins", "seed_cost", "harvest_value", "target_harvests", "quest_xp", "level_xp", "target_score"] and value != floor(value):
			errors.append("rules.%s: 정수가 필요합니다." % key)
	return errors

func validate_state(value) -> String:
	if not value is Dictionary or value.keys().size() != state.keys().size():
		return "장르 모듈의 저장 형식이 올바르지 않습니다."
	for key in state:
		if not value.has(key):
			return "장르 상태가 빠졌습니다: " + key
		if state[key] is bool:
			if not value[key] is bool:
				return "장르 상태가 참/거짓 값이 아닙니다: " + key
		elif state[key] is Array:
			if not value[key] is Array or value[key].size() != state[key].size():
				return "장르 상태 배열 길이가 다릅니다: " + key
			for item in value[key]:
				if not item is bool:
					return "수집 상태는 참/거짓이어야 합니다."
		else:
			if not (value[key] is int or value[key] is float) or not is_finite(float(value[key])) or value[key] < 0 or value[key] > 10000000:
				return "장르 상태의 숫자 범위가 올바르지 않습니다: " + key
	return ""

func attach_world(_world: Node2D) -> void:
	pass

func tick(_delta: float, _world: Node2D) -> void:
	pass

func primary_action(_world: Node2D) -> String:
	return "이 장르에는 기본 행동이 없습니다."

func draw(_world: Node2D) -> void:
	pass

func status() -> String:
	return ""

func action_label() -> String:
	return "행동 [J]"

func can_move() -> bool:
	return not state.get("finished", false)

func result() -> Dictionary:
	var complete = state.get("finished", false)
	var success = complete and state.get("won", true)
	return {"complete": complete, "success": success,
		"title": "목표 달성!" if success else "도전을 마쳤습니다", "summary": status()}

func snapshot() -> Dictionary:
	return state.duplicate(true)

func checkpoint(_world: Node2D) -> void:
	pass

