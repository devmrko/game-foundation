class_name GFSession
extends RefCounted
## Pure game state. The engine world and UI consume these signals.

signal changed
signal scene_changed(scene_id: String)
signal dialogue_changed

var pack: Dictionary = {}
var flags: Dictionary = {}
var scene_id = ""
var dialogue_id = ""
var player_position = Vector2.ZERO
var revision = ""
var module: GFModule

func configure(data: Dictionary) -> Array:
	var errors = GFContent.validate(data)
	if not errors.is_empty():
		return errors
	pack = data.duplicate(true)
	revision = GFContent.fingerprint(pack)
	module = GFModules.create(pack.module)
	module.setup(self, pack.get("rules", {}))
	restart()
	return []

func restart() -> void:
	module.state = module.initial_state()
	flags = pack.initial_flags.duplicate(true)
	dialogue_id = ""
	change_scene(pack.start_scene)

func matches(condition: Dictionary) -> bool:
	for key in condition:
		if not flags.has(key) or flags[key] != condition[key]:
			return false
	return true

func change_scene(target: String) -> void:
	scene_id = target
	dialogue_id = ""
	var spawn = pack.scenes[target].spawn
	player_position = Vector2(spawn[0], spawn[1])
	scene_changed.emit(target)
	dialogue_changed.emit()
	changed.emit()

func interact(object_id: String) -> String:
	if dialogue_id != "":
		return "대화를 먼저 마쳐 주세요."
	for object in pack.scenes[scene_id].objects:
		if object.id != object_id:
			continue
		if not matches(object.get("when", {})):
			return object.get("locked_text", "아직 사용할 수 없습니다.")
		if object.behavior == "portal":
			change_scene(object.target)
		else:
			dialogue_id = object.dialogue
			dialogue_changed.emit()
			changed.emit()
		return ""
	return "없는 상호작용 대상입니다."

func visible_choices() -> Array:
	var result: Array = []
	if dialogue_id == "":
		return result
	var choices: Array = pack.dialogues[dialogue_id].choices
	for index in range(choices.size()):
		if matches(choices[index].get("when", {})):
			result.append({"index": index, "text": choices[index].text})
	return result

func choose(index: int) -> String:
	if dialogue_id == "":
		return "진행 중인 대화가 없습니다."
	var choices: Array = pack.dialogues[dialogue_id].choices
	if index < 0 or index >= choices.size() or not matches(choices[index].get("when", {})):
		return "선택할 수 없는 항목입니다."
	# No recursive automatic transitions: one bounded batch per user choice.
	for action in choices[index].actions:
		match action.type:
			"set_flag":
				flags[action.flag] = action.value
			"goto_dialogue":
				dialogue_id = action.target
			"change_scene":
				change_scene(action.target)
			"end_dialogue":
				dialogue_id = ""
	dialogue_changed.emit()
	changed.emit()
	return ""

func snapshot() -> Dictionary:
	return {"save_version": 1, "pack_id": pack.id, "content_revision": revision,
		"scene": scene_id, "position": [player_position.x, player_position.y],
		"flags": flags.duplicate(true), "dialogue": dialogue_id, "module": pack.module, "module_state": module.snapshot()}

func restore(data) -> String:
	if not data is Dictionary or data.get("save_version") != 1:
		return "저장 형식이 올바르지 않습니다."
	if data.get("pack_id") != pack.id or data.get("content_revision") != revision:
		return "다른 콘텐츠 또는 수정 전 콘텐츠의 저장입니다. 원래 콘텐츠를 선택해 주세요."
	if not pack.scenes.has(data.get("scene", "")) or not GFContent.point_valid(data.get("position")):
		return "저장된 장면 또는 위치가 올바르지 않습니다."
	if not data.get("flags") is Dictionary or data.flags.size() != pack.initial_flags.size():
		return "저장된 진행 상태가 올바르지 않습니다."
	for key in pack.initial_flags:
		if not data.flags.has(key) or not data.flags[key] is bool:
			return "저장된 플래그가 올바르지 않습니다: " + key
	if not data.get("dialogue") is String:
		return "저장된 대화 정보가 올바르지 않습니다."
	if data.dialogue != "" and not pack.dialogues.has(data.dialogue):
		return "저장된 대화를 찾을 수 없습니다."
	if data.get("module") != pack.module:
		return "저장된 장르 모듈이 일치하지 않습니다."
	var module_error = module.validate_state(data.get("module_state"))
	if module_error != "":
		return module_error
	var pos = Vector2(data.position[0], data.position[1])
	if not GFContent.position_clear(pack.scenes[data.scene], pos):
		return "저장된 위치가 장애물 안에 있습니다."
	# Nothing above mutates the live session. Commit only after all checks pass.
	scene_id = data.scene
	player_position = pos
	flags = data.flags.duplicate(true)
	dialogue_id = data.dialogue
	module.state = data.module_state.duplicate(true)
	scene_changed.emit(scene_id)
	dialogue_changed.emit()
	changed.emit()
	return ""

func save_to(path: String) -> String:
	var data = snapshot()
	data.saved_at = Time.get_unix_time_from_system()
	return GFStorage.write_json(path, data)

func load_from(path: String) -> String:
	if not FileAccess.file_exists(path):
		return "아직 저장한 진행이 없습니다."
	var loaded = GFStorage.read_json(path)
	if loaded.error != "":
		return loaded.error
	return restore(loaded.data)
