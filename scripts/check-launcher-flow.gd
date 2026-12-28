extends SceneTree
var stage: SubViewport
var launcher: Control
var failures: Array = []
func _initialize() -> void:
	_run.call_deferred()
func _check(condition: bool, label: String) -> void:
	print("LAUNCHER ", "OK " if condition else "FAIL ", label)
	if not condition: failures.append(label)
func _click(control: Control) -> void:
	var point = control.get_global_rect().get_center()
	var motion = InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	stage.push_input(motion, true)
	for down in [true, false]:
		var event = InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
		event.pressed = down
		stage.push_input(event, true)
		await process_frame
	await process_frame
func _save(name: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	assert(stage.get_texture().get_image().save_png("res://build/flow-" + name + ".png") == OK)
func _run() -> void:
	stage = SubViewport.new()
	stage.size = Vector2i(1280, 900)
	stage.process_mode = Node.PROCESS_MODE_ALWAYS
	stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(stage)
	launcher = load("res://examples/kit_launcher.tscn").instantiate()
	stage.add_child(launcher)
	await process_frame
	await process_frame
	await _save("start")
	await _click(launcher.menu.get_child(1))
	_check(launcher.host is GFWorkbench3D, "click 3D menu")
	await _save("3d-ready")
	if launcher.host is GFWorkbench3D:
		var host = launcher.host
		await _click(host.start_button)
		_check(host.flow.phase == GFPlayFlow.Phase.PLAYING, "click play")
		host.arena.actor.position = Vector3(-3.25, 0.02, 1.2)
		for down in [true, false]:
			var key = InputEventKey.new()
			key.keycode = KEY_J
			key.physical_keycode = KEY_J
			key.pressed = down
			stage.push_input(key)
		for frame in range(22): await physics_frame
		_check(host.arena.sports.contacts == 1, "J after menu/play reaches native kick")
	await _click(launcher.back)
	_check(launcher.host == null and launcher.menu.visible and not paused, "back from 3D")
	await _click(launcher.menu.get_child(2))
	_check(launcher.host is GFGomokuWorkbench, "click gomoku menu")
	await _save("gomoku")
	await _click(launcher.back)
	_check(launcher.host == null and launcher.menu.visible, "back from gomoku")
	await _click(launcher.menu.get_child(3))
	_check(launcher.host is GFCreationWorkbench, "click creation menu")
	await _save("creation")
	if launcher.host is GFCreationWorkbench:
		var host = launcher.host
		await _click(host.choices.get_child(0))
		_check(host.story.dialogue_id != "", "click story conversation")
		await _save("dialogue")
	await _click(launcher.back)
	_check(launcher.menu.visible and launcher.host == null and not paused, "back from creation")
	launcher.queue_free()
	await process_frame
	stage.queue_free()
	await process_frame
	quit(0 if failures.is_empty() else 1)
