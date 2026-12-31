class_name GFWebKit
extends GFGameKit
## A game whose rules are JavaScript. bridge.mjs sets window.<bridge> with view() and dispatch(json), both answering JSON,
## and may add snapshot() and restore(json). This side never decides rules or results.

var page: GFWebPage


func _init(id: String, bridge_name: String, version := 1) -> void:
	kit_id = id
	kit_version = version
	page = GFWebPage.new(bridge_name)
	if not GFWebPage.on_web():
		initialization_error = "이 게임은 Web 빌드에서 실행합니다."


func dispatch(_player: String, command: Dictionary) -> GFGameResult:
	var result := page.ask_data("dispatch", JSON.stringify(command))
	if result.is_empty():
		return rejected("규칙 실행기가 준비되지 않았습니다.")
	return GFGameResult.new(str(result.get("error", "")), result.get("events", []))


func view(_viewer: String) -> Dictionary:
	return page.ask_data("view")


func snapshot() -> Dictionary:
	return page.ask_data("snapshot")


func restore(data: Dictionary) -> String:
	if not page.has("restore"):
		return "저장한 판을 열 수 없습니다."
	return page.ask("restore", JSON.stringify(data))
