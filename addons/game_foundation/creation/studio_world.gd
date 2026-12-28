class_name GFStudioWorld
extends GFWorld
## Images replace presentation; movement, collisions and proximity remain in GFWorld.
signal built
var images: Dictionary = {}
var backdrop: Sprite2D

func _physics_process(delta: float) -> void:
	super._physics_process(delta)
	if actor == null: return
	var near_npc := false
	for child in get_children():
		if child is GFActor and child != actor:
			near_npc = near_npc or actor.position.distance_to(child.position) < 110
			child.caption_visible = session.dialogue_id == ""
			child.queue_redraw()
	actor.caption_visible = session.dialogue_id == "" and not near_npc

func build() -> void:
	super.build()
	backdrop = null
	if images.get(session.scene_id) is Texture2D:
		ground_layer.hide()
		var scenery = get_node_or_null("SceneryTiles")
		if scenery != null: scenery.hide()
		backdrop = Sprite2D.new()
		backdrop.texture = images[session.scene_id]
		backdrop.centered = false
		backdrop.scale = GFContent.WORLD_SIZE / Vector2(backdrop.texture.get_size())
		backdrop.z_index = -19
		add_child(backdrop)
	built.emit()

func _make_actor(id: String, fallback_skin: String) -> GFActor:
	var character := super._make_actor(id, fallback_skin)
	if images.get(id) is Texture2D:
		var frames := SpriteFrames.new()
		for animation in ["idle", "run", "hit"]:
			if not frames.has_animation(animation): frames.add_animation(animation)
			frames.add_frame(animation, images[id])
		var look := GFCharacterLook.new()
		look.frames = frames
		look.visible_height = 124
		look.padding = 0
		look.foot_level = 0
		look.marker_height = 138
		character.skin_id = "knight"
		character.look_override = look
	else:
		character.skin_id = "human_explorer" if id == session.pack.player_character else "human_guide"
		if id == "archivist": character.modulate = Color("c9d4ff")
	return character
