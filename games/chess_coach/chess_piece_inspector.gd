class_name GFChessPieceInspector
extends VBoxContainer
signal preview_requested(from: String, to: String)
signal analysis_requested
signal close_requested
var heading: Label
var bio: Label
var role_body: Label
var can_body: Label
var cannot_body: Label
var special_body: Label
var current_body: Label
var advice_note: Label
var advice_body: Label
var option_list: VBoxContainer
var option_detail: Label
var analysis_button: Button
var rules: VBoxContainer
var story_button: Button
var info: Dictionary = {}

func label(value: String, font_size := 15, ink := Color("263a35"), bold := false) -> Label:
	var node := Label.new(); node.text = value; node.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	node.add_theme_font_size_override("font_size",font_size); node.add_theme_color_override("font_color",ink)
	if bold: node.add_theme_font_override("font",GFMobileTheme.font(650))
	node.add_theme_constant_override("line_spacing",4); node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return node
func section(title: String, fill: Color, accent: Color) -> VBoxContainer:
	var panel := PanelContainer.new(); panel.add_theme_stylebox_override("panel",GFMobileTheme.panel(fill,accent.lightened(.48),8,12)); add_child(panel)
	var column := VBoxContainer.new(); column.add_theme_constant_override("separation",8); panel.add_child(column)
	column.add_child(label(title,16,accent,true)); return column
func action(title: String, callback: Callable, parent: Node) -> Button:
	var node := Button.new(); node.text = title; node.custom_minimum_size.y = 44
	node.add_theme_stylebox_override("normal",GFMobileTheme.panel(Color("fffdf6"),Color("a1b7c2"),6,10)); node.add_theme_color_override("font_color",Color("164a66"))
	node.pressed.connect(callback); parent.add_child(node); return node
func _ready() -> void:
	add_theme_constant_override("separation",12)
	var title_box := PanelContainer.new(); title_box.add_theme_stylebox_override("panel",GFMobileTheme.panel(Color("173e55"),Color("173e55"),8,12)); add_child(title_box)
	heading = label("",20,Color("ffffff"),true); title_box.add_child(heading)
	var advice := section("지금 이렇게 검토해 보세요",Color("edf5fb"),Color("175979"))
	advice_body = label(""); advice.add_child(advice_body)
	option_list = VBoxContainer.new(); option_list.add_theme_constant_override("separation",6); advice.add_child(option_list)
	option_detail = label("",14); advice.add_child(option_detail); option_detail.hide()
	advice_note = label("합법 수의 검토 예시입니다. 누르면 경로만 표시합니다.",12,Color("4b6879")); advice.add_child(advice_note)
	analysis_button = action("전체 국면의 후보 분석",func(): analysis_requested.emit(),advice)
	var current := section("현재 국면",Color("f1f2f8"),Color("494d7c")); current_body = label(""); current.add_child(current_body)
	var role := section("이 말의 역할",Color("f2f5ed"),Color("3d6041")); role_body = label(""); role.add_child(role_body)
	story_button = action("이야기 속 인물",func(): bio.visible = not bio.visible,self)
	bio = label("",14,Color("53645a")); add_child(bio); bio.hide()
	var rule_button := action("이동 규칙 · 가능 / 제한  ▾",func(): rules.visible = not rules.visible,self)
	rules = VBoxContainer.new(); rules.add_theme_constant_override("separation",10); add_child(rules); rules.hide()
	for entry in [["할 수 있는 것","eaf3eb","326240"],["할 수 없는 것","fbefea","8b3c32"],["특수 규칙","f8f2e5","795b28"]]:
		var panel := PanelContainer.new(); panel.add_theme_stylebox_override("panel",GFMobileTheme.panel(Color(entry[1]),Color(entry[2]).lightened(.5),8,12)); rules.add_child(panel)
		var column := VBoxContainer.new(); column.add_theme_constant_override("separation",6); panel.add_child(column)
		column.add_child(label(entry[0],16,Color(entry[2]),true)); var body := label(""); column.add_child(body)
		if entry[0] == "할 수 있는 것": can_body = body
		elif entry[0] == "할 수 없는 것": cannot_body = body
		else: special_body = body
	action("국면 설명으로",func(): close_requested.emit(),self)
func display(value: Dictionary) -> void:
	if str(info.get("square","")) != str(value.square):
		bio.hide(); rules.hide(); option_detail.hide()
	info = value; analysis_button.disabled = not info.get("canAnalyze",true); heading.text = "선택됨 · "+str(info.title)
	role_body.text = str(info.role); can_body.text = str(info.can); cannot_body.text = str(info.cannot); special_body.text = str(info.special)
	current_body.text = str(info.context); bio.text = str(info.get("bio","")); story_button.visible = not bio.text.is_empty()
	var advice: Dictionary = info.get("advice",{})
	advice_body.text = str(advice.get("summary","먼저 내 킹의 체크와 공격받는 말을 살펴보세요."))
	for child in option_list.get_children(): option_list.remove_child(child); child.queue_free()
	for option in advice.get("options",[]):
		var choice: Dictionary = option
		action(str(choice.title)+"  ·  보기",func():
			option_detail.text = str(choice.reason); option_detail.show(); preview_requested.emit(choice.from,choice.to),option_list)
