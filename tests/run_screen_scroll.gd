extends SceneTree
var failures := 0
func check(ok: bool, caption: String) -> void:
	print("SCROLL ","OK " if ok else "FAIL ",caption)
	if not ok: failures += 1
func _initialize() -> void: run.call_deferred()
func frames() -> void:
	for i in range(4): await process_frame
func pointer(at: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = at; event.button_index = MOUSE_BUTTON_LEFT; event.pressed = down
	root.push_input(event,true)
	await process_frame
func swipe(from: Vector2) -> void:
	await pointer(from,true)
	for step in range(1,7):
		var event := InputEventMouseMotion.new()
		event.position = from+Vector2(0,-step*30); event.relative = Vector2(0,-30); event.button_mask = MOUSE_BUTTON_MASK_LEFT
		root.push_input(event,true)
		await process_frame
	await pointer(from-Vector2(0,180),false)
func run() -> void:
	Input.emulate_touch_from_mouse = true
	root.size = Vector2i(390,640); root.content_scale_size = Vector2i(390,640)
	var deck := GFScreenDeck.new(); root.add_child(deck)
	var page := deck.add_page("test","Touch scroll")
	var pressed := [0]
	var card := Button.new(); card.text = "Card"; card.custom_minimum_size.y = 220
	card.pressed.connect(func(): pressed[0] += 1); page.add_child(card)
	var panel := PanelContainer.new(); panel.custom_minimum_size.y = 1200; page.add_child(panel)
	var label := Label.new(); label.text = "Long content"; panel.add_child(label)
	var footer := Button.new(); footer.text = "Continue"; footer.custom_minimum_size.y = 48; deck.footer.add_child(footer)
	deck.show_page("test"); await frames()
	var footer_rect := footer.get_global_rect()
	check(card.mouse_filter == Control.MOUSE_FILTER_PASS and panel.mouse_filter == Control.MOUSE_FILTER_PASS,"cards and panels pass drag to native ScrollContainer")
	check(DisplayServer.is_touchscreen_available(),"native drag scrolling uses emulated touchscreen in this test")
	await swipe(card.get_global_rect().get_center())
	check(deck.scroll.scroll_vertical > 40 and pressed[0] == 0,"swipe starting on a button scrolls without activating the button")
	check(footer.get_global_rect() == footer_rect,"fixed primary action does not move with body")
	deck.scroll.scroll_vertical = 0; await frames()
	var point := card.get_global_rect().get_center()
	await pointer(point,true); await pointer(point,false)
	check(pressed[0] == 1,"ordinary tap still activates button once")
	deck.scroll.scroll_vertical = 1100; await frames()
	var before := deck.scroll.scroll_vertical
	await swipe(deck.scroll.get_global_rect().get_center())
	check(deck.scroll.scroll_vertical >= before,"long panel remains scrollable near the end")
	deck.queue_free(); await process_frame
	print("SCROLL FAILURES: ",failures)
	quit(1 if failures else 0)
