class_name GFGameResult
extends RefCounted
## Small typed outcome; game-specific commands/state keep their own schemas.
var error: String
var events: Array
func _init(message: String = "", emitted: Array = []) -> void:
	error = message
	events = emitted.duplicate(true)
