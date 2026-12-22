class_name GFControls
extends RefCounted

const DEFAULTS = {"gf_left": KEY_A, "gf_right": KEY_D, "gf_up": KEY_W, "gf_down": KEY_S, "gf_interact": KEY_E, "gf_primary": KEY_J, "gf_pause": KEY_ESCAPE}
const LABELS = {"gf_left": "왼쪽", "gf_right": "오른쪽", "gf_up": "위", "gf_down": "아래", "gf_interact": "상호작용", "gf_primary": "기본 행동", "gf_pause": "일시정지"}
const ARROWS = {"gf_left": KEY_LEFT, "gf_right": KEY_RIGHT, "gf_up": KEY_UP, "gf_down": KEY_DOWN}

static func validate(bindings, allow_legacy_space: bool = false) -> String:
	if not bindings is Dictionary or bindings.size() != DEFAULTS.size():
		return "조작 키 구성이 올바르지 않습니다."
	if not allow_legacy_space and KEY_SPACE in bindings.values():
		return "Space는 메뉴·텍스트 입력용입니다. 다른 키를 지정해 주세요."
	var used: Array = []
	for action in DEFAULTS:
		var key = bindings.get(action)
		if not key is int or key <= 0 or key >= (1 << 23) or OS.get_keycode_string(key).is_empty() or key in [KEY_SHIFT, KEY_CTRL, KEY_ALT, KEY_META] or key in ARROWS.values():
			return "키를 지정할 수 없습니다. 방향키는 이동용으로 유지됩니다."
		if key in used:
			return "다른 동작에 지정된 키입니다."
		used.append(key)
	return ""

static func ensure_defaults() -> void:
	if not InputMap.has_action("gf_pause"):
		apply(DEFAULTS)

static func apply(bindings: Dictionary) -> void:
	for action in DEFAULTS:
		if not InputMap.has_action(action):
			InputMap.add_action(action)
		InputMap.action_erase_events(action)
		var event = InputEventKey.new()
		event.physical_keycode = bindings[action]
		InputMap.action_add_event(action, event)
		if ARROWS.has(action):
			var arrow = InputEventKey.new()
			arrow.physical_keycode = ARROWS[action]
			InputMap.action_add_event(action, arrow)
			var axis = InputEventJoypadMotion.new()
			axis.axis = JOY_AXIS_LEFT_X if action in ["gf_left", "gf_right"] else JOY_AXIS_LEFT_Y
			axis.axis_value = -1.0 if action in ["gf_left", "gf_up"] else 1.0
			InputMap.action_add_event(action, axis)
		else:
			var button = InputEventJoypadButton.new()
			button.button_index = {"gf_interact": JOY_BUTTON_X, "gf_primary": JOY_BUTTON_A, "gf_pause": JOY_BUTTON_START}[action]
			InputMap.action_add_event(action, button)

static func key_label(action: String, bindings: Dictionary) -> String:
	return OS.get_keycode_string(bindings[action])

## Install isolated game actions without overwriting another game's bindings.
static func ensure_profile(bindings: Dictionary) -> void:
	for action in bindings:
		if InputMap.has_action(action): continue
		InputMap.add_action(action)
		for key in bindings[action]:
			var event := InputEventKey.new()
			event.physical_keycode = key
			InputMap.action_add_event(action,event)

static func profile_label(action: String, bindings: Dictionary) -> String:
	var labels := PackedStringArray()
	for key in bindings.get(action,[]): labels.append(OS.get_keycode_string(key))
	return "/".join(labels)

static func migrate_legacy(bindings: Dictionary) -> Dictionary:
	var migrated = bindings.duplicate()
	for action in migrated:
		if migrated[action] != KEY_SPACE: continue
		for key in [DEFAULTS[action], KEY_J, KEY_K, KEY_F, KEY_H, KEY_L, KEY_G, KEY_I, KEY_O]:
			if key not in migrated.values():
				migrated[action] = key
				break
	return migrated
