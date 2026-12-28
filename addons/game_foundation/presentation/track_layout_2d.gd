class_name GFTrackLayout2D
extends RefCounted
## Orientation/input projection and aspect-preserving scenery camera.
var orientation := "vertical"
var transform := Transform2D.IDENTITY
var background_source := Rect2()
var scale_factor := 1.0
var lateral_scale := 1.0
var road_width := 400.0
var scenery_curve: Curve
var course_length := 1.0

func configure(view_size: Vector2, image_size: Vector2, length: float, progress: float) -> void:
	if view_size.x <= 0 or view_size.y <= 0 or image_size.x <= 0 or image_size.y <= 0 or length <= 0: return
	course_length = length
	if orientation == "vertical":
		scale_factor = maxf(view_size.x/image_size.x,view_size.y/image_size.y)
		var world_height := image_size.y*scale_factor
		var start := world_height-130
		# A minimum world-unit scale makes a long course overshoot the scenery.
		var finish_margin := minf(220.0,view_size.y*0.7)
		var units := (start-finish_margin)/length
		var camera := clampf(start-_scenery_progress(progress)*units-view_size.y*0.70,0,maxf(0,world_height-view_size.y))
		road_width = view_size.x*0.38
		lateral_scale = road_width/220.0
		# Physical distances must not be compressed or warped by scenery traversal.
		var track_units := maxf(0.2,view_size.y/1400.0)
		transform = Transform2D(Vector2(0,-track_units),Vector2(lateral_scale,0),Vector2(view_size.x/2,view_size.y*0.70+progress*track_units))
		background_source = Rect2(Vector2((image_size.x-view_size.x/scale_factor)/2,camera/scale_factor),view_size/scale_factor)
	else:
		var camera := clampf(progress-240,0,maxf(0,length-view_size.x+100))
		transform = Transform2D(Vector2.RIGHT,Vector2.DOWN,Vector2(-camera,view_size.y-130))
		road_width = 210
		lateral_scale = 1
		scale_factor = maxf(view_size.x/image_size.x,view_size.y/image_size.y)
		var extent := view_size/scale_factor
		background_source = Rect2((image_size-extent)/2,extent)

func project(progress: float, lateral: float) -> Vector2:
	return transform*Vector2(progress,lateral)

func _scenery_progress(progress: float) -> float:
	if scenery_curve == null: return progress
	return scenery_curve.sample(clampf(progress/course_length,0,1))*course_length

func input_axis(screen_axis: Vector2) -> Vector2:
	return Vector2(-screen_axis.y,screen_axis.x) if orientation == "vertical" else screen_axis

## Aspect-preserving crop constrained to a content-defined region of an atlas.
static func fit_source_region(view_size: Vector2, image_size: Vector2, region: Rect2) -> Rect2:
	if view_size.x <= 0 or view_size.y <= 0 or region.size.x <= 0 or region.size.y <= 0: return Rect2()
	var pixels := Rect2(region.position*image_size,region.size*image_size)
	var cover := maxf(view_size.x/pixels.size.x,view_size.y/pixels.size.y)
	var extent := view_size/cover
	return Rect2(pixels.get_center()-extent/2,extent)
