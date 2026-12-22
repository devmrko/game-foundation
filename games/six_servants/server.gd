extends "res://addons/game_foundation/network/room_server.gd"
var tick_accum := 0.0
func _initialize() -> void:
	port = 8891
	var content := "res://content/game.json" if FileAccess.file_exists("res://content/game.json") else GFServantsKit.CONFIG_PATH
	authority = GFServantsRooms.new(content)
	super._initialize()
func _tick(delta: float) -> void:
	tick_accum += delta
	if tick_accum >= 0.05:
		authority.advance(minf(tick_accum,0.1))
		tick_accum = 0.0
