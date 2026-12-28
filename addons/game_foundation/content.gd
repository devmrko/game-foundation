class_name GFContent
extends RefCounted
## Validates content before the engine creates any scene or executes actions.

const ACTIONS = ["set_flag", "goto_dialogue", "change_scene", "end_dialogue"]
const BEHAVIORS = ["player_move", "interact", "portal"]
const WORLD_SIZE = Vector2(960, 500)

static func load_pack(path: String) -> Dictionary:
	if not FileAccess.file_exists(path):
		return {"errors": ["%s: 콘텐츠 파일이 없습니다." % path]}
	return parse_text(FileAccess.get_file_as_string(path), path)

static func parse_text(text: String, source: String = "JSON") -> Dictionary:
	var parser = JSON.new()
	var err = parser.parse(text)
	if err != OK:
		return {"errors": ["%s:%s: %s" % [source, parser.get_error_line(), parser.get_error_message()]]}
	var errors = validate(parser.data)
	return {"data": parser.data, "errors": errors}

static func fingerprint(data: Dictionary) -> String:
	return JSON.stringify(data, "", true).sha256_text()

static func is_number(value) -> bool:
	return (value is int or value is float) and is_finite(float(value))

static func integer_valid(value, minimum: int, maximum: int) -> bool:
	return is_number(value) and value == floor(value) and value >= minimum and value <= maximum

static func point_valid(value) -> bool:
	return value is Array and value.size() == 2 and is_number(value[0]) and is_number(value[1]) and value[0] >= 24 and value[0] <= WORLD_SIZE.x - 24 and value[1] >= 24 and value[1] <= WORLD_SIZE.y - 24

static func text_valid(value) -> bool:
	return value is String and not value.strip_edges().is_empty()

static func color_valid(value) -> bool:
	return value is String and Color.html_is_valid(value)

static func position_clear(scene: Dictionary, position: Vector2) -> bool:
	for obstacle in scene.obstacles:
		var rect = Rect2(obstacle[0], obstacle[1], obstacle[2], obstacle[3])
		var closest = position.clamp(rect.position, rect.end)
		if position.distance_to(closest) < 13.9:
			return false
	return true

static func validate(data) -> Array:
	var errors: Array = []
	if not data is Dictionary:
		return ["project: JSON 객체여야 합니다."]
	if data.get("schema_version") != 1:
		errors.append("schema_version: 지원 버전은 1입니다.")
	for key in ["id", "title", "start_scene", "player_character"]:
		if not text_valid(data.get(key)):
			errors.append("%s: 비어 있지 않은 문자열이 필요합니다." % key)
	# IDs become save filenames; never allow paths supplied by content.
	var id = data.get("id", "")
	if id is String:
		if id.length() > 64: errors.append("id: 최대 64자입니다.")
		for character in id:
			if not character in "abcdefghijklmnopqrstuvwxyz0123456789_-":
				errors.append("id: 영문 소문자·숫자·_·-만 사용할 수 있습니다.")
				break
	if data.get("title") is String and data.title.length() > 100:
		errors.append("title: 최대 100자입니다.")
	for key in ["initial_flags", "characters", "scenes", "dialogues"]:
		if not data.get(key) is Dictionary:
			errors.append("%s: JSON 객체가 필요합니다." % key)
	if not errors.is_empty():
		return errors
	if not data.get("module") is String or not GFModules.TYPES.has(data.get("module", "")):
		return ["module: arcade·action·simulation·rpg·sports 중 등록된 모듈이 필요합니다."]
	errors.append_array(GFModules.create(data.module).validate_config(data.get("rules", {})))
	errors.append_array(GFArtLibrary.validate(data))
	var characters: Dictionary = data.characters
	var scenes: Dictionary = data.scenes
	var dialogues: Dictionary = data.dialogues
	var flags: Dictionary = data.initial_flags
	for key in flags:
		if not text_valid(key) or not flags[key] is bool:
			errors.append("initial_flags.%s: 이름과 참/거짓 값이 필요합니다." % key)
	if not scenes.has(data.start_scene):
		errors.append("start_scene: 없는 장면입니다: %s" % data.start_scene)
	if not characters.has(data.player_character):
		errors.append("player_character: 없는 캐릭터입니다.")
	for key in characters:
		var c = characters[key]
		var path = "characters.%s" % key
		if not c is Dictionary:
			errors.append(path + ": 객체가 필요합니다.")
			continue
		if not text_valid(c.get("name")) or not color_valid(c.get("color")):
			errors.append(path + ": 이름과 HTML 색상이 필요합니다.")
		if not is_number(c.get("speed")) or c.get("speed", 0) < 40 or c.get("speed", 999) > 400:
			errors.append(path + ".speed: 40~400 사이의 속도가 필요합니다.")
	for key in scenes:
		var scene = scenes[key]
		var path = "scenes.%s" % key
		if not scene is Dictionary:
			errors.append(path + ": 객체가 필요합니다.")
			continue
		if not text_valid(scene.get("name")) or not color_valid(scene.get("color")) or not point_valid(scene.get("spawn")):
			errors.append(path + ": 이름·배경색·유효한 시작 좌표가 필요합니다.")
		if not scene.get("objects") is Array or not scene.get("obstacles") is Array:
			errors.append(path + ": objects와 obstacles 배열이 필요합니다.")
			continue
		var ids = {}
		for index in range(scene.objects.size()):
			var object = scene.objects[index]
			var object_path = path + ".objects[%s]" % index
			if not object is Dictionary:
				errors.append(object_path + ": 객체가 필요합니다.")
				continue
			if not text_valid(object.get("id")) or ids.has(object.get("id", "")):
				errors.append(object_path + ".id: 장면 안에서 고유한 ID가 필요합니다.")
			ids[object.get("id", "")] = true
			if not point_valid(object.get("position")):
				errors.append(object_path + ".position: 유효한 좌표가 필요합니다.")
			if not object.get("behavior") in ["interact", "portal"]:
				errors.append(object_path + ".behavior: interact 또는 portal이 필요합니다.")
			if object.get("behavior") == "interact":
				if not characters.has(object.get("character", "")):
					errors.append(object_path + ".character: 없는 캐릭터입니다.")
				if not dialogues.has(object.get("dialogue", "")):
					errors.append(object_path + ".dialogue: 없는 대화입니다.")
			else:
				if not scenes.has(object.get("target", "")):
					errors.append(object_path + ".target: 없는 장면입니다.")
				if not text_valid(object.get("label")):
					errors.append(object_path + ".label: 표시 이름이 필요합니다.")
			_validate_condition(object.get("when", {}), flags, object_path + ".when", errors)
		for index in range(scene.obstacles.size()):
			var rect = scene.obstacles[index]
			var valid = rect is Array and rect.size() == 4
			if valid:
				for value in rect:
					valid = valid and is_number(value)
			if valid:
				valid = rect[0] >= 24 and rect[1] >= 24 and rect[2] > 0 and rect[3] > 0 and rect[0] + rect[2] <= 936 and rect[1] + rect[3] <= 476
			if not valid:
				errors.append(path + ".obstacles[%s]: 범위 안의 [x,y,너비,높이]가 필요합니다." % index)
	for key in dialogues:
		var dialogue = dialogues[key]
		var path = "dialogues.%s" % key
		if not dialogue is Dictionary:
			errors.append(path + ": 객체가 필요합니다.")
			continue
		if not text_valid(dialogue.get("text")) or not characters.has(dialogue.get("speaker", "")):
			errors.append(path + ": 대사와 존재하는 화자가 필요합니다.")
		if not dialogue.get("choices") is Array or dialogue.get("choices", []).is_empty():
			errors.append(path + ".choices: 하나 이상의 선택지가 필요합니다.")
			continue
		for index in range(dialogue.choices.size()):
			var choice = dialogue.choices[index]
			var choice_path = path + ".choices[%s]" % index
			if not choice is Dictionary:
				errors.append(choice_path + ": 객체가 필요합니다.")
				continue
			if not text_valid(choice.get("text")):
				errors.append(choice_path + ".text: 선택지 문구가 필요합니다.")
			_validate_condition(choice.get("when", {}), flags, choice_path + ".when", errors)
			if not choice.get("actions") is Array or choice.get("actions", []).is_empty():
				errors.append(choice_path + ".actions: 동작 배열이 필요합니다.")
				continue
			for action_index in range(choice.actions.size()):
				var action = choice.actions[action_index]
				var action_path = choice_path + ".actions[%s]" % action_index
				if not action is Dictionary or not action.get("type") in ACTIONS:
					errors.append(action_path + ": 등록되지 않은 동작입니다.")
					continue
				match action.type:
					"set_flag":
						if not flags.has(action.get("flag", "")) or not action.get("value") is bool:
							errors.append(action_path + ": 선언한 플래그와 참/거짓 값이 필요합니다.")
					"goto_dialogue":
						if not dialogues.has(action.get("target", "")):
							errors.append(action_path + ".target: 없는 대화입니다.")
					"change_scene":
						if not scenes.has(action.get("target", "")):
							errors.append(action_path + ".target: 없는 장면입니다.")
				if action.type != "set_flag" and action_index != choice.actions.size() - 1:
					errors.append(action_path + ": 전환·종료 동작은 마지막에 한 번만 사용합니다.")
	# Explicit graph walk finds entirely disconnected scenes/dialogue nodes.
	if errors.is_empty():
		for key in scenes:
			var spawn = scenes[key].spawn
			if not position_clear(scenes[key], Vector2(spawn[0], spawn[1])):
				errors.append("scenes.%s.spawn: 시작 위치가 장애물 안에 있습니다." % key)
		var reachable = {data.start_scene: true}
		var queue: Array = [data.start_scene]
		var seen_dialogues = {}
		while not queue.is_empty():
			var current = queue.pop_front()
			for object in scenes[current].objects:
				if object.behavior == "portal" and not reachable.has(object.target):
					reachable[object.target] = true
					queue.append(object.target)
				if object.behavior == "interact":
					var dialogue_queue: Array = [object.dialogue]
					while not dialogue_queue.is_empty():
						var node = dialogue_queue.pop_front()
						if seen_dialogues.has(node):
							continue
						seen_dialogues[node] = true
						for choice in dialogues[node].choices:
							for action in choice.actions:
								if action.type == "goto_dialogue":
									dialogue_queue.append(action.target)
								if action.type == "change_scene" and not reachable.has(action.target):
									reachable[action.target] = true
									queue.append(action.target)
		for key in scenes:
			if not reachable.has(key):
				errors.append("scenes.%s: 시작 장면에서 연결되지 않았습니다." % key)
		for key in dialogues:
			if not seen_dialogues.has(key):
				errors.append("dialogues.%s: 상호작용에서 연결되지 않았습니다." % key)
	return errors

static func _validate_condition(condition, flags: Dictionary, path: String, errors: Array) -> void:
	if not condition is Dictionary:
		errors.append(path + ": 플래그 이름과 참/거짓 값의 객체가 필요합니다.")
		return
	for key in condition:
		if not flags.has(key) or not condition[key] is bool:
			errors.append(path + ".%s: 선언되지 않은 플래그 또는 잘못된 값입니다." % key)

