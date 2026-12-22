class_name GFContent3D
extends RefCounted
## Explicit 3D sample schema; 2D content and saves keep their contracts.
static func load_pack(path: String) -> Dictionary:
	var result = GFStorage.read_json(path)
	if result.error != "": return {"errors": [result.error], "data": {}}
	return {"errors": validate(result.data), "data": result.data}

static func validate(data) -> Array:
	if not data is Dictionary: return ["3D 콘텐츠 객체가 필요합니다."]
	if data.get("schema_version") != 1 or data.get("dimension") != "3d": return ["3D 콘텐츠 버전이 올바르지 않습니다."]
	for key in ["id", "title", "player_name", "guide_name", "guide_text"]:
		if not data.get(key) is String or data[key].strip_edges().is_empty() or data[key].length() > (500 if key == "guide_text" else 80): return [key + ": 길이를 확인해 주세요."]
	if data.get("model") not in ["rogue", "mage"]: return ["등록되지 않은 3D 모델입니다."]
	for key in {"player_speed": [1, 10], "duration": [10, 600], "target_score": [1, 20], "kick_strength": [2, 18]}:
		var limits = {"player_speed": [1, 10], "duration": [10, 600], "target_score": [1, 20], "kick_strength": [2, 18]}[key]
		if not GFContent.is_number(data.get(key)) or not is_finite(float(data[key])) or data[key] < limits[0] or data[key] > limits[1]: return [key + ": 범위를 확인해 주세요."]
	if data.target_score != floor(data.target_score): return ["목표 득점은 정수여야 합니다."]
	return []
