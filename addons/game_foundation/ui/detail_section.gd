class_name GFDetailSection
extends PanelContainer
## Readable, optionally collapsible details. Content and actions belong to the game.
const TONES := {
 "info":["edf5fb","175979"], "success":["eaf3eb","326240"],
 "warning":["f8f2e5","795b28"], "danger":["fbefea","8b3c32"],
 "neutral":["f1f2f8","494d7c"]
}
var content: VBoxContainer
var body_label: Label
var heading: Label
var toggle: Button
var _title := ""
var _body := ""
var _tone := "info"
var _collapsible := false
var _expanded := false

func configure(title: String, body: String, tone := "info", collapsible := false, expanded := false) -> void:
 _title = title; _body = body; _tone = tone if TONES.has(tone) else "info"
 _collapsible = collapsible; _expanded = expanded
 if is_node_ready(): _apply()

func _ready() -> void:
 var column := VBoxContainer.new(); column.add_theme_constant_override("separation",8); add_child(column)
 heading = _label(16,650); column.add_child(heading)
 toggle = Button.new(); toggle.custom_minimum_size.y = 48; toggle.alignment = HORIZONTAL_ALIGNMENT_LEFT
 toggle.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
 toggle.add_theme_font_override("font",GFMobileTheme.font(650)); toggle.add_theme_font_size_override("font_size",16)
 toggle.pressed.connect(func(): set_expanded(not _expanded)); column.add_child(toggle)
 content = VBoxContainer.new(); content.add_theme_constant_override("separation",8); column.add_child(content)
 body_label = _label(16,500); body_label.add_theme_color_override("font_color",Color("263a35")); content.add_child(body_label)
 _apply()

func _label(pixels: int, weight: float) -> Label:
 var node := Label.new(); node.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
 node.add_theme_font_override("font",GFMobileTheme.font(weight)); node.add_theme_font_size_override("font_size",pixels)
 node.add_theme_constant_override("line_spacing",4); node.mouse_filter = Control.MOUSE_FILTER_IGNORE
 return node

func set_expanded(value: bool) -> void:
 _expanded = value
 if is_node_ready():
  content.visible = not _collapsible or _expanded
  toggle.text = _title+ (" · 접기" if _expanded else " · 펼치기")
  toggle.accessibility_name = toggle.text

func _apply() -> void:
 var colors: Array = TONES[_tone]; var fill := Color(colors[0]); var ink := Color(colors[1])
 add_theme_stylebox_override("panel",GFMobileTheme.panel(fill,ink.lightened(.48),8,12))
 heading.text = _title; heading.add_theme_color_override("font_color",ink); heading.visible = not _collapsible
 toggle.visible = _collapsible
 for state in ["normal","hover","pressed","disabled"]:
  toggle.add_theme_stylebox_override(state,GFMobileTheme.panel(fill.darkened(.04) if state == "pressed" else fill,ink.lightened(.48),6,8))
 for state in ["font_color","font_hover_color","font_pressed_color","font_focus_color"]: toggle.add_theme_color_override(state,ink)
 toggle.add_theme_stylebox_override("focus",GFMobileTheme.panel(Color.TRANSPARENT,ink,6,2))
 body_label.text = _body; body_label.visible = not _body.is_empty()
 set_expanded(_expanded)
