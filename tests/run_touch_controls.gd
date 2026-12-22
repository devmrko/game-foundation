extends SceneTree
var failures := 0
var pad: GFTouchGamepad
var fired: Array[String] = []
func check(ok: bool, label: String) -> void:
	print("TOUCH ","OK " if ok else "FAIL ",label)
	if not ok: failures += 1
func touch(id: int, at: Vector2, down: bool, canceled := false) -> void:
	var event := InputEventScreenTouch.new()
	event.index = id; event.position = at; event.pressed = down; event.canceled = canceled
	root.push_input(event,true)
func drag(id: int, at: Vector2) -> void:
	var event := InputEventScreenDrag.new(); event.index = id; event.position = at; root.push_input(event,true)
func mouse(at: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new(); event.position = at; event.button_index = MOUSE_BUTTON_LEFT; event.pressed = down; root.push_input(event,true)
func _initialize() -> void: run.call_deferred()
func run() -> void:
	pad = GFTouchGamepad.new(); root.add_child(pad); pad.size = Vector2(356,180)
	pad.configure([{"id":"skill","label":"A","name":"능력"},{"id":"item","label":"B","name":"아이템"}])
	pad.action_pressed.connect(func(action): fired.append(action))
	pad.enabled = true; await process_frame
	var center := pad.stick_center()
	touch(0,center,true); drag(0,center+Vector2(0,-100))
	check(pad.axis.is_equal_approx(Vector2.UP),"stick clamps outside drag to full speed")
	touch(1,pad.button_center(0),true)
	check(fired == ["skill"] and pad.axis == Vector2.UP,"second finger fires A while first finger keeps moving")
	touch(2,pad.button_center(1),true)
	check(fired == ["skill","item"] and pad.axis == Vector2.UP,"third finger independently fires B")
	touch(1,Vector2(-100,-100),false)
	check(pad.axis == Vector2.UP,"releasing action outside control preserves stick")
	drag(2,center+Vector2.RIGHT*48)
	check(pad.axis == Vector2.UP,"action finger cannot steal stick")
	touch(0,Vector2(-100,-100),false,true)
	check(pad.axis == Vector2.ZERO and pad.stick_id == -2,"canceled stick returns to neutral outside bounds")
	touch(2,pad.button_center(1),false)
	touch(0,center,true); drag(0,center+Vector2(2,0))
	check(pad.axis == Vector2.ZERO,"small center movement stays within deadzone")
	drag(0,center+Vector2(-80,-80))
	check(is_equal_approx(pad.axis.length(),1),"diagonal drag never exceeds unit magnitude")
	pad.enabled = false
	check(pad.axis == Vector2.ZERO and pad.owners.is_empty(),"blocking gameplay clears all fingers")
	touch(0,center,true); touch(1,pad.button_center(0),true)
	check(pad.axis == Vector2.ZERO and fired.size() == 2,"blocked controls reject new input")
	pad.enabled = true; pad.set_status("item","없음",false)
	touch(1,pad.button_center(1),true); touch(1,pad.button_center(1),false)
	check(fired.size() == 2,"unavailable item button does not dispatch")
	mouse(center,true)
	var motion := InputEventMouseMotion.new(); motion.position = center+Vector2.RIGHT*48; root.push_input(motion,true)
	check(pad.axis == Vector2.RIGHT,"mouse drag uses same analog stick")
	mouse(Vector2(-10,-10),false)
	check(pad.axis == Vector2.ZERO,"mouse release outside clears stick")
	touch(0,center,true); drag(0,center+Vector2.UP*48)
	root.focus_exited.emit()
	check(pad.axis == Vector2.ZERO and pad.owners.is_empty(),"window focus loss clears held touch")
	check(center.x+68 < pad.button_center(0).x-42 and pad.button_center(1).x+42 < pad.size.x,"356-wide control areas remain separate")
	var feedback := GFVisualFeedback.new(); root.add_child(feedback)
	feedback.play("collect",Vector2.ZERO,"상자 획득")
	var caption: Label
	for child in feedback.get_children():
		if child is Label: caption = child
	check(caption != null and caption.get_theme_font("font").has_char("획".unicode_at(0)),"feedback captions use a font with Korean glyphs")
	feedback.queue_free(); pad.queue_free(); await process_frame
	print("TOUCH FAILURES: ",failures); quit(1 if failures else 0)
