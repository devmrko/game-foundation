extends SceneTree
func _initialize() -> void:
	_run.call_deferred()
func _run() -> void:
	var model = load("res://addons/game_foundation/art/kaykit/Rogue.glb").instantiate()
	root.add_child(model)
	var player: AnimationPlayer = model.find_children("*", "AnimationPlayer", true, false)[0]
	var rig: Skeleton3D = model.find_children("*", "Skeleton3D", true, false)[0]
	player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	print("kick duration: ", player.get_animation("Unarmed_Melee_Attack_Kick").length)
	for time in [0.0, 0.15, 0.25, 0.35, 0.45, 0.55, 0.7]:
		player.play("Unarmed_Melee_Attack_Kick")
		player.seek(time, true)
		player.advance(0)
		print(time, " foot: ", rig.get_bone_global_pose(rig.find_bone("foot.r")).origin)
	model.queue_free()
	await process_frame
	quit()
