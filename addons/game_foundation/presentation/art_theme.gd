class_name GFArtTheme
extends Resource
## Standard Godot resource: replace textures/TileSet in the inspector.

@export var id = ""
@export var label = ""
@export var tile_set: TileSet
@export var floor_tiles: Array[Vector2i] = []
@export var path_tile = Vector2i.ZERO
@export var default_skin = "knight"
@export var npc_skin = "mage"
@export var enemy_skin = "goblin"
@export var wall: Texture2D
@export var crate: Texture2D
@export var pickup: Texture2D
@export var plant: Texture2D
@export var weapon: Texture2D
@export var particle_color = Color("f6d58d")
@export var label_color = Color("ffffff")
@export var shadow_color = Color(0.05, 0.08, 0.1, 0.35)

