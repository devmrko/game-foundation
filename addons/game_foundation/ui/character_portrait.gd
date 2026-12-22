class_name GFCharacterPortrait
extends Control
## Fixed portrait stage; visible bounds exclude source-file transparent padding.
var texture: Texture2D
var visible_bounds := Rect2()
var padding := 8.0

func _ready() -> void:
	custom_minimum_size.y = 224
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	resized.connect(queue_redraw)

func set_portrait(value: Texture2D, bounds := Rect2()) -> void:
	texture = value
	visible_bounds = bounds
	if texture != null:
		var image := texture.get_image()
		var full := Rect2(Vector2.ZERO,texture.get_size())
		if visible_bounds.size.x <= 0 or visible_bounds.size.y <= 0:
			visible_bounds = Rect2(image.get_used_rect()) if image != null else full
		visible_bounds = visible_bounds.intersection(full)
	queue_redraw()

func portrait_rect() -> Rect2:
	if texture == null or visible_bounds.size.x <= 0 or visible_bounds.size.y <= 0: return Rect2()
	var available := (size-Vector2.ONE*padding*2).max(Vector2.ZERO)
	var scale_factor := minf(available.x/visible_bounds.size.x,available.y/visible_bounds.size.y)
	var extent := visible_bounds.size*scale_factor
	return Rect2(Vector2((size.x-extent.x)/2,size.y-padding-extent.y),extent)

func _draw() -> void:
	if texture != null and portrait_rect().has_area():
		draw_texture_rect_region(texture,portrait_rect(),visible_bounds)
