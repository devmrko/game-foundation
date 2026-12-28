@abstract
class_name GFGameKit
extends RefCounted
## A running game's five operations. Rendering and transport are outside this contract.
var kit_id = ""
var kit_version = 1
var initialization_error = ""

@abstract func dispatch(player: String, command: Dictionary) -> GFGameResult
@abstract func view(viewer: String) -> Dictionary
@abstract func snapshot() -> Dictionary
@abstract func restore(data: Dictionary) -> String

func advance(_seconds: float) -> Array:
	return []

static func accepted(events: Array = []) -> GFGameResult:
	return GFGameResult.new("", events)

static func rejected(error: String) -> GFGameResult:
	return GFGameResult.new(error)
