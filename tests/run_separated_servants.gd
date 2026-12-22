extends SceneTree
## Copied into an independent consumer, after editing only its owned content.
func _initialize() -> void: run.call_deferred()
func run() -> void:
	var host := GFServantsWorkbench.new(); root.add_child(host)
	await process_frame
	if host.screens.story.title != "Independent consumer story" or host.config.characters.stretch.name != "Independent runner":
		printerr("Independent game did not read its own story/character settings"); quit(1); return
	host._practice(); host.set_process(false)
	if host.game == null or host.game._kit.config.characters.stretch.name != "Independent runner":
		printerr("Independent practice did not read its own rules"); quit(1); return
	var rooms := GFServantsRooms.new("res://content/game.json")
	rooms.receive(1,{"type":"create"})
	if rooms.rooms[GFServantsRooms.FIXED_ROOM_CODE].game._kit.config.characters.stretch.name != "Independent runner":
		printerr("Independent room authority did not read the game settings"); quit(1); return
	if DirAccess.dir_exists_absolute("res://addons/game_foundation/racing"):
		printerr("Game-specific code leaked back into the SDK"); quit(1); return
	print("Independent game: owned story, character, practice and authority settings PASS")
	host.queue_free(); await process_frame; quit()
