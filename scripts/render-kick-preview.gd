extends SceneTree
## Render native game/action contact poses, without OS screen capture.
func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	ThemeDB.fallback_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	var stage = SubViewport.new()
	stage.size = Vector2i(960, 500)
	stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(stage)
	var session = GFSession.new()
	assert(session.configure(GFContent.load_pack("res://examples/packs/sports.json").data).is_empty())
	var world = GFWorld.new()
	stage.add_child(world)
	world.bind_session(session)
	world.set_process(false)
	world.set_physics_process(false)
	world.actor.set_physics_process(false)
	world.actor.position = Vector2(180, 290)
	world.actor.definition = world.actor.definition.duplicate(true)
	world.actor.definition.name = "준비"
	world.actor.start_action("kick", Vector2.RIGHT, Callable())
	world.actor.action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	world.actor.action_player.advance(0.04)
	world.actor._layout_sprite()
	for entry in [["접촉", Vector2(390, 290), Vector2.RIGHT, 0.10], ["마무리", Vector2(600, 290), Vector2.RIGHT, 0.24], ["왼쪽 킥", Vector2(810, 290), Vector2.LEFT, 0.10], ["앞쪽", Vector2(390, 460), Vector2.DOWN, 0.10], ["뒤쪽", Vector2(600, 460), Vector2.UP, 0.10]]:
		var actor = GFActor.new()
		actor.definition = {"name": entry[0], "color": "#75dfbe"}
		actor.skin_id = "human_explorer"
		actor.controllable = true
		actor.position = entry[1]
		world.add_child(actor)
		actor.set_physics_process(false)
		actor.start_action("kick", entry[2], Callable())
		actor.action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
		actor.action_player.advance(entry[3])
		actor._layout_sprite()
	# Keep native ball aligned with the actual contact pose.
	session.module.ball.freeze = true
	session.module.ball.position = Vector2(434, 290)
	world.queue_redraw()
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	assert(stage.get_texture().get_image().save_png("res://build/kick-preview.png") == OK)
	stage.queue_free()
	await process_frame
	quit()
