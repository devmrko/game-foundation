class_name GFGameTitleScreen
extends Control
## Reusable game title composition: scenery, uncropped foreground, mode cards.
signal action_pressed(action: String)
var scenery: Texture2D
var figures: Array[Texture2D] = []
var game_title := ""
var subtitle := ""
## Configure before add_child; action IDs belong to the consuming game.
var primary_label := "시작"
var primary_action := "start"
var secondary_label := "함께 플레이"
var secondary_action := "multiplayer"
var resume_label := "이전 게임으로 돌아가기"
var build_label := ""
var story_label := ""
var story_button: Button
var primary_button: Button
var secondary_button: Button
var resume_button: Button
var help_button: Button
var settings_button: Button
var title_label: Label
var subtitle_label: Label
var figure_rects: Array[Rect2] = []
var safe := Vector4.ZERO
var top_shade: GradientTexture2D
var bottom_shade: GradientTexture2D
var caption_font: Font
func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	theme = GFGameMenuSkin.create()
	caption_font = GFMobileTheme.font(500)
	top_shade = _shade(Color(0.08,0.20,0.15,0.58),Color(0.08,0.20,0.15,0))
	bottom_shade = _shade(Color(0.08,0.20,0.15,0),Color(0.08,0.20,0.15,0.72))
	title_label = _label(game_title,44,850)
	title_label.add_theme_color_override("font_color",Color("fff5d7")); title_label.add_theme_color_override("font_outline_color",Color("26463d")); title_label.add_theme_constant_override("outline_size",9)
	title_label.add_theme_color_override("font_shadow_color",Color(0.06,0.18,0.12,0.45)); title_label.add_theme_constant_override("shadow_offset_y",4)
	subtitle_label = _label(subtitle,18,700)
	subtitle_label.add_theme_color_override("font_color",Color("fff7dd")); subtitle_label.add_theme_color_override("font_outline_color",Color("26463d")); subtitle_label.add_theme_constant_override("outline_size",5)
	primary_button = _button(primary_label,primary_action); GFGameMenuSkin.action(primary_button,true)
	primary_button.icon = GFGameSymbols.texture("solo"); primary_button.expand_icon = true; primary_button.add_theme_constant_override("icon_max_width",28)
	secondary_button = _button(secondary_label,secondary_action); GFGameMenuSkin.action(secondary_button)
	secondary_button.icon = GFGameSymbols.texture("party"); secondary_button.expand_icon = true; secondary_button.add_theme_constant_override("icon_max_width",28)
	resume_button = _button(resume_label,"reconnect"); resume_button.hide(); resume_button.visibility_changed.connect(_layout)
	help_button = _button("?","help"); help_button.tooltip_text = "게임 방법"
	story_button = _button(story_label,"story"); story_button.visible = not story_label.is_empty()
	settings_button = _button("","settings"); settings_button.icon = GFGameSymbols.texture("settings"); settings_button.expand_icon = true; settings_button.add_theme_constant_override("icon_max_width",24); settings_button.tooltip_text = "설정"
	resized.connect(_layout); _layout()
func _label(text: String, font_size: int, weight: float) -> Label:
	var node := Label.new(); node.text = text; node.mouse_filter = Control.MOUSE_FILTER_IGNORE; node.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	node.add_theme_font_override("font",GFMobileTheme.font(weight)); node.add_theme_font_size_override("font_size",font_size); add_child(node); return node
func _button(text: String, action: String) -> Button:
	var node := Button.new(); node.text = text; node.focus_mode = Control.FOCUS_NONE; node.custom_minimum_size = Vector2(48,48)
	node.pressed.connect(func(): action_pressed.emit(action)); add_child(node); return node
func set_safe_insets(value: Vector4) -> void:
	safe = value; _layout()
func _place(node: Control, rect: Rect2) -> void:
	node.position = rect.position; node.size = rect.size
func _layout() -> void:
	if primary_button == null: return
	var left := 20.0+safe.x; var right := size.x-20-safe.z; var top := 20.0+safe.y; var bottom := size.y-24-safe.w
	var width := right-left
	var landscape := size.x > size.y*1.45
	var action_x := left; var action_width := width; var action_y := bottom-160
	if landscape:
		action_width = minf(320,width*0.35); action_x = right-action_width; action_y = maxf(top+115,bottom-206)
	var title_width := minf(width,620)
	var title_y := top+4 if landscape else top+52
	_place(title_label,Rect2(Vector2(left+(width-title_width)/2,title_y),Vector2(title_width,76)))
	_place(subtitle_label,Rect2(Vector2(left+(width-title_width)/2,title_y+76),Vector2(title_width,30)))
	title_label.add_theme_font_size_override("font_size",clampi(int(width*0.075),30,56))
	if not landscape:
		_place(primary_button,Rect2(left,action_y,width,62))
		_place(secondary_button,Rect2(left,action_y+76,width,56))
	else:
		_place(primary_button,Rect2(action_x,action_y,action_width,64))
		_place(secondary_button,Rect2(action_x,action_y+80,action_width,58))
	primary_button.add_theme_font_size_override("font_size",22)
	secondary_button.add_theme_font_size_override("font_size",19)
	_place(resume_button,Rect2(action_x,action_y-58,action_width,48))
	_place(settings_button,Rect2(right-48,top,48,48)); _place(help_button,Rect2(right-104,top,48,48))
	_place(story_button,Rect2(left,top,minf(124,width-112),48))
	figure_rects.clear()
	var stage := Rect2(left,top+114 if landscape else top+168,(action_x-left-16) if landscape else width,maxf(80,(bottom-top-130) if landscape else (action_y-top-188)))
	if resume_button.visible and not landscape: stage.size.y = maxf(80,stage.size.y-60)
	var height := minf(stage.size.y,330 if landscape else 360)
	var center := stage.get_center().x
	for i in range(mini(figures.size(),2)):
		var texture := figures[i]
		var figure_size := Vector2(texture.get_width(),texture.get_height())*height/float(texture.get_height())
		if figure_size.x > stage.size.x*0.52: figure_size *= stage.size.x*0.52/figure_size.x
		var offset := 0.0 if figures.size() == 1 else (-0.20 if i == 0 else 0.22)
		var x := center+offset*stage.size.x-figure_size.x/2
		figure_rects.append(Rect2(Vector2(x,stage.end.y-figure_size.y),figure_size))
	queue_redraw()
func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO,size),Color("a9cbbc"))
	if scenery != null:
		var source_size := Vector2(scenery.get_size())
		var scale_factor := maxf(size.x/source_size.x,size.y/source_size.y)
		var crop := size/scale_factor
		draw_texture_rect_region(scenery,Rect2(Vector2.ZERO,size),Rect2(Vector2((source_size.x-crop.x)/2,source_size.y-crop.y),crop))
	# Restrained shade makes title and modes readable over the scenery.
	draw_texture_rect(top_shade,Rect2(0,0,size.x,minf(240,size.y*0.4)),false)
	draw_texture_rect(bottom_shade,Rect2(0,size.y*0.55,size.x,size.y*0.45),false)
	for i in range(figure_rects.size()):
		var rect := figure_rects[i]
		draw_ellipse(rect.get_center()+Vector2(0,rect.size.y/2-3),rect.size.x*0.38,8,Color(0.07,0.15,0.1,0.22))
		draw_texture_rect(figures[i],rect,false)
	draw_string(caption_font,Vector2(20+safe.x,size.y-8-safe.w),build_label,HORIZONTAL_ALIGNMENT_LEFT,-1,11,Color("e5e9d5"))

func _shade(top: Color, bottom: Color) -> GradientTexture2D:
	var gradient := Gradient.new(); gradient.set_color(0,top); gradient.set_color(1,bottom)
	var texture := GradientTexture2D.new(); texture.gradient = gradient; texture.fill_from = Vector2.ZERO; texture.fill_to = Vector2.DOWN; return texture
