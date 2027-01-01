class_name GFTableStyle
## The look shared by card tables: colours, texts, buttons and round portraits.
const LIGHT := Color("eef5f1")
const DARK := Color("20180a")
const QUIET := Color("a9c6ba")
const ROUND := """shader_type canvas_item;
// A round portrait with a ring. The ring turns gold on that player's turn.
uniform vec4 ring : source_color = vec4(0.55, 0.36, 0.2, 1.0);
void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0; float soft = fwidth(r);
	vec4 face = texture(TEXTURE, (UV - vec2(0.5)) * 0.98 + vec2(0.5));
	COLOR = mix(face, ring, smoothstep(0.90 - soft, 0.90 + soft, r)) * COLOR;
	COLOR.a *= 1.0 - smoothstep(1.0 - soft * 1.5, 1.0, r);
}"""
static var round_shader: Shader


static func label(node: Label, font_size: int, color := LIGHT) -> Label:
	node.add_theme_font_size_override("font_size", font_size)
	node.add_theme_color_override("font_color", color)
	node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return node


## A label whose lines break between words only. Set its text with whole_words().
static func wrapped(words: String, font_size: int, color := LIGHT) -> Label:
	var node := label(Label.new(), font_size, color)
	node.text = whole_words(words)
	node.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	return node


static func button(words: String, action: Callable, tone := "plain") -> Button:
	var node := Button.new()
	node.text = words
	node.custom_minimum_size.y = 50
	node.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	paint(node, tone)
	node.pressed.connect(action)
	return node


## "main" is the button to press next, "quiet" stands back.
static func paint(node: Button, tone: String) -> void:
	var fill: Color = {"main": Color("f2b632"), "plain": Color("f7f3e6"), "quiet": Color("164c3d")}[tone]
	var edge: Color = {"main": Color("ffe09a"), "plain": Color("c9c2b0"), "quiet": Color("3c7a66")}[tone]
	for item in [["normal", fill], ["disabled", fill], ["hover", fill.lightened(.1)], ["pressed", fill.darkened(.14)]]:
		node.add_theme_stylebox_override(item[0], GFMobileTheme.panel(item[1], edge, 10, 8))
	for key in ["font_color", "font_disabled_color", "font_hover_color", "font_pressed_color", "font_focus_color"]:
		node.add_theme_color_override(key, LIGHT if tone == "quiet" else DARK)


static func portrait(texture: Texture2D = null) -> TextureRect:
	if round_shader == null:
		round_shader = Shader.new()
		round_shader.code = ROUND
	var node := TextureRect.new()
	node.texture = texture
	node.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	node.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	node.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	node.material = ShaderMaterial.new()
	node.material.shader = round_shader
	return node


static func ring(node: TextureRect, active: bool) -> void:
	node.material.set_shader_parameter("ring", Color("ffc94a") if active else Color("8a5a32"))


## Godot may break a Korean line inside a word. A word joiner between letters keeps words whole.
static func whole_words(words: String) -> String:
	var out := ""
	for i in range(words.length()):
		if i > 0 and words[i] not in " \n" and words[i - 1] not in " \n":
			out += "\u2060"
		out += words[i]
	return out


static func put(node: Control, x: float, y: float, w: float, h: float) -> void:
	node.position = Vector2(x, y)
	node.size = Vector2(w, h)


static func clear(box: Node) -> void:
	for child in box.get_children():
		box.remove_child(child)
		child.queue_free()


static func text_width(node: Control, words: String) -> float:
	return (
		node
		. get_theme_font("font")
		. get_string_size(words, HORIZONTAL_ALIGNMENT_LEFT, -1, node.get_theme_font_size("font_size"))
		. x
	)


## One line at the wanted size, or smaller when the room is short, so its end is never cut off.
static func one_line(node: Label, room: float, wanted: int) -> void:
	node.add_theme_font_size_override("font_size", wanted)
	var need := text_width(node, node.text)
	if need > room - 1:
		node.add_theme_font_size_override("font_size", maxi(10, int(wanted * (room - 1) / need)))
