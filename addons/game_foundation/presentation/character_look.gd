class_name GFCharacterLook
extends Resource
## Presentation layout, separate from collision and game state.

@export var frames: SpriteFrames
@export var visible_height = 112.0
@export var padding = 8.0
@export var foot_level = 12.0
@export var weapon_offset = Vector2(24, -32)
@export var marker_height = 124.0
@export var marker_offset_x = 0.0
@export var texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR

func sprite_scale(animation: StringName) -> float:
	var texture = frames.get_frame_texture(animation, 0)
	return visible_height / maxf(1, texture.get_height() - padding * 2)

func sprite_offset(animation: StringName) -> Vector2:
	var texture = frames.get_frame_texture(animation, 0)
	return Vector2(0, foot_level - (texture.get_height() / 2.0 - padding) * sprite_scale(animation))
