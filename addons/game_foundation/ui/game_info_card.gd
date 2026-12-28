class_name GFGameInfoCard
extends PanelContainer
## Compact details for a selected character, item, or mode. No game rules.
var heading: Label
var summary: Label
var detail: Label
func _ready() -> void:
	add_theme_stylebox_override("panel",GFMobileTheme.panel(Color("fffbef"),Color("cbb98b"),12,16))
	var column := VBoxContainer.new(); column.add_theme_constant_override("separation",10); add_child(column)
	heading = _label(22,750); column.add_child(heading)
	summary = _label(15,500); column.add_child(summary)
	var divider := HSeparator.new(); column.add_child(divider)
	detail = _label(15,650); detail.add_theme_color_override("font_color",Color("75541f")); column.add_child(detail)
func _label(pixels: int, weight: float) -> Label:
	var node := Label.new(); node.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	node.add_theme_font_override("font",GFMobileTheme.font(weight)); node.add_theme_font_size_override("font_size",pixels)
	node.add_theme_color_override("font_color",GFGameMenuSkin.INK); return node
func set_content(title: String, body: String, action: String) -> void:
	heading.text = title; summary.text = body; detail.text = action
