class_name GFActionBar
extends GridContainer
## The buttons of a turn. New ones wait a moment, because quick taps would answer the next question.
signal chosen(id: String)
var ready_at := 0
var last_press := -1000
var asked := ""  ## what the last buttons were for, to tell new buttons from redrawn ones


## `buttons`: [{id, label, tone, off}]. `words`: what is being asked. `pause`: milliseconds before new buttons can be pressed.
func show_buttons(buttons: Array, words: String, pause: int, font_size := 16) -> void:
	GFTableStyle.clear(self)
	var question := words + str(buttons.map(func(b): return b.id))
	var fresh := question != asked
	asked = question
	if fresh:
		ready_at = Time.get_ticks_msec() + pause
	for item in buttons:
		var id: String = item.id
		var node := GFTableStyle.button(item.label, func(): press(id), item.tone)
		node.clip_text = true
		node.add_theme_font_size_override("font_size", font_size)
		add_child(node)
		if item.get("off", false):
			node.disabled = true
			node.modulate.a = .4
		elif fresh:
			node.create_tween().tween_property(node, "modulate:a", 1.0, pause / 1000.0).from(.45)


func press(id: String) -> void:
	var now := Time.get_ticks_msec()
	if now < ready_at:
		ready_at = maxi(ready_at, now + 600)
		return  # still tapping what was here before
	if now - last_press > 400:
		last_press = now
		chosen.emit(id)


## Sets the columns for a width of w and returns the height the buttons need. `one_row`: all labels are short.
func height_for(w: float, high: float, one_row := false) -> float:
	var amount := get_child_count()
	if amount == 0:
		return 0.0
	var long_words := get_children().any(func(b): return b.text.length() > 9)
	columns = amount if one_row else 2 if amount > 3 or (amount == 3 and w < 480 and long_words) else amount
	add_theme_constant_override("h_separation", 8)
	add_theme_constant_override("v_separation", 6)
	for node in get_children():
		node.custom_minimum_size.y = high
	var rows := ceili(float(amount) / columns)
	return rows * high + (rows - 1) * 6.0
