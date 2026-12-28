class_name GFArtLibrary
extends RefCounted
## Registration keeps presentation IDs separate from rules and resource paths.

const RESOURCE_DIR = "res://addons/game_foundation/presentation/resources/"
const THEMES = {"meadow": "초원 마을 · Kenney", "dungeon": "돌의 던전 · 0x72"}
const SKINS = {"human_explorer": "모험가 · 청록 코트", "human_guide": "안내자 · 초록 코트", "knight": "기사", "ranger": "탐험가", "rogue": "궁수", "mage": "마법사", "goblin": "고블린"}

static func look_for(key: String) -> GFCharacterLook:
	var path = RESOURCE_DIR + key + "_look.tres"
	return load(path) if ResourceLoader.exists(path) else null

static func is_human(key: String) -> bool:
	return key in ["human_explorer", "human_guide"]

static func layers_for(key: String) -> Array:
	if look_for(key) != null: return []
	if not is_human(key): return []
	var layers: Array = []
	for part in ["pants", "boots", "blue" if key == "human_explorer" else "green", "head", "hair"]:
		layers.append(load(RESOURCE_DIR + "lpc_" + part + "_frames.tres"))
	return layers

static func theme_for(pack: Dictionary) -> GFArtTheme:
	var key = pack.get("presentation", {}).get("theme", "meadow")
	# ResourceLoader already reuses live resources. A static Resource dictionary
	# would retain textures and custom resource scripts beyond scene shutdown.
	return load(RESOURCE_DIR + key + ".tres")

static func frames_for(key: String) -> SpriteFrames:
	return load(RESOURCE_DIR + key + "_frames.tres")

static func validate(pack: Dictionary) -> Array:
	var errors: Array = []
	var presentation = pack.get("presentation", {})
	if not presentation is Dictionary:
		return ["presentation: 그래픽 설정 객체가 필요합니다."]
	var theme_id = presentation.get("theme", "meadow")
	if not theme_id is String or not THEMES.has(theme_id):
		errors.append("presentation.theme: 등록되지 않은 그래픽 테마입니다.")
	elif not ResourceLoader.exists(RESOURCE_DIR + theme_id + ".tres"):
		errors.append("presentation.theme: 테마 리소스가 없습니다. 공통 애드온 전체를 설치해 주세요.")
	if pack.get("characters") is Dictionary:
		for key in pack.characters:
			var character = pack.characters[key]
			if not character is Dictionary or not character.has("skin"):
				continue
			if not character.skin is String or not SKINS.has(character.skin):
				errors.append("characters.%s.skin: 등록되지 않은 외형입니다." % key)
			elif not ResourceLoader.exists(RESOURCE_DIR + character.skin + "_frames.tres"):
				errors.append("characters.%s.skin: 애니메이션 리소스가 없습니다." % key)
	return errors

