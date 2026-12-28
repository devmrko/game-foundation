extends SceneTree
var checks = 0
var failures: Array = []
func _initialize() -> void:
	_run.call_deferred()
func check(value: bool, label: String) -> void:
	checks += 1
	if not value:
		failures.append(label)
		printerr("FAIL 3D: ", label)
func _run() -> void:
	var loaded = GFContent3D.load_pack("res://examples/three_d/sports.json")
	check(loaded.errors.is_empty(), "example content is valid")
	var bad = loaded.data.duplicate(true)
	bad.player_speed = INF
	check(not GFContent3D.validate(bad).is_empty(), "reject nonfinite speed")
	bad = loaded.data.duplicate(true)
	bad.target_score = 1.5
	check(not GFContent3D.validate(bad).is_empty(), "reject fractional target")
	var host = GFWorkbench3D.new()
	root.add_child(host)
	check(paused and host.flow.phase == GFPlayFlow.Phase.READY, "shared lifecycle starts ready and paused")
	check(host.arena.actor is CharacterBody3D and host.arena.sports.ball is RigidBody3D, "native 3D character and ball")
	check(host.arena.actor.animation.has_animation("Unarmed_Melee_Attack_Kick"), "real skeletal kick exists")
	for mesh in host.arena.guide.model.find_children("*", "MeshInstance3D", true, false):
		if mesh.name in ["Spellbook", "Spellbook_open", "1H_Wand", "2H_Staff"]: check(not mesh.visible, "guide accessory hidden: " + str(mesh.name))
	host.arena.set_close_view(true)
	check(host.arena.camera.projection == Camera3D.PROJECTION_PERSPECTIVE, "close camera uses actual 3D perspective")
	host.arena.set_close_view(false)
	host._start()
	var actor = host.arena.actor
	var sports = host.arena.sports
	var before = actor.position
	Input.action_press("gf_right")
	for frame in range(15): await physics_frame
	Input.action_release("gf_right")
	check(actor.position.distance_to(before) > 0.3, "camera relative native movement")
	for frame in range(15): await physics_frame
	check(actor.is_on_floor() and absf(actor.position.y) < 0.1, "capsule rests on native floor")
	actor.set_physics_process(false)
	sports.set_physics_process(false)
	actor.position = Vector3(-3.25, 0.02, 1.2)
	sports.reset_ball()
	# Actual viewport key route uses the same GFGameInput as the 2D host.
	for down in [true, false]:
		var key = InputEventKey.new()
		key.physical_keycode = KEY_J
		key.keycode = KEY_J
		key.pressed = down
		root.push_input(key)
	check(actor._busy and sports.ball.linear_velocity == Vector3.ZERO, "J starts windup without instant ball launch")
	host._kick()
	actor.advance_action(0.15)
	check(sports.contacts == 0, "repeated action cannot bypass contact time")
	actor.advance_action(0.11)
	check(sports.contacts == 1 and sports.ball.linear_velocity.x > 0, "native kick contact launches ball once")
	var rig: Skeleton3D = actor.model.find_children("*", "Skeleton3D", true, false)[0]
	check(rig.get_bone_global_pose(rig.find_bone("foot.r")).origin.z > 0.3, "contact uses extended foot pose on the same sample")
	actor.advance_action(0.1)
	check(sports.contacts == 1, "contact does not repeat during follow through")
	actor.advance_action(0.5)
	check(not actor._busy, "kick recovers to idle")
	sports.reset_ball()
	host._kick()
	sports.ball.position.x += 3
	actor.advance_action(0.3)
	check(sports.contacts == 1, "ball can escape before contact")
	actor.advance_action(0.5)
	var timer = sports.remaining
	host._pause()
	host._kick()
	await physics_frame
	await physics_frame
	check(paused and sports.remaining == timer and not actor._busy, "pause freezes native world and blocks action")
	host._pause()
	for index in range(3):
		sports.ball.position = Vector3(9.1, 0.3, 0)
		sports._physics_process(0)
	check(sports.score == 3 and sports.finished and paused and host.flow.phase == GFPlayFlow.Phase.FINISHED, "goal plane scores and shared result freezes world")
	host._restart()
	check(host.arena.sports.score == 0 and not host.arena.sports.finished and host.flow.phase == GFPlayFlow.Phase.READY, "retry resets native scene")
	host.queue_free()
	await process_frame
	check(not paused, "closing host releases tree pause")
	print("3D CHECKS: ", checks, " FAILURES: ", failures.size())
	quit(0 if failures.is_empty() else 1)
