class_name GFTerrain
extends RefCounted
## Uses TileMapLayer/TileSet rather than implementing another tile renderer.

static func build(world: Node2D, theme: GFArtTheme) -> TileMapLayer:
	var ground = TileMapLayer.new()
	ground.name = "GroundTiles"
	ground.tile_set = theme.tile_set
	ground.scale = Vector2(2, 2)
	ground.z_index = -20
	ground.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	for y in range(16):
		for x in range(30):
			var tile: Vector2i = theme.floor_tiles[(x * 17 + y * 31) % theme.floor_tiles.size()]
			ground.set_cell(Vector2i(x, y), 0, tile)
	world.add_child(ground)
	# A consistent walking route keeps scenery legible across all genre examples.
	if theme.id == "meadow":
		for y in range(6, 10):
			for x in range(1, 29):
				var tile = Vector2i(1, 2)
				if y == 6: tile.y = 1
				if y == 9: tile.y = 3
				if x == 1: tile.x = 0
				if x == 28: tile.x = 2
				ground.set_cell(Vector2i(x, y), 0, tile)
		var scenery = TileMapLayer.new()
		scenery.name = "SceneryTiles"
		scenery.tile_set = theme.tile_set
		scenery.scale = Vector2(2, 2)
		scenery.z_index = -10
		scenery.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		for x in [1, 3, 5, 8, 11, 18, 22, 26, 28]:
			for y in [1, 13]:
				scenery.set_cell(Vector2i(x, y), 0, Vector2i(4, 0))
				scenery.set_cell(Vector2i(x, y + 1), 0, Vector2i(4, 1))
		# Small roof/door arrangements assembled from the unmodified atlas.
		for start in [Vector2i(9, 2), Vector2i(23, 2)]:
			for x in range(3):
				scenery.set_cell(start + Vector2i(x, 0), 0, Vector2i(x, 4))
				scenery.set_cell(start + Vector2i(x, 1), 0, Vector2i(x, 5))
				scenery.set_cell(start + Vector2i(x, 2), 0, Vector2i(x, 6))
		world.add_child(scenery)
	else:
		# Author's wall texture around the room; collisions remain engine-owned.
		var border = Node2D.new()
		border.z_index = -10
		for x in range(30):
			for y in [0, 15]:
				var sprite = Sprite2D.new()
				sprite.texture = theme.wall
				sprite.position = Vector2(x * 32 + 16, y * 32 + 16)
				sprite.scale = Vector2(2, 2)
				sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
				border.add_child(sprite)
		world.add_child(border)
	return ground
