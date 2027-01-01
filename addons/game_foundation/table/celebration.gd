class_name GFCelebration
extends Control
## Large words that pop up over a place, with paper snow for a real win.
var words := Label.new()
var paper := CPUParticles2D.new()
var said := ""


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	GFTableStyle.label(words, 34, Color("ffe07a"))
	words.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	words.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	words.z_index = 8
	words.add_theme_color_override("font_outline_color", GFTableStyle.DARK)
	words.add_theme_constant_override("outline_size", 10)
	words.hide()
	add_child(words)
	build_paper()


func build_paper() -> void:
	paper.emitting = false
	paper.one_shot = true
	paper.amount = 60
	paper.lifetime = 2.2
	paper.explosiveness = .9
	paper.z_index = 7
	paper.direction = Vector2(0, -1)
	paper.spread = 70
	paper.initial_velocity_min = 160
	paper.initial_velocity_max = 380
	paper.gravity = Vector2(0, 420)
	paper.scale_amount_min = 5
	paper.scale_amount_max = 9
	paper.angular_velocity_min = -300
	paper.angular_velocity_max = 300
	var colors := Gradient.new()
	colors.interpolation_mode = Gradient.GRADIENT_INTERPOLATE_CONSTANT
	colors.offsets = PackedFloat32Array([0, .25, .5, .75])
	colors.colors = PackedColorArray([Color("f2b632"), Color("ff7a6b"), Color("7ad1ff"), Color("9be38a")])
	paper.color_initial_ramp = colors
	add_child(paper)


## Says the praise once; "" makes ready for the next one.
func praise(line: String, over: Rect2, big: bool) -> void:
	if line == "":
		said = ""
		words.hide()
		return
	if line == said:
		return
	said = line
	words.text = line
	words.add_theme_font_size_override("font_size", 38 if size.x >= 700 else 28)
	words.size = Vector2(over.size.x, 60)
	words.position = over.get_center() - words.size / 2
	words.pivot_offset = words.size / 2
	words.modulate.a = 1
	words.show()
	var show := create_tween()
	show.tween_property(words, "scale", Vector2.ONE, .35).from(Vector2(.4, .4)).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	show.tween_interval(1.5 if big else .8)
	show.tween_property(words, "modulate:a", 0.0, .3)
	show.tween_callback(words.hide)
	if big:
		paper.position = over.get_center()
		paper.restart()
		paper.emitting = true
