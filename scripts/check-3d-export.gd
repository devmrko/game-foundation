extends SceneTree
func _initialize() -> void:
	_run.call_deferred()
func _run() -> void:
	for path in ["res://addons/game_foundation/three_d/README.md", "res://addons/game_foundation/art/kaykit/LICENSE.txt", "res://addons/game_foundation/art/kaykit/sources.json", "res://addons/game_foundation/CREATION_GUIDE.md", "res://addons/game_foundation/creation/templates/character_2d_brief.md", "res://addons/game_foundation/creation/templates/character_3d_brief.md", "res://addons/game_foundation/creation/templates/world_2d_brief.md", "res://addons/game_foundation/creation/templates/world_3d_brief.md", "res://addons/game_foundation/creation/templates/story_brief.md"]:
		if not FileAccess.file_exists(path) or FileAccess.get_file_as_string(path).length() < 50:
			printerr("Missing packed data: ", path)
			quit(1)
			return
	var content = GFContent3D.load_pack("res://examples/three_d/sports.json")
	if not content.errors.is_empty():
		printerr(content.errors)
		quit(1)
		return
	for key in ["rogue", "mage"]:
		var model = load("res://addons/game_foundation/three_d/" + key + ".tres").scene.instantiate()
		var player: AnimationPlayer = model.find_children("*", "AnimationPlayer", true, false)[0]
		assert(player.has_animation("Unarmed_Melee_Attack_Kick"))
		model.free()
	for dimension in ["2d", "3d"]:
		var pack = GFCreationPack.open("res://addons/game_foundation/creation/samples/adventure_" + dimension + ".json")
		if not pack.errors.is_empty():
			printerr(pack.errors)
			quit(1)
			return
	var game = GFGameSession.new(GFGomokuKit.new())
	assert(game.dispatch("black", {"type": "place", "x": 7, "y": 7}).error == "")
	print("KIT PCK: both creation bundles, source resources and common command API loaded")
	print("3D PCK: content, guide, source/license and two animated models loaded")
	quit()
