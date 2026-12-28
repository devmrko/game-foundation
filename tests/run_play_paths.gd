extends SceneTree
var failures := 0
var checks := 0

func check(value: bool, label: String) -> void:
	checks += 1
	print("PLAY ", "OK " if value else "FAIL ", label)
	if not value: failures += 1

func key(code: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = down
	Input.parse_input_event(event)

func hold(code: Key, frames: int) -> void:
	key(code, true)
	for frame in range(frames): await physics_frame
	key(code, false)
	await physics_frame
	await process_frame

func click(button: Button) -> void:
	# Container sorting is deferred; wait for the new dialogue button's final rectangle.
	await process_frame
	await process_frame
	var point := button.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
		event.pressed = down
		root.push_input(event, true)
		await process_frame
	await process_frame

func find_button(node: Node, text: String) -> Button:
	if node is Button and node.text == text: return node
	for child in node.get_children():
		var found := find_button(child, text)
		if found != null: return found
	return null

func _initialize() -> void: run.call_deferred()

func run() -> void:
	GFControls.apply(GFControls.DEFAULTS)
	var runtime := GFStudioRuntime.new()
	root.add_child(runtime)
	await process_frame
	check(runtime.notice != null, "runtime UI initializes completely")
	if runtime.notice == null:
		quit(1)
		return
	var loaded := GFContent.load_pack("res://addons/game_foundation/creation/samples/story.json")
	check(runtime.configure({"id": "play-path", "title": "플레이 경로 검사", "story": loaded.data, "images": {}}).is_empty(), "2D starts in a real world")
	await process_frame
	var start := runtime.world.actor.position
	await hold(KEY_D, 25)
	check(runtime.world.actor.position.x > start.x + 50, "D moves actual player without reposition fixture")
	key(KEY_ESCAPE, true); key(KEY_ESCAPE, false)
	await process_frame
	var stopped := runtime.world.actor.position
	await hold(KEY_D, 12)
	check(runtime.flow.phase == GFPlayFlow.Phase.PAUSED and runtime.world.actor.position.is_equal_approx(stopped), "Esc pauses real movement")
	key(KEY_ESCAPE, true); key(KEY_ESCAPE, false)
	await process_frame
	key(KEY_E, true); key(KEY_E, false)
	await process_frame
	check(runtime.session.dialogue_id == "intro", "E near guide opens dialogue")
	if runtime.session.dialogue_id == "intro":
		key(KEY_ESCAPE, true); key(KEY_ESCAPE, false)
		key(KEY_1, true); key(KEY_1, false)
		await process_frame
		check(not runtime.dialogue_panel.visible and not runtime.session.flags.has_letter, "pause hides dialogue and blocks response keys")
		key(KEY_ESCAPE, true); key(KEY_ESCAPE, false)
		await process_frame
		runtime.dialogue_panel.show_line({"name": "숲지기"}, "긴 대사도 잘리지 않고 스크롤해 읽을 수 있어야 합니다. ".repeat(80), runtime.session.visible_choices())
		for frame in range(8): await process_frame
		var scroll := runtime.dialogue_panel.scroll
		check(scroll.get_v_scroll_bar().max_value > scroll.get_v_scroll_bar().page and scroll.get_parent().size.y < runtime.stage.size.y * 0.65, "long dialogue scrolls while leaving world visible")
		runtime._refresh()
		await click(find_button(runtime.dialogue_panel, "대화 닫기 ×"))
		check(runtime.session.dialogue_id == "" and not runtime.session.flags.has_letter, "close dialogue without accepting quest")
		key(KEY_E, true); key(KEY_E, false)
		await process_frame
		key(KEY_1, true); key(KEY_1, false)
		await process_frame
		check(runtime.session.flags.has_letter, "number key selects offered response")
		key(KEY_E, true); key(KEY_E, false)
		await process_frame
		check(runtime.session.dialogue_id == "", "E advances single response and closes dialogue")
		await hold(KEY_S, 18)
		await hold(KEY_D, 208)
		key(KEY_E, true); key(KEY_E, false)
		await process_frame
		check(runtime.session.scene_id == "lookout", "walk around obstacles and use exit with E")
		if runtime.session.scene_id == "lookout":
			await hold(KEY_D, 60)
			key(KEY_E, true); key(KEY_E, false)
			await process_frame
			check(runtime.session.dialogue_id == "delivery", "walk to archivist and interact")
			if runtime.session.dialogue_id == "delivery":
				await click(runtime.choices.get_child(0))
				if runtime.choices.get_child_count() > 0: await click(runtime.choices.get_child(0))
				check(runtime.result_panel.visible and runtime.session.module.state.xp == 120, "complete quest shows actual reward")
				await process_frame
				await process_frame
				var center := runtime.result_panel.get_global_rect().get_center()
				check(center.distance_to(runtime.get_global_rect().get_center()) < 3, "result panel centered in game canvas")
	runtime.queue_free()
	await process_frame
	await process_frame
	var host := GFWorkbench3D.new()
	host.auto_start = true
	root.add_child(host)
	await process_frame
	check(host.flow.phase == GFPlayFlow.Phase.PLAYING and not paused, "embedded 3D starts without inner button")
	var origin := host.arena.actor.position
	await hold(KEY_D, 25)
	check(host.arena.actor.position.distance_to(origin) > 1, "3D D moves actor immediately")
	await hold(KEY_S, 8)
	key(KEY_J, true); key(KEY_J, false)
	for frame in range(30): await physics_frame
	check(host.arena.sports.contacts > 0, "walk to ball and J makes physical contact")
	var old_arena := host.arena.get_instance_id()
	await click(find_button(host, "다시 시작"))
	check(host.arena.get_instance_id() != old_arena and host.flow.phase == GFPlayFlow.Phase.PLAYING and not paused, "embedded restart replaces arena and remains playable")
	host.queue_free()
	await process_frame
	print("PLAY CHECKS: ", checks, " FAILURES: ", failures)
	quit(1 if failures else 0)
