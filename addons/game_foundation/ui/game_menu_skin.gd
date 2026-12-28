class_name GFGameMenuSkin
extends RefCounted
## Optional storybook game skin layered on the shared mobile interaction tokens.
const INK := Color("263e39")
const PAPER := Color("fff6df")
const GOLD := Color("f3bf56")
const GREEN := Color("244f46")
static func create() -> Theme:
	var theme := GFMobileTheme.create(GREEN)
	theme.set_color("font_color","Label",INK)
	for kind in ["Button","LineEdit"]:
		for state in ["normal","hover","pressed"]:
			var box := GFMobileTheme.panel(Color("fffbef") if state == "normal" else Color("f6e7bd"),Color("cab888"),12,14)
			box.shadow_color = Color(0.20,0.24,0.16,0.12); box.shadow_offset = Vector2(0,3); box.shadow_size = 2
			theme.set_stylebox(state,kind,box)
	return theme
static func action(button: Button, primary := false) -> void:
	var fill := GOLD if primary else GREEN
	var border := Color("8a5a24") if primary else Color("142f2a")
	for state in ["normal","hover","pressed"]:
		var box := GFMobileTheme.panel(fill.lightened(0.08) if state == "hover" else fill.darkened(0.08) if state == "pressed" else fill,border,14,16)
		box.set_border_width_all(2); box.shadow_color = Color(0.08,0.17,0.12,0.3); box.shadow_size = 0; box.shadow_offset = Vector2(0,5 if state != "pressed" else 1)
		button.add_theme_stylebox_override(state,box)
	for state in ["font_color","font_hover_color","font_pressed_color","font_focus_color"]: button.add_theme_color_override(state,Color("382b17") if primary else Color("fff5dc"))
	button.add_theme_font_override("font",GFMobileTheme.font(750))
