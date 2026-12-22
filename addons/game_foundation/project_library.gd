class_name GFProjectLibrary
extends RefCounted

const MAX_IMPORT = 1048576
const MAX_LIBRARY = 8388608
const MAX_PROJECTS = 16
var path = "user://projects.json"
var projects: Array = []
var reserved_ids: Array = []
var writable = true

func load_projects() -> String:
	if not FileAccess.file_exists(path):
		return ""
	var loaded = GFStorage.read_json(path, MAX_LIBRARY)
	if loaded.error != "":
		writable = false
		return loaded.error
	var data = loaded.data
	if not data is Dictionary or data.get("version") != 1 or not data.get("projects") is Array:
		writable = false
		return "사용자 프로젝트 목록 형식이 올바르지 않습니다. 원본 파일을 보존합니다."
	var errors = _validate_list(data.projects)
	if errors != "":
		writable = false
		return errors
	projects = data.projects.duplicate(true)
	return ""

func _validate_list(candidate: Array) -> String:
	if candidate.size() > MAX_PROJECTS:
		return "사용자 프로젝트는 최대 %s개입니다." % MAX_PROJECTS
	var ids = reserved_ids.duplicate()
	for project in candidate:
		var errors = GFContent.validate(project)
		if not errors.is_empty():
			return "\n".join(errors)
		if project.id in ids:
			return "이미 있는 프로젝트 ID입니다: " + project.id
		ids.append(project.id)
	return ""

func inspect_text(text: String) -> Dictionary:
	if text.to_utf8_buffer().size() > MAX_IMPORT:
		return {"errors": ["가져오기는 최대 1MiB입니다."]}
	var parsed = GFContent.parse_text(text)
	if not parsed.errors.is_empty():
		return parsed
	var candidate = projects.duplicate(true)
	candidate.append(parsed.data)
	var error = _validate_list(candidate)
	return {"errors": [] if error == "" else [error], "data": parsed.data}

func import_text(text: String) -> Dictionary:
	var inspected = inspect_text(text)
	if not inspected.errors.is_empty():
		return inspected
	if not writable:
		return {"errors": ["손상된 사용자 목록을 보호하기 위해 추가를 중단했습니다. projects.json을 복구해 주세요."]}
	var candidate = projects.duplicate(true)
	candidate.append(inspected.data)
	var envelope = {"version": 1, "projects": candidate}
	if JSON.stringify(envelope, "\t").to_utf8_buffer().size() > MAX_LIBRARY:
		return {"errors": ["프로젝트 목록 크기는 최대 8MiB입니다."]}
	var error = GFStorage.write_json(path, envelope)
	if error != "":
		return {"errors": [error]}
	projects = candidate
	return {"errors": [], "data": inspected.data}

func clone_project(source: Dictionary, title: String) -> Dictionary:
	if title.strip_edges().is_empty() or title.length() > 100:
		return {"errors": ["제목을 1~100자로 입력해 주세요."]}
	var copy = source.duplicate(true)
	copy.id = "game-%s-%s" % [Time.get_unix_time_from_system(), Time.get_ticks_usec()]
	copy.id = copy.id.replace(".", "-")
	copy.title = title.strip_edges()
	return import_text(JSON.stringify(copy))
