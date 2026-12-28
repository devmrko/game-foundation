class_name GFCreationPack
extends RefCounted
## Bundles native resources and an existing story pack; does not implement another importer.
var data: Dictionary
var characters: Dictionary = {}
var worlds: Dictionary = {}
var story: Dictionary

static func open(path: String) -> Dictionary:
	var loaded = GFStorage.read_json(path, 1048576)
	if loaded.error != "": return {"errors": [loaded.error]}
	return inspect(loaded.data)

static func inspect(value) -> Dictionary:
	var errors: Array = []
	if not value is Dictionary or value.get("format") != 1 or value.get("dimension") not in ["2d", "3d"]:
		return {"errors": ["제작 팩의 형식과 차원을 확인해 주세요."]}
	if not value.get("characters") is Dictionary or value.characters.is_empty() or not value.get("worlds") is Dictionary or value.worlds.is_empty():
		return {"errors": ["캐릭터와 배경 정의가 필요합니다."]}
	var pack = GFCreationPack.new()
	pack.data = value.duplicate(true)
	for category in ["characters", "worlds"]:
		for id in value[category]:
			var path = value[category][id]
			if not path is String or not path.begins_with("res://"):
				errors.append(str(id) + ": 프로젝트 안의 정의 파일을 지정해 주세요.")
				continue
			var loaded = GFStorage.read_json(path, 1048576)
			if loaded.error != "" or not loaded.get("data") is Dictionary:
				errors.append(str(id) + ": 정의 파일을 읽을 수 없습니다.")
				continue
			var definition: Dictionary = loaded.data
			var expected = "character" if category == "characters" else "world"
			if definition.get("kind") != expected or definition.get("format") != 1 or definition.get("dimension") != value.dimension or definition.get("units") != ("pixels" if value.dimension == "2d" else "meters"):
				errors.append(str(id) + ": 종류·차원·단위가 다릅니다.")
				continue
			if not definition.get("source") is Dictionary or not GFContent.text_valid(definition.source.get("origin")) or not GFContent.text_valid(definition.source.get("license")):
				errors.append(str(id) + ": 원본 출처와 사용 조건을 기록해 주세요.")
				continue
			if category == "characters":
				errors.append_array(_check_character(str(id), definition))
				pack.characters[id] = definition
			else:
				errors.append_array(_check_world(str(id), definition))
				pack.worlds[id] = definition
	var story_path = value.get("story")
	if not story_path is String or not story_path.begins_with("res://"):
		errors.append("이야기 파일을 지정해 주세요.")
	else:
		var loaded = GFContent.load_pack(story_path)
		errors.append_array(loaded.errors)
		if loaded.errors.is_empty():
			pack.story = loaded.data
			if not pack.characters.has(pack.story.player_character): errors.append("플레이어 캐릭터가 팩에 없습니다.")
			for id in pack.story.characters:
				if not pack.characters.has(id): errors.append("이야기의 캐릭터가 팩에 없습니다: " + str(id))
			for id in pack.story.scenes:
				if not pack.worlds.has(id): errors.append("이야기의 배경이 팩에 없습니다: " + str(id))
	return {"errors": errors, "pack": pack if errors.is_empty() else null}

static func _check_character(id: String, definition: Dictionary) -> Array:
	var errors: Array = []
	if not GFContent.text_valid(definition.get("name")): return [id + ": 표시 이름이 필요합니다."]
	var path = definition.get("profile")
	if not path is String or not ResourceLoader.exists(path): return [id + ": 캐릭터 리소스가 없습니다."]
	if not definition.get("required_animations") is Dictionary or not definition.required_animations.has_all(["idle", "move"]): return [id + ": 대기·이동 동작 연결이 필요합니다."]
	var profile = load(path)
	var frames: SpriteFrames
	var player: AnimationPlayer
	var model: Node
	if definition.dimension == "2d":
		if not profile is GFCharacterLook: return [id + ": 2D 캐릭터 표시 리소스가 필요합니다."]
		if definition.get("skin") not in GFArtLibrary.SKINS: return [id + ": 등록된 표시 방식을 지정해 주세요."]
		frames = profile.frames
		if frames == null: return [id + ": 스프라이트 프레임이 없습니다."]
		for animation in ["idle", "run", "hit"]:
			if not frames.has_animation(animation): errors.append(id + ": 기본 동작 별칭이 없습니다: " + animation)
	else:
		if not profile is GFCharacterModel3D or profile.scene == null: return [id + ": 3D 모델 리소스가 필요합니다."]
		model = profile.scene.instantiate()
		var players = model.find_children("*", "AnimationPlayer", true, false)
		if players.is_empty():
			model.free()
			return [id + ": 골격 애니메이션이 없습니다."]
		player = players[0]
		for animation in [profile.idle, profile.run, profile.kick]:
			if not player.has_animation(animation): errors.append(id + ": 모델 프로필에 없는 동작입니다: " + str(animation))
	for action in definition.required_animations:
		var animation = definition.required_animations[action]
		if not animation is String or (not frames.has_animation(animation) if frames != null else not player.has_animation(animation)):
			errors.append(id + ": 없는 동작입니다: " + str(animation))
	if model != null: model.free()
	return errors

static func _check_world(id: String, definition: Dictionary) -> Array:
	var path = definition.get("scene")
	if not path is String or not ResourceLoader.exists(path, "PackedScene"): return [id + ": 배경 장면이 없습니다."]
	if not definition.get("markers") is Array or definition.markers.is_empty(): return [id + ": 시작·배치 지점을 지정해 주세요."]
	var world = load(path).instantiate()
	var errors: Array = []
	for required in ["PlayerSpawn", "GuideSpawn"]:
		if not required in definition.markers: errors.append(id + ": 미리보기 필수 지점을 선언해 주세요: " + required)
	if (not world is Node2D if definition.dimension == "2d" else not world is Node3D): errors.append(id + ": 배경 차원이 다릅니다.")
	for marker in definition.markers:
		if not marker is String or not world.has_node(NodePath(marker)):
			errors.append(id + ": 없는 배치 지점: " + str(marker))
		elif (not world.get_node(NodePath(marker)) is Marker2D if definition.dimension == "2d" else not world.get_node(NodePath(marker)) is Marker3D):
			errors.append(id + ": 배치 지점 종류가 다릅니다: " + marker)
	world.free()
	return errors

func make_character(id: String) -> Node:
	var definition: Dictionary = characters[id]
	if data.dimension == "2d":
		var actor = GFActor.new()
		actor.skin_id = definition.skin
		actor.look_override = load(definition.profile)
		actor.definition = {"name": definition.name, "color": "#75dfbe"}
		return actor
	var actor = GFActor3D.new()
	actor.profile = load(definition.profile)
	actor.display_name = definition.name
	return actor

func make_world(id: String) -> Node:
	return load(worlds[id].scene).instantiate()

func make_story() -> GFSession:
	var session = GFSession.new()
	var resolved = story.duplicate(true)
	for id in resolved.characters: resolved.characters[id].name = characters[id].name
	session.configure(resolved)
	return session
