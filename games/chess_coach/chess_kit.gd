class_name GFChessCoachKit
extends GFGameKit
## Web-only local adapter. chess.js is the rule authority, not this renderer.
func _init() -> void:
	kit_id = "chess-coach"; kit_version = 1
	if not OS.has_feature("web"): initialization_error = "이 체스 시제품은 Web 빌드에서 실행합니다."
func dispatch(_player: String, command: Dictionary) -> GFGameResult:
	var raw = JavaScriptBridge.eval("window.chessBridge.dispatch("+JSON.stringify(JSON.stringify(command))+")")
	var result = JSON.parse_string(str(raw))
	if not result is Dictionary: return rejected("Web 규칙 실행기가 준비되지 않았습니다.")
	return GFGameResult.new(str(result.get("error","")),result.get("events",[]))
func view(_viewer: String) -> Dictionary:
	if not OS.has_feature("web"): return {}
	var state = JSON.parse_string(str(JavaScriptBridge.eval("window.chessBridge.view()")))
	return state if state is Dictionary else {}
func snapshot() -> Dictionary:
	return JSON.parse_string(str(JavaScriptBridge.eval("window.chessBridge.snapshot()")))
func restore(data: Dictionary) -> String:
	return str(JavaScriptBridge.eval("window.chessBridge.restore("+JSON.stringify(JSON.stringify(data))+")"))
