extends SceneTree
## Render a reproducible game-art fixture into build/, not an OS screenshot.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var font = FontFile.new()
	font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	ThemeDB.fallback_font = font
	var stage = SubViewport.new()
	stage.size = Vector2i(960, 500)
	stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(stage)
	var session = GFSession.new()
	assert(session.configure(GFContent.load_pack("res://examples/packs/arcade.json").data).is_empty())
	var world = GFWorld.new()
	stage.add_child(world)
	world.bind_session(session)
	world.set_process(false)
	world.set_physics_process(false)
	world.actor.set_physics_process(false)
	world.actor.position = Vector2(210, 300)
	world.actor.definition = world.actor.definition.duplicate(true)
	world.actor.definition.name = "정지 · 112px"
	world.actor.update_animation(0)
	world.actor.sprite.pause()
	for entry in [["안내자 · 100px", Vector2(390, 300), "idle_down", 0], ["안내자 · 걷기", Vector2(570, 300), "run_right", 1], ["뒷모습", Vector2(750, 300), "idle_up", 0]]:
		var actor = GFActor.new()
		actor.definition = {"name": entry[0], "color": "#75dfbe"}
		actor.skin_id = "human_guide"
		actor.position = entry[1]
		world.add_child(actor)
		actor.set_physics_process(false)
		actor.sprite.play(entry[2])
		actor.sprite.pause()
		actor.sprite.frame = entry[3]
		actor._layout_sprite()
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var rendered = stage.get_texture().get_image()
	assert(rendered != null and not rendered.is_empty(), "Rendering backend is required")
	DirAccess.make_dir_recursive_absolute("res://build")
	assert(rendered.save_png("res://build/character-preview.png") == OK)
	print("RENDER: build/character-preview.png · native GFWorld/GFActor, actual game scale")
	stage.queue_free()
	await process_frame
	quit()
