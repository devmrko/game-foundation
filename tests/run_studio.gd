extends SceneTree
var failures := 0
var checks := 0

func check(value: bool, label: String) -> void:
	checks += 1
	if not value:
		failures += 1
		printerr("FAIL: ", label)

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	DirAccess.make_dir_recursive_absolute("res://build/studio")
	# Export an existing native SpriteFrames frame as a test input, not a new AI output.
	var frames: SpriteFrames = load("res://addons/game_foundation/presentation/resources/human_explorer_frames.tres")
	var texture := frames.get_frame_texture("idle", 0)
	check(texture.get_image().save_png("res://build/studio/fixture-character.png") == OK, "native frame exported for import test")
	var background := Image.create(960, 540, false, Image.FORMAT_RGBA8)
	background.fill(Color("315666"))
	check(background.save_png("res://build/studio/fixture-background.png") == OK, "technical background fixture exported")
	if "--fixture-only" in OS.get_cmdline_user_args():
		print("STUDIO FIXTURES READY")
		quit(1 if failures else 0)
		return
	var runtime := GFStudioRuntime.new()
	root.add_child(runtime)
	await process_frame
	var error := runtime.load_manifest_file("res://build/studio/runtime-fixture.json")
	check(error.is_empty(), "Studio manifest uses existing GFContent validator")
	if not error.is_empty():
		printerr(error)
		quit(1)
		return
	check(runtime.world.actor.sprite.sprite_frames.get_frame_texture("idle", 0) != null, "imported character is a world actor")
	check(runtime.world.backdrop != null, "imported background appears in world")
	check(runtime.session.interact("guide") == "", "story interaction uses GFSession")
	check(runtime.session.choose(0) == "", "letter accepted")
	check(runtime.session.choose(0) == "", "dialogue ends")
	check(runtime.session.interact("exit") == "", "condition opens second location")
	check(runtime.session.interact("archivist") == "", "second character dialogue")
	check(runtime.session.choose(0) == "", "quest completed")
	check(runtime.session.choose(0) == "" and runtime.result_panel.visible, "result screen appears after story completion")
	var saved := runtime.session.snapshot()
	runtime._restart()
	check(not runtime.result_panel.visible, "replay clears result")
	check(runtime.session.restore(saved) == "" and runtime.result_panel.visible, "progress restore returns to same result")
	runtime.queue_free()
	print("STUDIO CHECKS: ", checks, " FAILURES: ", failures)
	quit(1 if failures else 0)
