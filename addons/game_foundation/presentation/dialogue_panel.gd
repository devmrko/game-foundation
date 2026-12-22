class_name GFDialoguePanel
extends Control
## Dialogue presentation only; the host owns story rules and input routing.
signal selected(index: int)
signal dismissed
var speaker: Label
var line: Label
var choices: VBoxContainer
var scroll: ScrollContainer
var content: VBoxContainer
var margins: MarginContainer
var entries: Array = []

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	margins = MarginContainer.new()
	margins.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	margins.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(margins)
	var column := VBoxContainer.new()
	column.mouse_filter = Control.MOUSE_FILTER_IGNORE
	margins.add_child(column)
	var space := Control.new()
	space.mouse_filter = Control.MOUSE_FILTER_IGNORE
	space.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(space)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", _style("142536", "6f91ac", 20))
	column.add_child(panel)
	scroll = ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	panel.add_child(scroll)
	content = VBoxContainer.new()
	content.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	content.add_theme_constant_override("separation", 12)
	scroll.add_child(content)
	var header := HBoxContainer.new()
	content.add_child(header)
	speaker = Label.new()
	speaker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	speaker.add_theme_font_size_override("font_size", 19)
	header.add_child(speaker)
	var close := Button.new()
	close.text = "대화 닫기 ×"
	close.add_theme_color_override("font_color", Color("f0f4f8"))
	close.focus_mode = Control.FOCUS_NONE
	close.custom_minimum_size.y = 36
	close.pressed.connect(func(): dismissed.emit())
	header.add_child(close)
	line = Label.new()
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	line.add_theme_color_override("font_color", Color("f0f4f8"))
	line.add_theme_font_size_override("font_size", 20)
	content.add_child(line)
	choices = VBoxContainer.new()
	choices.add_theme_constant_override("separation", 6)
	content.add_child(choices)
	resized.connect(_fit)
	content.minimum_size_changed.connect(_fit.call_deferred)
	_fit.call_deferred()

func _style(background: String, border: String, padding: int) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = Color(background)
	style.border_color = Color(border)
	style.set_border_width_all(1)
	style.set_corner_radius_all(10)
	style.content_margin_left = padding
	style.content_margin_right = padding
	style.content_margin_top = 14
	style.content_margin_bottom = 14
	return style

func show_line(person: Dictionary, text: String, options: Array) -> void:
	speaker.text = str(person.get("name", ""))
	speaker.add_theme_color_override("font_color", Color(str(person.get("color", "#f6ce7e"))))
	line.text = text
	entries = options.duplicate(true)
	for child in choices.get_children():
		choices.remove_child(child)
		child.queue_free()
	for position in range(entries.size()):
		var entry: Dictionary = entries[position]
		var button := Button.new()
		var key_hint := "E" if entries.size() == 1 else str(position + 1)
		button.text = "[" + key_hint + "]  " + str(entry.text)
		button.alignment = HORIZONTAL_ALIGNMENT_LEFT
		button.add_theme_color_override("font_color", Color("f0f4f8"))
		button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		button.focus_mode = Control.FOCUS_NONE
		button.custom_minimum_size.y = 44
		button.add_theme_stylebox_override("normal", _style("233c51", "466279", 12))
		button.add_theme_stylebox_override("hover", _style("315b70", "9ddbd9", 12))
		button.add_theme_stylebox_override("pressed", _style("23625f", "9ddbd9", 12))
		var index := int(entry.index)
		button.pressed.connect(func(): selected.emit(index))
		choices.add_child(button)
	scroll.scroll_vertical = 0
	show()
	_fit.call_deferred()

func _fit() -> void:
	if margins == null: return
	var side := maxi(16, int((size.x - 880) / 2))
	margins.add_theme_constant_override("margin_left", side)
	margins.add_theme_constant_override("margin_right", side)
	margins.add_theme_constant_override("margin_bottom", 16)
	scroll.custom_minimum_size.y = minf(content.get_combined_minimum_size().y, maxf(130, size.y * 0.48))
