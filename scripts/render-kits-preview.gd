extends SceneTree
func _initialize() -> void:
	_run.call_deferred()
func _run() -> void:
	var stage = SubViewport.new()
	stage.size = Vector2i(1280, 900)
	stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(stage)
	var creation = "--creation" in OS.get_cmdline_user_args()
	var dimension3d = "--3d" in OS.get_cmdline_user_args()
	var host: Control = GFCreationWorkbench.new() if creation else GFGomokuWorkbench.new()
	stage.add_child(host)
	if creation:
		if dimension3d: host._load_pack(1)
		host.story.interact("guide")
	else:
		for point in [[5, 7], [6, 6], [6, 7], [7, 6], [7, 7], [8, 6], [8, 7]]:
			host.game.dispatch(host.game.view().state.turn, {"type": "place", "x": point[0], "y": point[1]})
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var name = "creation-3d" if dimension3d else "creation-2d" if creation else "gomoku"
	assert(stage.get_texture().get_image().save_png("res://build/" + name + "-preview.png") == OK)
	host.queue_free()
	await process_frame
	stage.queue_free()
	await process_frame
	quit()
