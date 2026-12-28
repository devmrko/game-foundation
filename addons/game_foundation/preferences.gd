class_name GFPreferences
extends RefCounted

var path = "user://preferences.cfg"
var values: Dictionary = defaults()

static func defaults() -> Dictionary:
	return {"version": 2, "sound": false, "volume": 0.6, "music":true,"music_volume":0.3,"shake": true, "autopause": true, "autosave": true, "bindings": GFControls.DEFAULTS.duplicate()}

static func validate(data) -> String:
	if not data is Dictionary or data.get("version") not in [1, 2]:
		return "설정 버전이 올바르지 않습니다."
	for key in ["sound", "shake", "autopause", "autosave"]:
		if not data.get(key) is bool:
			return "설정 값이 올바르지 않습니다: " + key
	if not GFContent.is_number(data.get("volume")) or data.volume < 0 or data.volume > 1:
		return "음량은 0~100% 범위여야 합니다."
	if not data.get("music",true) is bool: return "음악 설정은 참/거짓이어야 합니다."
	var music_volume = data.get("music_volume",0.3)
	if not GFContent.is_number(music_volume) or music_volume < 0 or music_volume > 1: return "음악 음량은 0~100% 범위여야 합니다."
	return GFControls.validate(data.get("bindings"), data.version == 1)

func load_settings() -> String:
	if not FileAccess.file_exists(path):
		return ""
	var config = ConfigFile.new()
	if config.load(path) != OK:
		return "설정 파일을 읽지 못했습니다. 기본 설정으로 실행합니다."
	var candidate = config.get_value("foundation", "preferences", null)
	var error = validate(candidate)
	if error != "": return error
	if candidate.version == 1:
		candidate = candidate.duplicate(true)
		candidate.bindings = GFControls.migrate_legacy(candidate.bindings)
		candidate.version = 2
		return commit(candidate)
	values = defaults()
	values.merge(candidate,true)
	return ""

func commit(candidate: Dictionary) -> String:
	var error = validate(candidate)
	if error != "":
		return error
	var config = ConfigFile.new()
	config.set_value("foundation", "preferences", candidate)
	if config.save(path + ".tmp") != OK:
		return "설정을 저장하지 못했습니다."
	error = GFStorage.replace_file(path + ".tmp", path)
	if error == "":
		values = candidate.duplicate(true)
	return error
