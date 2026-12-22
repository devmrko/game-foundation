extends SceneTree
var failures := 0
func check(ok: bool, message: String) -> void:
	print("GAME MENU ","OK " if ok else "FAIL ",message)
	if not ok: failures += 1
func _initialize() -> void: run.call_deferred()
func run() -> void:
	var menu := GFGameTitleScreen.new()
	menu.game_title = "설원 이야기"; menu.subtitle = "첫 장"
	menu.primary_label = "이야기 시작"; menu.primary_action = "story"
	menu.secondary_label = "도전"; menu.secondary_action = "challenge"
	var figure := GradientTexture2D.new(); figure.width = 80; figure.height = 160
	menu.figures.assign([figure])
	var actions: Array[String] = []
	menu.action_pressed.connect(func(action): actions.append(action))
	root.add_child(menu); await process_frame
	check(menu.title_label.text == "설원 이야기" and menu.primary_button.text == "이야기 시작","game supplies its own title and mode labels")
	menu.primary_button.pressed.emit(); menu.secondary_button.pressed.emit()
	check(actions == ["story","challenge"],"mode IDs are independent of the race kit")
	check(menu.build_label.is_empty() and not menu.resume_button.visible,"consumer chooses build and recovery display")
	check(not menu.story_button.visible,"optional story entry is hidden for consumers without a story page")
	menu.resume_button.show()
	for dimensions in [Vector2i(320,640),Vector2i(390,844),Vector2i(844,390)]:
		root.content_scale_size = dimensions; root.size = dimensions
		menu.set_safe_insets(Vector4(8,12,8,16))
		for i in range(4): await process_frame
		var bounds := Rect2(Vector2.ZERO,Vector2(dimensions))
		check(bounds.encloses(menu.resume_button.get_global_rect()) and bounds.encloses(menu.primary_button.get_global_rect()),"recovery and primary fit with safe insets "+str(dimensions))
		var rect: Rect2 = menu.figure_rects[0]
		check(bounds.encloses(rect) and is_equal_approx(rect.size.x/rect.size.y,0.5),"single foreground preserves ratio "+str(dimensions))
		if dimensions.x < dimensions.y:
			check(is_equal_approx(rect.get_center().x,dimensions.x/2.0),"single foreground is centered")
	menu.figures.clear(); menu.set_safe_insets(Vector4.ZERO); await process_frame
	check(menu.figure_rects.is_empty(),"title can be used without character art")
	menu.queue_free(); await process_frame
	print("GAME MENU FAILURES: ",failures); quit(1 if failures else 0)
