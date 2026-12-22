class_name GFModules
extends RefCounted
## Add a module here and a JSON pack to the launcher; core state need not change.

const TYPES = {
	"arcade": "res://addons/game_foundation/modules/arcade.gd",
	"action": "res://addons/game_foundation/modules/action.gd",
	"simulation": "res://addons/game_foundation/modules/simulation.gd",
	"rpg": "res://addons/game_foundation/modules/rpg.gd",
	"sports": "res://addons/game_foundation/modules/sports.gd",
}

static func create(id: String) -> GFModule:
	return load(TYPES[id]).new() if TYPES.has(id) else null
