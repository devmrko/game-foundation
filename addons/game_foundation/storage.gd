class_name GFStorage
extends RefCounted
## One bounded JSON reader and atomic replacement policy for local data.

static func read_json(path: String, limit: int = 8388608) -> Dictionary:
	var file = FileAccess.open(path, FileAccess.READ)
	if file == null:
		return {"error": "파일을 열 수 없습니다: " + path}
	if file.get_length() > limit:
		return {"error": "파일 크기 제한을 초과했습니다."}
	var parser = JSON.new()
	if parser.parse(file.get_as_text()) != OK:
		return {"error": "%s:%s: %s" % [path, parser.get_error_line(), parser.get_error_message()]}
	return {"error": "", "data": parser.data}

static func replace_file(temporary: String, path: String) -> String:
	var result = DirAccess.rename_absolute(temporary, path)
	return "" if result == OK else "파일을 교체하지 못했습니다: %s" % result

static func latest_json_path(paths: Array, fallback: String) -> String:
	var latest = fallback
	var latest_time = -1.0
	for path in paths:
		if not FileAccess.file_exists(path): continue
		var modified = float(FileAccess.get_modified_time(path))
		var loaded = read_json(path)
		if loaded.error == "" and loaded.data is Dictionary:
			var timestamp = loaded.data.get("saved_at")
			if GFContent.is_number(timestamp) and timestamp >= 0: modified = timestamp
		if modified > latest_time:
			latest = path
			latest_time = modified
	return latest

static func write_json(path: String, value) -> String:
	var file = FileAccess.open(path + ".tmp", FileAccess.WRITE)
	if file == null:
		return "저장 파일을 열 수 없습니다: %s" % FileAccess.get_open_error()
	file.store_string(JSON.stringify(value, "\t"))
	file.flush()
	var result = file.get_error()
	file.close()
	if result != OK:
		return "저장 파일을 기록하지 못했습니다."
	return replace_file(path + ".tmp", path)
