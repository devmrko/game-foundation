class_name GFCreationWorkbench
extends Control
## Preview authored resources and the existing GFSession story without new dialogue syntax.
@export var content_path = ""
var pack: GFCreationPack
var story: GFSession
var viewport: SubViewport
var world: Node
var choices: VBoxContainer
var text: Label
var dimension: OptionButton

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var theme = Theme.new()
	var font = FontVariation.new()
	font.base_font = load("res://addons/game_foundation/fonts/NotoSansKR.ttf")
	font.variation_opentype = {TextServerManager.get_primary_interface().name_to_tag("wght"): 500}
	theme.default_font = font
	theme.default_font_size = 18
	self.theme = theme
	var margin = MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]: margin.add_theme_constant_override("margin_" + side, 20)
	add_child(margin)
	var column = VBoxContainer.new()
	column.add_theme_constant_override("separation", 10)
	margin.add_child(column)
	dimension = OptionButton.new()
	dimension.add_item("2D 캐릭터·배경")
	dimension.add_item("3D 캐릭터·배경")
	dimension.item_selected.connect(_load_pack)
	dimension.disabled = content_path != ""
	column.add_child(dimension)
	var preview_note := Label.new()
	preview_note.text = "준비된 소재·이야기 미리보기 · 아래 버튼으로 대화와 장소 이동"
	preview_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	preview_note.add_theme_font_size_override("font_size", 15)
	column.add_child(preview_note)
	var container = SubViewportContainer.new()
	container.stretch = true
	container.custom_minimum_size = Vector2(0, 330)
	container.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(container)
	viewport = SubViewport.new()
	viewport.size = Vector2i(960, 500)
	viewport.own_world_3d = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	container.add_child(viewport)
	viewport.size_changed.connect(_fit_2d)
	text = Label.new()
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(text)
	choices = VBoxContainer.new()
	choices.add_theme_constant_override("separation", 6)
	column.add_child(choices)
	_load_pack(0)

func _load_pack(index: int) -> void:
	var loaded = GFCreationPack.open(content_path if content_path != "" else "res://addons/game_foundation/creation/samples/adventure_" + ("2d" if index == 0 else "3d") + ".json")
	if not loaded.errors.is_empty():
		text.text = str(loaded.errors)
		return
	pack = loaded.pack
	dimension.select(0 if pack.data.dimension == "2d" else 1)
	var previous := story.snapshot() if story != null else {}
	story = pack.make_story()
	if not previous.is_empty(): story.restore(previous)
	story.scene_changed.connect(_scene_changed)
	story.dialogue_changed.connect(_refresh)
	_scene_changed(story.scene_id)
	_refresh()

func _scene_changed(id: String) -> void:
	if world != null:
		viewport.remove_child(world)
		world.queue_free()
	world = pack.make_world(id)
	viewport.add_child(world)
	var actor = pack.make_character(story.pack.player_character)
	world.add_child(actor)
	if actor is GFActor: actor.controllable = true
	actor.set_physics_process(false)
	actor.position = world.get_node("PlayerSpawn").position
	for object in story.pack.scenes[id].objects:
		if object.behavior != "interact": continue
		var character = pack.make_character(object.character)
		world.add_child(character)
		character.position = world.get_node("GuideSpawn").position
		if pack.data.dimension == "2d": character.position = Vector2(object.position[0], object.position[1])
		else: character.position += Vector3((float(object.position[0]) - 270.0) / 60.0, 0, (float(object.position[1]) - 250.0) / 60.0)
	if pack.data.dimension == "2d":
		var camera = Camera2D.new()
		camera.name = "PreviewCamera"
		camera.position = Vector2(480, 250)
		world.add_child(camera)
		_fit_2d()

func _fit_2d() -> void:
	if world != null and world.has_node("PreviewCamera"):
		world.get_node("PreviewCamera").zoom = Vector2.ONE * minf(viewport.size.x / 960.0, viewport.size.y / 500.0)

func _refresh() -> void:
	for child in choices.get_children():
		choices.remove_child(child)
		child.queue_free()
	if story.dialogue_id != "":
		var line: Dictionary = story.pack.dialogues[story.dialogue_id]
		text.text = story.pack.characters[line.speaker].name + " · " + line.text
		for choice in story.visible_choices():
			var index: int = choice.index
			_button(choice.text, func(): story.choose(index))
	else:
		text.text = story.pack.scenes[story.scene_id].name + " · " + story.pack.scenes[story.scene_id].objective
		for object in story.pack.scenes[story.scene_id].objects:
			var object_id: String = object.id
			var label = "대화: " + story.pack.characters[object.character].name if object.behavior == "interact" else object.get("label", "이동")
			_button(label, func():
				var error = story.interact(object_id)
				if error != "": text.text = error)

func _button(label: String, callback: Callable) -> void:
	var button = Button.new()
	button.text = label
	button.custom_minimum_size.y = 38
	button.pressed.connect(callback)
	choices.add_child(button)
