class_name GFGameSession
extends RefCounted
## Trusted local/authority boundary. A future transport must bind player identity itself.
signal changed
signal occurred(event: Dictionary)
var _kit: GFGameKit
var revision = 0

func _init(kit: GFGameKit) -> void:
	_kit = kit

func dispatch(player: String, command: Dictionary, expected_revision: int = -1) -> Dictionary:
	if _kit.initialization_error != "": return _failure(_kit.initialization_error)
	if expected_revision >= 0 and expected_revision != revision: return _failure("게임 상태가 바뀌었습니다. 새 상태를 확인해 주세요.")
	var result = _kit.dispatch(player, command.duplicate(true))
	if result.error != "": return _failure(result.error)
	revision += 1
	_publish(result.events)
	return {"error": "", "revision": revision, "events": result.events.duplicate(true)}

func advance(seconds: float) -> String:
	if not is_finite(seconds) or seconds < 0 or seconds > 1: return "시간 간격은 0~1초여야 합니다."
	if _kit.initialization_error != "": return _kit.initialization_error
	var events = _kit.advance(seconds)
	revision += 1
	_publish(events)
	return ""

func view(viewer: String = "") -> Dictionary:
	return {"kit": _kit.kit_id, "revision": revision, "state": _kit.view(viewer).duplicate(true)}

func snapshot() -> Dictionary:
	return {"format": 1, "kit": _kit.kit_id, "kit_version": _kit.kit_version, "revision": revision, "data": _kit.snapshot().duplicate(true)}

func restore(data: Dictionary) -> String:
	if data.get("format") != 1 or data.get("kit") != _kit.kit_id or data.get("kit_version") != _kit.kit_version:
		return "저장 형식 또는 게임 키트가 다릅니다."
	var saved_revision = data.get("revision")
	if not GFContent.is_number(saved_revision) or saved_revision < 0 or saved_revision != floor(saved_revision) or saved_revision > 9007199254740000 or not data.get("data") is Dictionary:
		return "저장된 리비전 또는 상태가 올바르지 않습니다."
	var error = _kit.restore(data.data.duplicate(true))
	if error != "": return error
	# Invalidate local stale commands instead of rewinding the revision counter.
	revision = maxi(revision, int(saved_revision)) + 1
	_publish([])
	return ""

func _publish(events: Array) -> void:
	for event in events: occurred.emit(event.duplicate(true))
	changed.emit()

func _failure(error: String) -> Dictionary:
	return {"error": error, "revision": revision, "events": []}
