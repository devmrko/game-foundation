extends GFWorkbench

func _ready() -> void:
	pack_paths.assign([
		"res://examples/packs/arcade.json",
		"res://examples/packs/action.json",
		"res://examples/packs/simulation.json",
		"res://examples/packs/forest.json",
		"res://examples/packs/orbit.json",
		"res://examples/packs/sports.json",
	])
	super._ready()
