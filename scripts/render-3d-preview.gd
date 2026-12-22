extends SceneTree
## Standalone engine render of the complete 3D host, not an OS screenshot.
func _initialize() -> void:
	_run.call_deferred()
func _run() -> void:
	var stage = SubViewport.new()
	stage.size = Vector2i(1280, 900)
	stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(stage)
	var host = GFWorkbench3D.new()
	stage.add_child(host)
	var close_view = "--close" in OS.get_cmdline_user_args()
	if close_view: host.arena.set_close_view(true)
	host._start()
	host.arena.actor.set_physics_process(false)
	host.arena.sports.set_physics_process(false)
	host.arena.sports.ball.freeze = true
	host.arena.actor.position = Vector3(-3.25, 0.02, 1.2)
	host.arena.actor.start_kick(Vector3.RIGHT)
	host.arena.actor.advance_action(0.25)
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	assert(stage.get_texture().get_image().save_png("res://build/3d-close-preview.png" if close_view else "res://build/3d-preview.png") == OK)
	host.queue_free()
	await process_frame
	stage.queue_free()
	await process_frame
	quit()
