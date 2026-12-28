extends SceneTree
## Select alpha-bounded atlas regions; original generated PNGs stay unchanged.

const OUTPUT = "res://addons/game_foundation/presentation/resources/"
func _initialize() -> void:
	_build("hero", "human_explorer", 112.0)
	_build("guide", "human_guide", 100.0)
	quit()

func _build(folder: String, skin: String, height: float) -> void:
	var art = "res://addons/game_foundation/art/" + folder + "/"
	var report: Dictionary = {"version": 1, "frames": {}}
	var frames = SpriteFrames.new()
	frames.remove_animation("default")
	var idle = load(art + "idle-source.png").get_image()
	var walking = load(art + "walk-source.png").get_image()
	assert(idle != null and walking != null)
	assert(idle.get_format() == Image.FORMAT_RGBA8 and walking.get_format() == Image.FORMAT_RGBA8)
	var states = ["idle", "run", "hit"]
	if ResourceLoader.exists(art + "kick-source.png"): states.append("kick")
	for state in states:
		var sheet = "walk-source.png" if state == "run" else "kick-source.png" if state == "kick" else "idle-source.png"
		var texture: Texture2D = load(art + sheet)
		var source = texture.get_image()
		var columns = 3 if state == "kick" else 4
		var rows = 4 if state in ["run", "kick"] else 1
		var records: Array = []
		for row in range(4):
			for column in range(columns if rows == 4 else 1):
				var x = column if rows == 4 else row
				var y = row if rows == 4 else 0
				var left = roundi(float(source.get_width()) * x / columns)
				var top = roundi(float(source.get_height()) * y / rows)
				var right = roundi(float(source.get_width()) * (x + 1) / columns)
				var bottom = roundi(float(source.get_height()) * (y + 1) / rows)
				var cell = Rect2i(left, top, right - left, bottom - top)
				var bounds = _opaque_bounds(source, cell)
				assert(bounds.size.x > 20 and bounds.size.y > 100, "Missing character in atlas cell")
				assert(source.get_pixel(left, top).a < 0.1, "Atlas cell background must be transparent")
				records.append({"row": row, "column": column, "bounds": bounds, "cell_left": left, "cell_width": right - left})
		var canvas = Vector2i.ZERO
		for record in records: canvas = canvas.max(record.bounds.size + Vector2i(16, 16))
		if state == "kick": canvas.x = ceili(float(source.get_width()) / columns) + 16
		for row in range(4):
			var animation = state + "_" + ["down", "left", "up", "right"][row]
			frames.add_animation(animation)
			frames.set_animation_loop(animation, state not in ["hit", "kick"])
			frames.set_animation_speed(animation, 7 if state == "run" else 3)
			report.frames[animation] = []
			for record in records:
				if record.row != row: continue
				var bounds: Rect2i = record.bounds
				var atlas = AtlasTexture.new()
				atlas.atlas = texture
				atlas.region = Rect2(bounds)
				var horizontal = bounds.position.x - record.cell_left + 8 if state == "kick" else (canvas.x - bounds.size.x) / 2.0
				atlas.margin = Rect2(Vector2(horizontal, canvas.y - 8 - bounds.size.y), Vector2(canvas - bounds.size))
				atlas.filter_clip = true
				frames.add_frame(animation, atlas)
				report.frames[animation].append([bounds.position.x, bounds.position.y, bounds.size.x, bounds.size.y])
		frames.add_animation(state)
		frames.set_animation_speed(state, frames.get_animation_speed(state + "_down"))
		frames.set_animation_loop(state, state not in ["hit", "kick"])
		for index in range(frames.get_frame_count(state + "_down")):
			frames.add_frame(state, frames.get_frame_texture(state + "_down", index))
	ResourceSaver.save(frames, OUTPUT + skin + "_frames.tres")
	var look = GFCharacterLook.new()
	look.frames = load(OUTPUT + skin + "_frames.tres")
	look.visible_height = height
	if skin == "human_guide":
		look.marker_height = 48.0
		look.marker_offset_x = -32.0
	ResourceSaver.save(look, OUTPUT + skin + "_look.tres")
	var error = GFStorage.write_json(art + "layout.json", report)
	assert(error == "", error)
	print(skin + ": 4 directional idle poses and 4 x 4 walk frames, normalized feet/height")

func _opaque_bounds(source: Image, cell: Rect2i) -> Rect2i:
	var start = cell.end
	var end = cell.position
	for y in range(cell.position.y, cell.end.y):
		for x in range(cell.position.x, cell.end.x):
			if source.get_pixel(x, y).a > 0.5:
				start = start.min(Vector2i(x, y))
				end = end.max(Vector2i(x + 1, y + 1))
	return Rect2i(start, end - start)
