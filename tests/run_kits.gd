extends SceneTree
var checks = 0
var failures: Array = []
func _initialize() -> void:
	_run.call_deferred()
func check(value: bool, label: String) -> void:
	checks += 1
	if not value:
		failures.append(label)
		printerr("FAIL KIT: ", label)
func _run() -> void:
	_gomoku()
	await _sports()
	await _board_ui()
	await _creation()
	print("KIT CHECKS: ", checks, " FAILURES: ", failures.size())
	quit(0 if failures.is_empty() else 1)
func _gomoku() -> void:
	var game = GFGameSession.new(GFGomokuKit.new({"size": 9}))
	var before = game.snapshot()
	check(game.dispatch("white", {"type": "place", "x": 0, "y": 0}).error != "" and game.snapshot() == before, "wrong player cannot mutate game")
	check(game.dispatch("black", {"type": "place", "x": 0.5, "y": 0}).error != "", "fractional placement rejected")
	check(game.dispatch("black", {"type": "place", "x": INF, "y": 0}).error != "", "nonfinite placement rejected")
	check(game.dispatch("black", {"type": "place", "x": 9, "y": 0}).error != "", "offboard placement rejected")
	check(game.dispatch("black", {"type": "place", "x": 0, "y": 0}, 100).error != "", "stale revision rejected")
	check(game.dispatch("black", {"type": "place", "x": 0, "y": 0}, 0).events[0].type == "stone_placed", "validated action emits common event")
	before = game.snapshot()
	check(game.dispatch("white", {"type": "place", "x": 0, "y": 0}).error != "" and game.snapshot() == before, "occupied placement is atomic")
	var public = game.view("spectator")
	public.state.board[0] = 99
	check(game.view().state.board[0] == 1, "view cannot mutate authority state")
	for x in range(4):
		game.dispatch("white", {"type": "place", "x": x, "y": 1})
		game.dispatch("black", {"type": "place", "x": x + 1, "y": 0})
	check(game.view().state.finished and game.view().state.winner == "black", "five in a row completes game")
	var saved = JSON.parse_string(JSON.stringify(game.snapshot()))
	var restored = GFGameSession.new(GFGomokuKit.new({"size": 9}))
	check(restored.restore(saved) == "" and restored.view().state == game.view().state, "JSON save roundtrip derives legal board and winner")
	check(restored.revision > saved.revision, "restore invalidates old local revision")
	before = restored.snapshot()
	var invalid = saved.duplicate(true)
	invalid.data.moves.append(["white", 8, 8])
	check(restored.restore(invalid) != "" and restored.snapshot() == before, "illegal post-win history cannot partially restore")
	invalid = saved.duplicate(true)
	invalid.kit = "other-game"
	check(restored.restore(invalid) != "" and restored.snapshot() == before, "cross-kit save rejected")
	check(GFGameSession.new(GFGomokuKit.new()).restore(saved) != "", "different board options rejected")
	check(GFGomokuKit.new({"size": 2}).initialization_error != "", "invalid kit options rejected")
	check(game.advance(-1) != "" and game.advance(NAN) != "", "common clock rejects invalid input")
	var draw = GFGameSession.new(GFGomokuKit.new({"size": 3, "win_length": 3}))
	for point in [[0, 0], [1, 0], [2, 0], [1, 1], [0, 1], [2, 1], [1, 2], [0, 2], [2, 2]]:
		draw.dispatch(draw.view().state.turn, {"type": "place", "x": point[0], "y": point[1]})
	check(draw.view().state.finished and draw.view().state.winner == "", "full board can draw")
	check(draw.dispatch("black", {"type": "place", "x": 0, "y": 0}).error != "", "finished match rejects moves")
func _sports() -> void:
	var world = GFArena3D.new()
	world.config = GFContent3D.load_pack("res://examples/three_d/sports.json").data
	root.add_child(world)
	world.actor.set_physics_process(false)
	world.sports.set_physics_process(false)
	world.sports.ball.freeze = true
	world.actor.position = Vector3(-3.25, 0.02, 1.2)
	var game = world.sports.game
	check(game is GFGameSession and game.view().kit == "goal-practice-3d", "native 3D game uses same running interface")
	check(game.dispatch("spectator", {"type": "kick"}).error != "", "spectator cannot control 3D actor")
	var saved = JSON.parse_string(JSON.stringify(game.snapshot()))
	check(game.dispatch("player", {"type": "kick"}).error == "" and world.actor._busy, "common dispatch starts native skeletal action")
	world.actor.advance_action(0.3)
	check(world.sports.contacts == 1, "native contact remains physical")
	check(game.restore(saved) == "" and not world.actor._busy and world.sports.contacts == 0, "same restore API cancels unfinished action and restores physics")
	var before = game.snapshot()
	var invalid = saved.duplicate(true)
	invalid.data.ball_velocity = [0, "broken", 0]
	check(game.restore(invalid) != "" and game.snapshot() == before, "bad 3D restore cannot partially mutate scene")
	world.sports.ball.position = Vector3(9.1, 0.3, 0)
	check(game.advance(0) == "" and game.view().state.score == 1, "common advance drives real goal detection")
	world.queue_free()
	await process_frame
func _board_ui() -> void:
	var host = GFGomokuWorkbench.new()
	host._save_path = "user://test-kit-" + str(Time.get_ticks_usec()) + ".json"
	root.add_child(host)
	await process_frame
	await process_frame
	var area = host.board._geometry()
	var point = host.board.get_global_transform_with_canvas() * (area.position + area.size / 2)
	var motion = InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	for down in [true, false]:
		var click = InputEventMouseButton.new()
		click.position = point
		click.global_position = point
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = down
		root.push_input(click, true)
	await process_frame
	check(host.game.view().state.moves.size() == 1, "real pointer places exactly one stone through interface")
	host._save()
	host._new_game()
	host._load_game()
	check(host.game.view().state.moves.size() == 1, "board UI reuses file storage and common restore")
	DirAccess.remove_absolute(host._save_path)
	host.queue_free()
	await process_frame

func _creation() -> void:
	for dimension in ["2d", "3d"]:
		var path = "res://addons/game_foundation/creation/samples/adventure_" + dimension + ".json"
		var loaded = GFCreationPack.open(path)
		check(loaded.errors.is_empty(), dimension + ": authored bundle validates: " + str(loaded.errors))
		if not loaded.errors.is_empty(): continue
		var pack: GFCreationPack = loaded.pack
		var world = pack.make_world("field")
		root.add_child(world)
		var character = pack.make_character("player")
		world.add_child(character)
		character.set_physics_process(false)
		check(world.has_node("PlayerSpawn") and character != null, dimension + ": native scene and real character instantiate")
		var story = pack.make_story()
		check(story.interact("exit") != "", dimension + ": existing story blocks locked scene")
		check(story.interact("guide") == "" and not story.visible_choices().is_empty(), dimension + ": story template has playable choices")
		var invalid = pack.data.duplicate(true)
		invalid.characters.erase("guide")
		check(not GFCreationPack.inspect(invalid).errors.is_empty(), dimension + ": missing story character caught before preview")
		invalid = pack.data.duplicate(true)
		invalid.dimension = "3d" if dimension == "2d" else "2d"
		check(not GFCreationPack.inspect(invalid).errors.is_empty(), dimension + ": incompatible dimensions rejected")
		world.queue_free()
		await process_frame
	var preview = GFCreationWorkbench.new()
	root.add_child(preview)
	check(preview.story != null and preview.world is Node2D, "authoring preview loads complete 2D bundle")
	preview._load_pack(1)
	check(preview.world is Node3D and preview.choices.get_child_count() > 0, "same authoring preview loads 3D and story choices")
	preview.queue_free()
	await process_frame
