extends SceneTree
## Run only when replacing source artwork. Runtime consumes native TRES files.

const ART = "res://addons/game_foundation/art/"
const OUTPUT = "res://addons/game_foundation/presentation/resources/"

func _initialize() -> void:
	_build.call_deferred()

func _build() -> void:
	for entry in {"knight": "knight_m", "ranger": "elf_m", "rogue": "elf_f", "mage": "wizzard_m", "goblin": "goblin"}:
		_build_frames(entry, {"knight": "knight_m", "ranger": "elf_m", "rogue": "elf_f", "mage": "wizzard_m", "goblin": "goblin"}[entry])
	var meadow = GFArtTheme.new()
	meadow.id = "meadow"
	meadow.label = "초원 마을 · Kenney"
	meadow.tile_set = _tile_set(ART + "town/tiles.png")
	meadow.floor_tiles.assign([Vector2i(0, 0), Vector2i(1, 0)])
	meadow.path_tile = Vector2i(1, 2)
	meadow.default_skin = "human_explorer"
	meadow.npc_skin = "human_guide"
	_common_textures(meadow)
	ResourceSaver.save(meadow, OUTPUT + "meadow.tres")
	var dungeon = GFArtTheme.new()
	dungeon.id = "dungeon"
	dungeon.label = "돌의 던전 · 0x72"
	dungeon.tile_set = _dungeon_tiles()
	dungeon.floor_tiles.assign([Vector2i(0, 0), Vector2i(1, 0), Vector2i(2, 0)])
	dungeon.path_tile = Vector2i(1, 0)
	dungeon.default_skin = "human_explorer"
	dungeon.npc_skin = "human_guide"
	_common_textures(dungeon)
	dungeon.particle_color = Color("a2c8ff")
	ResourceSaver.save(dungeon, OUTPUT + "dungeon.tres")
	print("ART: wrote 5 SpriteFrames and 2 native theme resources")
	quit()

func _build_frames(key: String, prefix: String) -> void:
	var resource = SpriteFrames.new()
	resource.remove_animation("default")
	for animation in ["idle", "run", "hit"]:
		resource.add_animation(animation)
		resource.set_animation_loop(animation, animation != "hit")
		resource.set_animation_speed(animation, 7 if animation == "idle" else 10)
		for index in range(1 if animation == "hit" else 4):
			var path = ART + "dungeon/frames/%s_%s_anim_f%s.png" % [prefix, animation, index]
			if not ResourceLoader.exists(path):
				path = ART + "dungeon/frames/%s_idle_anim_f0.png" % prefix
			resource.add_frame(animation, load(path))
	ResourceSaver.save(resource, OUTPUT + key + "_frames.tres")

func _tile_set(path: String) -> TileSet:
	var tile_set = TileSet.new()
	tile_set.tile_size = Vector2i(16, 16)
	var source = TileSetAtlasSource.new()
	source.texture = load(path)
	source.texture_region_size = Vector2i(16, 16)
	for y in range(source.texture.get_height() / 16):
		for x in range(source.texture.get_width() / 16):
			source.create_tile(Vector2i(x, y))
	tile_set.add_source(source, 0)
	return tile_set

func _dungeon_tiles() -> TileSet:
	# The author's floor atlas is an unmodified PNG with 16px cells.
	return _tile_set(ART + "dungeon/atlas_floor-16x16.png")

func _common_textures(theme: GFArtTheme) -> void:
	theme.wall = load(ART + "dungeon/frames/wall_mid.png")
	theme.crate = load(ART + "dungeon/frames/crate.png")
	theme.pickup = load(ART + "dungeon/frames/coin_anim_f0.png")
	theme.plant = load(ART + "dungeon/frames/flask_big_green.png")
	theme.weapon = load(ART + "dungeon/frames/weapon_regular_sword.png")
