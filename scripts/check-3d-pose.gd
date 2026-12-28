extends SceneTree
func _initialize() -> void:
	_run.call_deferred()
func _run() -> void:
	var actor = GFActor3D.new()
	root.add_child(actor)
	actor.set_physics_process(false)
	var rig: Skeleton3D = actor.model.find_children("*", "Skeleton3D", true, false)[0]
	actor.start_kick(Vector3.RIGHT)
	for delta in [0.0, 0.25, 0.0, 0.05]:
		actor.advance_action(delta)
		print(actor.animation.current_animation_position, " foot ", rig.get_bone_global_pose(rig.find_bone("foot.r")).origin)
	actor.queue_free()
	await process_frame
	quit()
