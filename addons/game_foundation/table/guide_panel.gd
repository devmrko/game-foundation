class_name GFGuidePanel
extends PanelContainer
## The panel that speaks to the learner: a teacher's face, a tag and a text that has a short and a full form.
signal detail_changed
var detail := false  ## the full text is shown only when asked for
var face: TextureRect
var tag := Label.new()
var more: Button
var scroll := ScrollContainer.new()
var text := Label.new()
var wanted_font := 16


func _init(teacher: Texture2D = null) -> void:
	add_theme_stylebox_override("panel", GFMobileTheme.panel(Color("fbf4e0"), Color("d8c48f"), 12, 10))
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	add_child(row)
	face = GFTableStyle.portrait(teacher)
	face.custom_minimum_size = Vector2(56, 56)
	face.size_flags_vertical = SIZE_SHRINK_BEGIN
	row.add_child(face)
	var words := VBoxContainer.new()
	words.size_flags_horizontal = SIZE_EXPAND_FILL
	words.add_theme_constant_override("separation", 4)
	row.add_child(words)
	words.add_child(build_tag_row())
	scroll.size_flags_vertical = SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	words.add_child(scroll)
	GFTableStyle.label(text, 16, Color("2b2415"))
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.size_flags_horizontal = SIZE_EXPAND_FILL
	scroll.add_child(text)
	scroll.resized.connect(settle)


func build_tag_row() -> HBoxContainer:
	var row := HBoxContainer.new()
	GFTableStyle.label(tag, 14, Color("8a5a00"))
	tag.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	tag.size_flags_horizontal = SIZE_EXPAND_FILL
	tag.size_flags_vertical = SIZE_SHRINK_CENTER
	row.add_child(tag)
	more = GFTableStyle.button("자세히", turn_detail, "quiet")
	more.size_flags_horizontal = SIZE_FILL
	more.size_flags_vertical = SIZE_SHRINK_CENTER
	more.add_theme_font_size_override("font_size", 13)
	for key in ["normal", "hover", "pressed"]:
		var box: StyleBox = more.get_theme_stylebox(key)
		box.content_margin_top = 2
		box.content_margin_bottom = 2
	row.add_child(more)
	return row


func turn_detail() -> void:
	detail = not detail
	detail_changed.emit()


## `guide`: {tag, text} and, when there is a short form, {short}.
func show_guide(guide: Dictionary) -> void:
	var brief: bool = guide.get("short") is String
	tag.text = guide.tag
	scroll.scroll_vertical = 0
	more.visible = brief
	more.text = "짧게" if detail else "자세히"
	text.text = GFTableStyle.whole_words(guide.short if brief and not detail else guide.text)
	settle.call_deferred()


func fit(font_size: int, with_face: bool, low: bool) -> void:
	wanted_font = font_size
	tag.add_theme_font_size_override("font_size", 16 if font_size > 19 else 14)
	face.visible = with_face
	more.custom_minimum_size = Vector2(66, 24 if low else 36)
	settle.call_deferred()


## The largest size from the wanted one down to 13 at which the whole text is in view; below that it scrolls.
func settle() -> void:
	var chosen := GFTextFit.fit(text, scroll.size, wanted_font)
	# A bar takes width, which would wrap the words into more lines and so keep itself in view.
	scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_SHOW_NEVER if chosen > 13 else ScrollContainer.SCROLL_MODE_AUTO
