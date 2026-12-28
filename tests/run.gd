extends SceneTree
## Integration tests use the real engine, collisions, rules, and save files.

var checks = 0
var failures: Array = []
const PACKS = ["arcade", "action", "simulation", "forest", "orbit", "sports"]

func _initialize() -> void:
	_run.call_deferred()

func check(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)
		printerr("FAIL: ", message)

func same_json(left, right) -> bool:
	# JSON has one number type; Godot's native Dictionary equality distinguishes
	# int from float after parsing. Compare the serialized contract, not storage types.
	return JSON.parse_string(JSON.stringify(left)) == JSON.parse_string(JSON.stringify(right))

func pack_data(name: String) -> Dictionary:
	var loaded = GFContent.load_pack("res://examples/packs/%s.json" % name)
	check(loaded.errors.is_empty(), name + ": valid content")
	return loaded.data

func create_session(name: String) -> GFSession:
	var session = GFSession.new()
	check(session.configure(pack_data(name)).is_empty(), name + ": configure")
	return session

func create_world(session: GFSession) -> GFWorld:
	var world = GFWorld.new()
	root.add_child(world)
	world.bind_session(session)
	world.set_process(false)
	world.set_physics_process(false)
	world.actor.set_physics_process(false)
	return world

func _run() -> void:
	_content_errors()
	_save_integrity()
	_play_services()
	await _art_contract()
	await _rpg_and_lifecycle()
	await _arcade()
	await _action()
	await _simulation()
	await _sports()
	await _native_movement()
	await _workbench()
	print("CHECKS: %s  FAILURES: %s" % [checks, failures.size()])
	quit(0 if failures.is_empty() else 1)

func _art_contract() -> void:
	for key in GFArtLibrary.SKINS:
		var frames = GFArtLibrary.frames_for(key)
		check(frames != null, key + ": SpriteFrames resource loads")
		check(frames.get_frame_count("idle") >= 1 and frames.get_frame_count("run") >= 4, key + ": authored idle/run animation frames")
		check(frames.get_frame_texture("idle", 0).resource_path != frames.get_frame_texture("run", 0).resource_path, key + ": idle and run use different textures")
	var bad = pack_data("forest")
	bad.presentation = {"theme": "unknown"}
	check(not GFContent.validate(bad).is_empty(), "reject unknown art theme")
	bad.presentation = []
	check(not GFContent.validate(bad).is_empty(), "reject malformed art settings")
	bad = pack_data("forest")
	bad.characters.player.skin = "unknown"
	check(not GFContent.validate(bad).is_empty(), "reject unknown character skin")
	for name in PACKS:
		var baseline: Dictionary = {}
		for theme_id in GFArtLibrary.THEMES:
			var data = pack_data(name)
			data.presentation = {"theme": theme_id}
			var session = GFSession.new()
			check(session.configure(data).is_empty(), name + ": configure with theme " + theme_id)
			var world = create_world(session)
			check(world.ground_layer is TileMapLayer and world.ground_layer.get_used_cells().size() == 480, name + ": engine tilemap for " + theme_id)
			check(world.actor.sprite is AnimatedSprite2D, name + ": native animated character")
			check(world.actor.look != null and world.actor.sprite.get_child_count() == 0, name + ": approved hero uses its complete silhouette without old clothing overlays")
			var guide_count = 0
			for child in world.get_children():
				if child is GFActor and not child.controllable and child.skin_id == "human_guide":
					guide_count += 1
					check(child.look != null and child.sprite.get_child_count() == 0, name + ": guide shares complete painted character pipeline")
					check(child.sprite.sprite_frames.resource_path.ends_with("human_guide_frames.tres"), name + ": guide has its own matching design")
					check(child.sprite.animation in ["idle", "idle_down"], name + ": guide starts facing the player")
					check(child.position.y + child.look.foot_level - child.look.visible_height >= 0, name + ": guide head fits initial scene")
					check(child.position.y - child.look.marker_height - 10 >= 0 and absf(child.look.marker_offset_x) >= 28, name + ": guide interaction marker stays visible beside shoulder")
			check(guide_count > 0, name + ": guide is included in scene-wide art review")
			world.actor.update_animation(0.1, Vector2.UP * 100)
			check(world.actor.sprite.animation == "run_up", name + ": human faces away when moving up")
			world.actor.sprite.frame = 3
			check(world.actor.sprite.frame == 3, name + ": authored directional walk frame is selected")
			for animation in ["idle_down", "idle_left", "idle_up", "idle_right", "run_down", "run_left", "run_up", "run_right"]:
				world.actor.sprite.play(animation)
				world.actor._layout_sprite()
				var texture = world.actor.sprite.sprite_frames.get_frame_texture(animation, 0)
				var scale = world.actor.sprite.scale.y
				var foot_baseline = world.actor.sprite.position.y + (texture.get_height() / 2.0 - world.actor.look.padding) * scale
				check(absf(foot_baseline - world.actor.look.foot_level) < 0.01, name + ": feet remain anchored for " + animation)
				check(absf((texture.get_height() - world.actor.look.padding * 2) * scale - 112) < 0.01, name + ": display height stays consistent for " + animation)
			world.actor.velocity = Vector2(100, 0)
			world.actor.update_animation(0.1)
			check(world.actor.sprite.animation.begins_with("run"), name + ": movement animation")
			world.actor.velocity = Vector2.ZERO
			world.actor.update_animation(0.1)
			check(world.actor.sprite.animation.begins_with("idle"), name + ": idle animation")
			var before = session.module.snapshot()
			world.feedback.play("collect", world.actor.position)
			check(world.feedback.emitted_count == 1 and session.module.snapshot() == before, name + ": feedback does not change rules")
			match data.module:
				"arcade":
					world.actor.position = Vector2(280, 170)
					session.module.tick(0.25, world)
				"action":
					world.actor.position = Vector2(350, 170)
					session.module.primary_action(world)
				"simulation":
					world.actor.position = Vector2(520, 250)
					session.module.primary_action(world)
					session.module.primary_action(world)
					session.module.tick(3, world)
				"rpg":
					session.flags.complete = true
					session.module.tick(0.25, world)
				"sports":
					session.module.ball.position = Vector2(910, 250)
					session.module.tick(0.25, world)
			before = session.module.snapshot()
			if baseline.is_empty():
				baseline = before
			else:
				check(before == baseline, name + ": same actions under different art preserve game rules")
			var state = session.snapshot()
			check(session.restore(state) == "", name + ": themed state roundtrip")
			check(session.module.feedback.get_connections().size() == 1, name + ": one presentation event subscription after rebuild")
			world.queue_free()
			await process_frame

func _content_errors() -> void:
	for name in PACKS:
		var data = pack_data(name)
		check(GFContent.fingerprint(data) == GFContent.fingerprint(data.duplicate(true)), name + ": stable fingerprint")
	var good = pack_data("forest")
	for change in [
		func(data): data.scenes.field.objects[0].character = "missing",
		func(data): data.scenes.field.objects[1].target = "missing",
		func(data): data.dialogues.intro.choices[0].actions[0].type = "run_code",
		func(data): data.dialogues.intro.choices[0].when = {"undeclared": true},
		func(data): data.scenes.field.objects[1].id = "guide",
		func(data): data.module = "unregistered",
		func(data): data.rules = {"wrong": 1},
		func(data): data.characters.player.speed = -1,
		func(data): data.schema_version = 2,
		func(data): data.id = "../../outside",
		func(data): data.scenes.field.spawn = [NAN, 2],
		func(data): data.scenes.field.spawn = [450, 150],
		func(data): data.scenes["isolated"] = data.scenes.field.duplicate(true); data.scenes.isolated.objects = [],
		func(data): data.dialogues["isolated"] = data.dialogues.intro.duplicate(true),
	]:
		var bad = good.duplicate(true)
		change.call(bad)
		check(not GFContent.validate(bad).is_empty(), "reject malformed content: " + str(change))
	check(not GFContent.validate([]).is_empty(), "reject non-object content")
	check(not GFContent.load_pack("res://missing.json").errors.is_empty(), "missing content gives readable error")

func _save_integrity() -> void:
	for name in PACKS:
		var session = create_session(name)
		session.player_position = Vector2(120, 140)
		var saved = session.snapshot()
		var fresh = create_session(name)
		check(fresh.restore(saved) == "", name + ": restore into fresh session")
		check(fresh.snapshot() == saved, name + ": all state preserved")
		var path = "user://test_%s.json" % session.pack.id
		check(session.save_to(path) == "", name + ": write real save file")
		check(fresh.load_from(path) == "", name + ": reload save file")
		check(same_json(fresh.snapshot(), saved), name + ": disk roundtrip")
		DirAccess.remove_absolute(path)
		for field in ["save_version", "pack_id", "content_revision", "scene", "position", "flags", "dialogue", "module", "module_state"]:
			var damaged = saved.duplicate(true)
			damaged.erase(field)
			check(fresh.restore(damaged) != "", name + ": reject missing " + field)
			check(same_json(fresh.snapshot(), saved), name + ": failed restore is atomic")
		var bad = saved.duplicate(true)
		bad.module_state.finished = "yes"
		check(fresh.restore(bad) != "", name + ": reject malformed module state")
		check(same_json(fresh.snapshot(), saved), name + ": malformed module leaves state intact")
	var session = create_session("forest")
	var original = session.snapshot()
	var invalid = original.duplicate(true)
	invalid.position = [450, 150]
	check(session.restore(invalid) != "", "reject position inside obstacle")
	var corner = original.duplicate(true)
	corner.position = [410, 80]
	check(session.restore(corner) == "", "valid circle position outside obstacle corner restores")
	session.restore(original)
	invalid = original.duplicate(true)
	invalid.flags.has_letter = 1
	check(session.restore(invalid) != "", "reject non-boolean flag")
	var other = create_session("orbit")
	check(other.restore(original) != "", "prevent cross-pack save use")
	var altered = session.pack.duplicate(true)
	altered.characters.player.name = "변경"
	var edited = GFSession.new()
	edited.configure(altered)
	check(edited.restore(original) != "", "prevent stale content save use")
	var path = "user://test_corrupt.json"
	var file = FileAccess.open(path, FileAccess.WRITE)
	file.store_string("not JSON")
	file.close()
	check(session.load_from(path) != "" and session.snapshot() == original, "corrupt file does not reset progress")
	DirAccess.remove_absolute(path)

func _rpg_and_lifecycle() -> void:
	for name in ["forest", "orbit"]:
		var session = create_session(name)
		var world = create_world(session)
		check(session.interact("exit") != "" and session.scene_id == "field", name + ": quest gate locked")
		check(session.interact("guide") == "", name + ": enter dialogue")
		check(session.visible_choices().size() == 2, name + ": condition hides invalid choice")
		check(session.choose(1) != "", name + ": cannot invoke hidden choice by index")
		check(session.choose(0) == "" and session.flags.has_letter, name + ": choice sets quest flag")
		check(session.dialogue_id == "accepted", name + ": dialogue branch")
		var checkpoint = session.snapshot()
		var restored = create_session(name)
		check(restored.restore(checkpoint) == "" and restored.dialogue_id == "accepted", name + ": restore exact dialogue node")
		session.choose(0)
		var previous_actor = world.actor
		check(session.interact("exit") == "" and session.scene_id == "lookout", name + ": native world scene change")
		world.actor.set_physics_process(false)
		await process_frame
		check(not is_instance_valid(previous_actor), name + ": old scene actor freed")
		session.interact("archivist")
		session.choose(0)
		session.choose(0)
		session.module.tick(0.1, world)
		check(session.module.state.xp == 120 and session.module.state.level == 2, name + ": quest rewards and leveling")
		session.module.tick(0.1, world)
		check(session.module.state.xp == 120, name + ": quest reward is once only")
		var count = world.get_child_count()
		for index in range(12):
			session.change_scene("field")
			session.change_scene("lookout")
		check(world.get_child_count() == count, name + ": no node accumulation on scene switch")
		check(session.scene_changed.get_connections().size() == 1, name + ": one world event subscription")
		world.queue_free()
		await process_frame

func _arcade() -> void:
	var session = create_session("arcade")
	var world = create_world(session)
	for wave in range(2):
		for point in [Vector2(280,170),Vector2(460,340),Vector2(640,180),Vector2(780,350)]:
			world.actor.position = point
			session.module.tick(0.1, world)
	check(session.module.state.score == 800 and session.module.state.won, "arcade: collect two waves and win")
	session.restart()
	world.actor.set_physics_process(false)
	session.module.tick(61, world)
	check(session.module.state.finished and not session.module.state.won, "arcade: deadline ends round")
	world.queue_free()
	await process_frame

func _action() -> void:
	var session = create_session("action")
	var world = create_world(session)
	var module = session.module
	world.actor.position = Vector2(350, 170)
	module.primary_action(world)
	check(module.state.enemy_0_health == 2, "action: hit applies configured damage")
	module.primary_action(world)
	check(module.state.enemy_0_health == 2, "action: cooldown prevents repeated damage")
	for index in range(3):
		for hit in range(3):
			module.state.cooldown = 0
			world.actor.position = module.targets[index].position - Vector2(40,0)
			module.primary_action(world)
	check(module.state.won and module.state.defeated.count(true) == 3, "action: defeat three targets")
	session.restart()
	world.actor.set_physics_process(false)
	module = session.module
	world.actor.position = module.targets[0].position - Vector2(30,0)
	await physics_frame
	module.tick(0.01, world)
	check(module.state.health == 7, "action: contact damages player")
	module.tick(0.01, world)
	check(module.state.health == 7, "action: temporary invulnerability prevents per-frame damage")
	world.queue_free()
	await process_frame

func _simulation() -> void:
	var session = create_session("simulation")
	var world = create_world(session)
	world.actor.position = Vector2(460,250)
	var module = session.module
	for harvest in range(3):
		module.primary_action(world)
		check(module.state.coins == 10 + harvest * 3 - 2, "simulation: seed consumes resources")
		module.tick(10, world)
		check(module.state.growth == 0, "simulation: unwatered seed does not grow")
		module.primary_action(world)
		module.tick(6, world)
		check(module.state.growth == 6, "simulation: watered crop grows with time")
		module.primary_action(world)
	check(module.state.finished and module.state.coins == 19, "simulation: three harvests finish resource loop")
	world.queue_free()
	await process_frame

func _sports() -> void:
	var session = create_session("sports")
	var world = create_world(session)
	var module = session.module
	world.actor.position = Vector2(430,250)
	check(module.ball is RigidBody2D, "sports: uses native physics ball")
	var actor = world.actor
	actor.action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	module.primary_action(world)
	check(actor.sprite.animation == "kick_right" and not actor.weapon.visible, "sports: dedicated kick faces ball without sword")
	check(module.ball.linear_velocity == Vector2.ZERO, "sports: windup does not launch ball")
	module.primary_action(world)
	actor.action_player.advance(0.09)
	check(module.ball.linear_velocity == Vector2.ZERO, "sports: repeated input cannot bypass windup")
	actor.action_player.advance(0.02)
	check(module.ball.linear_velocity.x > 0 and actor.sprite.frame == 1, "sports: contact frame launches physical ball")
	var impact_speed = module.ball.linear_velocity.x
	actor._action_contact()
	check(module.ball.linear_velocity.x == impact_speed, "sports: each action contacts only once")
	actor.action_player.advance(0.30)
	check(not actor.action_busy() and actor.sprite.animation == "idle_right", "sports: follow through returns to idle")
	module.ball.position = actor.position + Vector2(40, 0)
	module.ball.linear_velocity = Vector2.ZERO
	module.primary_action(world)
	module.ball.position += Vector2(150, 0)
	actor.action_player.advance(0.11)
	check(module.ball.linear_velocity == Vector2.ZERO, "sports: moving ball can escape contact range")
	actor.action_player.advance(0.30)
	for direction in [Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
		module.ball.position = actor.position + direction * 40
		module.ball.linear_velocity = Vector2.ZERO
		module.primary_action(world)
		actor.action_player.advance(0.11)
		check(module.ball.linear_velocity.dot(direction) > 0 and actor.sprite.animation.begins_with("kick_"), "sports: kick follows ball in " + str(direction))
		actor.action_player.advance(0.30)
	module.ball.position = actor.position + Vector2(40, 0)
	module.ball.linear_velocity = Vector2(700, 0)
	module.primary_action(world)
	actor.action_player.advance(0.11)
	check(module.ball.linear_velocity.length() <= module.MAX_BALL_SPEED, "sports: repeated contact cannot build unlimited speed")
	actor.action_player.advance(0.30)
	module.ball.linear_velocity = Vector2.ZERO
	module.primary_action(world)
	actor.action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_PHYSICS
	paused = true
	await physics_frame
	await physics_frame
	check(actor.action_player.current_animation_position == 0 and module.ball.linear_velocity == Vector2.ZERO, "sports: pause freezes windup and contact")
	paused = false
	actor.action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	actor.action_player.advance(0.4)
	for goal in range(3):
		module.ball.position = Vector2(910,250)
		module.tick(0.1, world)
	check(module.state.score == 3 and module.state.won, "sports: goal region scores and ends match")
	var saved = session.snapshot()
	check(session.restore(saved) == "", "sports: roundtrip score and physics state")
	session.restart()
	world.actor.set_physics_process(false)
	session.module.tick(91, world)
	check(session.module.state.finished and not session.module.state.won, "sports: match clock ends play")
	world.queue_free()
	await process_frame

func _native_movement() -> void:
	var session = create_session("forest")
	var world = create_world(session)
	world.actor.position = Vector2(380,150)
	world.actor.set_physics_process(true)
	world.actor.touch_axis = Vector2.RIGHT
	for index in range(45):
		await physics_frame
	check(world.actor.position.x > 380 and world.actor.position.x < 407, "native movement: CharacterBody2D stops at obstacle")
	world.actor.touch_axis = Vector2.ZERO
	session.interact("guide")
	var position_before = world.actor.position
	world.actor.touch_axis = Vector2.LEFT
	for index in range(8): await physics_frame
	check(world.actor.position.distance_to(position_before) < 0.1, "dialogue pauses native player movement")
	world.queue_free()
	await process_frame

func _workbench() -> void:
	var workbench = load("res://examples/launcher.tscn").instantiate()
	workbench.library.path = "user://test_ui_projects.json"
	workbench.preferences.path = "user://test_ui_preferences.cfg"
	DirAccess.remove_absolute(workbench.library.path)
	DirAccess.remove_absolute(workbench.preferences.path)
	root.add_child(workbench)
	await process_frame
	check(workbench.packs.size() == 6, "workbench: all five genres and RPG reskin load")
	for index in range(6):
		workbench._select_pack(index)
		await process_frame
		check(workbench.world.actor != null, "workbench: creates world for pack " + str(index))
	check(paused and workbench.flow.phase == GFPlayFlow.Phase.READY, "workbench: ready screen pauses world")
	workbench._select_pack(0)
	var remaining = workbench.session.module.state.remaining
	await create_timer(0.12).timeout
	check(workbench.session.module.state.remaining == remaining, "ready screen freezes arcade timer")
	workbench.flow.start()
	await create_timer(0.12).timeout
	check(workbench.session.module.state.remaining < remaining, "play starts real physics clock")
	workbench.flow.pause()
	remaining = workbench.session.module.state.remaining
	workbench._primary_action()
	await create_timer(0.12).timeout
	check(workbench.session.module.state.remaining == remaining, "pause stops timer and guarded action")
	workbench._open_editor()
	await process_frame
	workbench._close_editor()
	check(paused and workbench.flow.phase == GFPlayFlow.Phase.PAUSED, "closing editor preserves existing pause")
	workbench.flow.start()
	workbench._open_editor()
	await process_frame
	check(paused, "editor pauses the game tree")
	workbench.character_name.text = "테스트 캐릭터"
	workbench.edit_data.characters.player.name = "테스트 캐릭터"
	check(workbench.edit_data.characters.player.name != workbench.session.pack.characters.player.name, "editor changes are staged independently")
	workbench._close_editor()
	check(not paused, "closing editor resumes game")
	workbench.tools_ui.open_settings()
	await process_frame
	check(paused and workbench.flow.holds.has("settings"), "settings hold freezes world")
	for child in workbench.get_children():
		if child is Window and child.title == "플레이 설정":
			workbench._close_modal(child, "settings")
	check(not paused, "settings releases only its own hold")
	workbench.session.module.state.finished = true
	workbench.session.module.state.won = true
	await process_frame
	check(workbench.flow.phase == GFPlayFlow.Phase.FINISHED and paused, "common result stops world")
	workbench._retry()
	check(not paused and not workbench.session.module.state.finished, "retry resets module and resumes")
	workbench.preferences.values.autopause = true
	workbench.preferences.values.autosave = false
	workbench._focus_lost()
	check(paused, "focus loss pauses playing world")
	workbench.flow.start()
	workbench.flow.hold("editor")
	workbench._focus_lost()
	workbench.flow.release("editor")
	check(not paused, "opening modal does not introduce an extra focus pause")
	await _keyboard_routing(workbench)
	var created = workbench.library.clone_project(workbench.packs[0], "UI 테스트")
	check(created.errors.is_empty(), "workbench: cloned project persists")
	workbench._add_project(created.data)
	check(workbench.picker.item_count == 7 and workbench.selected == 6 and paused, "new project joins picker at ready screen")
	workbench._open_editor()
	workbench._reset_content()
	check(workbench.session.pack.id == created.data.id, "custom project reset uses its own original")
	workbench.flow.start()
	workbench.preferences.values.autosave = true
	workbench._save()
	workbench._toggle_pause()
	var auto_path = "user://autosave_%s.json" % created.data.id
	check(FileAccess.file_exists(auto_path) and FileAccess.file_exists(workbench._save_path()), "manual and automatic save files stay separate")
	check(workbench.session.restore(JSON.parse_string(FileAccess.get_file_as_string(auto_path))) == "", "automatic save passes normal restore validation")
	workbench._restore()
	check(not paused, "continue restores and resumes play")
	DirAccess.remove_absolute(auto_path)
	DirAccess.remove_absolute(workbench._save_path())
	DirAccess.remove_absolute(workbench.library.path)
	workbench.queue_free()
	await process_frame

func _play_services() -> void:
	var flow = GFPlayFlow.new()
	check(flow.blocked(), "flow starts ready")
	flow.start()
	flow.hold("editor")
	flow.hold("settings")
	flow.release("editor")
	check(flow.blocked(), "nested holds remain independent")
	flow.release("settings")
	check(not flow.blocked(), "last hold resumes underlying play")
	flow.pause()
	flow.hold("editor")
	flow.release("editor")
	check(flow.blocked() and flow.phase == GFPlayFlow.Phase.PAUSED, "release preserves manual pause")
	for name in PACKS:
		var session = create_session(name)
		check(not session.module.result().complete, name + ": result initially incomplete")
		session.module.state.finished = true
		if session.module.state.has("won"): session.module.state.won = true
		check(session.module.result().complete and session.module.result().success, name + ": common success result")
		if session.module.state.has("won"):
			session.module.state.won = false
			check(not session.module.result().success, name + ": common loss result")
	var prefs = GFPreferences.new()
	prefs.path = "user://test_preferences.cfg"
	var candidate = GFPreferences.defaults()
	candidate.volume = 0.35
	candidate.bindings.gf_primary = KEY_K
	check(prefs.commit(candidate) == "", "preferences atomically save ConfigFile")
	var reread = GFPreferences.new()
	reread.path = prefs.path
	check(reread.load_settings() == "" and reread.values == candidate, "preferences disk roundtrip")
	var bad = candidate.duplicate(true)
	bad.volume = 2
	check(prefs.commit(bad) != "" and prefs.values == candidate, "bad settings do not replace state")
	bad = candidate.duplicate(true)
	bad.bindings.gf_primary = KEY_A
	check(prefs.commit(bad) != "", "reject duplicate key binding")
	bad.bindings.gf_primary = KEY_LEFT
	check(prefs.commit(bad) != "", "reject arrow collision with movement fallback")
	GFControls.apply(candidate.bindings)
	var key = InputEventKey.new()
	key.physical_keycode = KEY_K
	key.pressed = true
	check(InputMap.event_is_action(key, "gf_primary"), "new key reaches InputMap action")
	key.physical_keycode = KEY_J
	check(not InputMap.event_is_action(key, "gf_primary"), "previous key is removed")
	key.physical_keycode = KEY_LEFT
	check(InputMap.event_is_action(key, "gf_left"), "arrow movement remains registered")
	GFControls.apply(GFControls.DEFAULTS)
	var config = ConfigFile.new()
	config.set_value("foundation", "preferences", {"version": 20})
	config.save(prefs.path)
	check(prefs.load_settings() != "" and prefs.values == candidate, "malformed config preserves live preferences")
	var legacy = GFPreferences.defaults()
	legacy.version = 1
	legacy.volume = 0.35
	legacy.bindings.gf_primary = KEY_SPACE
	config.set_value("foundation", "preferences", legacy)
	config.save(prefs.path)
	check(prefs.load_settings() == "" and prefs.values.bindings.gf_primary == KEY_J and prefs.values.volume == 0.35, "legacy Space migrates to J while preserving preferences")
	check(config.load(prefs.path) == OK and config.get_value("foundation", "preferences").version == 2, "migrated bindings persist as version 2")
	legacy.bindings.gf_left = KEY_J
	config.set_value("foundation", "preferences", legacy)
	config.save(prefs.path)
	check(prefs.load_settings() == "" and prefs.values.bindings.gf_left == KEY_J and prefs.values.bindings.gf_primary == KEY_K, "migration preserves customized J and picks unused K")
	check(GFControls.validate(legacy.bindings) != "", "new bindings cannot assign Space")
	DirAccess.remove_absolute(prefs.path)
	var library = GFProjectLibrary.new()
	library.path = "user://test_library.json"
	DirAccess.remove_absolute(library.path)
	library.reserved_ids = ["arcade"]
	var source = pack_data("arcade")
	var too_long = source.duplicate(true)
	too_long.id = "a".repeat(65)
	check(not GFContent.validate(too_long).is_empty(), "content bounds filename ID length")
	too_long = source.duplicate(true)
	too_long.title = "가".repeat(101)
	check(not GFContent.validate(too_long).is_empty(), "content bounds display title length")
	library.reserved_ids = [source.id]
	check(not library.import_text(JSON.stringify(source)).errors.is_empty(), "library rejects built-in ID collision")
	check(not library.import_text("{broken").errors.is_empty(), "library rejects malformed JSON")
	check(not library.inspect_text(" ".repeat(GFProjectLibrary.MAX_IMPORT + 1)).errors.is_empty(), "library enforces import byte limit")
	var created = library.clone_project(source, "나의 새 게임")
	check(created.errors.is_empty() and created.data.id != source.id, "clone gets new ID")
	var stored = FileAccess.get_file_as_string(library.path)
	check(not library.import_text(JSON.stringify(created.data)).errors.is_empty(), "library rejects duplicate imported ID")
	check(FileAccess.get_file_as_string(library.path) == stored, "rejected import preserves disk file")
	var reload_library = GFProjectLibrary.new()
	reload_library.path = library.path
	reload_library.reserved_ids = library.reserved_ids
	check(reload_library.load_projects() == "" and reload_library.projects.size() == 1, "library persists across instances")
	var invalid = source.duplicate(true)
	invalid.id = "valid-import"
	invalid.start_scene = "missing"
	check(not library.import_text(JSON.stringify(invalid)).errors.is_empty(), "import validates cross references")
	invalid = source.duplicate(true)
	invalid.id = "valid-import"
	check(library.import_text(JSON.stringify(invalid)).errors.is_empty() and library.projects.size() == 2, "valid JSON import is committed")
	GFStorage.write_json(library.path, {"version": 99})
	check(reload_library.load_projects() != "" and reload_library.projects.size() == 1 and not reload_library.writable, "corrupt library preserves live state and blocks overwrite")
	check(not reload_library.clone_project(source, "보호 확인").errors.is_empty(), "corrupt library cannot be overwritten by clone")
	DirAccess.remove_absolute(library.path)
	var full = GFProjectLibrary.new()
	for index in range(GFProjectLibrary.MAX_PROJECTS):
		var entry = source.duplicate(true)
		entry.id = "capacity-%s" % index
		full.projects.append(entry)
	check(not full.inspect_text(JSON.stringify(source)).errors.is_empty(), "library enforces project count limit")
	var unwritable = GFProjectLibrary.new()
	unwritable.path = "user://missing-%s/projects.json" % Time.get_ticks_usec()
	check(not unwritable.import_text(JSON.stringify(source)).errors.is_empty() and unwritable.projects.is_empty(), "failed disk commit never appends a project")
	prefs.path = "user://missing-%s/preferences.cfg" % Time.get_ticks_usec()
	check(prefs.commit(GFPreferences.defaults()) != "" and prefs.values.volume == 0.35, "failed settings commit preserves current preferences")
	GFStorage.write_json("user://test_recent_manual.json", {"saved_at": 1000.75})
	GFStorage.write_json("user://test_recent_auto.json", {"saved_at": 1000.25})
	check(GFStorage.latest_json_path(["user://test_recent_manual.json", "user://test_recent_auto.json"], "") == "user://test_recent_manual.json", "continue selects latest manual save within same second")
	GFStorage.write_json("user://test_recent_auto.json", {"saved_at": 1000.95})
	check(GFStorage.latest_json_path(["user://test_recent_manual.json", "user://test_recent_auto.json"], "") == "user://test_recent_auto.json", "continue selects newer automatic save")
	DirAccess.remove_absolute("user://test_recent_manual.json")
	DirAccess.remove_absolute("user://test_recent_auto.json")

func _push_key(target: Viewport, keycode: int, pressed: bool, echo: bool = false) -> void:
	var event = InputEventKey.new()
	event.physical_keycode = keycode
	event.keycode = keycode
	event.unicode = 32 if keycode == KEY_SPACE else 0
	event.pressed = pressed
	event.echo = echo
	target.push_input(event)

func _keyboard_routing(workbench: GFWorkbench) -> void:
	workbench._select_pack(2)
	workbench.flow.start()
	check(workbench.action_button.text.ends_with("[J]") and workbench._key_hint("Space로 심고 Space를 누르세요.") == "J로 심고 J를 누르세요.", "button and legacy content hints use J")
	workbench.world.actor.position = Vector2(520, 250)
	workbench.session.player_position = Vector2(520, 250)
	# Real Viewport event dispatch, including focused GUI, rather than calling the action.
	workbench.picker.grab_focus()
	_push_key(root, KEY_J, true)
	_push_key(root, KEY_J, false)
	await process_frame
	check(workbench.session.module.state.planted, "J plants after clicking genre picker")
	check(not workbench.session.module.state.watered and workbench.session.module.state.coins == 8, "one J dispatches exactly one game action")
	check(not workbench.picker.get_popup().visible, "J does not open genre popup during play")
	workbench.picker.get_popup().hide()
	_push_key(root, KEY_J, true, true)
	_push_key(root, KEY_J, false)
	check(not workbench.session.module.state.watered, "J repeat does not trigger another action")
	_push_key(root, KEY_J, true)
	_push_key(root, KEY_J, false)
	await process_frame
	check(workbench.session.module.state.watered, "second J waters through the same input route")
	var before_space = workbench.session.module.snapshot()
	_push_key(root, KEY_SPACE, true)
	_push_key(root, KEY_SPACE, false)
	check(workbench.session.module.snapshot() == before_space and not workbench.picker.get_popup().visible, "Space triggers neither gameplay nor the focused menu")
	workbench.flow.pause()
	var before = workbench.session.module.snapshot()
	_push_key(root, KEY_J, true)
	_push_key(root, KEY_J, false)
	check(workbench.session.module.snapshot() == before and not workbench.picker.get_popup().visible, "paused J neither acts nor opens selector")
	workbench.picker.get_popup().hide()
	workbench.flow.start()
	workbench.session.restart()
	workbench.world.actor.position = Vector2(520, 250)
	workbench.session.player_position = Vector2(520, 250)
	var scroll: ScrollContainer = workbench.game_column.get_parent().get_parent()
	scroll.ensure_control_visible(workbench.action_button)
	await process_frame
	await process_frame
	var point = workbench.action_button.get_global_rect().get_center()
	check(root.get_visible_rect().has_point(point), "action button is visible for real pointer dispatch")
	var motion = InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await process_frame
	for pressed in [true, false]:
		var mouse = InputEventMouseButton.new()
		mouse.button_index = MOUSE_BUTTON_LEFT
		mouse.position = point
		mouse.global_position = point
		mouse.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
		mouse.pressed = pressed
		root.push_input(mouse, true)
		await process_frame
	await process_frame
	check(workbench.session.module.state.planted and not workbench.session.module.state.watered, "mouse action button triggers exactly one action")
	_push_key(root, KEY_J, true)
	_push_key(root, KEY_J, false)
	check(workbench.session.module.state.watered, "J still works after clicking action button")
	_push_key(root, KEY_ESCAPE, true)
	_push_key(root, KEY_ESCAPE, false)
	check(workbench.flow.phase == GFPlayFlow.Phase.PAUSED, "Escape routes to pause before focused GUI")
	before = workbench.session.module.snapshot()
	workbench._open_editor()
	await process_frame
	workbench.character_name.get_parent().get_parent().current_tab = 1
	await process_frame
	workbench.character_name.text = "Captain"
	workbench.character_name.caret_column = 7
	workbench.character_name.grab_focus()
	await process_frame
	_push_key(workbench.editor, KEY_SPACE, true)
	_push_key(workbench.editor, KEY_SPACE, false)
	check(workbench.character_name.text == "Captain ", "Space remains text input in editor")
	check(workbench.session.module.snapshot() == before, "editing Space never performs gameplay action")
	workbench._close_editor()
	check(workbench.flow.phase == GFPlayFlow.Phase.PAUSED, "editing input preserves pause")
	workbench._select_pack(5)
	workbench.flow.start()
	workbench.world.actor.position = Vector2(440, 250)
	workbench.session.player_position = workbench.world.actor.position
	var kicker = workbench.world.actor
	kicker.action_player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	_push_key(root, KEY_J, true)
	_push_key(root, KEY_J, false)
	check(kicker.action_busy() and workbench.session.module.ball.linear_velocity == Vector2.ZERO, "sports: real J input begins windup instead of instant launch")
	kicker.action_player.advance(0.11)
	check(workbench.session.module.ball.linear_velocity.x > 0 and not kicker.weapon.visible, "sports: J routes to timed foot contact without sword")
	kicker.action_player.advance(0.30)
	scroll.scroll_vertical = 0
	workbench._select_pack(0)
