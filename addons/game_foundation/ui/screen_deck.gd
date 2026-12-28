class_name GFScreenDeck
extends Control
## One visible detail screen: back header, scrolling body, fixed primary action.
signal back_requested
var route := ""
var pages: Dictionary = {}
var header: Label
var back_button: Button
var body: VBoxContainer
var footer: VBoxContainer
var scroll: ScrollContainer
var background: ColorRect
var outer: MarginContainer
var safe := Vector4.ZERO
var content: VBoxContainer
func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	background = ColorRect.new(); background.color = Color.WHITE; background.mouse_filter = Control.MOUSE_FILTER_IGNORE; background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); add_child(background)
	outer = MarginContainer.new(); outer.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); add_child(outer)
	for edge in ["left","right"]: outer.add_theme_constant_override("margin_"+edge,16)
	content = VBoxContainer.new(); outer.add_child(content)
	var top := HBoxContainer.new(); top.custom_minimum_size.y = 56; content.add_child(top)
	back_button = Button.new(); back_button.text = "‹ 뒤로"; back_button.custom_minimum_size = Vector2(72,48); back_button.pressed.connect(func(): back_requested.emit()); top.add_child(back_button)
	header = Label.new(); header.size_flags_horizontal = Control.SIZE_EXPAND_FILL; header.add_theme_font_size_override("font_size",22); header.add_theme_font_override("font",GFMobileTheme.font(650)); top.add_child(header)
	scroll = ScrollContainer.new(); scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED; scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL; content.add_child(scroll)
	scroll.scroll_deadzone = 12
	body = VBoxContainer.new(); body.size_flags_horizontal = Control.SIZE_EXPAND_FILL; body.add_theme_constant_override("separation",16); scroll.add_child(body)
	footer = VBoxContainer.new(); footer.add_theme_constant_override("separation",8); content.add_child(footer)
	resized.connect(_layout)
	_layout()
	var bottom := Control.new(); bottom.custom_minimum_size.y = 16; content.add_child(bottom)
func add_page(id: String, title: String) -> VBoxContainer:
	var page := VBoxContainer.new(); page.name = id; page.set_meta("title",title); page.add_theme_constant_override("separation",16); body.add_child(page); page.hide(); pages[id] = page; return page
func show_page(id: String, root_page := false) -> void:
	if not pages.has(id): return
	_prepare_scroll_content(body)
	route = id
	for key in pages: pages[key].visible = key == id
	header.text = str(pages[id].get_meta("title")); back_button.visible = not root_page
	scroll.scroll_vertical = 0; show()

func _prepare_scroll_content(node: Node) -> void:
	# Stop-filtering panels/buttons create dead zones for native touch scrolling.
	# Ignore overlays stay transparent; text editors retain their selection behavior.
	if node is LineEdit or node is TextEdit or node is Slider: return
	if node is Control and node.mouse_filter != Control.MOUSE_FILTER_IGNORE:
		node.mouse_filter = Control.MOUSE_FILTER_PASS
	for child in node.get_children(): _prepare_scroll_content(child)

func set_safe_insets(value: Vector4) -> void:
	safe = value; _layout()
func _layout() -> void:
	if outer == null: return
	var side := maxi(16,int((size.x-840)/2))
	outer.add_theme_constant_override("margin_left",side+int(safe.x))
	outer.add_theme_constant_override("margin_right",side+int(safe.z))
	outer.add_theme_constant_override("margin_top",int(safe.y))
	outer.add_theme_constant_override("margin_bottom",int(safe.w))
