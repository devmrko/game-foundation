class_name GFMobileTheme
extends RefCounted
## Godot adapter for pinned mobile-foundation tokens and detail/actionbar layout.
const TOKENS_PATH := "res://addons/game_foundation/ui/mobile_foundation/tokens.json"
static func tokens() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(TOKENS_PATH))
static func panel(fill: Color, border: Color, radius: int = 6, padding: int = 16) -> StyleBoxFlat:
	var box := StyleBoxFlat.new(); box.bg_color = fill; box.border_color = border
	box.set_border_width_all(1); box.set_corner_radius_all(radius); box.set_content_margin_all(padding)
	return box
static func font(weight := 500.0) -> FontVariation:
	var face := FontVariation.new(); face.base_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf"); face.variation_opentype = {TextServerManager.get_primary_interface().name_to_tag("wght"):weight}; return face
static func create(primary := Color("176b57")) -> Theme:
	var t := tokens(); var colors: Dictionary = t.colors
	var theme := Theme.new(); theme.default_font = font(500); theme.default_font_size = t.body
	theme.set_font("font","Button",font(600))
	theme.set_font("font","LineEdit",font(500))
	for kind in ["Label","Button","LineEdit","CheckButton"]:
		theme.set_color("font_color",kind,Color(colors.text))
		theme.set_color("font_focus_color",kind,Color(colors.text))
		theme.set_color("font_hover_color",kind,Color(colors.text))
		theme.set_color("font_pressed_color",kind,Color(colors.text))
		theme.set_color("font_disabled_color",kind,Color(colors.muted))
	for kind in ["Button","LineEdit"]:
		theme.set_stylebox("normal",kind,panel(Color(colors.bg),Color(colors.border),t.radius,12))
		theme.set_stylebox("hover",kind,panel(Color("eaf3ed"),primary,t.radius,12))
		theme.set_stylebox("pressed",kind,panel(Color("dcece4"),primary,t.radius,12))
		theme.set_stylebox("disabled",kind,panel(Color(colors.surface),Color(colors.border),t.radius,12))
		theme.set_stylebox("focus",kind,panel(Color(0,0,0,0),primary,t.radius,2))
	# TooltipPanel has a dark engine default; set its fill and label ink together.
	theme.set_stylebox("panel","TooltipPanel",panel(Color(colors.bg),Color(colors.border),t.radius,12))
	theme.set_color("font_color","TooltipLabel",Color(colors.text))
	theme.set_font("font","TooltipLabel",font(500))
	theme.set_font_size("font_size","TooltipLabel",t.body)
	theme.set_color("font_placeholder_color","LineEdit",Color(colors.muted))
	theme.set_stylebox("panel","PanelContainer",panel(Color(colors.bg),Color(colors.border),t.radius_large))
	for kind in ["VBoxContainer","HBoxContainer","GridContainer"]: theme.set_constant("separation",kind,t.gap)
	return theme
static func primary(button: Button, color := Color("176b57")) -> void:
	for state in ["normal","hover","pressed"]:
		button.add_theme_stylebox_override(state,panel(color.lightened(0.1) if state == "hover" else color.darkened(0.1) if state == "pressed" else color,color,4,12))
	for state in ["font_color","font_focus_color","font_hover_color","font_pressed_color"]: button.add_theme_color_override(state,Color.WHITE)
